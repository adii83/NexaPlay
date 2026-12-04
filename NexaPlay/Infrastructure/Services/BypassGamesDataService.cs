using NexaPlay.Contracts.Services;
using NexaPlay.Core.Constants;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using System.Text.Json;

namespace NexaPlay.Infrastructure.Services;

/// <summary>Parses locally persisted Bypass feeds. Network ownership belongs to DynamicFeedRefreshService.</summary>
public sealed class BypassGamesDataService : IBypassGamesDataService
{
    private readonly IAppLogService _log;
    private readonly ICatalogRepository _catalog;
    private readonly ISteamSharingWebsiteSource? _websiteSource;
    private readonly string _cacheFile;
    private readonly string _newCacheFile;
    private readonly string _steamGamesFile;
    private IReadOnlyList<FixEntry>? _cached;
    private IReadOnlyList<FixEntry>? _newCached;
    private IReadOnlyList<FixEntry>? _steamCached;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private static readonly IReadOnlyDictionary<int, GameCategory> PreviewCategories = LoadPreviewCategories();

    private static IReadOnlyDictionary<int, GameCategory> LoadPreviewCategories()
    {
        var categories = new Dictionary<int, GameCategory>();
#if NEXAPLAY_DENUVO_PREVIEW
        // Explicit build opt-in only. Never rewrite the shared feed/cache.
        using var stream = typeof(BypassGamesDataService).Assembly.GetManifestResourceStream("NexaPlay.Testing.BypassCategories.json");
        if (stream is not null)
        {
            using var json = JsonDocument.Parse(stream);
            foreach (var item in json.RootElement.GetProperty("games").EnumerateArray())
                if (item.TryGetProperty("appid", out var id) && id.TryGetInt32(out var appId) && appId > 0 &&
                    item.TryGetProperty("category", out var category) && category.GetString() == "denuvo")
                    categories[appId] = GameCategory.Denuvo;
        }
#endif
        return categories;
    }

    public BypassGamesDataService(IAppLogService log, ICatalogRepository catalog, ISteamSharingWebsiteSource websiteSource)
        : this(log, catalog, Path.Combine(AppConstants.AppDataPath, "runtime_catalog_sources"), websiteSource)
    {
    }

    public BypassGamesDataService(IAppLogService log, ICatalogRepository catalog, string sourceDirectory, ISteamSharingWebsiteSource? websiteSource = null)
    {
        _log = log;
        _catalog = catalog;
        _websiteSource = websiteSource;
        var dir = sourceDirectory;
        Directory.CreateDirectory(dir);
        _cacheFile = Path.Combine(dir, AppConstants.BypassGamesCacheFileName);
        _newCacheFile = Path.Combine(dir, AppConstants.NewFixGamesCacheFileName);
        _steamGamesFile = Path.Combine(dir, AppConstants.SteamGamesCacheFileName);
    }

    public async Task<IReadOnlyList<FixEntry>> GetAllFixesAsync(CancellationToken ct = default)
    {
        await EnsureLoadedAsync(ct);
        return _cached!;
    }

    public async Task<FixEntry?> GetFixAsync(int appId, CancellationToken ct = default)
    {
        var all = await GetAllFixesAsync(ct);
        return BypassAppIdRules.Find(all, appId);
    }

    public async Task<IReadOnlyList<FixEntry>> GetNewFixesAsync(CancellationToken ct = default)
    {
        await EnsureNewLoadedAsync(ct);
        return _newCached!;
    }

    /// <summary>Load steam_games.json (Steam Account + Steam Sharing games)</summary>
    public async Task<IReadOnlyList<FixEntry>> GetSteamGamesAsync(CancellationToken ct = default)
    {
        await EnsureSteamLoadedAsync(ct);
        var website = _websiteSource is null ? Array.Empty<FixEntry>() : await _websiteSource.GetGamesAsync(ct);
        // Prefer the feed's custom artwork for matching website cards. Duplicate
        // accounts may have distinct art; the first usable feed poster is stable.
        var steamPosters = new Dictionary<int, string>();
        foreach (var entry in _steamCached!)
            if (entry.AppId > 0 && !string.IsNullOrWhiteSpace(entry.PosterUrl) &&
                !entry.PosterUrl.Trim().Equals("NO CONTENT", StringComparison.OrdinalIgnoreCase))
                steamPosters.TryAdd(entry.AppId, entry.PosterUrl);
        var entries = _steamCached!.Concat(website).ToList();
        var appIds = entries.Where(entry => !entry.UsesSteamSharingWebsite && entry.AppId > 0)
            .Select(entry => entry.AppId).Distinct().ToArray();
        IReadOnlyDictionary<int, CatalogListingIndexEntry> flags = new Dictionary<int, CatalogListingIndexEntry>();
        if (appIds.Length > 0)
        {
            try
            {
                flags = await _catalog.GetListingIndexByAppIdsAsync(appIds, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _log.Log("FixData", $"Steam protection catalog unavailable; unknown entries use Akun: {ex.Message}");
            }
        }

        ct.ThrowIfCancellationRequested();
        var resolved = entries.Select(entry =>
        {
            if (entry.UsesSteamSharingWebsite)
                return steamPosters.TryGetValue(entry.AppId, out var poster)
                    ? entry.CopyForListing(poster, entry.IsPremium) : entry;
            flags.TryGetValue(entry.AppId, out var game);
            return CopyWithSharingFlags(entry, entry.ProtectionOverride ?? game?.HasDenuvo ?? false,
                game?.RequiresThirdParty ?? false);
        }).ToList();
        foreach(var group in resolved.GroupBy(e=>e.AppId))
        {
            var number=0;var count=group.Count();
            foreach(var card in group) card.AccountLabel=count>1?$"Akun {++number}":string.Empty;
        }
        return resolved;
    }

    private static FixEntry CopyWithSharingFlags(FixEntry entry, bool hasDenuvo, bool requiresThirdParty) => new()
    {
        AppId = entry.AppId, Title = entry.Title, Publisher = entry.Publisher, Category = entry.Category,
        PosterUrl = entry.PosterUrl, Username = entry.Username, Password = entry.Password,
        IsPremium = entry.IsPremium, HasDenuvo = hasDenuvo, ProtectionOverride = entry.ProtectionOverride,
        RequiresThirdParty = requiresThirdParty,
        UsesSteamSharingWebsite = entry.UsesSteamSharingWebsite,
        AktivasiOffline = entry.AktivasiOffline, DapatkanKode = entry.DapatkanKode,
        TargetAppId = entry.TargetAppId,
        ExeHint = entry.ExeHint, LaunchOption = entry.LaunchOption, UseShortcut = entry.UseShortcut, Files = entry.Files
    };

    public async Task RefreshAsync(CancellationToken ct = default)
    {
        _cached = null;
        _newCached = null;
        _steamCached = null;
        await Task.WhenAll(EnsureLoadedAsync(ct), EnsureNewLoadedAsync(ct), EnsureSteamLoadedAsync(ct));
    }

    public void UpdateCacheItem(FixEntry updatedEntry)
    {
        // Update in _cached
        if (_cached is not null)
        {
            var list = _cached.ToList();
            var idx = list.FindIndex(f => f.AppId == updatedEntry.AppId && (updatedEntry.AppId != 0 || f.Title == updatedEntry.Title));
            if (idx >= 0)
            {
                list[idx] = updatedEntry;
                _cached = list;
            }
        }
        
        // Update in _steamCached
        if (_steamCached is not null)
        {
            var list = _steamCached.ToList();
            var idx = list.FindIndex(f => f.AppId == updatedEntry.AppId && f.Category == updatedEntry.Category &&
                f.Username == updatedEntry.Username && f.Title == updatedEntry.Title);
            if (idx >= 0)
            {
                list[idx] = updatedEntry;
                _steamCached = list;
            }
        }
    }

    // ─── fix_games.json ────────────────────────────────────────────

    private async Task EnsureLoadedAsync(CancellationToken ct)
    {
        if (_cached is not null) return;
        await _lock.WaitAsync(ct);
        try
        {
            if (_cached is not null) return;
            await LoadFixGamesAsync(ct);
        }
        finally { _lock.Release(); }
    }

    private async Task LoadFixGamesAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _cached = TryParseFile(_cacheFile, json => ParseFixGamesJson(json, PreviewCategories));
        _log.Log("FixData", $"Loaded {_cached.Count} fixes from local snapshot");
    }

    // ─── new_fix_games.json ────────────────────────────────────────

    private async Task EnsureNewLoadedAsync(CancellationToken ct)
    {
        if (_newCached is not null) return;
        await _lock.WaitAsync(ct);
        try
        {
            if (_newCached is not null) return;
            await LoadNewAsync(ct);
        }
        finally { _lock.Release(); }
    }

    private async Task LoadNewAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _newCached = TryParseFile(_newCacheFile, json => ParseFixGamesJson(json, PreviewCategories));
        _log.Log("FixData", $"Loaded {_newCached.Count} new fixes from local snapshot");
    }

    // ─── steam_games.json ────────────────────────────────────────

    private async Task EnsureSteamLoadedAsync(CancellationToken ct)
    {
        if (_steamCached is not null) return;
        await _lock.WaitAsync(ct);
        try
        {
            if (_steamCached is not null) return;
            await LoadSteamGamesAsync(ct);
        }
        finally { _lock.Release(); }
    }

    private async Task LoadSteamGamesAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _steamCached = TryParseFile(_steamGamesFile, ParseSteamGamesJson);
        _log.Log("FixData", $"Loaded {_steamCached.Count} steam games from local snapshot");
    }

    private static IReadOnlyList<FixEntry> TryParseFile(
        string path,
        Func<string, IReadOnlyList<FixEntry>> parser)
    {
        try { return File.Exists(path) ? parser(File.ReadAllText(path)) : Array.Empty<FixEntry>(); }
        catch { return Array.Empty<FixEntry>(); }
    }

    // ─── Parsers ────────────────────────────────────────────────────

    internal static IReadOnlyList<FixEntry> ParseFixGamesJson(string json) => ParseFixGamesJson(json, null);

    internal static IReadOnlyList<FixEntry> ParseFixGamesJson(string json, IReadOnlyDictionary<int, GameCategory>? categoryOverrides)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("games", out var games)) return Array.Empty<FixEntry>();

            var list = new List<FixEntry>();
            foreach (var g in games.EnumerateArray())
            {
                try
                {
                    var appId    = 0;
                    if (g.TryGetProperty("appid", out var aid))
                    {
                        if (aid.ValueKind == JsonValueKind.Number)
                            appId = aid.GetInt32();
                        else if (aid.ValueKind == JsonValueKind.String)
                            int.TryParse(aid.GetString(), out appId);
                    }
                    if (appId <= 0) continue;
                    int? targetAppId = null;
                    if (g.TryGetProperty("target_appid", out var target) && target.ValueKind != JsonValueKind.Null)
                    {
                        var parsed = target.ValueKind == JsonValueKind.Number && target.TryGetInt32(out var number)
                            ? number
                            : target.ValueKind == JsonValueKind.String && int.TryParse(target.GetString(), out var textId)
                                ? textId : 0;
                        if (parsed <= 0) continue; // Never redirect malformed mappings to the catalogue game.
                        targetAppId = parsed;
                    }
                    var title    = g.TryGetProperty("title",      out var t)   ? t.GetString()   ?? "" : "";
                    var pub      = g.TryGetProperty("publisher",  out var p)   ? p.GetString()   ?? "" : "";
                    var catStr   = g.TryGetProperty("category",   out var c)   ? c.GetString()   ?? "" : "";
                    var poster   = g.TryGetProperty("poster",     out var po)  ? po.GetString()  : null;
                    var username = g.TryGetProperty("username",   out var un)  ? un.GetString()  : null;
                    var password = g.TryGetProperty("password",   out var pw)  ? pw.GetString()  : null;
                    var premium  = g.TryGetProperty("premium",    out var pr)  && pr.GetBoolean();
                    var offline  = g.TryGetProperty("aktivasi_offline", out var aof) && aof.GetBoolean();
                    var exeHint  = g.TryGetProperty("exe_hint",   out var ex)  ? ex.GetString()  : null;
                    var launchOption = g.TryGetProperty("launch_option", out var lo) ? lo.GetString()
                        : g.TryGetProperty("launch_options", out var los) ? los.GetString()
                        : g.TryGetProperty("launch", out var lz) ? lz.GetString()
                        : null;
                    var shortcut = g.TryGetProperty("use_shortcut", out var sc) && sc.GetBoolean();

                    var files = new List<FixFile>();
                    if (g.TryGetProperty("files", out var fa))
                    {
                        foreach (var f in fa.EnumerateArray())
                        {
                            files.Add(new FixFile
                            {
                                Part      = f.TryGetProperty("part",       out var pt) ? pt.GetInt32()  : 1,
                                Filename  = f.TryGetProperty("filename",   out var fn) ? fn.GetString() ?? "" : "",
                                GDriveId  = f.TryGetProperty("gdrive_id",  out var gi) ? gi.GetString() ?? "" : "",
                                GDriveUrl = f.TryGetProperty("gdrive_url", out var gu) ? gu.GetString() ?? "" : "",
                            });
                        }
                    }

                    var protection = ReadProtection(g);
                    var category = catStr.ToLowerInvariant() switch
                    {
                        "ubisoft"       => GameCategory.Ubisoft,
                        "ea"            => GameCategory.EA,
                        "rockstar"      => GameCategory.Rockstar,
                        "playstation"   => GameCategory.PlayStation,
                        "activision"    => GameCategory.Activision,
                        "denuvo"        => GameCategory.Denuvo,
                        "steam-account" => GameCategory.SteamAccount,
                        "steam-sharing" => GameCategory.SteamSharing,
                        _               => GameCategory.Other
                    };
                    if (category is not (GameCategory.SteamAccount or GameCategory.SteamSharing) &&
                        categoryOverrides is not null && categoryOverrides.TryGetValue(appId, out var localCategory) && localCategory == GameCategory.Denuvo)
                        category = localCategory;

                    list.Add(new FixEntry
                    {
                        AppId = appId, Title = title, Publisher = pub, Category = category,
                        HasDenuvo = protection == true, ProtectionOverride = protection,
                        PosterUrl = poster, Username = username, Password = password, IsPremium = premium,
                        TargetAppId = targetAppId,
                        AktivasiOffline = offline, ExeHint = exeHint, LaunchOption = launchOption, UseShortcut = shortcut, Files = files
                    });
                }
                catch { /* skip malformed entries */ }
            }
            return list;
        }
        catch { return Array.Empty<FixEntry>(); }
    }

    /// <summary>Parses steam_games.json — flat array format (no "games" wrapper)</summary>
    private static IReadOnlyList<FixEntry> ParseSteamGamesJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // Format bisa array langsung atau object dengan wrapper
            JsonElement gamesArray;
            if (root.ValueKind == JsonValueKind.Array)
                gamesArray = root;
            else if (root.TryGetProperty("games", out var g))
                gamesArray = g;
            else
                return Array.Empty<FixEntry>();

            var list = new List<FixEntry>();
            foreach (var g in gamesArray.EnumerateArray())
            {
                try
                {
                    // Wajib: appid, title, poster, username, password
                    if (!g.TryGetProperty("appid",    out var aidProp))  continue;
                    if (!g.TryGetProperty("title",    out var titleProp)) continue;
                    if (!g.TryGetProperty("poster",   out var postProp))  continue;
                    if (!g.TryGetProperty("username", out var unProp))    continue;
                    if (!g.TryGetProperty("password", out var pwProp))    continue;

                    var appId    = aidProp.ValueKind == JsonValueKind.Number ? aidProp.GetInt32()
                                  : int.TryParse(aidProp.GetString(), out var p) ? p : 0;
                    var title    = titleProp.GetString() ?? "";
                    var poster   = postProp.GetString();
                    var username = unProp.GetString();
                    var password = pwProp.GetString();
                    var pub      = g.TryGetProperty("publisher", out var pubProp) ? pubProp.GetString() ?? "" : "";
                    var premium  = g.TryGetProperty("premium",   out var prProp)  && prProp.GetBoolean();
                    var offline  = g.TryGetProperty("aktivasi_offline", out var aof) && aof.GetBoolean();
                    var dk       = g.TryGetProperty("dapatkan_kode", out var dkProp) && dkProp.GetBoolean();

                    var catStr   = g.TryGetProperty("category", out var catProp) ? catProp.GetString() ?? "" : "";
                    var protection = ReadProtection(g);
                    var category = catStr.ToLowerInvariant() switch
                    {
                        "steam-sharing" => GameCategory.SteamSharing,
                        _               => GameCategory.SteamAccount
                    };

                    list.Add(new FixEntry
                    {
                        AppId = appId, Title = title, Publisher = pub, Category = category,
                        PosterUrl = poster, Username = username, Password = password, IsPremium = premium,
                        AktivasiOffline = offline, DapatkanKode = dk, Files = Array.Empty<FixFile>(),
                        HasDenuvo = protection == true, ProtectionOverride = protection
                    });
                }
                catch { /* skip malformed entries */ }
            }

            // Sort alphabetical seperti GameHub
            return list
                .OrderBy(e => System.Text.RegularExpressions.Regex.Replace(e.Title, @"[®™:]", "").Trim(),
                         StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch { return Array.Empty<FixEntry>(); }
    }
    private static bool? ReadProtection(JsonElement game) =>
        game.TryGetProperty("protection", out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean() : null;
}
