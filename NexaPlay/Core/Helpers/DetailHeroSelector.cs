using NexaPlay.Core.Models;
using System.Text.Json;

namespace NexaPlay.Core.Helpers;

public static class DetailHeroSelector
{
    public static string Select(
        NexaPlayCatalogOverride? catalogOverride,
        GameDetailEntry? detail,
        GameEntry? game) => GetCandidates(catalogOverride, detail, game).FirstOrDefault() ?? string.Empty;

    public static IReadOnlyList<string> GetCandidates(
        NexaPlayCatalogOverride? catalogOverride,
        GameDetailEntry? detail,
        GameEntry? game)
    {
        var candidates = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        using var document = ParseMetadata(detail?.RawMetadataJson);
        var root = document?.RootElement ?? default;

        Add(catalogOverride?.LibraryHero2x);
        AddAssets("library_hero");
        AddAssets("library_hero_2x");
        AddAssets("sgdb_hero");
        Add(game?.LibraryHero2xUrl);
        AddAssets("background_raw");
        Add(game?.BackgroundRawImageUrl);
        Add(detail?.BackgroundImageUrl);
        AddAssets("header");
        Add(game?.HeaderImageUrl);
        return candidates;

        void Add(string? value)
        {
            if (ImageUriResolver.TryCreate(value, out var uri) && seen.Add(uri.AbsoluteUri))
                candidates.Add(uri.AbsoluteUri);
        }

        void AddAssets(string key)
        {
            if (root.ValueKind != JsonValueKind.Object)
                return;

            var node = root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Object &&
                       assets.TryGetProperty(key, out var nested)
                ? nested
                : root.TryGetProperty(key, out var direct) ? direct : default;

            if (node.ValueKind != JsonValueKind.Array)
                return;

            foreach (var item in node.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty("url", out var url) &&
                    url.ValueKind == JsonValueKind.String)
                    Add(url.GetString());
            }
        }
    }

    private static JsonDocument? ParseMetadata(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try { return JsonDocument.Parse(json); }
        catch (JsonException) { return null; }
    }
}
