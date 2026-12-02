namespace NexaPlay.Core.Models;

public sealed record SteamSharingNoticeState(int Version, DateTimeOffset? SuppressedAtUtc);
