using NexaPlay.Core.Models;

namespace NexaPlay.Core.Helpers;

public static class BypassAppIdRules
{
    public static bool Matches(FixEntry entry, int appId) => appId > 0 &&
        (entry.AppId == appId || !entry.IsSteamType && entry.TargetAppId == appId);

    // Prefer the selected catalogue entry when another package targets the same game.
    public static FixEntry? Find(IReadOnlyList<FixEntry> entries, int appId)
    {
        if (appId <= 0) return null;
        return entries.FirstOrDefault(entry => entry.AppId == appId)
            ?? entries.FirstOrDefault(entry => Matches(entry, appId));
    }

    public static bool HasAvailableRoute(int appId, IReadOnlyList<FixEntry> fixes,
        IReadOnlyList<FixEntry> steamGames) =>
        GameAvailabilityRules.Resolve(appId, fixes, steamGames).Route != GameAvailabilityRoute.Unavailable;
}
