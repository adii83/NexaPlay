using NexaPlay.Core.Models;

namespace NexaPlay.Contracts.Services;

public interface IStandardLicenseLauncher
{
    bool IsEnabled { get; }
    Task<LicenseInfo?> PrepareAsync(CancellationToken ct = default);
}
