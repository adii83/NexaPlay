using NexaPlay.Core.Models;

namespace NexaPlay.Contracts.Services;

public interface ISteamSharingWebsiteSource
{
    bool UsesAppPages => false;
    Task<IReadOnlyList<FixEntry>> GetGamesAsync(CancellationToken ct = default);
    Task<int> ResolvePlayGuideAppIdAsync(int appId, CancellationToken ct = default);
}
