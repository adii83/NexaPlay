namespace NexaPlay.Infrastructure.Platform;

// Only the console/window-detachment shell is replaced in this non-GUI harness.
// NativeOperationProcess request validation, dispatch, error mapping, result transport,
// cancellation, and cleanup remain compile-linked source. No UAC or Steam launch occurs.
internal static class PluginMaintenanceProcess
{
    internal static int RunDetached(Func<int> action) => action();
}

// Fail closed if a test forgets the injected parent Steam callback.
internal sealed class AddGameSteamService
{
    internal Task StartAsync(string path, CancellationToken ct) => throw new InvalidOperationException("Real Steam is forbidden in P00 fixtures.");
    internal Task ClearDownloadCacheAndRestartAsync(string path, CancellationToken ct) => throw new InvalidOperationException("Real Steam is forbidden in P00 fixtures.");
}
