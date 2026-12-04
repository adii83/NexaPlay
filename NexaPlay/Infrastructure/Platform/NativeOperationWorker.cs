using NexaPlay.Contracts.Services;
using NexaPlay.Core.Constants;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Services;
using System.Text.Json;

namespace NexaPlay.Infrastructure.Platform;

internal sealed class NativeBypassJob
{
    public FixEntry Entry { get; set; } = new();
    public string GamePath { get; set; } = "";
    public uint ActiveUser { get; set; }
}

/// <summary>Fixed operations only. The interactive parent, never the administrator child, launches Steam.</summary>
internal static class NativeOperationWorker
{
    internal static async Task<BypassRunResult> RunBypassAsync(FixEntry entry, Func<CancellationToken, Task<string?>> prepareGamePath, string? steam,
        IProgress<BypassProgressState> progress, CancellationToken ct)
    {
        try
        {
            var copy = new FixEntry { AppId = entry.AppId, TargetAppId = entry.TargetAppId, Title = entry.Title,
                Category = entry.Category, Password = entry.Password, UseShortcut = entry.UseShortcut, ExeHint = entry.ExeHint, Files = entry.Files };
            return await NativeOperationProcess.RunAsync<BypassRunResult>("bypass", new { }, steam ?? "", AppConstants.AppDataPath, progress, ct,
                preparePayload: async token =>
                {
                    var path = await prepareGamePath(token);
                    if (string.IsNullOrWhiteSpace(path)) throw new OperationCanceledException("Proses dibatalkan.", token);
                    return new NativeBypassJob { Entry = copy, GamePath = path, ActiveUser = BypassSteamService.ActiveUser() };
                });
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        { return new(BypassRunOutcome.Cancelled, "Izin dibatalkan.", false); }
        catch (OperationCanceledException) { return new(BypassRunOutcome.Cancelled, "Proses dibatalkan.", false); }
        catch (Exception ex) { return new(BypassRunOutcome.Failed, OperationAccessRules.Message(ex), false); }
    }

    internal static async Task<JsonElement> DispatchAsync(NativeOperationRequest request, NativeOperationContext context, CancellationToken ct)
    {
        var steam = PluginPaths.Safe(request.Steam).TrimEnd(Path.DirectorySeparatorChar);
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
        if (!File.Exists(Path.Combine(steam, "steam.exe")) || steam == Path.GetPathRoot(steam)?.TrimEnd('\\') || steam.StartsWith(windows, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Steam tidak ditemukan.");
        if (request.Kind == "bypass")
        {
            var job = request.Payload.Deserialize<NativeBypassJob>(PluginPaths.Json) ?? throw new IOException("Data bypass tidak valid.");
            var game = PluginPaths.Safe(job.GamePath).TrimEnd('\\');
            if (!Directory.Exists(game) || game == Path.GetPathRoot(game)?.TrimEnd('\\') || game.Equals(steam, StringComparison.OrdinalIgnoreCase) || game.StartsWith(windows, StringComparison.OrdinalIgnoreCase))
                throw new IOException("Folder instalasi game tidak valid.");
            var scoped = new ScopedSteam(steam);
            var processes = new AddGameSteamService();
            var sync = new BypassSteamService(scoped, processes, () => job.ActiveUser,
                _ => context.StartSteamAsync(false, ct).GetAwaiter().GetResult(), TimeSpan.FromSeconds(10));
            var log = new WorkerLog();
            var defender = new WindowsDefenderService(log);
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
            var service = new BypassExecutionService(log, scoped, sync, http,
                Path.Combine(Path.GetTempPath(), "NexaPlayBypass"), () => true, async path =>
                {
                    foreach (var location in new[] { path, steam }.Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        var result = await defender.EnsurePathExcludedAsync(location);
                        if (result.NeedsAdmin) throw new UnauthorizedAccessException("Pengecualian Defender ditolak oleh Windows.");
                        if (!result.Success && !result.DefenderMissing) throw new IOException("Pengecualian Defender belum dapat diterapkan. Periksa Windows Security.");
                        if (result.DefenderMissing) break;
                    }
                }, isolated: false, operationDirectory: request.OperationDirectory);
            var result = await service.RunAsync(job.Entry, game, new DirectProgress(context.Report), ct);
            return JsonSerializer.SerializeToElement(result, PluginPaths.Json);
        }
        if (request.Kind == "restart")
        {
            using var operation = await GameOperationLease.EnterAsync(request.OperationDirectory, ct);
            await new AddGameSteamService().StopAsync(steam, ct);
            await context.StartSteamAsync(request.Payload.GetProperty("clearCache").GetBoolean(), ct);
            return JsonSerializer.SerializeToElement(true);
        }
        if (request.Kind == "files")
        {
            var job = request.Payload.Deserialize<NativeFileJob>(PluginPaths.Json) ?? throw new IOException("Data file tidak valid.");
            var result = await NativeFileOperations.ExecuteAsync(job, steam, request.OperationDirectory,
                (clear, token) => context.StartSteamAsync(clear, token), ct);
            return JsonSerializer.SerializeToElement(result);
        }
        if (request.Kind == "plugin")
        {
            var job = request.Payload.Deserialize<PluginJob>(PluginPaths.Json) ?? throw new IOException("Data plugin tidak valid.");
            if (!job.Steam.Equals(steam, StringComparison.OrdinalIgnoreCase) || job.OperationDirectory != request.OperationDirectory) throw new IOException("Data plugin tidak cocok.");
            if (Path.GetFileName(PluginPaths.Safe(job.Root).TrimEnd('\\')) != "NexaPlayPlugin" ||
                Path.GetFileName(PluginPaths.Safe(job.Config)) != "config.json" || Path.GetFileName(Path.GetDirectoryName(job.Config)) != "CloudRedirect")
                throw new IOException("Lokasi plugin tidak valid.");
            await PluginMaintenanceProcess.VerifyPublishedManifestAsync(job, ct);
            var result = await PluginMaintenanceProcess.ExecuteAsync(job, (clear, token) => context.StartSteamAsync(clear, token), ct);
            return JsonSerializer.SerializeToElement(result, PluginPaths.Json);
        }
        throw new IOException("Operasi tidak dikenali.");
    }
    private sealed class DirectProgress(Action<BypassProgressState> report) : IProgress<BypassProgressState>
    { public void Report(BypassProgressState value) => report(value); }
    private sealed class WorkerLog : IAppLogService
    {
        public event EventHandler<string>? LogAppended { add { } remove { } }
        public void Log(string message) { }
        public void Log(string category, string message) { }
        public IReadOnlyList<string> GetRecentLogs(int count = 200) => [];
        public Task<string> GetFullLogAsync() => Task.FromResult("");
        public void Clear() { }
    }
    private sealed class ScopedSteam(string root) : ISteamService
    {
        public string GetSteamBasePath() => root;
        public IReadOnlyList<string> GetLibraryPaths() => [];
        public IReadOnlyList<InstalledGame> ScanInstalledGames() => [];
        public string? ResolveGameInstallPath(int appId) => null;
        public string? GetGameName(int appId) => null;
        public Task<SteamFinalizeResult> FinalizeBypassAsync(int appId, string? launchOptions) => throw new NotSupportedException();
        public Task RestoreManagedManifestReadOnlyAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task RestartAsync() => throw new NotSupportedException();
    }
}
