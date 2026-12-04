using NexaPlay.Core.Constants;
using NexaPlay.Infrastructure.Services;

namespace NexaPlay.Infrastructure.Platform;

internal sealed class NativeFileJob
{
    public string Mode { get; set; } = "";
    public string AppId { get; set; } = "";
    public string Source { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public string GamePath { get; set; } = "";
    public string PluginRoot { get; set; } = "";
    public string[] LuaRoots { get; set; } = [];
    public bool RestoreSteam { get; set; }
    public Dictionary<string, string> Files { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

internal static class NativeFileOperations
{
    internal static Task<string> ElevateAsync(NativeFileJob job, string steam, string? operationDirectory, CancellationToken ct) =>
        NativeOperationProcess.RunAsync<string>("files", job, steam, operationDirectory ?? AppConstants.AppDataPath, null, ct);

    internal static async Task<string> ExecuteAsync(NativeFileJob job, string steam, string directory,
        Func<bool, CancellationToken, Task> start, CancellationToken ct)
    {
        if (!PluginLuaOwnership.ValidId(job.AppId)) throw new IOException("AppID tidak valid.");
        using var lease = await GameOperationLease.EnterAsync(directory, ct);
        if (job.Mode == "add" || job.Mode == "remove")
        {
            if (job.LuaRoots.Length is 0 or > 2) throw new IOException("Lokasi Lua tidak valid.");
            foreach (var root in job.LuaRoots)
            {
                var full = PluginPaths.Safe(root);
                if (full.Equals(steam, StringComparison.OrdinalIgnoreCase)) continue;
                var plugin = PluginPaths.Safe(job.PluginRoot);
                if (Path.GetFileName(plugin.TrimEnd('\\')) != "NexaPlayPlugin" || !full.Equals(PluginPaths.LuaRoot(plugin, steam), StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Lokasi Lua tidak valid.");
            }
            if (job.Mode == "add")
            {
                if (PluginPaths.Hash(job.Source) != job.Sha256) throw new IOException("Paket berubah. Coba Add Game kembali.");
                string? target = null;
                await OperationAccessRules.RetryLockedAsync(() => { target = AddGameFileInstaller.Install(job.AppId, job.Source, steam, ct, job.LuaRoots[0]); return Task.CompletedTask; }, ct);
                return target!;
            }
            if (AddGameService.IsAppManifestPresent(steam, job.AppId)) throw new IOException("Game masih terinstall di Steam. Uninstall dahulu.");
            foreach (var root in job.LuaRoots)
            foreach (var folder in AddGameFileInstaller.LuaFolders)
            foreach (var name in new[] { job.AppId + ".lua", job.AppId + ".lua.disabled" })
            { ct.ThrowIfCancellationRequested(); var file = PluginPaths.Under(root, "config/" + folder + "/" + name); if (File.Exists(file)) File.Delete(file); }
            return "removed";
        }
        if (job.Mode is not ("online-install" or "online-remove")) throw new IOException("Operasi file tidak valid.");
        var game = PluginPaths.Safe(job.GamePath).TrimEnd('\\');
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
        if (!Directory.Exists(game) || game == Path.GetPathRoot(game)?.TrimEnd('\\') || game.Equals(steam, StringComparison.OrdinalIgnoreCase) || game.StartsWith(windows, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Folder instalasi game tidak valid.");
        if (job.Mode == "online-install")
        {
            var files = PluginPaths.Files(job.Source).ToArray();
            if (files.Length != job.Files.Count || files.Any(file => !job.Files.TryGetValue(Path.GetRelativePath(job.Source, file).Replace('\\', '/'), out var hash) || PluginPaths.Hash(file) != hash))
                throw new IOException("Paket Online-Fix berubah. Coba lagi.");
        }
        await new AddGameSteamService().StopAsync(steam, ct);
        try
        {
            var id = int.Parse(job.AppId, System.Globalization.CultureInfo.InvariantCulture);
            if (job.Mode == "online-install")
                await OperationAccessRules.RetryLockedAsync(() => { OnlineFixFileTransaction.Install(game, job.Source, id, _ => { }, ct); return Task.CompletedTask; }, ct);
            else if (OnlineFixFileTransaction.HasTransaction(game, id)) OnlineFixFileTransaction.Remove(game, id, ct);
            else
            {
                var log = Path.Combine(game, AppConstants.FixLogPrefix + id + ".log");
                if (File.Exists(log)) OnlineFixFileTransaction.RemoveLegacy(game, log, ct);
            }
        }
        finally
        {
            if (job.RestoreSteam) { using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(120)); await start(false, deadline.Token); }
        }
        return "done";
    }
    internal static async Task ApplyOnlineAsync(NativeFileJob job, string steam, string directory, CancellationToken ct)
    {
        var inspected = false;
        try
        {
            job.RestoreSteam = AddGameSteamService.IsRunning(steam);
            inspected = true;
            await ExecuteAsync(job, steam, directory, (clear, token) => new AddGameSteamService().StartAsync(steam, token), ct);
        }
        catch (Exception ex) when (OperationAccessRules.NeedsElevation(ex) && !ct.IsCancellationRequested)
        { if (!inspected) job.RestoreSteam = true; await ElevateAsync(job, steam, directory, ct); }
    }
}
