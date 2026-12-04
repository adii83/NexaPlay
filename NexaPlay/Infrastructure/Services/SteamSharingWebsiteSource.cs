using NexaPlay.Contracts.Services;
using NexaPlay.Core.Constants;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Collections.Concurrent;

namespace NexaPlay.Infrastructure.Services;

/// <summary>Reads cached website availability and per-game play guides.</summary>
public sealed class SteamSharingWebsiteSource : ISteamSharingWebsiteSource
{
    private static readonly HttpClient GuideClient = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(8),
        MaxResponseContentBufferSize = 96 * 1024
    };
    private readonly IAppLogService _log;
    private readonly ICatalogRepository _catalog;
    private readonly string _sourcePath;
    private readonly string _seedPath;
    private readonly string? _localConfigPath;
    private string? _localJson;
    private IReadOnlyList<SteamSharingLocalManifest.Card> _localCards = [];
    private readonly bool _useVpsAppPages;
    private readonly ConcurrentDictionary<int, SteamSharingAppAccess> _vpsAccesses = new();
    private readonly ConcurrentDictionary<string, SteamSharingAppAccess> _cardAccesses = new();
    private readonly Func<CancellationToken,Task<string>>? _cardLoader;
    private readonly string _cardCachePath;
    private IReadOnlyList<CardReference>? _cardIndex;
    private DateTimeOffset _cardIndexRead;
    private readonly SemaphoreSlim _cardLock = new(1,1);
    public bool UsesAppPages => _useVpsAppPages;

    public SteamSharingWebsiteSource(IAppLogService log, ICatalogRepository catalog)
        : this(log, catalog,
            Path.Combine(AppConstants.AppDataPath, "runtime_catalog_sources", SteamSharingWebsiteSettings.AppIdsFileName),
            Path.Combine(AppContext.BaseDirectory, "data", SteamSharingWebsiteSettings.SeedFileName),
            SteamSharingLocalManifest.EnvironmentPath(), UseVpsAppPages(), FetchCardsAsync) { }

    private static bool UseVpsAppPages()
    {
#if DEBUG
        return Environment.GetEnvironmentVariable("NEXAPLAY_SHARING_VPS_V1") != "0";
#else
        return true;
#endif
    }

    public SteamSharingWebsiteSource(IAppLogService log, ICatalogRepository catalog, string sourcePath, string seedPath, string? localConfigPath = null, bool useVpsAppPages = false, Func<CancellationToken,Task<string>>? cardLoader = null)
    {
        _log = log;
        _catalog = catalog;
        _sourcePath = sourcePath;
        _seedPath = seedPath;
        _localConfigPath = localConfigPath;
        _useVpsAppPages = useVpsAppPages;
        _cardLoader = cardLoader;
        _cardCachePath=Path.Combine(Path.GetDirectoryName(sourcePath)!,"sharing_account_cards.json");
    }

    public async Task<int> ResolvePlayGuideAppIdAsync(int appId, CancellationToken ct = default)
    {
        if (appId <= 0 || appId == SteamSharingWebsiteSettings.DefaultDenuvoGuideAppId)
            return SteamSharingWebsiteSettings.DefaultDenuvoGuideAppId;

        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"{SteamSharingWebsiteSettings.Origin}/api/steam-sharing/{appId}/instructions");
        var credentials = $"{SteamSharingWebsiteSettings.AccessUserName}:{SteamSharingWebsiteSettings.AccessPassword}";
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.UTF8.GetBytes(credentials)));
        try
        {
            using var response = await GuideClient.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
            {
                using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                if (HasPlayGuide(document.RootElement)) return appId;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            _log.Log("SteamWebsite", $"Play guide unavailable for App ID {appId} ({ex.GetType().Name}).");
        }
        return SteamSharingWebsiteSettings.DefaultDenuvoGuideAppId;
    }

    internal static bool HasPlayGuide(JsonElement response) => response.ValueKind == JsonValueKind.Object &&
        response.TryGetProperty("html", out var html) && html.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(html.GetString());

    internal sealed record CardReference(int AppId,string AccessId,string? AccountId,string? Category=null);
    internal static IReadOnlyList<CardReference> ParseCards(string json)
    {
        using var doc=JsonDocument.Parse(json);
        if(doc.RootElement.GetProperty("api_version").GetInt32()!=1)throw new JsonException("Unsupported card index.");
        var cards=new List<CardReference>();var seen=new HashSet<(int,string,string?)>();
        foreach(var row in doc.RootElement.GetProperty("cards").EnumerateArray())
        {
            var appId=row.GetProperty("appid").GetInt32();
            var access=row.GetProperty("access_id").GetString();
            var account=row.GetProperty("account_id").GetString();
            if(appId<=0||!Guid.TryParseExact(access,"D",out _)||account is not null&&!Guid.TryParseExact(account,"D",out _)||cards.Count>=20000)
                throw new JsonException("Invalid account card reference.");
            var category=row.TryGetProperty("category",out var kind)?kind.GetString():null;
            if(category is not (null or "denuvo" or "third-party" or "regular"))throw new JsonException("Invalid manual category.");
            if(seen.Add((appId,access!,account)))cards.Add(new(appId,access!,account,category));
        }
        return cards;
    }

    private static async Task<string> FetchCardsAsync(CancellationToken ct)
    {
        using var request=new HttpRequestMessage(HttpMethod.Get,SteamSharingWebsiteSettings.Origin+"/api/app/v1/steam-sharing");
        request.Headers.Authorization=new AuthenticationHeaderValue("Basic",Convert.ToBase64String(Encoding.UTF8.GetBytes(
            $"{SteamSharingWebsiteSettings.AccessUserName}:{SteamSharingWebsiteSettings.AccessPassword}")));
        using var response=await CardClient.SendAsync(request,ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(ct);
    }
    private static readonly HttpClient CardClient=new(new HttpClientHandler{AllowAutoRedirect=false})
        {Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=4*1024*1024};

    private async Task<IReadOnlyList<CardReference>?> GetCardsAsync(CancellationToken ct)
    {
        if(!_useVpsAppPages||_cardLoader is null)return null;
        await _cardLock.WaitAsync(ct);
        try
        {
            if(_cardIndex is null&&File.Exists(_cardCachePath))
            {
                try{_cardIndex=ParseCards(await File.ReadAllTextAsync(_cardCachePath,ct));}
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException) { }
            }
            if(_cardIndex is not null&&DateTimeOffset.UtcNow-_cardIndexRead<TimeSpan.FromMinutes(2))return _cardIndex;
            try
            {
                var json=await _cardLoader(ct);
                _cardIndex=ParseCards(json);_cardIndexRead=DateTimeOffset.UtcNow;
                try{await File.WriteAllTextAsync(_cardCachePath,json,ct);}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){ }
            }
            catch(Exception ex) when(ex is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException || ex is OperationCanceledException&&!ct.IsCancellationRequested)
            { _log.Log("SteamWebsite",$"Account card index unavailable ({ex.GetType().Name}); retaining previous references."); }
            return _cardIndex;
        }
        finally{_cardLock.Release();}
    }

    public async Task<IReadOnlyList<FixEntry>> GetGamesAsync(CancellationToken ct = default)
    {
        var legacy = await GetLegacyGamesAsync(ct);
        if (string.IsNullOrWhiteSpace(_localConfigPath)) return legacy;
        try
        {
            if (!Path.IsPathFullyQualified(_localConfigPath) || new FileInfo(_localConfigPath).Length > 64 * 1024)
                throw new JsonException("Invalid local manifest file.");
            var json = await File.ReadAllTextAsync(_localConfigPath, ct);
            if (_localJson != json)
            {
                _localCards = SteamSharingLocalManifest.Parse(json);
                _localJson = json;
            }
            var metadata = await _catalog.GetListingIndexByAppIdsAsync(_localCards.Select(c => c.AppId).Distinct().ToArray(), ct);
            return legacy.Concat(_localCards.Select(card =>
            {
                metadata.TryGetValue(card.AppId, out var game);
                var title = game?.Title ?? $"App {card.AppId}";
                return new FixEntry
                {
                    AppId = card.AppId, Title = string.IsNullOrEmpty(card.Label) ? title : $"{title} · {card.Label}",
                    Category = GameCategory.SteamAccount, UsesSteamSharingWebsite = true, SharingAppAccess = card.Access,
                    IsPremium = game?.IsPremium ?? true, HasDenuvo = game?.HasDenuvo ?? false,
                    RequiresThirdParty = game?.RequiresThirdParty ?? false
                };
            })).ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            _log.Log("SteamWebsite", $"Local application manifest unavailable ({ex.GetType().Name}).");
            return legacy; // Never silently route a failed trial reference to a default web account.
        }
    }

    private async Task<IReadOnlyList<FixEntry>> GetLegacyGamesAsync(CancellationToken ct)
    {
        try
        {
            if (!File.Exists(_sourcePath) && File.Exists(_seedPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_sourcePath)!);
                try { File.Copy(_seedPath, _sourcePath, overwrite: false); }
                catch (IOException) when (File.Exists(_sourcePath)) { }
            }
            IReadOnlyList<int> ids = File.Exists(_sourcePath)
                ? SteamSharingWebsiteRules.ParseAppIds(await File.ReadAllTextAsync(_sourcePath, ct))
                : Array.Empty<int>();
            var accountCards=await GetCardsAsync(ct);
            // A valid VPS index is authoritative, including an intentionally empty catalog.
            // Keep the older feed only when neither a live nor a cached index is available.
            if (accountCards is not null) ids = accountCards.Select(c => c.AppId).Distinct().ToArray();
            if (ids.Count == 0) return Array.Empty<FixEntry>();
            IReadOnlyDictionary<int, CatalogListingIndexEntry> metadata = new Dictionary<int, CatalogListingIndexEntry>();
            try { metadata = await _catalog.GetListingIndexByAppIdsAsync(ids, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _log.Log("SteamWebsite", $"Local listing metadata unavailable ({ex.GetType().Name}); App IDs retained.");
            }
            return ids.SelectMany(id =>
            {
                metadata.TryGetValue(id, out var game);
                var variants=accountCards?.Where(c=>c.AppId==id).ToArray();
                var references=variants is {Length:>0}?variants.Select(c=>_cardAccesses.GetOrAdd($"{id}:{c.AccessId}:{c.AccountId}",
                    _=>new(SteamSharingWebsiteSettings.Origin,c.AccessId,c.AccountId))).ToArray():
                    new SteamSharingAppAccess?[]{_useVpsAppPages?_vpsAccesses.GetOrAdd(id,_=>new(SteamSharingWebsiteSettings.Origin)):null};
                return references.Select(reference=>
                {
                    var category=variants?.FirstOrDefault(c=>c.AccessId==reference?.AccessId&&c.AccountId==reference?.AccountId)?.Category;
                    return new FixEntry
                    {
                    AppId = id, Title = game?.Title ?? $"App {id}",
                    Category = GameCategory.SteamAccount, UsesSteamSharingWebsite = true,
                    SharingAppAccess = reference,
                    IsPremium = game?.IsPremium ?? true,
                    HasDenuvo = category is null ? game?.HasDenuvo ?? false : category=="denuvo",
                    RequiresThirdParty = category is null ? game?.RequiresThirdParty ?? false : category=="third-party"
                    };
                });
            }).ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _log.Log("SteamWebsite", $"Website App ID source could not be read ({ex.GetType().Name}).");
            return Array.Empty<FixEntry>();
        }
    }
}
