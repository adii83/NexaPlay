using NexaPlay.Core.Models;

namespace NexaPlay.Contracts.Services;

public interface IBypassExecutionService
{
    Task<string?> FindGamePathAsync(FixEntry entry, CancellationToken ct = default);
    Task<BypassRunResult> RunPreparedAsync(FixEntry entry, Func<CancellationToken, Task<string?>> prepareGamePath,
        IProgress<BypassProgressState> progress, CancellationToken ct = default);
    Task<BypassRunResult> RunAsync(FixEntry entry, string gamePath, IProgress<BypassProgressState> progress, CancellationToken ct = default);
}
