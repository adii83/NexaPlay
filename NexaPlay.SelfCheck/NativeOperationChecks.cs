using NexaPlay.Contracts.Services;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Platform;
using NexaPlay.Infrastructure.Services;
using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using System.IO.Compression;

internal static class NativeOperationChecks
{
    private static int _checks;
    private static void Check(bool value, string text) { _checks++; if (!value) throw new Exception("Native operations: " + text); }
    internal static Task<JsonElement> DispatchAsync(NativeOperationRequest request, NativeOperationContext context, CancellationToken ct) => FixtureAsync();
    private static async Task<JsonElement> FixtureAsync() { await Task.Yield(); return JsonSerializer.SerializeToElement(true); }
    internal static async Task<JsonElement> ChildAsync(NativeOperationRequest request, NativeOperationContext context, CancellationToken ct)
    {
        if (request.Kind == "bypass" && (!request.AwaitPayload || !request.Payload.GetProperty("prepared").GetBoolean()))
            throw new InvalidDataException("Bypass dispatched before the selected folder arrived.");
        if (request.Kind == "permission") throw new UnauthorizedAccessException("fixture permission");
        if (request.Kind == "locked") throw new IOException("fixture sharing violation", unchecked((int)0x80070020));
        if (request.Kind == "wait") await Task.Delay(Timeout.Infinite, ct);
        if (request.Kind is "start" or "start-cache") await context.StartSteamAsync(request.Kind == "start-cache", ct);
        context.Report(new() { AppId = 42, Percent = 100, Message = "fixture ready" });
        return JsonSerializer.SerializeToElement(true);
    }
    internal static async Task RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "nexaplay-operation-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var concurrentCancel = Path.Combine(root, "concurrent-cancel");
            Parallel.For(0, 64, _ => NativeOperationProcess.RequestCancellation(concurrentCancel));
            Check(File.Exists(concurrentCancel + ".cancel"), "concurrent cancellation lost its marker");
            File.Delete(concurrentCancel + ".cancel");
            foreach (var code in new[] { 5, 740, 1314 }) Check(OperationAccessRules.NeedsElevation(new Win32Exception(code)), "native access failure not elevated");
            foreach (var code in new[] { 32, 33, 1224 }) Check(OperationAccessRules.IsLocked(new Win32Exception(code)) && !OperationAccessRules.NeedsElevation(new Win32Exception(code)), "lock treated as permission");
            Check(OperationAccessRules.NeedsElevation(new IOException("outer", new UnauthorizedAccessException())), "wrapped permission lost");
            Check(!OperationAccessRules.NeedsElevation(new TimeoutException()) && !OperationAccessRules.NeedsElevation(new InvalidDataException()) && !OperationAccessRules.NeedsElevation(new Win32Exception(1223)), "timeout/package/cancel escalated");
            var attempts = 0;
            await OperationAccessRules.RetryLockedAsync(() => { if (++attempts < 3) throw new IOException("locked", unchecked((int)0x80070020)); return Task.CompletedTask; }, default);
            Check(attempts == 3, "transient lock did not recover");
            using (var cancel = new CancellationTokenSource(100))
                await ExpectAsync<OperationCanceledException>(() => OperationAccessRules.RetryLockedAsync(() => throw new IOException("locked", unchecked((int)0x80070020)), cancel.Token));
            var processes = new SteamProcess { Error = new UnauthorizedAccessException() }; var elevations = 0;
            await SteamRestartCoordinator.RestartAsync(root, processes, Path.Combine(root, "lease"), default, _ => { elevations++; using var free = GameOperationLease.TryEnter(Path.Combine(root, "lease")); Check(free is not null, "parent held lease during elevation"); return Task.CompletedTask; });
            Check(elevations == 1 && processes.Starts == 0, "access failure must elevate once before cache start");
            processes.Error = new IOException("locked", unchecked((int)0x80070020));
            await ExpectAsync<IOException>(() => SteamRestartCoordinator.RestartAsync(root, processes, Path.Combine(root, "lease"), default, _ => { elevations++; return Task.CompletedTask; }));
            Check(elevations == 1, "locked restart elevated");
            processes.Error = null;
            await SteamRestartCoordinator.RestartAsync(root, processes, Path.Combine(root, "lease"), default);
            Check(processes.Starts == 1, "ordinary restart did not clear/start");
            var launches = 0; var steamStarts = 0;
            Process? Launch(ProcessStartInfo requested)
            {
                Check(requested.Verb == "runas" && requested.UseShellExecute && requested.ArgumentList[0] == NativeOperationProcess.Switch, "production helper did not request UAC");
                launches++;
                var child = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
                child.ArgumentList.Add("--operation-child-fixture"); child.ArgumentList.Add(requested.ArgumentList[1]);
                return Process.Start(child);
            }
            var ipc = Path.Combine(root, "NexaPlayOperations");
            Task<bool> Run(string kind, CancellationToken ct = default) => NativeOperationProcess.RunAsync<bool>(kind, new { fixture = true }, root, Path.Combine(root, "lease"), null, ct, ipc, Launch,
                (clear, token) => { Check(clear == (kind == "start-cache"), "Steam parent handshake changed cache-clear intent"); steamStarts++; return Task.CompletedTask; });
            Check(await Run("success"), "headless worker result lost");
            Check(await Run("start") && steamStarts == 1, "unelevated parent Steam handshake failed");
            Check(await Run("start-cache") && steamStarts == 2, "unelevated parent cache-clear handshake failed");
            await ExpectAsync<UnauthorizedAccessException>(() => Run("permission"));
            await ExpectAsync<IOException>(() => Run("locked"));
            using (var cancel = new CancellationTokenSource(500)) await ExpectAsync<OperationCanceledException>(() => Run("wait", cancel.Token).WaitAsync(TimeSpan.FromSeconds(8)));
            Check(launches == 6 && !Directory.EnumerateFiles(Path.Combine(ipc, "jobs")).Any(), "worker files leaked or repeated UAC");
            await ExpectAsync<Win32Exception>(() => NativeOperationProcess.RunAsync<bool>("cancel", new { }, root, root, null, default, ipc,
                _ => throw new Win32Exception(1223)));
            Check(!Directory.EnumerateFiles(Path.Combine(ipc, "jobs")).Any(), "cancelled UAC leaked job");
            var preparations = 0;
            var beforePrepared = launches;
            var beforeStarts = steamStarts;
            async Task<object> Prepare(CancellationToken ct)
            {
                Check(launches == beforePrepared + 1, "folder preparation preceded UAC or requested a second worker");
                Check(Directory.EnumerateFiles(Path.Combine(ipc, "jobs"), "*.ready").Count() == 1, "folder dialog opened before privileged readiness");
                Check(steamStarts == beforeStarts, "Steam changed before folder selection");
                preparations++;
                await Task.Yield();
                return new { prepared = true };
            }
            Check(await NativeOperationProcess.RunAsync<bool>("bypass", new { }, root, root, null, default, ipc, Launch,
                preparePayload: Prepare), "prepared bypass payload did not reach the same child");
            Check(preparations == 1 && launches == beforePrepared + 1, "prepared bypass repeated preparation or UAC");
            Check(!Directory.EnumerateFiles(Path.Combine(ipc, "jobs")).Any(), "prepared bypass files leaked");
            await ExpectAsync<Win32Exception>(() => NativeOperationProcess.RunAsync<bool>("bypass", new { }, root, root, null, default, ipc,
                _ => throw new Win32Exception(1223), preparePayload: Prepare));
            Check(preparations == 1 && !Directory.EnumerateFiles(Path.Combine(ipc, "jobs")).Any(), "denied UAC opened folder selection or leaked files");
            await ExpectAsync<OperationCanceledException>(() => NativeOperationProcess.RunAsync<bool>("bypass", new { }, root, root, null, default, ipc, Launch,
                preparePayload: _ => throw new OperationCanceledException("folder cancelled")));
            Check(!Directory.EnumerateFiles(Path.Combine(ipc, "jobs")).Any() && steamStarts == beforeStarts, "folder cancellation leaked child/files or changed Steam");
            await ExpectAsync<IOException>(() => NativeOperationProcess.RunAsync<bool>("bypass", new { }, root, root, null, default, ipc, Launch,
                preparePayload: _ => throw new IOException("folder preparation failed")));
            Check(!Directory.EnumerateFiles(Path.Combine(ipc, "jobs")).Any(), "failed preparation leaked privileged child/files");
            using (var cancel = new CancellationTokenSource())
            {
                await ExpectAsync<OperationCanceledException>(() => NativeOperationProcess.RunAsync<bool>("bypass", new { }, root, root, null, cancel.Token, ipc, Launch,
                    preparePayload: async token => { cancel.CancelAfter(100); await Task.Delay(Timeout.Infinite, token); return new { prepared = true }; }));
                Check(!Directory.EnumerateFiles(Path.Combine(ipc, "jobs")).Any(), "cancelled folder wait leaked child/files");
            }
            var adminEntryCalls = 0; var downloaded = false;
            using var http = new HttpClient(new Handler(() => downloaded = true));
            var bypass = new BypassExecutionService(new TestLog(), new Steam(root), new BypassSync(), http, Path.Combine(root, "bypass"), () => false, _ => Task.CompletedTask,
                elevate: (_, _, _, _) => { adminEntryCalls++; return Task.FromResult(new BypassRunResult(BypassRunOutcome.Cancelled, "Izin dibatalkan.")); });
            var result = await bypass.RunAsync(new() { AppId = 42 }, root, new Progress<BypassProgressState>());
            Check(adminEntryCalls == 1 && !downloaded && result.Outcome == BypassRunOutcome.Cancelled, "bypass did work before its immediate UAC entry");
            var folderCalls = 0;
            result = await bypass.RunPreparedAsync(new() { AppId = 42 }, _ => { folderCalls++; return Task.FromResult<string?>(root); }, new Progress<BypassProgressState>());
            Check(adminEntryCalls == 2 && folderCalls == 0 && !downloaded && result.Outcome == BypassRunOutcome.Cancelled, "prepared bypass selected folder or downloaded before UAC approval");
            await FilesAsync(root);
            Console.WriteLine($"Native operation checks passed: {_checks}; real child IPC/cancellation/Steam handshake; simulated UAC and process actions.");
        }
        finally
        {
            if (Path.GetDirectoryName(Path.GetFullPath(root)) != Path.GetTempPath().TrimEnd('\\') || !Path.GetFileName(root).StartsWith("nexaplay-operation-check-")) throw new IOException("Unsafe test cleanup");
            Directory.Delete(root, true);
        }
    }
    private static async Task FilesAsync(string root)
    {
        var steam = Path.Combine(root, "Steam"); Directory.CreateDirectory(steam);
        File.WriteAllText(Path.Combine(steam, "steam.exe"), "inert fixture; never launched");
        var zip = Path.Combine(root, "42.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            using (var writer = new StreamWriter(archive.CreateEntry("42.lua").Open())) writer.Write("addappid(42)");
            using (var writer = new StreamWriter(archive.CreateEntry("44_111.manifest").Open())) writer.Write("fixture manifest");
        }
        var job = new NativeFileJob { Mode = "add", AppId = "42", Source = zip, Sha256 = PluginPaths.Hash(zip), LuaRoots = [steam] };
        var starts = 0;
        Task Start(bool clear, CancellationToken ct) { Check(!clear, "unexpected online cache clear"); starts++; return Task.CompletedTask; }
        Task<string> Run() => NativeFileOperations.ExecuteAsync(job, steam, Path.Combine(root, "files-lock"), Start, default);
        await Run();
        Check(starts == 0 && File.ReadAllText(Path.Combine(steam, "config", "lua", "42.lua")) == "addappid(42)" && File.Exists(Path.Combine(steam, "config", "stplug-in", "42.lua")), "privileged add did not mirror Lua or restarted Steam");
        var manifest = Path.Combine(steam, "config", "depotcache", "44_111.manifest");
        job.Mode = "remove"; await Run();
        Check(starts == 0 && !File.Exists(Path.Combine(steam, "config", "lua", "42.lua")) && File.Exists(manifest), "privileged remove deleted depotcache or restarted Steam");
        job.Mode = "add"; job.Sha256 = new string('f', 64); await ExpectAsync<IOException>(Run);
        job.Sha256 = PluginPaths.Hash(zip); job.PluginRoot = Path.Combine(root, "NexaPlayPlugin"); job.LuaRoots = [Path.Combine(root, "unrelated")]; await ExpectAsync<IOException>(Run);
        var pluginRoot = Path.Combine(root, "NexaPlayPlugin"); job.PluginRoot = pluginRoot; job.LuaRoots = [PluginPaths.LuaRoot(pluginRoot, steam)];
        await Run(); Check(!File.Exists(Path.Combine(steam, "config", "lua", "42.lua")) && File.Exists(Path.Combine(job.LuaRoots[0], "config", "lua", "42.lua")), "disabled Lua routing failed in elevated worker");
        var game = Path.Combine(root, "Game"); var source = Path.Combine(root, "staging"); Directory.CreateDirectory(game); Directory.CreateDirectory(source);
        File.WriteAllText(Path.Combine(game, "original.dll"), "original"); File.WriteAllText(Path.Combine(game, "save.dat"), "save");
        File.WriteAllText(Path.Combine(source, "original.dll"), "replacement"); File.WriteAllText(Path.Combine(source, "added.bin"), "added");
        job = new NativeFileJob { Mode = "online-install", AppId = "42", Source = source, GamePath = game, RestoreSteam = true,
            Files = PluginPaths.Files(source).ToDictionary(file => Path.GetFileName(file), PluginPaths.Hash) };
        await Run(); Check(starts == 1 && File.ReadAllText(Path.Combine(game, "original.dll")) == "replacement", "online install did not restore Steam state");
        job.Mode = "online-remove"; await Run();
        Check(starts == 2 && File.ReadAllText(Path.Combine(game, "original.dll")) == "original" && !File.Exists(Path.Combine(game, "added.bin")) && File.ReadAllText(Path.Combine(game, "save.dat")) == "save", "online removal changed saves or failed to restore original/Steam");
    }
    private static async Task ExpectAsync<T>(Func<Task> action) where T : Exception
    { try { await action(); } catch (T) { _checks++; return; } throw new Exception("Expected " + typeof(T).Name); }
    private sealed class SteamProcess : IAddGameSteamService
    {
        internal Exception? Error; internal int Starts;
        public Task StopAsync(string root, CancellationToken ct = default) { if (Error is not null) throw Error; return Task.CompletedTask; }
        public Task ClearDownloadCacheAndRestartAsync(string root, CancellationToken ct = default) { Starts++; return Task.CompletedTask; }
    }
    private sealed class Handler(Action requested) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) { requested(); throw new Exception("unexpected download"); } }
    private sealed class TestLog : IAppLogService
    {
        public event EventHandler<string> LogAppended { add { } remove { } }
        public void Log(string text) { } public void Log(string category, string text) { }
        public IReadOnlyList<string> GetRecentLogs(int count = 200) => [];
        public Task<string> GetFullLogAsync() => Task.FromResult(""); public void Clear() { }
    }
    private sealed class BypassSync : IBypassSteamService
    { public Task SynchronizeAsync(int id, string path, string hint, CancellationToken ct = default) => throw new Exception("unexpected sync"); }
    private sealed class Steam(string root) : ISteamService
    {
        public string GetSteamBasePath() => root; public IReadOnlyList<string> GetLibraryPaths() => [];
        public IReadOnlyList<InstalledGame> ScanInstalledGames() => []; public string? ResolveGameInstallPath(int id) => null; public string? GetGameName(int id) => null;
        public Task<SteamFinalizeResult> FinalizeBypassAsync(int id, string? options) => throw new NotSupportedException();
        public Task RestoreManagedManifestReadOnlyAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RestartAsync() => Task.CompletedTask;
    }
}
