using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using System.Text.Json;

namespace NexaPlay.Infrastructure.Services;

/// <summary>Explicit local trial cards, independent of the public account feeds.</summary>
internal static class SteamSharingLocalManifest
{
    internal const string EnvironmentVariable = "NEXAPLAY_SHARING_LOCAL_CONFIG";

    internal static string? EnvironmentPath()
    {
#if DEBUG
        return Environment.GetEnvironmentVariable(EnvironmentVariable);
#else
        return null;
#endif
    }

    internal sealed record Card(int AppId, string? Label, SteamSharingAppAccess Access);

    internal static IReadOnlyList<Card> Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || root.GetProperty("version").GetInt32() != 1 ||
            !SteamSharingWebsiteRules.IsLocalAppOrigin(root.GetProperty("origin").GetString()))
            throw new JsonException("Invalid local sharing manifest.");
        var origin = new Uri(root.GetProperty("origin").GetString()!).GetLeftPart(UriPartial.Authority);
        var result = new List<Card>();
        var seen = new HashSet<(int, string)>();
        foreach (var item in root.GetProperty("entries").EnumerateArray())
        {
            var appId = item.GetProperty("appid").GetInt32();
            if (appId <= 0 || !Guid.TryParseExact(item.GetProperty("access_id").GetString(), "D", out var access))
                throw new JsonException("Invalid local access reference.");
            var id = access.ToString("D");
            var label = item.TryGetProperty("label", out var name) ? name.GetString()?.Trim() : null;
            if (label?.Length > 100 || result.Count >= 200) throw new JsonException("Local manifest is too large.");
            if (seen.Add((appId, id))) result.Add(new(appId, label, new(origin, id)));
        }
        return result;
    }
}
