using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NexaPlay.Contracts.Navigation;
using NexaPlay.Contracts.Services;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using NexaPlay.Presentation.Helpers;
using NexaPlay.Presentation.Views.Pages;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace NexaPlay.Presentation.ViewModels;

/// <summary>
/// ViewModel for the game detail page.
/// Loads base metadata (GameEntry) from IMetadataService (already in memory),
/// then fetches rich detail (GameDetailEntry) from ISteamStoreService on-demand.
///
/// SOLID — Single Responsibility:
///   Only orchestrates data loading and action commands for the detail page.
///   Does not perform IO directly — delegates to service interfaces.
/// </summary>
public sealed partial class GameDetailViewModel : ObservableObject
{
    private readonly IMetadataService _metadata;
    private readonly ISteamStoreService _storeService;
    private readonly IOnlineFixService _onlineFix;
    private readonly IAddGameService _addGame;
    private readonly IBypassGamesDataService _fixData;
    private readonly ILicenseService _licenseService;
    private readonly IAppLogService _log;
    private readonly INexaPlayOverrideService _nexaPlayOverride;
    private readonly INavigationService _nav;

    // Base listing metadata from the local SQLite catalog.
    [ObservableProperty] public partial GameEntry? Game { get; set; }

    // —— Rich detail (from Steam Store API — loaded on-demand) ————————————————
    [ObservableProperty] public partial GameDetailEntry? Detail { get; set; }
    [ObservableProperty] public partial bool IsDetailLoading { get; set; }
    [ObservableProperty] public partial bool IsDetailAvailable { get; set; }

    // —— Fix catalog entry (from fix_games.json) ——————————————————————————————
    [ObservableProperty] public partial FixEntry? FixEntry { get; set; }
    [ObservableProperty] public partial bool HasFixAvailable { get; set; }

    // —— Applied state ————————————————————————————————————————————————————————
    [ObservableProperty] public partial bool IsFixApplied { get; set; }
    [ObservableProperty] public partial bool IsGameInstalled { get; set; }

    // —— Action states ————————————————————————————————————————————————————————
    [ObservableProperty] public partial bool IsApplyingFix { get; set; }
    [ObservableProperty] public partial bool IsAddingGame { get; set; }
    [ObservableProperty] public partial bool IsRestartingSteam { get; set; }
    [ObservableProperty] public partial bool IsCheckingAvailability { get; set; }
    [ObservableProperty] public partial int ActionPercent { get; set; }
    [ObservableProperty] public partial string ActionStatus { get; set; }
    [ObservableProperty] public partial BypassStatus CurrentBypassStatus { get; set; }

    // —— Selected screenshot index (for the strip) ————————————————————————————
    [ObservableProperty] public partial int SelectedScreenshotIndex { get; set; }
    [ObservableProperty] public partial string CurrentScreenshotUrl { get; set; }
    [ObservableProperty] public partial string HeroBackgroundUrl { get; set; }
    [ObservableProperty] public partial string GameIconUrl { get; set; }
    [ObservableProperty] public partial bool ShowRecommendedRequirements { get; set; }
    [ObservableProperty] public partial string RemoveBlockedDialogMessage { get; set; }
    [ObservableProperty] public partial int RemoveBlockedDialogRequestToken { get; set; }
    [ObservableProperty] public partial bool IsAddGameDialogOpen { get; set; }
    [ObservableProperty] public partial string AddGameDialogTitle { get; set; }
    [ObservableProperty] public partial string AddGameDialogStatus { get; set; }
    [ObservableProperty] public partial int AddGameDialogPercent { get; set; }
    [ObservableProperty] public partial bool ShowAddGameDialogProgress { get; set; }
    [ObservableProperty] public partial bool CanCloseAddGameDialog { get; set; }
    [ObservableProperty] public partial bool IsAddGameCancelRequested { get; set; }
    [ObservableProperty] public partial bool IsRemoveBlockedDialogOpen { get; set; }
    [ObservableProperty] public partial bool IsRemoveGameConfirmDialogOpen { get; set; }
    [ObservableProperty] public partial string RemoveGameConfirmMessage { get; set; }
    [ObservableProperty] public partial string UiInfoDialogTitle { get; set; }
    [ObservableProperty] public partial string UiInfoDialogMessage { get; set; }
    [ObservableProperty] public partial bool IsUiInfoDialogOpen { get; set; }
    [ObservableProperty] public partial bool IsOnlineFixDialogOpen { get; set; }
    [ObservableProperty] public partial string OnlineFixDialogTitle { get; set; }
    [ObservableProperty] public partial string OnlineFixDialogMessage { get; set; }
    [ObservableProperty] public partial int OnlineFixDialogPercent { get; set; }
    [ObservableProperty] public partial bool ShowOnlineFixDialogProgress { get; set; }
    [ObservableProperty] public partial bool ShowOnlineFixDialogSecondaryButton { get; set; }
    [ObservableProperty] public partial string OnlineFixDialogPrimaryText { get; set; }
    [ObservableProperty] public partial string OnlineFixDialogSecondaryText { get; set; }
    [ObservableProperty] public partial bool IsOnlineFixDialogPrimaryEnabled { get; set; }
    [ObservableProperty] public partial bool IsOnlineFixDialogSecondaryEnabled { get; set; }

    // —— About content loading state (set by Page, not ViewModel) ——————————————
    [ObservableProperty] public partial bool IsAboutContentLoading { get; set; }



    public IReadOnlyList<ScreenshotEntry> Screenshots => Detail?.Screenshots ?? Array.Empty<ScreenshotEntry>();
    public IReadOnlyList<MovieEntry> Movies => Detail?.Movies ?? Array.Empty<MovieEntry>();
    public IReadOnlyList<string> Categories => Detail?.Categories ?? Array.Empty<string>();
    public IReadOnlyList<string> GenreTags => BuildGenreTags(Game?.Genre);
    public string DisplayShortDescription => Detail?.ShortDescription ?? Game?.ShortDescription ?? string.Empty;
    public string OverviewScreenshotUrl1 => Detail?.Screenshots?.ElementAtOrDefault(0)?.FullUrl ?? string.Empty;
    public string OverviewScreenshotUrl2 => Detail?.Screenshots?.ElementAtOrDefault(1)?.FullUrl ?? string.Empty;
    public string OverviewScreenshotUrl3 => Detail?.Screenshots?.ElementAtOrDefault(2)?.FullUrl ?? string.Empty;
    public bool HasOverviewScreenshots => !string.IsNullOrEmpty(OverviewScreenshotUrl1);
    public IReadOnlyList<string> PostAboutScreenshotUrls => BuildPostAboutScreenshotUrls();
    public int PostAboutScreenshotCount => PostAboutScreenshotUrls.Count;
    public string PostAboutHeroScreenshotUrl => PostAboutScreenshotUrls.ElementAtOrDefault(0) ?? string.Empty;
    public IReadOnlyList<string> PostAboutTailScreenshotUrls => PostAboutScreenshotUrls.Skip(1).ToArray();
    public bool HasPostAboutScreenshots => !string.IsNullOrWhiteSpace(PostAboutHeroScreenshotUrl);
    public bool HasPostAboutTailScreenshots => PostAboutTailScreenshotUrls.Count > 0;
    public string PostAboutScreenshotUrl1 => PostAboutScreenshotUrls.ElementAtOrDefault(0) ?? string.Empty;
    public string PostAboutScreenshotUrl2 => PostAboutScreenshotUrls.ElementAtOrDefault(1) ?? string.Empty;
    public string PostAboutScreenshotUrl3 => PostAboutScreenshotUrls.ElementAtOrDefault(2) ?? string.Empty;
    public bool HasPostAboutLayoutSingle => PostAboutScreenshotCount == 1;
    public bool HasPostAboutLayoutDouble => PostAboutScreenshotCount == 2;
    public bool HasPostAboutLayoutTriple => PostAboutScreenshotCount >= 3;

    /// <summary>
    /// Konten utama "About the Game" — raw HTML dari Steam API.
    /// Ini yang ditampilkan oleh WebView2. Mayoritas game punya field ini.
    /// </summary>
    public string DisplayAboutTheGame => Detail?.AboutTheGame ?? string.Empty;

    /// <summary>
    /// Konten kaya — DetailedDescription diprioritaskan (biasanya lebih lengkap,
    /// mencakup AboutTheGame + konten ekstra seperti edition info).
    /// Fallback ke AboutTheGame jika DetailedDescription kosong.
    /// Tidak ada filter comparison — ambil konten apa adanya.
    /// </summary>
    public string DisplayRichDescription =>
        !string.IsNullOrWhiteSpace(Detail?.DetailedDescription)
            ? Detail!.DetailedDescription
            : Detail?.AboutTheGame ?? string.Empty;

    /// <summary>
    /// Konten "Detailed Description" — hanya ditampilkan jika berbeda dari AboutTheGame.
    /// Kebanyakan game punya isi identik, jadi ini biasanya kosong.
    /// </summary>
    public string DisplayDetailedDescription 
    {
        get 
        {
            var detailed = Detail?.DetailedDescription ?? string.Empty;
            var about = Detail?.AboutTheGame ?? string.Empty;
            if (string.Equals(detailed.Trim(), about.Trim(), StringComparison.OrdinalIgnoreCase))
                return string.Empty;
            return detailed;
        }
    }
    public string DisplayDeveloper => Detail?.Developers.Count > 0 ? string.Join(", ", Detail.Developers) : Game?.DeveloperDisplay ?? string.Empty;
    public string DisplayPublisher => Detail?.Publishers.Count > 0 ? string.Join(", ", Detail.Publishers) : Game?.PublisherDisplay ?? string.Empty;
    public string DisplayReleaseDate => Detail?.ReleaseDate ?? Game?.ReleaseDate ?? string.Empty;
    public string DisplayPrice => Game?.PriceNormalized > 0 ? $"Rp {Game.PriceNormalized:N0}" : "Free";
    public string DisplayWebsite => Detail?.Website ?? string.Empty;
    public string DisplaySupport => BuildSupportDisplay(Detail?.SupportUrl, Detail?.SupportEmail);
    public string DisplayLanguages => Detail?.SupportedLanguages ?? string.Empty;
    public string DisplayDrmNotice => Detail?.DrmNotice ?? string.Empty;
    public string DisplayLegalNotice => Detail?.LegalNotice ?? string.Empty;
    public bool IsPremiumGame => Game?.IsPremium == true;
    public bool HasDenuvo => Game?.HasDenuvo == true;
    public string PlanLabel => IsPremiumGame ? "PREMIUM" : "STANDARD";
    public string AddGameButtonText => IsGameInstalled ? "Remove Game" : IsAddingGame ? "Adding..." : "Add Game";
    public string OnlineFixButtonText => IsFixApplied ? "Remove Online-Fix" : (IsApplyingFix ? "Memproses..." : "Online-Fix");
    public bool CanAddGame => Game is not null && !IsAddingGame && !IsApplyingFix && !IsRestartingSteam && !IsCheckingAvailability;
    public bool CanApplyOnlineFix => Game is not null && !IsApplyingFix && !IsAddingGame && !IsRestartingSteam && !IsCheckingAvailability;
    public bool CanRestartSteam => !IsAddingGame && !IsApplyingFix && !IsRestartingSteam && !IsCheckingAvailability;
    public bool CanCheckBypass => Game is not null && CanRestartSteam;
    public bool CanCloseUiInfoDialog => !IsRestartingSteam;
    public string AddGameDialogPercentText => $"{Math.Max(0, AddGameDialogPercent)}%";
    public string AddGameDialogActionText => CanCloseAddGameDialog ? "Mengerti" : "Batal";
    public string OnlineFixDialogPercentText => $"{Math.Max(0, OnlineFixDialogPercent)}%";
    public Func<string, Task>? ShowLicenseGateDialogAsync { get; set; }
    public Func<GameAvailability, CancellationToken, Task<GameAvailabilityAction>>? ShowAvailabilityDialogAsync { get; set; }
    public Func<CancellationToken, Task<bool>>? ConfirmSteamSharingNavigationAsync { get; set; }

    private CancellationTokenSource? _fixCts;
    private bool _fixRequestRunning;
    private int _fixUiVersion;
    private CancellationTokenSource? _addGameCts;
    private OnlineFixDialogMode _onlineFixDialogMode = OnlineFixDialogMode.Idle;
    private int _loadVersion;
    private CancellationTokenSource? _availabilityCts;

    partial void OnGameChanged(GameEntry? value) => NotifyStatusProperties();
    partial void OnHasFixAvailableChanged(bool value) => NotifyStatusProperties();
    partial void OnIsFixAppliedChanged(bool value) => NotifyStatusProperties();
    partial void OnIsGameInstalledChanged(bool value) => NotifyStatusProperties();
    partial void OnIsApplyingFixChanged(bool value) => NotifyStatusProperties();
    partial void OnIsAddingGameChanged(bool value) => NotifyStatusProperties();
    partial void OnIsCheckingAvailabilityChanged(bool value) => NotifyStatusProperties();
    partial void OnIsRestartingSteamChanged(bool value)
    {
        NotifyStatusProperties();
        OnPropertyChanged(nameof(CanCloseUiInfoDialog));
    }
    partial void OnAddGameDialogPercentChanged(int value) => OnPropertyChanged(nameof(AddGameDialogPercentText));
    partial void OnCanCloseAddGameDialogChanged(bool value) => OnPropertyChanged(nameof(AddGameDialogActionText));
    partial void OnOnlineFixDialogPercentChanged(int value) => OnPropertyChanged(nameof(OnlineFixDialogPercentText));


    partial void OnShowRecommendedRequirementsChanged(bool value)
    {
        OnPropertyChanged(nameof(IsMinimumRequirementsSelected));
        OnPropertyChanged(nameof(IsRecommendedRequirementsSelected));
    }

    public bool IsMinimumRequirementsSelected => !ShowRecommendedRequirements;
    public bool IsRecommendedRequirementsSelected => ShowRecommendedRequirements;

    public GameDetailViewModel(
        IMetadataService metadata,
        ISteamStoreService storeService,
        IOnlineFixService onlineFix,
        IAddGameService addGame,
        IBypassGamesDataService fixData,
        ILicenseService licenseService,
        INexaPlayOverrideService nexaPlayOverride,
        IAppLogService log,
        INavigationService nav)
    {
        _metadata     = metadata;
        _storeService = storeService;
        _onlineFix    = onlineFix;
        _addGame      = addGame;
        _fixData      = fixData;
        _licenseService = licenseService;
        _nexaPlayOverride = nexaPlayOverride;
        _log          = log;
        _nav          = nav;

        // Default values for partial properties (initializers not allowed on partial properties)
        ActionStatus        = string.Empty;
        CurrentBypassStatus = BypassStatus.Unknown;
        CurrentScreenshotUrl = string.Empty;
        HeroBackgroundUrl   = string.Empty;
        GameIconUrl         = string.Empty;
        RemoveBlockedDialogMessage = string.Empty;
        RemoveGameConfirmMessage = string.Empty;
        AddGameDialogTitle = "Sedang Memproses";
        AddGameDialogStatus = string.Empty;
        ShowAddGameDialogProgress = true;
        UiInfoDialogTitle = string.Empty;
        UiInfoDialogMessage = string.Empty;
        OnlineFixDialogTitle = string.Empty;
        OnlineFixDialogMessage = string.Empty;
        OnlineFixDialogPrimaryText = "Mengerti";
        OnlineFixDialogSecondaryText = "Kembali";
        IsAddGameCancelRequested = false;
    }

    // —— Load ———————————————————————————————————————————————————————————————————

    /// <summary>
    /// Called by the page when navigated to with an AppId parameter.
    /// Step 1: resolve base metadata (instant — already in memory index).
    /// Step 2: check fix catalog and applied state.
    /// Step 3: fetch rich detail from Steam API (async, shows loading ring).
    /// </summary>
    public async Task LoadAsync(int appId, CancellationToken ct = default)
    {
        CancelAvailabilityOnNavigation();
        if (Game?.AppId != appId) CancelOnlineFixOnNavigation();
        _ = RefreshOnlineFixCatalogSafelyAsync(ct);
        var loadVersion = Interlocked.Increment(ref _loadVersion);
        ct.ThrowIfCancellationRequested();

        // Step 1 — base metadata (O(1) dictionary lookup)
        var baseGame = await _metadata.GetMetadataAsync(appId, ct);
        ct.ThrowIfCancellationRequested();
        if (loadVersion != _loadVersion) return;

        Game = baseGame;
        GameIconUrl = Game?.IconImageUrl
            ?? Game?.HeaderImageUrl
            ?? string.Empty;
        OnPropertyChanged(nameof(GenreTags));
        NotifyDisplayProperties();

        // Step 2 — fix catalog + applied state
        var fixes = await _fixData.GetAllFixesAsync(ct);
        ct.ThrowIfCancellationRequested();
        if (loadVersion != _loadVersion) return;
        FixEntry = BypassAppIdRules.Find(fixes, appId);
        HasFixAvailable = FixEntry is not null;
        IsFixApplied    = _onlineFix.IsApplied(appId);
        IsGameInstalled = _addGame.IsGameInstalled(appId.ToString());

        // Step 3 — rich detail (network / disk cache)
        IsDetailLoading   = true;
        IsDetailAvailable = false;
        try
        {
            var fetched = await _storeService.GetDetailAsync(appId, ct);
            ct.ThrowIfCancellationRequested();
            if (loadVersion != _loadVersion) return;

            var screenshotCount = fetched?.Screenshots?.Count ?? 0;
            var hasAbout = !string.IsNullOrWhiteSpace(fetched?.AboutTheGame);
            var hasDetailed = !string.IsNullOrWhiteSpace(fetched?.DetailedDescription);
            var hasRaw = !string.IsNullOrWhiteSpace(fetched?.RawMetadataJson);
            _log.Log("GameDetail", $"Detail fetch appId={appId} null={fetched is null} screenshots={screenshotCount} about={hasAbout} detailed={hasDetailed} raw={hasRaw}");

            CurrentScreenshotUrl = fetched?.Screenshots.FirstOrDefault()?.FullUrl
                ?? Game?.HeaderImageUrl
                ?? string.Empty;
                
            if (fetched?.Screenshots != null && !string.IsNullOrWhiteSpace(CurrentScreenshotUrl))
            {
                foreach (var s in fetched.Screenshots)
                {
                    s.IsSelected = string.Equals(s.FullUrl, CurrentScreenshotUrl, StringComparison.OrdinalIgnoreCase);
                }
            }
            
            Detail = fetched;
            IsDetailAvailable = Detail is not null;



            NotifyDisplayProperties();
            var heroOverride = await _nexaPlayOverride.GetCatalogOverrideAsync(appId);
            HeroBackgroundUrl = DetailHeroSelector.Select(heroOverride, Detail, Game);
            var iconOverride = (await _nexaPlayOverride.GetCatalogOverrideAsync(appId))?.Icon;
            GameIconUrl = iconOverride
                ?? ReadFirstAssetUrl(Detail?.RawMetadataJson, "icon")
                ?? Detail?.SgdbIconUrl
                ?? Game?.IconImageUrl
                ?? Game?.HeaderImageUrl
                ?? string.Empty;
        }
        finally
        {
            IsDetailLoading = false;
        }
    }

    // —— Commands ———————————————————————————————————————————————————————————————

    [RelayCommand]
    private async Task ApplyFixAsync()
    {
        if (Game is null || IsApplyingFix || IsAddingGame || IsRestartingSteam) return;
        IsFixApplied = _onlineFix.IsApplied(Game.AppId);
        if (IsFixApplied) { await RemoveFixAsync(); return; }
        var targetAppId = Game.AppId;
        var version = ++_fixUiVersion;
        var cts = new CancellationTokenSource();
        _fixCts?.Dispose();
        _fixCts = cts;
        _fixRequestRunning = true;
        IsApplyingFix = true;
        ActionPercent = 0;
        ActionStatus = GameOperationFeedback.Processing;
        CurrentBypassStatus = BypassStatus.Pending;
        var awaitingConfirmation = false;
        try
        {
            SetOnlineFixDialogChecking(targetAppId);
            var available = await _onlineFix.CheckAvailabilityAsync(targetAppId, cts.Token);
            cts.Token.ThrowIfCancellationRequested();
            if (!IsFixUiCurrent(targetAppId, version)) return;
            if (!available)
            {
                SetOnlineFixDialogUnavailable();
                ActionStatus = "Online-Fix belum tersedia.";
                CurrentBypassStatus = BypassStatus.NotAvailable;
                return;
            }
            SetOnlineFixDialogConfirm(targetAppId);
            awaitingConfirmation = true;
        }
        catch (OperationCanceledException)
        {
            if (IsFixUiCurrent(targetAppId, version))
            {
                SetOnlineFixDialogCancelled();
                ActionStatus = "Pemeriksaan Online-Fix dibatalkan.";
                CurrentBypassStatus = BypassStatus.Cancelled;
            }
        }
        catch (Exception ex)
        {
            if (IsFixUiCurrent(targetAppId, version))
            {
                SetOnlineFixDialogFailed(ex.Message);
                ActionStatus = "Gagal memeriksa katalog Online-Fix.";
                CurrentBypassStatus = BypassStatus.Failed;
            }
            _log.Log("OnlineFix", $"Availability failed appId={targetAppId}: {ex}");
        }
        finally
        {
            _fixRequestRunning = false;
            if (!awaitingConfirmation || !IsFixUiCurrent(targetAppId, version)) FinishFixRequest(cts);
        }
    }

    [RelayCommand]
    private void CancelFix() => HandleOnlineFixSecondaryAction();

    [RelayCommand]
    private async Task RemoveFixAsync()
    {
        if (Game is null || IsApplyingFix || IsAddingGame || IsRestartingSteam) return;
        var targetAppId = Game.AppId;
        var version = ++_fixUiVersion;
        var cts = new CancellationTokenSource();
        _fixCts = cts;
        _fixRequestRunning = true;
        IsApplyingFix = true;
        CurrentBypassStatus = BypassStatus.Applying;
        ActionStatus = GameOperationFeedback.Processing;
        SetOnlineFixDialogUnfixing();
        try
        {
            var result = await _onlineFix.UnfixAsync(targetAppId, cts.Token);
            if (!IsFixUiCurrent(targetAppId, version)) return;
            IsFixApplied = _onlineFix.IsApplied(targetAppId);
            ActionStatus = GameOperationFeedback.Processing;
            if (result.Outcome == OnlineFixOutcome.Removed)
            {
                SetOnlineFixDialogUnfixDone();
                CurrentBypassStatus = BypassStatus.Unknown;
            }
            else if (result.Outcome == OnlineFixOutcome.Cancelled)
            {
                SetOnlineFixDialogCancelled();
                CurrentBypassStatus = BypassStatus.Cancelled;
            }
            else
            {
                SetOnlineFixDialogUnfixFailed(result.Message);
                CurrentBypassStatus = BypassStatus.Failed;
            }
            ActionStatus = OnlineFixDialogMessage;
        }
        catch (Exception ex)
        {
            if (IsFixUiCurrent(targetAppId, version))
            {
                SetOnlineFixDialogUnfixFailed(ex.Message);
                CurrentBypassStatus = BypassStatus.Failed;
                ActionStatus = OnlineFixDialogMessage;
            }
            _log.Log("OnlineFix", $"Remove failed appId={targetAppId}: {ex}");
        }
        finally { FinishFixRequest(cts); }
    }

    private bool IsFixUiCurrent(int appId, int version) => Game?.AppId == appId && version == _fixUiVersion;

    private void FinishFixRequest(CancellationTokenSource cts)
    {
        if (!ReferenceEquals(_fixCts, cts)) return;
        _fixCts = null;
        _fixRequestRunning = false;
        cts.Dispose();
        IsApplyingFix = false;
    }

    public void CancelOnlineFixOnNavigation()
    {
        ++_fixUiVersion;
        _fixCts?.Cancel();
        IsOnlineFixDialogOpen = false;
        _onlineFixDialogMode = OnlineFixDialogMode.Idle;
        if (!_fixRequestRunning && _fixCts is { } cts) FinishFixRequest(cts);
    }

    private async Task RefreshOnlineFixCatalogSafelyAsync(CancellationToken ct)
    {
        try { await _onlineFix.RefreshCatalogAsync(ct); }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _log.Log("OnlineFixCatalog", $"Detail refresh failed non-fatally: {ex.Message}"); }
    }

    [RelayCommand]
    private Task AddGameAsync() => AddGameCoreAsync();

    private async Task AddGameCoreAsync(bool availabilityApproved = false)
    {
        if (!CanAddGame || Game is null) return;
        var requestedAppId = Game.AppId;
        var requestVersion = _loadVersion;
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        if (dispatcher is null) return;
        Task OnUiAsync(Action action)
        {
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!dispatcher.TryEnqueue(() =>
            {
                try { if (Game?.AppId == requestedAppId) action(); completion.TrySetResult(); }
                catch (Exception ex) { completion.TrySetException(ex); }
            })) completion.TrySetResult();
            return completion.Task;
        }
        if (!await EnsurePremiumAccessAsync(Game.IsPremium))
            return;
        if (Game?.AppId != requestedAppId || _loadVersion != requestVersion) return;

        if (IsGameInstalled)
        {
            if (availabilityApproved)
            {
                UiInfoDialogTitle = "Game sudah ditambahkan";
                UiInfoDialogMessage = "Silahkan Restart Steam";
                IsUiInfoDialogOpen = true;
                return;
            }
            OpenRemoveGameConfirmDialog();
            return;
        }

        if (!availabilityApproved && Game.HasDenuvo && !await CheckGameAvailabilityAsync(addingGame: true, dispatcher)) return;
        if (Game?.AppId != requestedAppId || _loadVersion != requestVersion) return;

        CancellationTokenSource? addRequest = null;
        await OnUiAsync(() =>
        {
            IsAddingGame  = true;
            ActionPercent = 0;
            ActionStatus = GameOperationFeedback.Processing;
            AddGameDialogTitle = "Sedang Memproses";
            AddGameDialogStatus = "Mohon tunggu...";
            AddGameDialogPercent = 0;
            ShowAddGameDialogProgress = true;
            CanCloseAddGameDialog = false;
            IsAddGameCancelRequested = false;
            IsAddGameDialogOpen = true;
            _addGameCts?.Dispose();
            _addGameCts = addRequest = new CancellationTokenSource();
        });
        if (addRequest is null) return;
        BypassProgressState? lastState = null;
        var acceptingProgress = true;

        void ApplyProgress(BypassProgressState state)
        {
            if (!acceptingProgress || Game?.AppId != requestedAppId) return;
            ActionPercent = state.Percent;
            AddGameDialogPercent = state.Percent < 0 ? AddGameDialogPercent : state.Percent;
            ActionStatus = IsAddGameCancelRequested ? "Membatalkan..." : GameOperationFeedback.Processing;
            if (state.Status == BypassStatus.Failed)
            {
                AddGameDialogTitle = "Add Game Gagal";
                AddGameDialogStatus = GameOperationFeedback.FailureMessage(state.Error ?? state.Message, state.Phase);
                ActionStatus = AddGameDialogStatus;
                ShowAddGameDialogProgress = false;
            }
        }
        var progress = new AddGameProgress(state =>
        {
            Interlocked.Exchange(ref lastState, state);
            dispatcher.TryEnqueue(() => ApplyProgress(state));
        });

        try
        {
            await _addGame.AddGameAsync(requestedAppId.ToString(), progress, addRequest.Token);
            var installed = await Task.Run(() => _addGame.IsGameInstalled(requestedAppId.ToString()));
            await OnUiAsync(() =>
            {
                IsGameInstalled = installed;
                CanCloseAddGameDialog = true;
                var finalState = Volatile.Read(ref lastState);
                if (finalState?.Status == BypassStatus.Failed)
                {
                    AddGameDialogTitle = "Add Game Gagal";
                    AddGameDialogStatus = GameOperationFeedback.FailureMessage(finalState.Error ?? finalState.Message, finalState.Phase);
                    ActionStatus = AddGameDialogStatus;
                    ShowAddGameDialogProgress = false;
                }
                else if (finalState?.Status == BypassStatus.Applied)
                {
                    AddGameDialogPercent = 100;
                    AddGameDialogTitle = "Berhasil";
                    AddGameDialogStatus = "Game ditambahkan. Silahkan Restart Steam";
                    ActionStatus = GameOperationFeedback.Success;
                }
                else if (IsAddGameCancelRequested || (_addGameCts?.IsCancellationRequested ?? false))
                {
                    AddGameDialogTitle = "Dibatalkan";
                    AddGameDialogStatus = GameOperationFeedback.Cancelled;
                    AddGameDialogPercent = Math.Max(0, AddGameDialogPercent);
                    ShowAddGameDialogProgress = false;
                    ActionStatus = GameOperationFeedback.Cancelled;
                }
                else
                {
                    AddGameDialogTitle = "Add Game Gagal";
                    AddGameDialogStatus = "Silakan coba lagi.";
                    ShowAddGameDialogProgress = false;
                    ActionStatus = AddGameDialogStatus;
                }
                acceptingProgress = false;
            });
        }
        catch (Exception ex)
        {
            _log.Log("AddGame", $"Command failed appid={requestedAppId}: {ex}");
            await OnUiAsync(() =>
            {
                acceptingProgress = false;
                CanCloseAddGameDialog = true;
                ShowAddGameDialogProgress = false;
                AddGameDialogTitle = "Add Game Gagal";
                AddGameDialogStatus = GameOperationFeedback.FailureMessage(ex.Message);
                ActionStatus = AddGameDialogStatus;
            });
        }
        finally
        {
            await OnUiAsync(() =>
            {
                acceptingProgress = false;
                _addGameCts?.Dispose();
                _addGameCts = null;
                IsAddingGame = false;
            });
        }
    }

    [RelayCommand]
    private async Task RemoveGameAsync()
    {
        if (Game is null) return;
        var result = await _addGame.RemoveGameAsync(Game.AppId.ToString());
        if (result.Success)
        {
            IsGameInstalled = false;
            ActionStatus = GameOperationFeedback.Success;
            return;
        }

        if (result.BlockedByInstalledGame)
        {
            RemoveBlockedDialogMessage = "Uninstall game dari Steam terlebih dahulu.";
            RemoveBlockedDialogRequestToken++;
            IsRemoveBlockedDialogOpen = true;
            ActionStatus = RemoveBlockedDialogMessage;
            return;
        }

        UiInfoDialogTitle = "Remove Game Gagal";
        UiInfoDialogMessage = GameOperationFeedback.FailureMessage(result.Error);
        IsUiInfoDialogOpen = true;
        ActionStatus = UiInfoDialogMessage;
    }

    public void CloseAddGameDialog()
    {
        IsAddGameDialogOpen = false;
    }

    public void HandleAddGameDialogAction()
    {
        if (CanCloseAddGameDialog)
        {
            CloseAddGameDialog();
            return;
        }

        if (Game is null || IsAddGameCancelRequested)
            return;

        IsAddGameCancelRequested = true;
        AddGameDialogStatus = "Membatalkan proses...";
        _addGameCts?.Cancel();
        _addGame.CancelAdd(Game.AppId.ToString());
    }

    public void CloseRemoveBlockedDialog()
    {
        IsRemoveBlockedDialogOpen = false;
    }

    public void OpenRemoveGameConfirmDialog()
    {
        if (Game is null) return;
        RemoveGameConfirmMessage = $"Hapus \"{Game.Name}\" dari Steam?";
        IsRemoveGameConfirmDialogOpen = true;
    }

    public void CloseRemoveGameConfirmDialog()
    {
        IsRemoveGameConfirmDialogOpen = false;
    }

    public async Task ConfirmRemoveGameAsync()
    {
        IsRemoveGameConfirmDialogOpen = false;
        await RemoveGameAsync();
    }

    public void CloseUiInfoDialog()
    {
        if (!CanCloseUiInfoDialog) return;
        IsUiInfoDialogOpen = false;
    }

    public async Task HandleOnlineFixPrimaryActionAsync()
    {
        if (_fixRequestRunning) return;
        if (_onlineFixDialogMode != OnlineFixDialogMode.ConfirmAvailable || Game is null || _fixCts is null)
        {
            IsOnlineFixDialogOpen = false;
            return;
        }
        var targetAppId = Game.AppId;
        var version = _fixUiVersion;
        var cts = _fixCts;
        _fixRequestRunning = true;
        SetOnlineFixDialogApplying();
        ActionStatus = GameOperationFeedback.Processing;
        CurrentBypassStatus = BypassStatus.Downloading;
        OnlineFixDialogPercent = 0;
        var acceptingProgress = true;
        var progress = new Progress<BypassProgressState>(state =>
        {
            if (!acceptingProgress || cts.IsCancellationRequested || !IsFixUiCurrent(targetAppId, version)) return;
            CurrentBypassStatus = state.Status;
            ActionPercent = Math.Clamp(state.Percent, 0, 100);
            OnlineFixDialogPercent = ActionPercent;
            OnlineFixDialogMessage = "Mohon tunggu...";
            ActionStatus = OnlineFixDialogMessage;
        });
        try
        {
            var result = await _onlineFix.ApplyAsync(targetAppId, progress, cts.Token);
            acceptingProgress = false;
            if (!IsFixUiCurrent(targetAppId, version)) return;
            IsFixApplied = _onlineFix.IsApplied(targetAppId);
            ActionStatus = GameOperationFeedback.Processing;
            switch (result.Outcome)
            {
                case OnlineFixOutcome.Applied:
                    SetOnlineFixDialogDone();
                    CurrentBypassStatus = BypassStatus.Applied;
                    ActionPercent = 100;
                    break;
                case OnlineFixOutcome.Cancelled:
                    SetOnlineFixDialogCancelled();
                    CurrentBypassStatus = BypassStatus.Cancelled;
                    break;
                case OnlineFixOutcome.NotInstalled:
                    SetOnlineFixDialogGameNotInstalled();
                    CurrentBypassStatus = BypassStatus.Failed;
                    break;
                case OnlineFixOutcome.NotAvailable:
                    SetOnlineFixDialogUnavailable();
                    CurrentBypassStatus = BypassStatus.NotAvailable;
                    break;
                default:
                    SetOnlineFixDialogFailed(result.Message);
                    CurrentBypassStatus = BypassStatus.Failed;
                    break;
            }
            ActionStatus = OnlineFixDialogMessage;
        }
        catch (Exception ex)
        {
            acceptingProgress = false;
            if (IsFixUiCurrent(targetAppId, version))
            {
                IsFixApplied = _onlineFix.IsApplied(targetAppId);
                SetOnlineFixDialogFailed(ex.Message);
                CurrentBypassStatus = BypassStatus.Failed;
                ActionStatus = OnlineFixDialogMessage;
            }
            _log.Log("OnlineFix", $"Apply failed appId={targetAppId}: {ex}");
        }
        finally { acceptingProgress = false; FinishFixRequest(cts); }
    }

    public void HandleOnlineFixSecondaryAction()
    {
        if (_fixRequestRunning)
        {
            _fixCts?.Cancel();
            IsOnlineFixDialogPrimaryEnabled = false;
            IsOnlineFixDialogSecondaryEnabled = false;
            OnlineFixDialogTitle = "Sedang Memproses";
            OnlineFixDialogMessage = "Membatalkan...";
            ActionStatus = OnlineFixDialogMessage;
            return;
        }
        IsOnlineFixDialogOpen = false;
        if (_onlineFixDialogMode == OnlineFixDialogMode.ConfirmAvailable)
        {
            _fixCts?.Cancel();
            if (_fixCts is { } cts) FinishFixRequest(cts);
            CurrentBypassStatus = BypassStatus.Unknown;
            ActionStatus = "Penerapan Online-Fix dibatalkan.";
            _onlineFixDialogMode = OnlineFixDialogMode.Idle;
        }
    }

    [RelayCommand]
    private async Task RestartSteamAsync()
    {
        if (!CanRestartSteam) return;
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        if (dispatcher is null) return;
        var version = _loadVersion;
        Task OnUiAsync(Action action)
        {
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!dispatcher.TryEnqueue(() =>
            {
                try { action(); completion.TrySetResult(); }
                catch (Exception ex) { completion.TrySetException(ex); }
            })) completion.TrySetResult();
            return completion.Task;
        }
        IsRestartingSteam = true;
        ActionStatus = GameOperationFeedback.Processing;
        UiInfoDialogTitle = "Sedang Memproses";
        UiInfoDialogMessage = "Mohon tunggu...";
        IsUiInfoDialogOpen = true;
        try
        {
            await _addGame.RestartSteamAsync();
            await OnUiAsync(() =>
            {
                if (_loadVersion != version) return;
                UiInfoDialogTitle = "Berhasil";
                UiInfoDialogMessage = GameOperationFeedback.RestartSteamSuccess;
                ActionStatus = GameOperationFeedback.Success;
            });
        }
        catch (Exception ex)
        {
            _log.Log("Steam", $"Restart failed: {ex}");
            await OnUiAsync(() =>
            {
                if (_loadVersion != version) return;
                UiInfoDialogTitle = "Restart Steam Gagal";
                UiInfoDialogMessage = GameOperationFeedback.FailureMessage(ex.Message);
                IsUiInfoDialogOpen = true;
                ActionStatus = UiInfoDialogMessage;
            });
        }
        finally { await OnUiAsync(() => IsRestartingSteam = false); }
    }

    [RelayCommand]
    private void SelectMinimumRequirements() => ShowRecommendedRequirements = false;

    [RelayCommand]
    private void SelectRecommendedRequirements() => ShowRecommendedRequirements = true;

    [RelayCommand]
    private async Task CheckBypassAsync()
    {
        if (!CanCheckBypass || Game is null) return;
        var appId = Game.AppId;
        var version = _loadVersion;
        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        if (dispatcher is null) return;
        if (!await CheckGameAvailabilityAsync(addingGame: false, dispatcher)) return;
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!dispatcher.TryEnqueue(async () =>
        {
            try
            {
                if (Game?.AppId == appId && _loadVersion == version) await AddGameCoreAsync(availabilityApproved: true);
                completion.TrySetResult();
            }
            catch (Exception ex) { completion.TrySetException(ex); }
        })) completion.TrySetResult();
        await completion.Task;
    }

    public void CancelAvailabilityOnNavigation()
    {
        try { _availabilityCts?.Cancel(); } catch (ObjectDisposedException) { }
    }

    private async Task<bool> CheckGameAvailabilityAsync(bool addingGame, Microsoft.UI.Dispatching.DispatcherQueue dispatcher)
    {
        var game = Game;
        if (game is null || IsCheckingAvailability) return false;
        if (addingGame && !game.HasDenuvo) return true;
        var version = _loadVersion;
        using var request = new CancellationTokenSource();
        var ct = request.Token;
        bool IsCurrent() => !ct.IsCancellationRequested && _loadVersion == version && Game?.AppId == game.AppId;
        Task OnUiAsync(Func<Task> action)
        {
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!dispatcher.TryEnqueue(async () =>
            {
                try { await action(); completion.TrySetResult(); }
                catch (Exception ex) { completion.TrySetException(ex); }
            })) completion.TrySetResult();
            return completion.Task;
        }
        var started = false;
        await OnUiAsync(() =>
        {
            if (IsCurrent() && !IsCheckingAvailability)
            {
                _availabilityCts = request;
                IsCheckingAvailability = true;
                started = true;
            }
            return Task.CompletedTask;
        });
        if (!started) return false;
        try
        {
            var fixes = await Task.Run(() => _fixData.GetAllFixesAsync(ct), ct);
            ct.ThrowIfCancellationRequested();
            var availability = GameAvailabilityRules.Resolve(game.AppId, fixes, Array.Empty<FixEntry>());
            if (availability.Route == GameAvailabilityRoute.Unavailable)
            {
                var steam = await Task.Run(() => _fixData.GetSteamGamesAsync(ct), ct);
                ct.ThrowIfCancellationRequested();
                availability = GameAvailabilityRules.Resolve(game.AppId, fixes, steam);
            }
            if (!IsCurrent()) return false;
            var step = availability.NextStep(game.HasDenuvo, addingGame);
            if (step == GameAvailabilityStep.ContinueAdd) return true;
            if (step == GameAvailabilityStep.Unavailable)
            {
                await OnUiAsync(() =>
                {
                    if (IsCurrent())
                    {
                        UiInfoDialogTitle = addingGame ? "Add Game Gagal" : "Bypass belum tersedia";
                        UiInfoDialogMessage = "Belum ada Bypass atau Steam Sharing untuk game ini.";
                        IsUiInfoDialogOpen = true;
                    }
                    return Task.CompletedTask;
                });
                return false;
            }
            var choice = GameAvailabilityAction.OpenDetail;
            if (step != GameAvailabilityStep.OpenSteamSharing)
            {
                choice = GameAvailabilityAction.Cancel;
                await OnUiAsync(async () =>
                {
                    if (IsCurrent() && ShowAvailabilityDialogAsync is not null)
                        choice = await ShowAvailabilityDialogAsync(availability, ct);
                });
            }
            if (!IsCurrent()) return false;
            if (choice == GameAvailabilityAction.AddGame) return true;
            if (choice != GameAvailabilityAction.OpenDetail || availability.Entry is not { } selected) return false;
            var allowed = true;
            if (selected.IsSteamType)
            {
                await OnUiAsync(async () =>
                {
                    allowed = IsCurrent() && await EnsurePremiumAccessAsync(requiresPremium: true);
                });
                if (!allowed || !IsCurrent()) return false;
                allowed = false;
                await OnUiAsync(async () =>
                {
                    if (IsCurrent() && ConfirmSteamSharingNavigationAsync is not null)
                        allowed = await ConfirmSteamSharingNavigationAsync(ct);
                });
            }
            if (!allowed || !IsCurrent()) return false;
            await OnUiAsync(() =>
            {
                if (IsCurrent()) _nav.Navigate<BypassGameDetailPage>((selected.AppId, selected));
                return Task.CompletedTask;
            });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        catch (Exception ex)
        {
            _log.Log("GameAvailability", $"Check failed appid={game.AppId}: {ex.GetType().Name}");
            await OnUiAsync(() =>
            {
                if (IsCurrent())
                {
                    UiInfoDialogTitle = "Pemeriksaan Gagal";
                    UiInfoDialogMessage = GameOperationFeedback.FailureMessage(ex.Message);
                    IsUiInfoDialogOpen = true;
                }
                return Task.CompletedTask;
            });
        }
        finally
        {
            await OnUiAsync(() =>
            {
                if (ReferenceEquals(_availabilityCts, request))
                {
                    _availabilityCts = null;
                    IsCheckingAvailability = false;
                }
                return Task.CompletedTask;
            });
        }
        return false;
    }

    public void SelectScreenshot(string? fullUrl)
    {
        if (!string.IsNullOrWhiteSpace(fullUrl) && Detail?.Screenshots != null)
        {
            CurrentScreenshotUrl = fullUrl;
            foreach (var screenshot in Detail.Screenshots)
            {
                screenshot.IsSelected = string.Equals(screenshot.FullUrl, fullUrl, StringComparison.OrdinalIgnoreCase);
            }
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
        OnPropertyChanged(nameof(DisplayShortDescription));
        OnPropertyChanged(nameof(OverviewScreenshotUrl1));
        OnPropertyChanged(nameof(OverviewScreenshotUrl2));
        OnPropertyChanged(nameof(OverviewScreenshotUrl3));
        OnPropertyChanged(nameof(HasOverviewScreenshots));
        OnPropertyChanged(nameof(PostAboutScreenshotUrls));
        OnPropertyChanged(nameof(PostAboutScreenshotCount));
        OnPropertyChanged(nameof(PostAboutHeroScreenshotUrl));
        OnPropertyChanged(nameof(PostAboutTailScreenshotUrls));
        OnPropertyChanged(nameof(HasPostAboutScreenshots));
        OnPropertyChanged(nameof(HasPostAboutTailScreenshots));
        OnPropertyChanged(nameof(PostAboutScreenshotUrl1));
        OnPropertyChanged(nameof(PostAboutScreenshotUrl2));
        OnPropertyChanged(nameof(PostAboutScreenshotUrl3));
        OnPropertyChanged(nameof(HasPostAboutLayoutSingle));
        OnPropertyChanged(nameof(HasPostAboutLayoutDouble));
        OnPropertyChanged(nameof(HasPostAboutLayoutTriple));
        OnPropertyChanged(nameof(DisplayAboutTheGame));
        OnPropertyChanged(nameof(DisplayRichDescription));
        OnPropertyChanged(nameof(DisplayDetailedDescription));
        OnPropertyChanged(nameof(DisplayDeveloper));
        OnPropertyChanged(nameof(DisplayPublisher));
        OnPropertyChanged(nameof(DisplayReleaseDate));
        OnPropertyChanged(nameof(DisplayPrice));
        OnPropertyChanged(nameof(DisplayWebsite));
        OnPropertyChanged(nameof(DisplaySupport));
        OnPropertyChanged(nameof(DisplayLanguages));
        OnPropertyChanged(nameof(DisplayDrmNotice));
        OnPropertyChanged(nameof(DisplayLegalNotice));
        NotifyStatusProperties();
    }

    private void NotifyStatusProperties()
    {
        OnPropertyChanged(nameof(IsPremiumGame));
        OnPropertyChanged(nameof(HasDenuvo));
        OnPropertyChanged(nameof(PlanLabel));
        OnPropertyChanged(nameof(AddGameButtonText));
        OnPropertyChanged(nameof(OnlineFixButtonText));
        OnPropertyChanged(nameof(CanAddGame));
        OnPropertyChanged(nameof(CanApplyOnlineFix));
        OnPropertyChanged(nameof(CanRestartSteam));
        OnPropertyChanged(nameof(CanCheckBypass));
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
                if (ShowLicenseGateDialogAsync is not null)
                    await ShowLicenseGateDialogAsync("license-invalid");
                return false;
            }

            if (!license.IsPremium)
            {
                if (ShowLicenseGateDialogAsync is not null)
                    await ShowLicenseGateDialogAsync("premium-required");
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            _log.Log("LicenseGate", $"GameDetail premium gate failed appid={Game?.AppId} err={ex.Message}");
            if (ShowLicenseGateDialogAsync is not null)
                await ShowLicenseGateDialogAsync("verification-failed");
            return false;
        }
    }

    private void SetOnlineFixDialogChecking(int appId)
    {
        _onlineFixDialogMode = OnlineFixDialogMode.Checking;
        IsOnlineFixDialogOpen = true;
        ShowOnlineFixDialogProgress = true;
        ShowOnlineFixDialogSecondaryButton = true;
        IsOnlineFixDialogPrimaryEnabled = false;
        IsOnlineFixDialogSecondaryEnabled = true;
        OnlineFixDialogTitle = "Sedang Memproses";
        OnlineFixDialogMessage = "Mohon tunggu...";
        OnlineFixDialogPrimaryText = "Terapkan Online-Fix";
        OnlineFixDialogSecondaryText = "Kembali";
        OnlineFixDialogPercent = 0;
    }

    private void SetOnlineFixDialogConfirm(int appId)
    {
        _onlineFixDialogMode = OnlineFixDialogMode.ConfirmAvailable;
        IsOnlineFixDialogOpen = true;
        ShowOnlineFixDialogProgress = false;
        ShowOnlineFixDialogSecondaryButton = true;
        IsOnlineFixDialogPrimaryEnabled = true;
        IsOnlineFixDialogSecondaryEnabled = true;
        OnlineFixDialogTitle = "Online-Fix Tersedia";
        OnlineFixDialogMessage = "Terapkan Online-Fix sekarang?";
        OnlineFixDialogPrimaryText = "Terapkan Online-Fix";
        OnlineFixDialogSecondaryText = "Kembali";
    }

    private void SetOnlineFixDialogApplying()
    {
        _onlineFixDialogMode = OnlineFixDialogMode.Applying;
        IsOnlineFixDialogOpen = true;
        ShowOnlineFixDialogProgress = true;
        ShowOnlineFixDialogSecondaryButton = true;
        IsOnlineFixDialogPrimaryEnabled = false;
        IsOnlineFixDialogSecondaryEnabled = true;
        OnlineFixDialogTitle = "Sedang Memproses";
        OnlineFixDialogMessage = "Mohon tunggu...";
        OnlineFixDialogSecondaryText = "Batal";
    }

    private void SetOnlineFixDialogUnavailable()
    {
        _onlineFixDialogMode = OnlineFixDialogMode.Unavailable;
        IsOnlineFixDialogOpen = true;
        ShowOnlineFixDialogProgress = false;
        ShowOnlineFixDialogSecondaryButton = false;
        IsOnlineFixDialogPrimaryEnabled = true;
        IsOnlineFixDialogSecondaryEnabled = false;
        OnlineFixDialogTitle = "Online-Fix Gagal";
        OnlineFixDialogMessage = "Online-Fix pada game ini belum tersedia.";
        OnlineFixDialogPrimaryText = "Mengerti";
    }

    private void SetOnlineFixDialogGameNotInstalled()
    {
        _onlineFixDialogMode = OnlineFixDialogMode.GameNotInstalled;
        IsOnlineFixDialogOpen = true;
        ShowOnlineFixDialogProgress = false;
        ShowOnlineFixDialogSecondaryButton = false;
        IsOnlineFixDialogPrimaryEnabled = true;
        IsOnlineFixDialogSecondaryEnabled = false;
        OnlineFixDialogTitle = "Online-Fix Gagal";
        OnlineFixDialogMessage = "Install game di Steam terlebih dahulu.";
        OnlineFixDialogPrimaryText = "Mengerti";
    }

    private void SetOnlineFixDialogDone()
    {
        _onlineFixDialogMode = OnlineFixDialogMode.Done;
        IsOnlineFixDialogOpen = true;
        ShowOnlineFixDialogProgress = true;
        ShowOnlineFixDialogSecondaryButton = false;
        IsOnlineFixDialogPrimaryEnabled = true;
        IsOnlineFixDialogSecondaryEnabled = false;
        OnlineFixDialogTitle = "Berhasil";
        OnlineFixDialogMessage = "Online-Fix diterapkan.";
        OnlineFixDialogPrimaryText = "Mengerti";
        OnlineFixDialogPercent = 100;
    }

    private void SetOnlineFixDialogUnfixing()
    {
        _onlineFixDialogMode = OnlineFixDialogMode.Unfixing;
        IsOnlineFixDialogOpen = true;
        ShowOnlineFixDialogProgress = false;
        ShowOnlineFixDialogSecondaryButton = false;
        IsOnlineFixDialogPrimaryEnabled = false;
        IsOnlineFixDialogSecondaryEnabled = false;
        OnlineFixDialogTitle = "Sedang Memproses";
        OnlineFixDialogMessage = "Mohon tunggu...";
        OnlineFixDialogPrimaryText = "Mengerti";
    }

    private void SetOnlineFixDialogUnfixDone()
    {
        _onlineFixDialogMode = OnlineFixDialogMode.UnfixDone;
        IsOnlineFixDialogOpen = true;
        ShowOnlineFixDialogProgress = false;
        ShowOnlineFixDialogSecondaryButton = false;
        IsOnlineFixDialogPrimaryEnabled = true;
        IsOnlineFixDialogSecondaryEnabled = false;
        OnlineFixDialogTitle = "Berhasil";
        OnlineFixDialogMessage = "Online-Fix dihapus.";
        OnlineFixDialogPrimaryText = "Mengerti";
    }

    private void SetOnlineFixDialogUnfixFailed(string? message)
    {
        _onlineFixDialogMode = OnlineFixDialogMode.UnfixFailed;
        IsOnlineFixDialogOpen = true;
        ShowOnlineFixDialogProgress = false;
        ShowOnlineFixDialogSecondaryButton = false;
        IsOnlineFixDialogPrimaryEnabled = true;
        IsOnlineFixDialogSecondaryEnabled = false;
        OnlineFixDialogTitle = "Remove Online-Fix Gagal";
        OnlineFixDialogMessage = GameOperationFeedback.FailureMessage(message);
        OnlineFixDialogPrimaryText = "Mengerti";
    }

    private void SetOnlineFixDialogCancelled()
    {
        _onlineFixDialogMode = OnlineFixDialogMode.Cancelled;
        IsOnlineFixDialogOpen = true;
        ShowOnlineFixDialogProgress = false;
        ShowOnlineFixDialogSecondaryButton = false;
        IsOnlineFixDialogPrimaryEnabled = true;
        IsOnlineFixDialogSecondaryEnabled = false;
        OnlineFixDialogTitle = "Proses Dibatalkan";
        OnlineFixDialogMessage = "Penerapan Online-Fix dibatalkan.";
        OnlineFixDialogPrimaryText = "Mengerti";
    }

    private void SetOnlineFixDialogFailed(string? message)
    {
        _onlineFixDialogMode = OnlineFixDialogMode.Failed;
        IsOnlineFixDialogOpen = true;
        ShowOnlineFixDialogProgress = false;
        ShowOnlineFixDialogSecondaryButton = false;
        IsOnlineFixDialogPrimaryEnabled = true;
        IsOnlineFixDialogSecondaryEnabled = false;
        OnlineFixDialogTitle = "Online-Fix Gagal";
        OnlineFixDialogMessage = GameOperationFeedback.FailureMessage(message);
        OnlineFixDialogPrimaryText = "Mengerti";
    }

    private enum OnlineFixDialogMode
    {
        Idle,
        Checking,
        ConfirmAvailable,
        Applying,
        Unavailable,
        GameNotInstalled,
        Done,
        Unfixing,
        UnfixDone,
        UnfixFailed,
        Failed,
        Cancelled
    }

    private static string BuildSupportDisplay(string? url, string? email)
    {
        var items = new[] { url, email }
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s!)
            .ToArray();

        return items.Length == 0 ? string.Empty : string.Join("\n", items);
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

    private IReadOnlyList<string> BuildPostAboutScreenshotUrls()
    {
        if (Detail?.Screenshots is null || Detail.Screenshots.Count == 0)
            return Array.Empty<string>();

        var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        AddIfNotEmpty(excluded, OverviewScreenshotUrl1);
        AddIfNotEmpty(excluded, OverviewScreenshotUrl2);
        AddIfNotEmpty(excluded, OverviewScreenshotUrl3);

        var result = new List<string>(capacity: 5);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var shot in Detail.Screenshots)
        {
            var url = shot.FullUrl;
            if (string.IsNullOrWhiteSpace(url))
                continue;
            if (excluded.Contains(url))
                continue;
            if (!seen.Add(url))
                continue;

            result.Add(url);
            if (result.Count >= 5)
                break;
        }

        return result;
    }

    private static void AddIfNotEmpty(HashSet<string> set, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            set.Add(value);
    }
    private sealed class AddGameProgress(Action<BypassProgressState> report) : IProgress<BypassProgressState>
    {
        public void Report(BypassProgressState state) => report(state);
    }

}
