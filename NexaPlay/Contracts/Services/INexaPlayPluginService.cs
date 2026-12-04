using NexaPlay.Core.Models;

namespace NexaPlay.Contracts.Services;

public interface INexaPlayPluginService
{
    NexaPlayPluginStatus Status { get; }
    event Action? Changed;
    Task CheckStartupAsync(CancellationToken ct = default);
    Task SetupFirstRunAsync(CancellationToken ct = default);
    Task<NexaPlayPluginStatus> SetOptionsAsync(bool enabled, bool steamGames, bool cloudFix, CancellationToken ct = default);
    Task<NexaPlayPluginStatus> StageOptionsAsync(bool enabled, bool steamGames, bool cloudFix, CancellationToken ct = default);
    Task<NexaPlayPluginStatus> ApplyPendingAndRestartAsync(CancellationToken ct = default);
    Task<NexaPlayPluginStatus> CheckHealthAsync(CancellationToken ct = default);
    string GetLuaRoot(string steamPath);
    IReadOnlyList<string> GetLuaRoots(string steamPath);
    void RegisterLuaGame(string steamPath, string appId);
}
