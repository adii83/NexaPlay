namespace NexaPlay.Contracts.Services;

public interface IAddGameSteamService
{
    Task StopAsync(string steamPath, CancellationToken ct = default);
    Task StartAsync(string steamPath, CancellationToken ct = default) => throw new NotSupportedException();
    Task ClearDownloadCacheAndRestartAsync(string steamPath, CancellationToken ct = default);
}
