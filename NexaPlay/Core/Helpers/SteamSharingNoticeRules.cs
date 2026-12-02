using NexaPlay.Core.Models;

namespace NexaPlay.Core.Helpers;

public static class SteamSharingNoticeRules
{
    public const int CurrentVersion = 1;
    public static readonly TimeSpan ReminderInterval = TimeSpan.FromHours(48);

    public static bool ShouldShow(SteamSharingNoticeState? state, DateTimeOffset now)
    {
        if (state?.Version != CurrentVersion || state.SuppressedAtUtc is not { } acceptedAt)
            return true;
        var elapsed = now - acceptedAt;
        // A rolled-back clock must not silently extend the reminder indefinitely.
        return elapsed < TimeSpan.Zero || elapsed >= ReminderInterval;
    }
}
