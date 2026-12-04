using NexaPlay.Core.Models;

namespace NexaPlay.Core.Helpers;

public static class GameAvailabilityRules
{
    public static GameAvailability Resolve(int appId, IReadOnlyList<FixEntry> fixes, IReadOnlyList<FixEntry> steamGames)
    {
        if (appId <= 0) return new(GameAvailabilityRoute.Unavailable, null);
        var bypass = fixes.FirstOrDefault(entry => !entry.IsSteamType && entry.AppId == appId)
            ?? fixes.FirstOrDefault(entry => !entry.IsSteamType && entry.TargetAppId == appId);
        if (bypass is not null) return new(GameAvailabilityRoute.Bypass, bypass);
        // Preserve source order and the complete selected account/access, including duplicates.
        var sharing = steamGames.FirstOrDefault(entry => entry.IsSteamType && entry.AppId == appId);
        return sharing is null ? new(GameAvailabilityRoute.Unavailable, null)
            : new(GameAvailabilityRoute.SteamSharing, sharing);
    }
}
