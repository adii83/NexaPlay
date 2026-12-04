using Microsoft.Win32;
using NexaPlay.Contracts.Services;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Platform;
using NexaPlay.Infrastructure.Services;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;

internal static class AddGameSafetyChecks
{
    private static int _checks;

    internal static async Task RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "nexaplay-add-safety-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            CheckInstallAndRollback(root);
            await CheckStreamingMemoryAsync(root);
            await CheckRemovalAsync(root);
            await CheckPipelineAsync(root);
            await CheckPendingPluginRestartAsync(root);
            await CheckConcurrentOperationsAsync(root);
            await CheckSourcesAsync(root);
            if (OperatingSystem.IsWindows())
            {
                await CheckCacheAsync(root);
                await CheckProcessStopAsync(root);
            }
            Console.WriteLine($"Add Game safety: {_checks} assertions passed (temporary files/processes and isolated registry only).");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static async Task CheckPendingPluginRestartAsync(string root)
    {
        var steam = new Steam(Path.Combine(root, "plugin-restart-steam"));
        var processes = new Operations(); var plugin = new PendingPlugin();
        var service = new AddGameService(new NullLogService(), steam, processes, plugin);
        await service.RestartSteamAsync();
        Check(plugin.Calls == 1 && processes.Events.Count == 0, "Restart applied pending plugin then restarted Steam a second time");
        plugin.Fail = true; plugin.Status = plugin.Status with { Pending = true, RestartRequired = true };
        await ExpectAsync<IOException>(() => service.RestartSteamAsync());
        Check(plugin.Calls == 2 && plugin.Status.RestartRequired && processes.Events.Count == 0, "Failed plugin/cache restart was reported successful or rerouted");
    }

    private sealed class PendingPlugin : INexaPlayPluginService
    {
        public NexaPlayPluginStatus Status { get; set; } = new() { Pending = true, RestartRequired = true };
        public event Action? Changed { add { } remove { } }
        internal int Calls; internal bool Fail;
        public Task<NexaPlayPluginStatus> ApplyPendingAndRestartAsync(CancellationToken ct = default)
        {
            Calls++;
            Status = Status with { Pending = Fail, RestartRequired = Fail, Message = Fail ? "fixture cache failed" : "fixture ready" };
            return Task.FromResult(Status);
        }
        public Task CheckStartupAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task SetupFirstRunAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task<NexaPlayPluginStatus> StageOptionsAsync(bool enabled, bool games, bool cloud, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<NexaPlayPluginStatus> SetOptionsAsync(bool enabled, bool games, bool cloud, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<NexaPlayPluginStatus> CheckHealthAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public string GetLuaRoot(string steam) => steam;
        public IReadOnlyList<string> GetLuaRoots(string steam) => [steam];
        public void RegisterLuaGame(string steam, string appId) { }
    }

    private static void CheckInstallAndRollback(string root)
    {
        var zip = Path.Combine(root, "install.zip");
        File.WriteAllBytes(zip, Package());
        var steam = Path.Combine(root, "install-steam");
        AddGameService.InstallLuaFromZip("42", zip, steam);
        var first = Path.Combine(steam, "config", "stplug-in", "42.lua");
        var second = Path.Combine(steam, "config", "lua", "42.lua");
        Check(File.ReadAllBytes(first).SequenceEqual(File.ReadAllBytes(second)), "Lua mirrors differ");
        Check(File.ReadAllText(first) == "addappid(42)\r\n", "Lua bytes changed");
        var manifest = Path.Combine(steam, "config", "depotcache", "44_111.manifest");
        Check(File.Exists(manifest) && !Directory.Exists(Path.Combine(steam, "depotcache")), "manifest at unsafe cache location");
        File.WriteAllText(first, "first-original");
        File.WriteAllText(second, "second-original");
        File.WriteAllText(manifest, "manifest-original");
        using (var locked = new FileStream(second, FileMode.Open, FileAccess.Read, FileShare.None))
            Expect<IOException>(() => AddGameService.InstallLuaFromZip("42", zip, steam));
        Check(File.ReadAllText(first) == "first-original" && File.ReadAllText(second) == "second-original", "failed second write did not restore both originals");
        Check(File.ReadAllText(manifest) == "manifest-original", "failed Lua write altered manifest");
        Check(!Directory.EnumerateFiles(steam, "*.tmp", SearchOption.AllDirectories).Any() &&
              !Directory.EnumerateFiles(steam, "*.backup", SearchOption.AllDirectories).Any(), "rollback left temporary files");
        AddGameService.InstallLuaFromZip("42", zip, steam);
        Check(File.ReadAllBytes(first).SequenceEqual(File.ReadAllBytes(second)), "retry after file unlock failed");
        Expect<InvalidDataException>(() => AddGameService.InstallLuaFromZip("../42", zip, steam));
        Expect<OperationCanceledException>(() => AddGameService.InstallLuaFromZip("42", zip, steam, new CancellationToken(true)));
    }

    private static async Task CheckRemovalAsync(string root)
    {
        var fixture = Create(root, "remove");
        var zip = Path.Combine(root, "remove.zip");
        File.WriteAllBytes(zip, Package());
        AddGameService.InstallLuaFromZip("42", zip, fixture.Steam.Root);
        foreach (var folder in new[] { "stplug-in", "lua" })
            File.WriteAllText(Path.Combine(fixture.Steam.Root, "config", folder, "42.lua.disabled"), "disabled");
        Check(fixture.Service.ListLibraryGames().SequenceEqual(new[] { "42" }), "library duplicated mirrored game");
        File.Delete(Path.Combine(fixture.Steam.Root, "config", "stplug-in", "42.lua"));
        File.Delete(Path.Combine(fixture.Steam.Root, "config", "stplug-in", "42.lua.disabled"));
        Check(fixture.Service.IsGameInstalled("42"), "second-folder-only install undetected");
        Directory.CreateDirectory(Path.Combine(fixture.Steam.Root, "steamapps"));
        var appManifest = Path.Combine(fixture.Steam.Root, "steamapps", "appmanifest_42.acf");
        File.WriteAllText(appManifest, "installed");
        Check((await fixture.Service.RemoveGameAsync("42")).BlockedByInstalledGame, "installed Steam game removal not blocked");
        File.Delete(appManifest);
        var target = Path.Combine(fixture.Steam.Root, "config", "lua", "42.lua");
        using (var locked = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.None))
            Check(!(await fixture.Service.RemoveGameAsync("42")).Success, "locked removal falsely succeeded");
        Check((await fixture.Service.RemoveGameAsync("42")).Success, "remove after unlocking failed");
        Check(!fixture.Service.IsGameInstalled("42") && !fixture.Service.ListLibraryGames().Any(), "remove left Lua copy/disabled copy");
        Check(File.Exists(Path.Combine(fixture.Steam.Root, "config", "depotcache", "44_111.manifest")), "remove deleted manifest");
        Check(!(await fixture.Service.RemoveGameAsync("../42")).Success, "remove accepted traversal");
        var legacy = Path.Combine(fixture.Steam.Root, "config", "stplug-in", "43.lua");
        File.WriteAllText(legacy, "legacy one-folder install");
        Check((await fixture.Service.RemoveGameAsync("43")).Success && !File.Exists(legacy), "legacy one-folder removal failed");
    }

    private static async Task CheckStreamingMemoryAsync(string root)
    {
        var path = Path.Combine(root, "streaming.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            using (var writer = new StreamWriter(zip.CreateEntry("42.lua").Open())) writer.Write("addappid(42)");
            using var manifest = zip.CreateEntry("large.manifest").Open();
            var block = new byte[64 * 1024];
            for (var i = 0; i < 256; i++) manifest.Write(block);
        }
        var before = GC.GetTotalAllocatedBytes(precise: true);
        await Task.Run(() => AddGameService.InstallLuaFromZip("42", path, Path.Combine(root, "streaming-steam")));
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - before;
        Check(allocated < 8 * 1024 * 1024, "16 MiB manifest installation allocated a full payload in RAM");
        Console.WriteLine($"Streaming 16 MiB manifest: {allocated / 1024:N0} KiB managed allocations.");
    }

    internal static async Task CheckLiveDownloadAsync(string appId)
    {
        var root = Path.Combine(Path.GetTempPath(), "nexaplay-add-live-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var fixture = Create(root, "live");
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            var service = new AddGameService(new LiveLog(), fixture.Steam, http,
                Path.Combine("NexaPlay", "data", "api.json"), fixture.Downloads, fixture.Operations);
            var states = new ProgressCapture();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(4));
            await service.AddGameAsync(appId, states, timeout.Token);
            Check(states.Last.Status == BypassStatus.Applied, "live download failed: " + states.Last.Error);
            Check(File.ReadAllBytes(Path.Combine(fixture.Steam.Root, "config", "lua", appId + ".lua"))
                .SequenceEqual(File.ReadAllBytes(Path.Combine(fixture.Steam.Root, "config", "stplug-in", appId + ".lua"))), "live payload Lua mirrors differ");
            Console.WriteLine("Live API download/validation/two-folder install passed; all installed files were in a temporary Steam fixture. Actual Steam/cache untouched.");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private sealed class LiveLog : IAppLogService
    {
        public event EventHandler<string> LogAppended { add { } remove { } }
        public void Log(string message) { }
        public void Log(string category, string message)
        {
            if (message.StartsWith("Coba unduh") || message.StartsWith("Respon ")) Console.WriteLine(message);
        }
        public IReadOnlyList<string> GetRecentLogs(int count = 200) => [];
        public Task<string> GetFullLogAsync() => Task.FromResult("");
        public void Clear() { }
    }

    private static async Task CheckPipelineAsync(string root)
    {
        foreach (var failure in new[] { "none", "stop", "cache" })
        {
            var fixture = Create(root, "pipeline-" + failure);
            fixture.Operations.Failure = failure;
            var states = new ProgressCapture();
            await fixture.Service.AddGameAsync("42", states);
            Check(fixture.Operations.Events.Count == 0, "Add Game stopped/cleared/restarted Steam");
            Check(states.Last.Status == BypassStatus.Applied, "Add Game depended on Steam restart/cache readiness");
            Check(File.Exists(Path.Combine(fixture.Steam.Root, "config", "lua", "42.lua")) &&
                File.Exists(Path.Combine(fixture.Steam.Root, "config", "stplug-in", "42.lua")) &&
                File.Exists(Path.Combine(fixture.Steam.Root, "config", "depotcache", "44_111.manifest")), "Add Game did not write both Lua copies and manifest");
            Check(states.Last.Message == "Game ditambahkan. Silahkan Restart Steam", "Add Game completion did not request manual Restart");
            Check(!Directory.EnumerateFiles(fixture.Downloads, "*", SearchOption.AllDirectories).Any(), "pipeline leaked downloads");
            fixture.Operations.BeforeStop = () => Check(fixture.Service.IsGameInstalled("42"), "manual Restart removed installed Lua");
            if (failure == "none") await fixture.Service.RestartSteamAsync();
            else if (failure == "stop") await ExpectAsync<IOException>(() => fixture.Service.RestartSteamAsync());
            else await ExpectAsync<TimeoutException>(() => fixture.Service.RestartSteamAsync());
            Check(fixture.Operations.Events.SequenceEqual(failure == "stop" ? new[] { "stop" } : new[] { "stop", "cache" }), "manual Restart did not stop/clear/start in order");
            Check(fixture.Service.IsGameInstalled("42"), "manual Restart failure altered installed Lua");
        }
    }

    private static async Task CheckConcurrentOperationsAsync(string root)
    {
        var fixture = Create(root, "concurrent");
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Operations.WaitUntilCancelled = started;
        var states = new ProgressCapture();
        using var restartCancellation = new CancellationTokenSource();
        var running = fixture.Service.RestartSteamAsync(restartCancellation.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var competing = new ProgressCapture();
        await fixture.Service.AddGameAsync("43", competing);
        Check(competing.Last.Status == BypassStatus.Failed && competing.Last.Phase == "start", "Add Game overlapped manual Restart");
        Check(!(await fixture.Service.RemoveGameAsync("42")).Success, "Remove overlapped manual Restart");
        using (var waiting = new CancellationTokenSource(200))
            await ExpectAsync<OperationCanceledException>(() => fixture.Service.RestartSteamAsync(waiting.Token));
        restartCancellation.Cancel();
        await ExpectAsync<OperationCanceledException>(() => running.WaitAsync(TimeSpan.FromSeconds(5)));
        Check(!Directory.Exists(fixture.Steam.Root) && fixture.Operations.Events.SequenceEqual(new[] { "stop" }), "cancelled Restart wrote files or requested cache");
        fixture.Operations.WaitUntilCancelled = null;
        await fixture.Service.AddGameAsync("42", new ProgressCapture());
        Check(fixture.Service.IsGameInstalled("42"), "cancellation did not release operation gate");
        var downloadBegan = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var http = new HttpClient(new BlockingHandler(downloadBegan));
        var blocked = new AddGameService(new NullLogService(), fixture.Steam, http, fixture.Config, fixture.Downloads, fixture.Operations);
        var adding = blocked.AddGameAsync("42", states);
        await downloadBegan.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using (var waiting = new CancellationTokenSource(200))
            await ExpectAsync<OperationCanceledException>(() => fixture.Service.RestartSteamAsync(waiting.Token));
        var secondAdd = new ProgressCapture();
        await fixture.Service.AddGameAsync("43", secondAdd);
        Check(secondAdd.Last.Status == BypassStatus.Failed, "parallel Add Game not rejected");
        blocked.CancelAdd("42");
        await adding.WaitAsync(TimeSpan.FromSeconds(5));
        Check(states.Last.Status == BypassStatus.Cancelled, "Add Game cancellation did not finish");
        await fixture.Service.RestartSteamAsync();
        Check(fixture.Operations.Events.SequenceEqual(new[] { "stop", "stop", "cache" }), "Restart did not recover after cancellation");
    }

    private static async Task CheckSourcesAsync(string root)
    {
        var bundle = Path.Combine(root, "bundle");
        var appData = Path.Combine(root, "appdata");
        Directory.CreateDirectory(Path.Combine(bundle, "data"));
        Directory.CreateDirectory(appData);
        var bundledConfig = Path.Combine(bundle, "data", "api.json");
        File.WriteAllText(bundledConfig, "{}");
        File.WriteAllText(Path.Combine(appData, "api.json"), "{}");
        Check(AddGameService.SelectApiJsonPath(bundle, appData) == bundledConfig, "stale AppData registry took priority");
        var fixture = Create(root, "sources");
        var calls = new List<string>();
        using var http = new HttpClient(new Handler(request =>
        {
            var name = request.RequestUri!.AbsolutePath.Split('/')[1];
            calls.Add(name);
            if (name == "error") throw new HttpRequestException("fixture network failure");
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Package()) };
            if (name == "truncated") response.Content.Headers.ContentLength = Package().Length + 1;
            return response;
        }));
        File.WriteAllText(fixture.Config, JsonSerializer.Serialize(new { api_list = new object[] {
            new { name = "skip", url = "https://fixture.test/skip/<appid>", enabled = false },
            new { name = "invalid", url = "not a URL" },
            new { name = "error", url = "https://fixture.test/error/<appid>" },
            new { name = "truncated", url = "https://fixture.test/truncated/<appid>" },
            new { name = "valid", url = "https://fixture.test/valid/{appid}" },
            new { name = "unused", url = "https://fixture.test/unused/<appid>" }
        }}));
        var service = new AddGameService(new NullLogService(), fixture.Steam, http, fixture.Config, fixture.Downloads, fixture.Operations);
        var states = new ProgressCapture();
        await service.AddGameAsync("42", states);
        Check(calls.SequenceEqual(new[] { "error", "truncated", "valid" }), "source order/disabled/default-enabled/fallback changed");
        Check(states.Last.Status == BypassStatus.Applied, "ordered source fallback failed");
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static async Task CheckCacheAsync(string root)
    {
        var keyName = @"Software\NexaPlaySelfCheck\" + Guid.NewGuid().ToString("N");
        using var key = Registry.CurrentUser.CreateSubKey(keyName);
        try
        {
            var started = false;
            var pendingObserved = false;
            var service = new AddGameSteamService(keyName,
                _ => { pendingObserved = (int)key.GetValue("FlushConfig", 0)! == 1; started = true; key.DeleteValue("FlushConfig"); },
                _ => true, TimeSpan.FromSeconds(2));
            await service.ClearDownloadCacheAndRestartAsync(root);
            Check(started && pendingObserved, "native cache marker not scheduled before restart");
            var timeout = new AddGameSteamService(keyName, _ => { }, _ => true, TimeSpan.FromMilliseconds(50));
            await ExpectAsync<TimeoutException>(() => timeout.ClearDownloadCacheAndRestartAsync(root));
            Check((int)key.GetValue("FlushConfig", 0)! == 1, "timeout removed pending Steam request");
            using var cancelled = new CancellationTokenSource();
            var cancellation = new AddGameSteamService(() => key.SetValue("FlushConfig", 1),
                () => true, _ => cancelled.Cancel(), _ => true, TimeSpan.FromSeconds(2));
            await ExpectAsync<OperationCanceledException>(() => cancellation.ClearDownloadCacheAndRestartAsync(root, cancelled.Token));
            started = false;
            var notReady = new AddGameSteamService(() => key.SetValue("FlushConfig", 1),
                () => !started, _ => started = true, _ => false, TimeSpan.FromMilliseconds(50));
            await ExpectAsync<TimeoutException>(() => notReady.ClearDownloadCacheAndRestartAsync(root));
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(keyName); }
    }

    private static async Task CheckProcessStopAsync(string root)
    {
        var processes = new List<Process>();
        try
        {
            foreach (var (folder, name) in new[] { ("target", "steam"), ("target", "steamwebhelper"), ("other", "steam") })
            {
                var path = Path.Combine(root, "processes", folder);
                Directory.CreateDirectory(path);
                if (!File.Exists(Path.Combine(path, "NexaPlay.SelfCheck.dll")))
                    foreach (var file in Directory.EnumerateFiles(AppContext.BaseDirectory))
                        File.Copy(file, Path.Combine(path, Path.GetFileName(file)), overwrite: true);
                var executable = Path.Combine(path, name + ".exe");
                File.Copy(Environment.ProcessPath!, executable, overwrite: true);
                var marker = Path.Combine(path, name + ".ready");
                var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
                start.ArgumentList.Add("--steam-process-fixture"); start.ArgumentList.Add(marker);
                var process = Process.Start(start)!; processes.Add(process);
                var timer = Stopwatch.StartNew();
                while (!File.Exists(marker) && !process.HasExited && timer.Elapsed < TimeSpan.FromSeconds(10)) await Task.Delay(50);
                Check(File.Exists(marker) && !process.HasExited, "process fixture failed to start");
            }
            await new AddGameSteamService().StopAsync(Path.Combine(root, "processes", "target"));
            Check(processes[0].HasExited && processes[1].HasExited, "target Steam handles not stopped");
            Check(!processes[2].HasExited, "another Steam installation was stopped");
        }
        finally
        {
            foreach (var process in processes)
            {
                if (!process.HasExited) { process.Kill(); await process.WaitForExitAsync(); }
                process.Dispose();
            }
        }
    }

    private sealed record Fixture(AddGameService Service, Steam Steam, Operations Operations, string Config, string Downloads);
    private static Fixture Create(string root, string name)
    {
        var config = Path.Combine(root, name + ".json");
        File.WriteAllText(config, """{"api_list":[{"name":"fixture","url":"https://fixture.test/package/<appid>","enabled":true}]}""");
        var steam = new Steam(Path.Combine(root, name + "-steam"));
        var operations = new Operations();
        var downloads = Path.Combine(root, name + "-downloads");
        var http = new HttpClient(new Handler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Package()) }));
        return new(new AddGameService(new NullLogService(), steam, http, config, downloads, operations), steam, operations, config, downloads);
    }
    private static byte[] Package()
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
        {
            using (var writer = new StreamWriter(zip.CreateEntry("42.lua").Open(), new UTF8Encoding(false))) writer.Write("addappid(42)\r\n");
            using var manifest = zip.CreateEntry("44_111.manifest").Open(); manifest.Write(new byte[] { 1, 2, 3 });
        }
        return memory.ToArray();
    }
    private static void Check(bool condition, string message) { if (!condition) throw new Exception("Add Game safety: " + message); _checks++; }
    private static void Expect<T>(Action action) where T : Exception
    { try { action(); } catch (T) { _checks++; return; } throw new Exception("Expected " + typeof(T).Name); }
    private static async Task ExpectAsync<T>(Func<Task> action) where T : Exception
    { try { await action(); } catch (T) { _checks++; return; } throw new Exception("Expected " + typeof(T).Name); }
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> route) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(route(request)); }
    private sealed class BlockingHandler(TaskCompletionSource started) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { started.TrySetResult(); await Task.Delay(Timeout.Infinite, ct); return new(HttpStatusCode.OK); }
    }
    private sealed class ProgressCapture : IProgress<BypassProgressState>
    { internal BypassProgressState Last = new(); public void Report(BypassProgressState value) => Last = value; }
    private sealed class Operations : IAddGameSteamService
    {
        internal string Failure = "none";
        internal readonly List<string> Events = [];
        internal Action? BeforeStop;
        internal TaskCompletionSource? WaitUntilCancelled;
        public async Task StopAsync(string path, CancellationToken ct = default)
        {
            Events.Add("stop"); BeforeStop?.Invoke();
            if (Failure == "stop") throw new IOException("stop failed");
            if (WaitUntilCancelled is { } signal) { signal.TrySetResult(); await Task.Delay(Timeout.Infinite, ct); }
        }
        public Task ClearDownloadCacheAndRestartAsync(string path, CancellationToken ct = default)
        { Events.Add("cache"); if (Failure == "cache") throw new TimeoutException("cache failed"); return Task.CompletedTask; }
    }
    private sealed class Steam(string root) : ISteamService
    {
        internal string Root => root;
        public string? GetSteamBasePath() => root;
        public IReadOnlyList<string> GetLibraryPaths() => [];
        public IReadOnlyList<InstalledGame> ScanInstalledGames() => [];
        public string? ResolveGameInstallPath(int appId) => null;
        public string? GetGameName(int appId) => null;
        public Task<SteamFinalizeResult> FinalizeBypassAsync(int appId, string? launchOptions) => throw new NotSupportedException();
        public Task RestoreManagedManifestReadOnlyAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RestartAsync() => Task.CompletedTask;
    }
}
