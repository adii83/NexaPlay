using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NexaPlay.Contracts.Navigation;
using NexaPlay.Contracts.Services;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Helpers;
using NexaPlay.Presentation.Helpers;
using NexaPlay.Core.Models;
using NexaPlay.Presentation.Views.Pages;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace NexaPlay.Presentation.ViewModels;

public sealed partial class BypassGameDetailViewModel : ObservableObject
{
    private readonly IMetadataService _metadata;
    private readonly ISteamStoreService _storeService;
    private readonly IBypassGamesDataService _bypassGamesData;
    private readonly INexaPlayOverrideService _nexaPlayOverride;
    private readonly IBypassTutorialVideoService _tutorialVideoService;
    private readonly ILicenseService _licenseService;
    private readonly IAppLogService _log;
    private readonly INavigationService _nav;
    private readonly IWindowsDefenderService _defender;
    private readonly IBypassExecutionService _bypassExecution;
    private CancellationTokenSource? _bypassCts;
    private readonly IAccountReportService _accountReportService;
    private readonly ISteamSharingWebsiteSource _steamSharingWebsite;
    private readonly ISteamGuardService _steamGuard;
    private CancellationTokenSource? _steamGuardCodeCts;
    private SteamSharingAppAccess? _nativeAppReference;
    private readonly SteamSharingAppAccess _nativeGuideReference=new(Core.Constants.SteamSharingWebsiteSettings.Origin);

    [ObservableProperty] public partial GameEntry? Game { get; set; }
    [ObservableProperty] public partial GameDetailEntry? Detail { get; set; }
    [ObservableProperty] public partial bool IsDetailLoading { get; set; }
    [ObservableProperty] public partial bool IsDetailAvailable { get; set; }
    public bool IsAccessDenied { get; private set; }

    [ObservableProperty] public partial IReadOnlyList<string> HeroBackgroundCandidates { get; set; } = [];
    [ObservableProperty] public partial string GameIconUrl { get; set; }
    [ObservableProperty] public partial FixEntry? BypassEntry { get; set; }
    [ObservableProperty] public partial string CoverArtUrl { get; set; }
    [ObservableProperty] public partial string TutorialVideoTitle { get; set; } = "Tutorial Video";
    [ObservableProperty] public partial string TutorialVideoEmbedUrl { get; set; } = string.Empty;
    [ObservableProperty] public partial string TutorialVideoWatchUrl { get; set; } = string.Empty;
    [ObservableProperty] public partial string TutorialVideoThumbnailUrl { get; set; } = string.Empty;
    public bool HasTutorialVideo => !string.IsNullOrWhiteSpace(TutorialVideoEmbedUrl);

    public IReadOnlyList<string> GenreTags => BuildGenreTags(Game?.Genre);
    public int DisplayAppId => Game?.AppId ?? BypassEntry?.AppId ?? 0;
    public string DisplayTitle => !string.IsNullOrWhiteSpace(Game?.Name) ? Game.Name
        : !string.IsNullOrWhiteSpace(BypassEntry?.Title) ? BypassEntry.Title : $"App {DisplayAppId}";
    public string DisplayShortDescription => Detail?.ShortDescription ?? Game?.ShortDescription ?? string.Empty;
    public string DisplayDeveloper => Detail?.Developers.Count > 0 ? string.Join(", ", Detail.Developers) : Game?.DeveloperDisplay ?? string.Empty;
    public string DisplayPublisher => Detail?.Publishers.Count > 0 ? string.Join(", ", Detail.Publishers) : Game?.PublisherDisplay ?? string.Empty;
    public string DisplayReleaseDate => Detail?.ReleaseDate ?? Game?.ReleaseDate ?? string.Empty;
    public string DisplayPrice => Game is null ? "—" : Game.PriceNormalized > 0 ? $"Rp {Game.PriceNormalized:N0}" : "Free";
    public bool IsPremiumGame => BypassEntry?.IsPremium ?? Game?.IsPremium == true;
    public bool ShowAktivasiOfflineBadge => BypassEntry?.AktivasiOffline == true;
    public bool ShowDenuvoBadge => BypassEntry is { IsSteamType: true, HasDenuvo: true };
    private GameCategory TutorialCategory => _websiteTutorialCategory ?? BypassEntry?.Category ?? GameCategory.SteamAccount;
    public bool UseSharingAccountTutorial => TutorialCategory == GameCategory.SteamSharing;
    public bool ShowThirdPartySection => BypassEntry is not null && !BypassEntry.IsSteamType;
    public bool ShowSteamSection => BypassEntry is not null && BypassEntry.IsSteamType && !BypassEntry.UsesSteamSharingWebsite;
    public bool UsesSharedNativePanel => ShowSteamSection;
    public bool ShowLegacySteamSection => ShowSteamSection && !UsesSharedNativePanel;
    public FixEntry? NativeAccountForPanel => UsesSharedNativePanel?BypassEntry:null;
    public bool ShowWebsiteSection => BypassEntry?.UsesSteamSharingWebsite == true;
    public bool UseDenuvoLayout => BypassEntry is { } entry && SteamSharingCategories.Matches(entry, SteamSharingCategories.BypassId);
    public bool ShowSteamDetailLayout => ShowLegacySteamSection || ((ShowWebsiteSection || UsesSharedNativePanel) && UseDenuvoLayout);
    public bool ShowFullWebsitePanel => (ShowWebsiteSection || UsesSharedNativePanel) && !UseDenuvoLayout;
    public bool ShowWebsiteAccountPanel => (ShowWebsiteSection || UsesSharedNativePanel) && UseDenuvoLayout;
    [ObservableProperty] public partial int SteamSharingGuideAppId { get; set; }
    public bool IsSteamSharingGuideFallback => SteamSharingGuideAppId > 0 && SteamSharingGuideAppId != BypassEntry?.AppId;
    public int WebsiteAppId => ShowWebsiteSection || UsesSharedNativePanel ? BypassEntry!.AppId : 0;
    public SteamSharingAppAccess? WebsiteAppAccess => _nativeAppReference ?? BypassEntry?.SharingAppAccess;
    public SteamSharingAppAccess? PlayGuideAppAccess => UsesSharedNativePanel?_nativeGuideReference:BypassEntry?.SharingAppAccess;
    public bool ShowDapatkanKode => ShowSteamSection;

    public string SteamUsername => BypassEntry?.Username ?? string.Empty;
    public string SteamPassword => BypassEntry?.Password ?? string.Empty;
    [ObservableProperty] public partial bool RevealSteamSharingPassword { get; set; }
    public string DisplaySteamSharingPassword => UseDenuvoLayout && !RevealSteamSharingPassword
        ? new string('•', SteamPassword.Length) : SteamPassword;
    public string SteamSharingPasswordToggleLabel => RevealSteamSharingPassword ? "Sembunyikan password" : "Tampilkan password";

    [ObservableProperty] public partial bool IsLoadingKode { get; set; }
    [ObservableProperty] public partial bool IsReportingAccount { get; set; }
    [ObservableProperty] public partial string SteamGuardCode { get; set; } = string.Empty;
    [ObservableProperty] public partial bool IsBypassProcessing { get; set; }
    [ObservableProperty] public partial int BypassProgressPercent { get; set; }
    [ObservableProperty] public partial string BypassProgressMessage { get; set; } = string.Empty;
    [ObservableProperty] public partial string BypassProgressDetail { get; set; } = string.Empty;
    [ObservableProperty] public partial string BypassErrorMessage { get; set; } = string.Empty;
    public bool HasSteamGuardCodeResult => !string.IsNullOrEmpty(SteamGuardCode);
    public bool IsSteamGuardCodeSuccess => System.Text.RegularExpressions.Regex.IsMatch(SteamGuardCode ?? "", "^[A-Z0-9]{5}$");
    public bool HasBypassProgress => IsBypassProcessing || BypassProgressPercent > 0;
    public bool HasBypassError => !string.IsNullOrWhiteSpace(BypassErrorMessage);
    public string BypassProgressPercentText => $"{Math.Clamp(BypassProgressPercent, 0, 100)}%";

    private int _loadVersion;
    private GameCategory? _websiteTutorialCategory;
    public Func<string, Task<bool>>? ConfirmAsync { get; set; }
    public Func<string, Task<string?>>? SelectFolderAsync { get; set; }
    public Func<string, string, Task>? ShowDialogAsync { get; set; }

    partial void OnGameChanged(GameEntry? value) => NotifyStatusProperties();
    partial void OnBypassEntryChanged(FixEntry? value)
    {
        _nativeAppReference=value is {IsSteamType:true,UsesSteamSharingWebsite:false}?SteamSharingNativeRules.Reference(value):null;
        RevealSteamSharingPassword = false;
        NotifyStatusProperties();
    }

    partial void OnRevealSteamSharingPasswordChanged(bool value)
    {
        OnPropertyChanged(nameof(DisplaySteamSharingPassword));
        OnPropertyChanged(nameof(SteamSharingPasswordToggleLabel));
    }

    [RelayCommand]
    private void ToggleSteamSharingPassword() => RevealSteamSharingPassword = !RevealSteamSharingPassword;
    partial void OnSteamSharingGuideAppIdChanged(int value) => OnPropertyChanged(nameof(IsSteamSharingGuideFallback));

    public BypassGameDetailViewModel(
        IMetadataService metadata,
        ISteamStoreService storeService,
        IBypassGamesDataService bypassGamesData,
        INexaPlayOverrideService nexaPlayOverride,
        IBypassTutorialVideoService tutorialVideoService,
        ILicenseService licenseService,
        IAppLogService log,
        INavigationService nav,
        IWindowsDefenderService defender,
        IBypassExecutionService bypassExecution,
        IAccountReportService accountReportService,
        ISteamSharingWebsiteSource steamSharingWebsite,
        ISteamGuardService steamGuard)
    {
        _metadata = metadata;
        _storeService = storeService;
        _bypassGamesData = bypassGamesData;
        _nexaPlayOverride = nexaPlayOverride;
        _tutorialVideoService = tutorialVideoService;
        _licenseService = licenseService;
        _log = log;
        _nav = nav;
        _defender = defender;
        _bypassExecution = bypassExecution;
        _accountReportService = accountReportService;
        _steamSharingWebsite = steamSharingWebsite;
        _steamGuard = steamGuard;

        GameIconUrl = string.Empty;
        CoverArtUrl = string.Empty;
        TutorialVideoThumbnailUrl = "https://img.youtube.com/vi/lkETeFanN7c/maxresdefault.jpg";
    }

    public async Task LoadAsync(int appId, FixEntry? preferredBypassEntry, CancellationToken ct = default)
    {
        CancelSteamGuardCode();
        CancelBypass();
        _bypassCts = null;
        var loadVersion = Interlocked.Increment(ref _loadVersion);
        ct.ThrowIfCancellationRequested();
        IsBypassProcessing = false;
        BypassProgressPercent = 0;
        BypassErrorMessage = string.Empty;
        BypassProgressMessage = string.Empty;
        BypassProgressDetail = string.Empty;
        IsAccessDenied = false;
        BypassEntry = null;
        Game = null;
        Detail = null;
        IsDetailAvailable = false;
        HeroBackgroundCandidates = [];
        SteamSharingGuideAppId = 0;
        _websiteTutorialCategory = null;

        var entry = preferredBypassEntry is not null && BypassAppIdRules.Matches(preferredBypassEntry, appId)
            ? preferredBypassEntry
            : await ResolveBypassEntryAsync(appId, ct);
        ct.ThrowIfCancellationRequested();
        if (loadVersion != _loadVersion) return;
        // Steam Sharing access is Premium-only, independent of the game's display badge.
        if (entry is { IsSteamType: true })
        {
            var allowed = await EnsurePremiumAccessAsync(requiresPremium: true);
            ct.ThrowIfCancellationRequested();
            if (loadVersion != _loadVersion) return;
            if (!allowed)
            {
                IsAccessDenied = true;
                return;
            }
        }

        var baseGame = await _metadata.GetMetadataAsync(appId, ct);
        ct.ThrowIfCancellationRequested();
        if (loadVersion != _loadVersion) return;
        Game = baseGame;
        if (entry is { UsesSteamSharingWebsite: true } && SteamSharingCategories.Matches(entry, SteamSharingCategories.BypassId))
        {
            var entries = await _bypassGamesData.GetSteamGamesAsync(ct);
            ct.ThrowIfCancellationRequested();
            if (loadVersion != _loadVersion) return;
            _websiteTutorialCategory = entries.FirstOrDefault(candidate => !candidate.UsesSteamSharingWebsite &&
                candidate.AppId == appId && SteamSharingCategories.Matches(candidate, SteamSharingCategories.BypassId))?.Category;
        }
        ct.ThrowIfCancellationRequested();
        if (loadVersion != _loadVersion) return;
        BypassEntry = entry;
        if (UseDenuvoLayout)
        {
            if (ShowWebsiteSection) SteamSharingGuideAppId = appId;
            else _ = LoadSteamSharingPlayGuideAsync(appId, loadVersion, ct);
        }
        GameIconUrl = Game?.IconImageUrl
            ?? Game?.HeaderImageUrl
            ?? string.Empty;
        HeroBackgroundCandidates = DetailHeroSelector.GetCandidates(null, null, Game);
        OnPropertyChanged(nameof(GenreTags));
        NotifyDisplayProperties();

        // Website access starts from local entry data while the native hero enriches asynchronously.
        IsDetailLoading = !ShowWebsiteSection;
        IsDetailAvailable = false;
        try
        {
            var fetched = await _storeService.GetDetailAsync(appId, ct);
            ct.ThrowIfCancellationRequested();
            if (loadVersion != _loadVersion) return;

            Detail = fetched;
            IsDetailAvailable = Detail is not null;

            NotifyDisplayProperties();
            var heroOverride = await _nexaPlayOverride.GetCatalogOverrideAsync(appId, ct);
            ct.ThrowIfCancellationRequested();
            if (loadVersion != _loadVersion) return;
            HeroBackgroundCandidates = DetailHeroSelector.GetCandidates(heroOverride, Detail, Game);

            var iconOverride = heroOverride?.Icon;
            GameIconUrl = iconOverride
                ?? ReadFirstAssetUrl(Detail?.RawMetadataJson, "icon")
                ?? Detail?.SgdbIconUrl
                ?? Game?.IconImageUrl
                ?? Game?.HeaderImageUrl
                ?? string.Empty;

            var overrideCover = heroOverride?.LibraryCapsule;
            var apiCover = Detail?.LibraryCapsuleUrl;
            var sgdbGrid = Detail?.SgdbGridUrl;

            // Cover art for default 3rd-party section (library capsule portrait 2:3)
            CoverArtUrl = !string.IsNullOrWhiteSpace(BypassEntry?.PosterUrl) ? BypassEntry.PosterUrl
                : !string.IsNullOrWhiteSpace(overrideCover) ? overrideCover
                : !string.IsNullOrWhiteSpace(apiCover) ? apiCover
                : !string.IsNullOrWhiteSpace(sgdbGrid) ? sgdbGrid
                : !string.IsNullOrWhiteSpace(Game?.LibraryCapsuleUrl) ? Game.LibraryCapsuleUrl
                : !string.IsNullOrWhiteSpace(Game?.HeaderImageUrl) ? Game.HeaderImageUrl
                : appId > 0 ? $"https://steamcdn-a.akamaihd.net/steam/apps/{appId}/library_600x900_2x.jpg"
                : string.Empty;

            OnPropertyChanged(nameof(CoverArtUrl));
            OnPropertyChanged(nameof(ShowSteamSection));
            OnPropertyChanged(nameof(ShowThirdPartySection));
            OnPropertyChanged(nameof(ShowDapatkanKode));
            OnPropertyChanged(nameof(SteamUsername));
            OnPropertyChanged(nameof(SteamPassword));
            SteamGuardCode = string.Empty;
            IsLoadingKode = false;

            if (!ShowWebsiteSection || UseDenuvoLayout)
            {
                var tutorial = await _tutorialVideoService.GetTutorialVideoAsync(appId, TutorialCategory, ct);
                ct.ThrowIfCancellationRequested();
                if (loadVersion != _loadVersion) return;
                TutorialVideoTitle = tutorial.Title;
                TutorialVideoEmbedUrl = tutorial.EmbedUrl;
                TutorialVideoWatchUrl = tutorial.WatchUrl;
                TutorialVideoThumbnailUrl = tutorial.ThumbnailUrl;
                OnPropertyChanged(nameof(HasTutorialVideo));
            }
        }
        finally
        {
            IsDetailLoading = false;
        }
    }

    public Task LoadAsync(int appId, CancellationToken ct = default) =>
        LoadAsync(appId, preferredBypassEntry: null, ct);

    private async Task LoadSteamSharingPlayGuideAsync(int appId, int loadVersion, CancellationToken ct)
    {
        try
        {
            var guideAppId = await _steamSharingWebsite.ResolvePlayGuideAppIdAsync(appId, ct);
            if (!ct.IsCancellationRequested && loadVersion == _loadVersion)
                SteamSharingGuideAppId = guideAppId;
        }
        catch (OperationCanceledException) { }
    }

    [RelayCommand]
    private async Task StartBypassGameAsync()
    {
        var entry = BypassEntry;
        var game = Game;
        if (entry is null || game is null || IsBypassProcessing || entry.IsSteamType) return;
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        if (dispatcher is null) return;
        var version = _loadVersion;
        using var request = new CancellationTokenSource();
        _bypassCts = request;
        IsBypassProcessing = true;
        BypassProgressPercent = 0;
        BypassErrorMessage = string.Empty;
        BypassProgressMessage = GameOperationFeedback.Processing;
        BypassProgressDetail = string.Empty;
        OnPropertyChanged(nameof(HasBypassError));
        OnPropertyChanged(nameof(HasBypassProgress));
        Task OnUiAsync(Func<Task> action)
        {
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!dispatcher.TryEnqueue(async () =>
            {
                try { if (_loadVersion == version && Game?.AppId == game.AppId) await action(); completion.TrySetResult(); }
                catch (Exception ex) { completion.TrySetException(ex); }
            })) completion.TrySetResult();
            return completion.Task;
        }
        try
        {
            if (!await EnsurePremiumAccessAsync(entry.IsPremium || game.IsPremium)) return;
            async Task<string?> PrepareGamePathAsync(CancellationToken token)
            {
                IReadOnlyList<AntivirusInfo> antivirus = [];
                try { antivirus = await Task.Run(() => _defender.DetectAntivirusAsync(), token); }
                catch (Exception) when (!token.IsCancellationRequested) { }
                var thirdParty = antivirus.Where(a => a.IsActive && a.Vendor != AntivirusVendor.WindowsDefender).ToArray();
                if (thirdParty.Length > 0)
                {
                    var confirmed = false;
                    await OnUiAsync(async () => confirmed = ConfirmAsync is not null && await ConfirmAsync(
                        "Antivirus pihak ketiga terdeteksi: " + string.Join(", ", thirdParty.Select(a => a.DisplayName)) +
                        ". Pastikan file bypass tidak diblokir. Tetap lanjut?"));
                    if (!confirmed) return null;
                }
                var gamePath = await _bypassExecution.FindGamePathAsync(entry, token);
                if (string.IsNullOrWhiteSpace(gamePath))
                    await OnUiAsync(async () => gamePath = SelectFolderAsync is null ? null : await SelectFolderAsync(
                        "Game belum terdeteksi otomatis. Pilih folder instalasi game."));
                token.ThrowIfCancellationRequested();
                return gamePath;
            }
            var acceptingProgress = true;
            var progress = new BypassUiProgress(state => dispatcher.TryEnqueue(() =>
            {
                if (!acceptingProgress || request.IsCancellationRequested || _loadVersion != version) return;
                BypassProgressPercent = Math.Clamp(state.Percent, 0, 100);
                BypassProgressMessage = GameOperationFeedback.Processing;
                BypassProgressDetail = string.Empty;
                OnPropertyChanged(nameof(HasBypassProgress));
                OnPropertyChanged(nameof(BypassProgressPercentText));
            }));
            var result = await _bypassExecution.RunPreparedAsync(entry, PrepareGamePathAsync, progress, request.Token);
            await OnUiAsync(async () =>
            {
                acceptingProgress = false;
                BypassProgressMessage = result.Outcome switch
                {
                    BypassRunOutcome.Applied => GameOperationFeedback.Success,
                    BypassRunOutcome.Cancelled => GameOperationFeedback.Cancelled,
                    _ => "Bypass Gagal"
                };
                BypassProgressPercent = result.Outcome == BypassRunOutcome.Applied ? 100 : BypassProgressPercent;
                var message = result.Outcome switch
                {
                    BypassRunOutcome.Applied => "Bypass selesai.",
                    BypassRunOutcome.Cancelled => result.GameFilesMayHaveChanged
                        ? "Ulangi Bypass untuk menyelesaikan pemasangan." : GameOperationFeedback.Cancelled,
                    _ => GameOperationFeedback.FailureMessage(result.Message)
                };
                BypassErrorMessage = result.Outcome == BypassRunOutcome.Failed ? message : string.Empty;
                if (result.Outcome == BypassRunOutcome.Cancelled && result.GameFilesMayHaveChanged)
                    BypassProgressDetail = message;
                OnPropertyChanged(nameof(HasBypassError));
                OnPropertyChanged(nameof(BypassProgressPercentText));
                if (!request.IsCancellationRequested && ShowDialogAsync is not null)
                    await ShowDialogAsync(result.Outcome switch
                    {
                        BypassRunOutcome.Applied => "Berhasil",
                        BypassRunOutcome.Cancelled => "Dibatalkan",
                        _ => "Bypass Gagal"
                    }, message);
            });
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            try { _log.Log("BypassDetail", $"Bypass command failed appid={game.AppId} type={ex.GetType().Name}"); } catch { }
            await OnUiAsync(async () =>
            {
                BypassProgressMessage = "Bypass Gagal";
                BypassErrorMessage = GameOperationFeedback.FailureMessage(ex.Message);
                OnPropertyChanged(nameof(HasBypassError));
                if (!request.IsCancellationRequested && ShowDialogAsync is not null) await ShowDialogAsync("Bypass Gagal", BypassErrorMessage);
            });
        }
        finally
        {
            await OnUiAsync(() =>
            {
                IsBypassProcessing = false;
                OnPropertyChanged(nameof(HasBypassProgress));
                return Task.CompletedTask;
            });
            if (ReferenceEquals(_bypassCts, request)) _bypassCts = null;
        }
    }

    public void CancelBypass()
    {
        try { _bypassCts?.Cancel(); } catch (ObjectDisposedException) { }
    }

    private sealed class BypassUiProgress(Action<BypassProgressState> report) : IProgress<BypassProgressState>
    {
        public void Report(BypassProgressState state) => report(state);
    }

    [RelayCommand]
    private void CopySteamUsername()
    {
        if (!string.IsNullOrEmpty(SteamUsername))
        {
            var dataPackage = new Windows.ApplicationModel.DataTransfer.DataPackage();
            dataPackage.SetText(SteamUsername);
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dataPackage);
        }
    }

    [RelayCommand]
    private void CopySteamPassword()
    {
        if (!string.IsNullOrEmpty(SteamPassword))
        {
            var dataPackage = new Windows.ApplicationModel.DataTransfer.DataPackage();
            dataPackage.SetText(SteamPassword);
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dataPackage);
        }
    }

    [RelayCommand(CanExecute = nameof(CanReportAccount))]
    private async Task ReportAccountAsync()
    {
        if (BypassEntry is null)
        {
            if (ShowDialogAsync is not null)
                await ShowDialogAsync("Laporkan Akun", "Data akun Steam tidak ditemukan. Coba buka ulang halaman ini.");
            return;
        }

        IsReportingAccount = true;
        ReportAccountCommand.NotifyCanExecuteChanged();
        try
        {
            var result = await _accountReportService.ReportAsync(BypassEntry);
            if (ShowDialogAsync is not null)
                await ShowDialogAsync(result.Title, result.Message);
        }
        finally
        {
            IsReportingAccount = false;
            ReportAccountCommand.NotifyCanExecuteChanged();
        }
    }

    private bool CanReportAccount() => !IsReportingAccount;

    [RelayCommand]
    private async Task GetSteamGuardCodeAsync()
    {
        if (IsLoadingKode || !ShowSteamSection) return;
        if (BypassEntry?.DapatkanKode == false)
        {
            SteamGuardCode = SteamSharingNativeRules.NoGuardRequiredMessage;
            OnPropertyChanged(nameof(HasSteamGuardCodeResult));
            OnPropertyChanged(nameof(IsSteamGuardCodeSuccess));
            return;
        }
        if (string.IsNullOrEmpty(SteamUsername)) return;

        using var request = new CancellationTokenSource();
        _steamGuardCodeCts = request;
        
        IsLoadingKode = true;
        SteamGuardCode = string.Empty;
        
        try
        {
            var code = await _steamGuard.FetchLatestSteamGuardCodeAsync(SteamUsername, request.Token);
            if (ReferenceEquals(_steamGuardCodeCts, request) && !request.IsCancellationRequested) SteamGuardCode = code;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (ReferenceEquals(_steamGuardCodeCts, request)) SteamGuardCode = $"Error: {ex.Message}";
        }
        finally
        {
            if (ReferenceEquals(_steamGuardCodeCts, request))
            {
                _steamGuardCodeCts = null;
                IsLoadingKode = false;
                OnPropertyChanged(nameof(HasSteamGuardCodeResult));
                OnPropertyChanged(nameof(IsSteamGuardCodeSuccess));
            }
        }
    }

    public void CancelSteamGuardCode()
    {
        var pending = _steamGuardCodeCts;
        _steamGuardCodeCts = null;
        pending?.Cancel();
        IsLoadingKode = false;
    }

    [RelayCommand]
    private void CopySteamGuardCode()
    {
        if (IsSteamGuardCodeSuccess)
        {
            var dataPackage = new Windows.ApplicationModel.DataTransfer.DataPackage();
            dataPackage.SetText(SteamGuardCode);
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(dataPackage);
        }
    }

    private static IReadOnlyList<string> BuildGenreTags(string? rawGenre)
    {
        if (string.IsNullOrWhiteSpace(rawGenre))
            return Array.Empty<string>();

        return rawGenre
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(6)
            .ToArray();
    }

    private void NotifyDisplayProperties()
    {
        OnPropertyChanged(nameof(DisplayAppId));
        OnPropertyChanged(nameof(DisplayTitle));
        OnPropertyChanged(nameof(DisplayShortDescription));
        OnPropertyChanged(nameof(DisplayDeveloper));
        OnPropertyChanged(nameof(DisplayPublisher));
        OnPropertyChanged(nameof(DisplayReleaseDate));
        OnPropertyChanged(nameof(DisplayPrice));
        NotifyStatusProperties();
    }

    private void NotifyStatusProperties()
    {
        OnPropertyChanged(nameof(IsPremiumGame));
        OnPropertyChanged(nameof(ShowAktivasiOfflineBadge));
        OnPropertyChanged(nameof(ShowDenuvoBadge));
        OnPropertyChanged(nameof(UseSharingAccountTutorial));
        OnPropertyChanged(nameof(ShowThirdPartySection));
        OnPropertyChanged(nameof(ShowSteamSection));
        OnPropertyChanged(nameof(UsesSharedNativePanel));
        OnPropertyChanged(nameof(ShowLegacySteamSection));
        OnPropertyChanged(nameof(NativeAccountForPanel));
        OnPropertyChanged(nameof(PlayGuideAppAccess));
        OnPropertyChanged(nameof(ShowWebsiteSection));
        OnPropertyChanged(nameof(UseDenuvoLayout));
        OnPropertyChanged(nameof(ShowSteamDetailLayout));
        OnPropertyChanged(nameof(ShowFullWebsitePanel));
        OnPropertyChanged(nameof(ShowWebsiteAccountPanel));
        OnPropertyChanged(nameof(DisplaySteamSharingPassword));
        OnPropertyChanged(nameof(WebsiteAppId));
        OnPropertyChanged(nameof(WebsiteAppAccess));
        OnPropertyChanged(nameof(ShowDapatkanKode));
        OnPropertyChanged(nameof(HasBypassProgress));
        OnPropertyChanged(nameof(HasBypassError));
        OnPropertyChanged(nameof(BypassProgressPercentText));
    }

    private async Task<bool> EnsurePremiumAccessAsync(bool requiresPremium)
    {
        if (!requiresPremium)
            return true;

        try
        {
            var license = await _licenseService.LoadAsync();
            if (!license.IsValid)
            {
                if (ShowDialogAsync is not null)
                    await ShowDialogAsync("License Tidak Valid", "License tidak valid. Silakan aktivasi license terlebih dahulu.");
                return false;
            }

            if (!license.IsPremium)
            {
                if (ShowDialogAsync is not null)
                    await ShowDialogAsync("Fitur Premium", "Upgrade Ke Premium Dulu, Ya, Untuk Buka Fitur Ini 😁");
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _log.Log("LicenseGate", $"BypassDetail premium gate failed appid={Game?.AppId} err={ex.Message}");
            if (ShowDialogAsync is not null)
                await ShowDialogAsync("Verifikasi Gagal", "Verifikasi license gagal. Pastikan aplikasi berjalan dengan benar.");
            return false;
        }
    }

    private async Task<FixEntry?> ResolveBypassEntryAsync(int appId, CancellationToken ct)
    {
        var steam = await _bypassGamesData.GetSteamGamesAsync(ct);
        var steamMatch = steam.FirstOrDefault(x => x.AppId == appId && x.UsesSteamSharingWebsite)
            ?? steam.FirstOrDefault(x => x.AppId == appId);
        if (steamMatch is not null)
            return steamMatch;

        var direct = await _bypassGamesData.GetFixAsync(appId, ct);
        if (direct is not null)
            return direct;

        var newer = await _bypassGamesData.GetNewFixesAsync(ct);
        return BypassAppIdRules.Find(newer, appId);
    }

    private static string? ReadFirstAssetUrl(string? rawMetadataJson, string assetKey)
    {
        if (string.IsNullOrWhiteSpace(rawMetadataJson))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(rawMetadataJson);
            JsonElement node;
            if (doc.RootElement.TryGetProperty("assets", out var assets) &&
                assets.TryGetProperty(assetKey, out var nestedNode))
            {
                node = nestedNode;
            }
            else if (doc.RootElement.TryGetProperty(assetKey, out var rootNode))
            {
                node = rootNode;
            }
            else
            {
                return null;
            }

            if (node.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in node.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.Object &&
                        item.TryGetProperty("url", out var url) &&
                        url.ValueKind == JsonValueKind.String)
                        return url.GetString();
                }
            }
        }
        catch { }

        return null;
    }
}
