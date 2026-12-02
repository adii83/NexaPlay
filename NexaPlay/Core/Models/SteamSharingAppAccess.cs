namespace NexaPlay.Core.Models;

/// <summary>Application-page reference. A missing access selects the VPS default on first load.</summary>
public sealed record SteamSharingAppAccess(string Origin, string? AccessId = null, string? AccountId = null)
{
    // Kept with the selected card across cover hydration and navigation; not persisted to a feed.
    public string? SelectedAccessId { get; set; } = AccessId;
}
