using NexaPlay.Core.Constants;
using System.Text.Json;
using NexaPlay.Core.Models;

namespace NexaPlay.Core.Helpers;

public static class SteamSharingWebsiteRules
{
    public static bool IsLocalAppOrigin(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttp &&
        uri.Host is "127.0.0.1" or "localhost" && uri.UserInfo.Length == 0 &&
        uri.AbsolutePath == "/" && uri.Query.Length == 0 && uri.Fragment.Length == 0;

    public static Uri GetAppUri(int appId, SteamSharingAppAccess access, string panel)
    {
        if (appId <= 0 || !(IsLocalAppOrigin(access.Origin) || IsVpsAppOrigin(access.Origin) || SteamSharingNativeRules.IsOrigin(access.Origin)) ||
            panel is not ("full" or "accounts" or "guide") ||
            (access.AccountId is not null && (!Guid.TryParseExact(access.AccountId,"D",out _) || access.SelectedAccessId is null)) ||
            (access.SelectedAccessId is null ? !IsVpsAppOrigin(access.Origin) : !Guid.TryParseExact(access.SelectedAccessId, "D", out _)))
            throw new ArgumentException("Invalid application reference.");
        return new Uri($"{access.Origin.TrimEnd('/')}/app/v1/steam-sharing/{appId}?panel={panel}" +
            (panel == "guide" || access.SelectedAccessId is null ? "" : $"&access={Uri.EscapeDataString(access.SelectedAccessId)}") +
            (panel == "guide" || access.AccountId is null ? "" : $"&account={access.AccountId}"));
    }

    public static bool IsVpsAppOrigin(string? value) => IsTrustedOrigin(value) &&
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.AbsolutePath == "/" &&
        uri.Query.Length == 0 && uri.Fragment.Length == 0;

    public static bool IsAppUri(string? value, int appId, SteamSharingAppAccess access, string panel, bool allowAccessSelection = false)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var candidate) || candidate.UserInfo.Length != 0 || candidate.Fragment.Length != 0)
            return false;
        var expected = GetAppUri(appId, access, panel);
        if (candidate.AbsoluteUri == expected.AbsoluteUri) return true;
        // The v1 selector replaces only this UUID query value. No other query/schema is accepted.
        var prefix = $"?panel={panel}&access=";
        return allowAccessSelection && access.AccountId is null && panel != "guide" &&
            candidate.GetLeftPart(UriPartial.Path) == expected.GetLeftPart(UriPartial.Path) &&
            ((access.AccessId is null && IsVpsAppOrigin(access.Origin) && candidate.Query == $"?panel={panel}") ||
             candidate.Query.StartsWith(prefix, StringComparison.Ordinal) &&
             Guid.TryParseExact(candidate.Query[prefix.Length..], "D", out _));
    }

    public static bool IsAppMessage(JsonElement message, int appId) => message.ValueKind == JsonValueKind.Object &&
        message.TryGetProperty("protocol", out var protocol) && protocol.ValueKind == JsonValueKind.String && protocol.GetString() == "nexaplay-sharing" &&
        message.TryGetProperty("version", out var version) && version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out var v) && v == 1 &&
        message.TryGetProperty("appid", out var id) && id.ValueKind == JsonValueKind.Number && id.TryGetInt32(out var a) && a == appId;

    public static Uri GetGameUri(int appId) => appId > 0
        ? new Uri($"{SteamSharingWebsiteSettings.Origin}/steam-sharing/{appId}")
        : throw new ArgumentOutOfRangeException(nameof(appId));

    public static bool IsTrustedOrigin(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
        string.Equals(uri.IdnHost, "sharing.nexaplayid.store", StringComparison.OrdinalIgnoreCase);

    public static bool IsGameUri(string? value, int appId) =>
        appId > 0 && IsTrustedOrigin(value) && Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.AbsolutePath.TrimEnd('/') == $"/steam-sharing/{appId}";

    public static IReadOnlyList<int> ParseAppIds(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (document.RootElement.ValueKind != JsonValueKind.Array)
            throw new JsonException("The website source must be an array of App IDs.");
        var ids = new List<int>();
        var seen = new HashSet<int>();
        foreach (var item in document.RootElement.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out var id) && id > 0 && seen.Add(id))
                ids.Add(id);
        }
        return ids;
    }
}
