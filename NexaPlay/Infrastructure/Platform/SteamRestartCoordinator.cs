using NexaPlay.Contracts.Services;
using NexaPlay.Core.Constants;
using NexaPlay.Infrastructure.Services;

namespace NexaPlay.Infrastructure.Platform;

internal static class SteamRestartCoordinator
{
    internal static Task RestartAsync(string steam, IAddGameSteamService processes, string? directory, CancellationToken ct,
        Func<CancellationToken, Task>? elevate = null) => Task.Run(async () =>
    {
        GameOperationLease? lease = null;
        try
        {
            lease = await GameOperationLease.EnterAsync(directory, ct);
            await processes.StopAsync(steam, ct);
            await processes.ClearDownloadCacheAndRestartAsync(steam, ct);
        }
        catch (Exception ex) when (OperationAccessRules.NeedsElevation(ex) && !ct.IsCancellationRequested)
        {
            lease?.Dispose(); lease = null;
            if (elevate is not null) await elevate(ct);
            else await NativeOperationProcess.RunAsync<bool>("restart", new { clearCache = true }, steam, directory ?? AppConstants.AppDataPath, null, ct);
        }
        finally { lease?.Dispose(); }
    });
}
