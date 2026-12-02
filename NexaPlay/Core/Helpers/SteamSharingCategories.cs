using NexaPlay.Core.Enums;
using NexaPlay.Core.Models;

namespace NexaPlay.Core.Helpers;

/// <summary>Groups Steam entries by account requirements and Denuvo status.</summary>
public static class SteamSharingCategories
{
    // Keep the sidebar's existing route as the default Denuvo tab (formerly Bypass).
    public const string BypassId = "steam-sharing";
    public const string ThirdPartyId = "steam-sharing-third-party";
    public const string AccountId = "steam-sharing-akun";

    public static bool IsSteamCategory(string? categoryId) =>
        string.Equals(categoryId, BypassId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(categoryId, ThirdPartyId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(categoryId, AccountId, StringComparison.OrdinalIgnoreCase);

    public static bool Matches(FixEntry entry, string categoryId) =>
        entry.IsSteamType && string.Equals(categoryId,
            entry.RequiresThirdParty ? ThirdPartyId : entry.HasDenuvo ? BypassId : AccountId,
            StringComparison.OrdinalIgnoreCase);
}
