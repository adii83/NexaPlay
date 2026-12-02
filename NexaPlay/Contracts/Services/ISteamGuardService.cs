namespace NexaPlay.Contracts.Services;

public interface ISteamGuardService
{
    Task<string> FetchLatestSteamGuardCodeAsync(string username, CancellationToken cancellationToken = default);
}
