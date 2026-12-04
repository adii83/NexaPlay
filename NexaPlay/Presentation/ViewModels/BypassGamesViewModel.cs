using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NexaPlay.Contracts.Services;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Models;
using System.Threading;
using System.Threading.Tasks;
using NexaPlay.Core.Helpers;

namespace NexaPlay.Presentation.ViewModels;

public sealed partial class BypassGamesViewModel : ObservableObject
{
    private readonly IBypassGamesDataService _fixData;
    private readonly IOnlineFixService _onlineFix;
    private readonly IWindowsDefenderService _defender;
    private readonly ISteamService _steam;
    private readonly IMetadataService _metadata;
    private readonly IAppLogService _log;
    private readonly TimeProvider _timeProvider;
    private int _daySeed;

    // ── Catalog state ────────────────────────────────────────────
    [ObservableProperty] public partial IReadOnlyList<FixEntry> DisplayGames { get; set; }
    [ObservableProperty] public partial bool IsLoading { get; set; }
    [ObservableProperty] public partial bool IsEmpty { get; set; }
    [ObservableProperty] public partial string SearchQuery { get; set; }
    [ObservableProperty] public partial int CurrentPage { get; set; } = 1;
    [ObservableProperty] public partial int TotalPages { get; set; } = 1;
    [ObservableProperty] public partial int TotalCount { get; set; }
    [ObservableProperty] public partial string CurrentPageLabel { get; set; } = "Halaman 1";
    public bool ShowPager => ActiveCategory == SteamSharingCategories.AccountId && TotalPages > 1;
    public bool CanGoPrevious => !IsLoading && CurrentPage > 1;
    public bool CanGoNext => !IsLoading && CurrentPage < TotalPages;
    public int PageSlot1 => TotalPages <= 3 ? 1 : Math.Clamp(CurrentPage - 1, 1, TotalPages - 2);
    public int PageSlot2 => TotalPages <= 3 ? Math.Min(2, TotalPages) : PageSlot1 + 1;
    public int PageSlot3 => TotalPages <= 3 ? Math.Min(3, TotalPages) : PageSlot1 + 2;
    public bool IsPage1Selected => CurrentPage == PageSlot1;
    public bool IsPage2Selected => CurrentPage == PageSlot2;
    public bool IsPage3Selected => CurrentPage == PageSlot3;
    public bool ShowPage1 => TotalPages >= 1;
    public bool ShowPage2 => TotalPages >= 2;
    public bool ShowPage3 => TotalPages >= 3;

    // ── Filter state ──────────────────────────────────────────────
    [ObservableProperty] public partial bool FilterStandard { get; set; }
    [ObservableProperty] public partial bool FilterPremium { get; set; }
    [ObservableProperty] public partial string ActiveCategory { get; set; }  // Third-party category or SteamSharingCategories tab ID.

    // ── AV scan ───────────────────────────────────────────────────
    [ObservableProperty] public partial IReadOnlyList<AntivirusInfo> AntivirusList { get; set; }
    [ObservableProperty] public partial bool IsScanning { get; set; }

    // ── Fix progress ──────────────────────────────────────────────
    [ObservableProperty] public partial FixEntry? SelectedFix { get; set; }
    [ObservableProperty] public partial bool IsApplying { get; set; }
    [ObservableProperty] public partial int FixPercent { get; set; }
    [ObservableProperty] public partial string FixPhase { get; set; }
    [ObservableProperty] public partial string BypassStatusMessage { get; set; }
    [ObservableProperty] public partial BypassStatus CurrentBypassStatus { get; set; }

    // ── Raw data ──────────────────────────────────────────────────
    private BypassListingIndex? _index;
    private CancellationTokenSource? _fixCts;
    private CancellationTokenSource? _listingCts;
    private CancellationTokenSource? _searchCts;
    private CancellationTokenSource? _pageCts;
    private bool _needsPageReload;
    private bool _loaded;
    private int _loadVersion;
    private int _gridColumns = 5;

    // ── Category labels (untuk UI) ────────────────────────────────
    public static readonly string[] CategoryIds = { "all", "ubisoft", "ea", "rockstar", "playstation", "denuvo", "other",
        SteamSharingCategories.BypassId, SteamSharingCategories.ThirdPartyId, SteamSharingCategories.AccountId };
    public static readonly string[] CategoryLabels = { "Semua", "Ubisoft", "EA", "Rockstar", "PlayStation", "Denuvo", "Other", "Steam Sharing Denuvo", "Steam Sharing Reguler" };

    public BypassGamesViewModel(
        IBypassGamesDataService fixData, IOnlineFixService onlineFix,
        IWindowsDefenderService defender, ISteamService steam,
        IMetadataService metadata,
        IAppLogService log, TimeProvider timeProvider)
    {
        _fixData          = fixData;
        _onlineFix        = onlineFix;
        _defender         = defender;
        _steam            = steam;
        _metadata         = metadata;
        _log              = log;
        _timeProvider     = timeProvider;

        DisplayGames        = Array.Empty<FixEntry>();
        AntivirusList       = Array.Empty<AntivirusInfo>();
        FixPhase            = string.Empty;
        BypassStatusMessage = string.Empty;
        SearchQuery         = string.Empty;
        ActiveCategory      = "all";
        FilterStandard      = true;
        FilterPremium       = true;
        CurrentBypassStatus = BypassStatus.Unknown;
    }

    // ── Load initial ──────────────────────────────────────────────

    public async Task LoadAsync()
    {
        var date = _timeProvider.GetLocalNow();
        var seed = date.Year * 10_000 + date.Month * 100 + date.Day;
        if (_daySeed != seed)
        {
            _daySeed = seed;
            _needsPageReload = true;
        }
        if (_loaded)
        {
            if (_needsPageReload) await ApplyFiltersAndPaginationAsync(resetPage: false);
            return;
        }
        _listingCts?.Cancel();
        _pageCts?.Cancel();
        _pageCts = null;
        using var cts = new CancellationTokenSource();
        _listingCts = cts;
        var version = ++_loadVersion;
        var started = Environment.TickCount64;
        IsLoading = true;
        IsEmpty   = false;
        try
        {
            // Microsoft.Data.Sqlite's async APIs still execute SQLite work synchronously.
            // Keep disk reads, row materialization and the one-time sort off the UI thread.
            var data = await Task.Run(async () =>
            {
                var fixes = (await _fixData.GetAllFixesAsync(cts.Token)).ToList();
                var steam = (await _fixData.GetSteamGamesAsync(cts.Token)).ToList();
                return (Index: new BypassListingIndex(fixes, steam), FixCount: fixes.Count, SteamCount: steam.Count);
            }, cts.Token);
            if (version != _loadVersion || cts.IsCancellationRequested) return;
            _index = data.Index;
            _loaded = true;
            _log.Log("BypassGames", $"Indexed {data.FixCount} fixes + {data.SteamCount} steam games in {Environment.TickCount64 - started}ms (without website posters).");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _log.Log("BypassGames", $"Load failed: {ex.Message}");
        }
        finally
        {
            if (version == _loadVersion) IsLoading = false;
            if (ReferenceEquals(_listingCts, cts)) _listingCts = null;
        }
        if (version == _loadVersion && !cts.IsCancellationRequested) await ApplyFiltersAndPaginationAsync();
    }

    public void InvalidateData()
    {
        _fixCts?.Cancel();
        _listingCts?.Cancel();
        _pageCts?.Cancel();
        _pageCts = null;
        CancelSearch();
        ++_loadVersion;
        _loaded = false;
        _index = null;
        DisplayGames = Array.Empty<FixEntry>();
        IsEmpty = true;
    }

    public async Task ReloadAsync()
    {
        InvalidateData();
        await LoadAsync();
    }

    // ── Filter ────────────────────────────────────────────────────

    public void SetCategory(string categoryId)
    {
        var changed = !string.Equals(ActiveCategory, categoryId, StringComparison.OrdinalIgnoreCase);
        if (!changed)
            return;

        ActiveCategory = categoryId;
        ApplyFilters();
    }

    public void ApplyFilters() => _ = ApplyFiltersAndPaginationAsync();

    private async Task ApplyFiltersAndPaginationAsync(bool resetPage = true)
    {
        CancelSearch();
        _pageCts?.Cancel();
        if (_index is null) return;
        using var cts = new CancellationTokenSource();
        _pageCts = cts;
        _needsPageReload = true;
        var version = _loadVersion;
        var page = _index.GetPage(ActiveCategory, SearchQuery, FilterStandard, FilterPremium,
            resetPage ? 1 : CurrentPage, _gridColumns * 10, _daySeed);
        IsLoading = true;
        IsEmpty = false;
        try
        {
            var items = await Task.Run(() => HydratePageCoversAsync(page.Items, cts.Token), cts.Token);
            if (cts.IsCancellationRequested || version != _loadVersion) return;
            DisplayGames = items;
            TotalCount = page.TotalCount;
            TotalPages = page.TotalPages;
            CurrentPage = page.Page;
            CurrentPageLabel = $"Halaman {CurrentPage}";
            RaisePagerProperties();
            _needsPageReload = false;
            _log.Log("BypassGames", $"Page {CurrentPage}/{TotalPages}: {items.Count}/{TotalCount} cards (page-only metadata).");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _log.Log("BypassGames", $"Page load failed: {ex.GetType().Name}"); }
        finally
        {
            if (ReferenceEquals(_pageCts, cts))
            {
                _pageCts = null;
                IsLoading = false;
                IsEmpty = DisplayGames.Count == 0;
            }
        }
    }

    private async Task<IReadOnlyList<FixEntry>> HydratePageCoversAsync(IReadOnlyList<FixEntry> page, CancellationToken ct)
    {
        var missingAppIds = page
            .Where(entry => entry.AppId > 0 && string.IsNullOrWhiteSpace(entry.PosterUrl))
            .Select(entry => entry.AppId)
            .Distinct()
            .ToList();
        if (missingAppIds.Count == 0)
            return page;

        IReadOnlyList<GameEntry> metadata;
        try { metadata = await _metadata.GetMetadataBatchAsync(missingAppIds, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Log("BypassGames", $"Page covers unavailable: {ex.GetType().Name}");
            return page;
        }
        var covers = metadata.ToDictionary(
            game => game.AppId,
            game => FirstNonEmpty(
                game.LibraryCapsuleUrl,
                game.RawHeaderImageUrl,
                $"https://steamcdn-a.akamaihd.net/steam/apps/{game.AppId}/library_600x900_2x.jpg"));

        ct.ThrowIfCancellationRequested();
        return page.Select(entry => string.IsNullOrWhiteSpace(entry.PosterUrl) &&
            covers.TryGetValue(entry.AppId, out var cover) && !string.IsNullOrWhiteSpace(cover)
                ? entry.CopyForListing(cover, entry.IsPremium) : entry).ToArray();
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));

    // ── Grid columns update ───────────────────────────────────────

    public void UpdateGridColumns(int columns)
    {
        var normalized = Math.Clamp(columns, 3, 6);
        if (_gridColumns == normalized) return;
        _gridColumns = normalized;
        _ = ApplyFiltersAndPaginationAsync(resetPage: false);
    }

    [RelayCommand]
    private Task NextPage() => CanGoNext ? GoToPage(CurrentPage + 1) : Task.CompletedTask;

    [RelayCommand]
    private Task PreviousPage() => CanGoPrevious ? GoToPage(CurrentPage - 1) : Task.CompletedTask;

    [RelayCommand]
    private Task GoToPage(object? value)
    {
        var page = value switch { int number => number, string text when int.TryParse(text, out var number) => number, _ => 0 };
        if (page < 1 || page > TotalPages || IsLoading) return Task.CompletedTask;
        CurrentPage = page;
        return ApplyFiltersAndPaginationAsync(resetPage: false);
    }

    private void RaisePagerProperties()
    {
        foreach (var name in new[] { nameof(ShowPager), nameof(CanGoPrevious), nameof(CanGoNext),
            nameof(PageSlot1), nameof(PageSlot2), nameof(PageSlot3), nameof(ShowPage1), nameof(ShowPage2),
            nameof(ShowPage3), nameof(IsPage1Selected), nameof(IsPage2Selected), nameof(IsPage3Selected) })
            OnPropertyChanged(name);
    }

    partial void OnIsLoadingChanged(bool value) => RaisePagerProperties();

    public void CancelPendingWork()
    {
        CancelSearch();
        _listingCts?.Cancel();
        _pageCts?.Cancel();
    }

    // ── Search & filter partial callbacks ────────────────────────

    public void CancelSearch() { _searchCts?.Cancel(); _searchCts = null; }

    private async Task DebounceSearchAsync()
    {
        CancelSearch();
        using var cts = new CancellationTokenSource();
        _searchCts = cts;
        try
        {
            await Task.Delay(250, cts.Token);
            if (!cts.IsCancellationRequested) await ApplyFiltersAndPaginationAsync();
        }
        catch (OperationCanceledException) { }
        finally { if (ReferenceEquals(_searchCts, cts)) _searchCts = null; }
    }

    partial void OnSearchQueryChanged(string value)
    {
        _pageCts?.Cancel();
        _ = DebounceSearchAsync();
    }
    partial void OnFilterStandardChanged(bool value) => ApplyFilters();
    partial void OnFilterPremiumChanged(bool value)  => ApplyFilters();

    // ── AV scan ───────────────────────────────────────────────────

    public async Task ScanSystemAsync()
    {
        IsScanning    = true;
        AntivirusList = await _defender.DetectAntivirusAsync();
        IsScanning    = false;
    }

    // ── Apply fix ─────────────────────────────────────────────────

    public async Task ApplyFixAsync(FixEntry fix)
    {
        if (IsApplying) return;
        SelectedFix = fix;
        IsApplying = true;
        FixPercent = 0;
        CurrentBypassStatus = BypassStatus.Pending;
        BypassStatusMessage = "Memeriksa katalog Online-Fix...";
        using var cts = new CancellationTokenSource();
        _fixCts = cts;
        var acceptingProgress = true;
        try
        {
            if (!await _onlineFix.CheckAvailabilityAsync(fix.AppId, cts.Token))
            {
                BypassStatusMessage = "Online-Fix belum tersedia di online_fix.json.";
                CurrentBypassStatus = BypassStatus.NotAvailable;
                return;
            }
            var progress = new Progress<BypassProgressState>(state =>
            {
                if (!acceptingProgress || cts.IsCancellationRequested) return;
                FixPercent = Math.Clamp(state.Percent, 0, 100);
                CurrentBypassStatus = state.Status;
                FixPhase = state.Phase;
                BypassStatusMessage = state.Message ?? (state.Phase switch
                {
                    "download" => "Mengunduh Online-Fix...",
                    "extract" => "Memeriksa arsip...",
                    "install" => "Membackup dan memasang file...",
                    _ => "Memproses Online-Fix..."
                });
            });
            var result = await _onlineFix.ApplyAsync(fix.AppId, progress, cts.Token);
            acceptingProgress = false;
            BypassStatusMessage = result.Message;
            CurrentBypassStatus = ResultStatus(result);
            if (result.Succeeded) FixPercent = 100;
        }
        catch (OperationCanceledException) { CurrentBypassStatus = BypassStatus.Cancelled; BypassStatusMessage = "Proses dibatalkan."; }
        catch (Exception ex) { CurrentBypassStatus = BypassStatus.Failed; BypassStatusMessage = ex.Message; }
        finally { acceptingProgress = false; _fixCts = null; IsApplying = false; }
    }

    public void CancelFix()
    {
        _fixCts?.Cancel();
        BypassStatusMessage = "Menunggu pembatalan dan pemulihan selesai...";
    }

    public async Task UnfixAsync(int appId)
    {
        if (IsApplying) return;
        IsApplying = true;
        try
        {
            var result = await _onlineFix.UnfixAsync(appId);
            BypassStatusMessage = result.Message;
            CurrentBypassStatus = ResultStatus(result);
        }
        catch (Exception ex) { BypassStatusMessage = ex.Message; CurrentBypassStatus = BypassStatus.Failed; }
        finally { IsApplying = false; }
    }

    private static BypassStatus ResultStatus(OnlineFixResult result) => result.Outcome switch
    {
        OnlineFixOutcome.Applied => BypassStatus.Applied,
        OnlineFixOutcome.Removed => BypassStatus.Unknown,
        OnlineFixOutcome.Cancelled => BypassStatus.Cancelled,
        OnlineFixOutcome.NotAvailable => BypassStatus.NotAvailable,
        _ => BypassStatus.Failed
    };

    public bool IsFixApplied(int appId) => _onlineFix.IsApplied(appId);
}
