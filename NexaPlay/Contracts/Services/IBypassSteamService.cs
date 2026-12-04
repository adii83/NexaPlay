namespace NexaPlay.Contracts.Services;

public interface IBypassSteamService
{
    Task SynchronizeAsync(int appId, string gamePath, string exeHint, CancellationToken ct = default);
    Task StopAsync(CancellationToken ct = default) => throw new NotSupportedException();
    Task RestartAsync(CancellationToken ct = default) => throw new NotSupportedException();
}
