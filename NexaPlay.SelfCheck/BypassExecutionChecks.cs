using NexaPlay.Contracts.Services;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Platform;
using NexaPlay.Infrastructure.Services;
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;

internal static class BypassExecutionChecks
{
    private static int _checks;
    private const string Vdf = "\"UserLocalConfigStore\"\n{\n\"Software\"\n{\n\"Valve\"\n{\n\"Steam\"\n{\n\"apps\"\n{\n}\n}\n}\n}\n}\n";
    internal static async Task RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "nexaplay-bypass-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            await CheckExtractorAsync(root);
            await CheckWorkerAsync(root);
            await CheckSteamAsync(root);
            await CheckChildAndGateAsync(root);
            await CheckStreamingAsync(root);
            Console.WriteLine($"Bypass worker/UnRAR/Steam self-check passed ({_checks} assertions).");
        }
        finally
        {
            for (var attempt = 0; ; attempt++)
            {
                try { Directory.Delete(root, recursive: true); break; }
                catch (IOException) when (attempt < 20) { await Task.Delay(50); }
            }
        }
    }

    private static async Task CheckExtractorAsync(string root)
    {
        var toolRoot = Make(root, "tool");
        var tool = EmbeddedBypassExtractor.PrepareTool(toolRoot);
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(tool))).Equals(EmbeddedBypassExtractor.ToolSha256, StringComparison.OrdinalIgnoreCase), "embedded helper differs from Tools");
        var timestamp = File.GetLastWriteTimeUtc(tool);
        Check(EmbeddedBypassExtractor.PrepareTool(toolRoot) == tool && File.GetLastWriteTimeUtc(tool) == timestamp, "unchanged helper rewritten");
        File.WriteAllText(tool, "tampered");
        EmbeddedBypassExtractor.PrepareTool(toolRoot);
        Check(new FileInfo(tool).Length > 500000, "helper integrity repair failed");
        var fixture = Path.Combine("NexaPlay.SelfCheck", "Fixtures", "Bypass");
        var volumes = new[] { Path.GetFullPath(Path.Combine(fixture, "fixture.part1.rar")), Path.GetFullPath(Path.Combine(fixture, "fixture.part2.rar")) };
        var destination = Make(root, "RAR 中文 and spaces");
        EmbeddedBypassExtractor.Validate(volumes, destination, "nexaplay-fixture", default);
        await EmbeddedBypassExtractor.ExtractAsync(tool, volumes[0], destination, "nexaplay-fixture", default);
        var target = Path.Combine(destination, "fixture.txt");
        Check(File.ReadAllBytes(target).SequenceEqual(File.ReadAllBytes(Path.Combine(fixture, "fixture.txt"))), "encrypted multipart RAR bytes differ");
        await ExpectAsync<IOException>(() => EmbeddedBypassExtractor.ExtractAsync(tool, volumes[0], destination, "wrong-password", default));
        using (var held = new FileStream(target, FileMode.Open, FileAccess.Read, FileShare.None))
            await ExpectAsync<IOException>(() => EmbeddedBypassExtractor.ExtractAsync(tool, volumes[0], destination, "nexaplay-fixture", default));
        Check(File.ReadAllBytes(target).SequenceEqual(File.ReadAllBytes(Path.Combine(fixture, "fixture.txt"))), "locked target modified");
        var missing = Make(root, "missing-part");
        File.Copy(volumes[0], Path.Combine(missing, "fixture.part1.rar"));
        await ExpectAsync<IOException>(() => EmbeddedBypassExtractor.ExtractAsync(tool, Path.Combine(missing, "fixture.part1.rar"), Make(root, "missing-output"), "nexaplay-fixture", default));
        var corrupt = Make(root, "corrupt-rar");
        foreach (var source in volumes) File.Copy(source, Path.Combine(corrupt, Path.GetFileName(source)));
        var bytes = File.ReadAllBytes(Path.Combine(corrupt, "fixture.part2.rar"));
        bytes[bytes.Length / 2] ^= 0xff;
        File.WriteAllBytes(Path.Combine(corrupt, "fixture.part2.rar"), bytes);
        await ExpectAsync<IOException>(() => EmbeddedBypassExtractor.ExtractAsync(tool, Path.Combine(corrupt, "fixture.part1.rar"), Make(root, "corrupt-output"), "nexaplay-fixture", default));
        var unsafeZip = Path.Combine(root, "unsafe.zip");
        File.WriteAllBytes(unsafeZip, Zip(("../escape.txt", "bad")));
        Expect<InvalidDataException>(() => EmbeddedBypassExtractor.Validate(new[] { unsafeZip }, destination, null, default));
        Check(!File.Exists(Path.Combine(root, "escape.txt")), "unsafe archive escaped target");
        var badCrc = Zip(("crc.txt", "CRC fixture"));
        for (var index = 0; index < badCrc.Length - 46; index++)
            if (BitConverter.ToUInt32(badCrc, index) == 0x02014b50) { badCrc[index + 16] ^= 0xff; break; }
        var crcFile = Path.Combine(root, "bad-crc.zip"); File.WriteAllBytes(crcFile, badCrc);
        Expect<InvalidDataException>(() => EmbeddedBypassExtractor.ExtractZip(crcFile, destination, null, default));
    }

    private static async Task CheckWorkerAsync(string root)
    {
        var archive = Zip(("launcher.exe", "text only, never executed"), ("data/fixture.txt", "payload"));
        var calls = 0;
        var workerContext = true;
        using var http = new HttpClient(new Handler((_, _) =>
        {
            calls++; workerContext &= SynchronizationContext.Current is null;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(archive) });
        }));
        var steam = new Steam(Make(root, "worker-steam"));
        var sync = new Sync();
        var excluded = 0;
        var work = Path.Combine(root, "worker-work");
        var worker = new BypassExecutionService(new NullLogService(), steam, sync, http, work, () => true, _ => { excluded++; return Task.CompletedTask; });
        var game = Make(root, "worker-game");
        var states = new Capture();
        var priorContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new SynchronizationContext());
        var run = worker.RunAsync(Entry(true), game, states);
        SynchronizationContext.SetSynchronizationContext(priorContext);
        var result = await run;
        Check(result.Outcome == BypassRunOutcome.Applied && workerContext, "worker did not complete off UI context");
        Check(sync.Calls == 1 && excluded == 1 && File.ReadAllText(Path.Combine(game, "data", "fixture.txt")) == "payload", "worker stage order/output incorrect");
        Check(!Directory.EnumerateFiles(root, "*.lnk", SearchOption.AllDirectories).Any(), "worker created a shortcut");
        Check(!Directory.EnumerateDirectories(work, "job-*").Any(), "successful worker staging leaked");
        result = await worker.RunAsync(Entry(false), game, new Capture());
        Check(result.Outcome == BypassRunOutcome.Applied && sync.Calls == 1 && sync.Restarts == 1 && sync.Stops == 2, "use_shortcut=false must stop/restart without Launch Options");
        foreach (var shortcut in new[] { false, true })
        foreach (var hint in new string?[] { null, "launcher.exe" })
        {
            var beforeSync = sync.Calls; var beforeRestarts = sync.Restarts; var beforeStops = sync.Stops;
            var entry = new FixEntry { AppId = 42, UseShortcut = shortcut, ExeHint = hint, Files = Entry(false).Files };
            result = await worker.RunAsync(entry, game, new Capture());
            Check(result.Outcome == BypassRunOutcome.Applied && sync.Stops == beforeStops + 1, "Bypass must stop Steam before every extraction");
            Check(sync.Calls - beforeSync == (shortcut && hint is not null ? 1 : 0) && sync.Restarts - beforeRestarts == (shortcut && hint is not null ? 0 : 1), "Bypass restart matrix incorrect");
        }
        sync.Fail = true;
        result = await worker.RunAsync(Entry(true), game, new Capture());
        Check(result.Outcome == BypassRunOutcome.Failed && result.GameFilesMayHaveChanged, "failed Steam sync falsely reported success");
        var noAdmin = new BypassExecutionService(new NullLogService(), steam, sync, http, work, () => false, _ => Task.CompletedTask);
        var previous = calls;
        result = await noAdmin.RunAsync(Entry(false), game, new Capture());
        Check(result.Outcome == BypassRunOutcome.Failed && calls == previous, "non-admin operation fetched game files");
        using (var lease = GameOperationLease.TryEnter(Path.Combine(root, "gate")))
        {
            result = await worker.RunAsync(Entry(false), game, new Capture());
            Check(result.Outcome == BypassRunOutcome.Failed && calls == previous, "worker overlapped Add/Remove lock");
        }
        var began = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var blocking = new HttpClient(new Handler(async (_, ct) => { began.TrySetResult(); await Task.Delay(Timeout.Infinite, ct); return new(HttpStatusCode.OK); }));
        var cancellable = new BypassExecutionService(new NullLogService(), steam, sync, blocking, work, () => true, _ => Task.CompletedTask);
        using var cancel = new CancellationTokenSource();
        var task = cancellable.RunAsync(Entry(false), game, new Capture(), cancel.Token);
        await began.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancel.Cancel();
        result = await task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(result.Outcome == BypassRunOutcome.Cancelled && !result.GameFilesMayHaveChanged, "cancelled download touched game or failed to finish");
        Check(!Directory.EnumerateDirectories(work, "job-*").Any(), "cancelled worker leaked staging");
        var traversal = new FixEntry { AppId = 42, Files = new[] { new FixFile { Part = 1, Filename = "../x.zip", GDriveUrl = "https://fixture.test/x.zip" } } };
        result = await worker.RunAsync(traversal, game, new Capture());
        Check(result.Outcome == BypassRunOutcome.Failed, "invalid catalog filename accepted");
        Check(states.Values.Last().Percent == 100 && states.Values.Count < 20, "progress flooded UI or did not finish");
        var requested = new List<string>();
        using var rarHttp = new HttpClient(new Handler((request, _) =>
        {
            var name = Path.GetFileName(request.RequestUri!.AbsolutePath); requested.Add(name);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StreamContent(File.OpenRead(Path.Combine("NexaPlay.SelfCheck", "Fixtures", "Bypass", name))) });
        }));
        var rarGame = Make(root, "worker-rar-game");
        var rarWorker = new BypassExecutionService(new NullLogService(), steam, new Sync(), rarHttp,
            Path.Combine(root, "worker-rar-work"), () => true, _ => Task.CompletedTask);
        FixEntry Rar(string password) => new() { AppId = 42, Password = password, Files = new[] {
            new FixFile { Part = 2, Filename = "fixture.part2.rar", GDriveUrl = "https://fixture.test/fixture.part2.rar" },
            new FixFile { Part = 1, Filename = "fixture.part1.rar", GDriveUrl = "https://fixture.test/fixture.part1.rar" } } };
        result = await rarWorker.RunAsync(Rar("nexaplay-fixture"), rarGame, new Capture());
        Check(result.Outcome == BypassRunOutcome.Applied && File.Exists(Path.Combine(rarGame, "fixture.txt")), "full RAR worker failed");
        Check(requested.SequenceEqual(new[] { "fixture.part1.rar", "fixture.part2.rar" }), "parts not downloaded/extracted in numeric order");
        result = await rarWorker.RunAsync(Rar("bad-password"), rarGame, new Capture());
        Check(result.Outcome == BypassRunOutcome.Failed && !result.GameFilesMayHaveChanged, "wrong password was not rejected before writing");
        using var deadlineHttp = new HttpClient(new Handler((_, _) => throw new TaskCanceledException("fixture HTTP timeout")));
        var deadlineWorker = new BypassExecutionService(new NullLogService(), steam, sync, deadlineHttp,
            Path.Combine(root, "deadline-work"), () => true, _ => Task.CompletedTask);
        result = await deadlineWorker.RunAsync(Entry(false), game, new Capture());
        Check(result.Outcome == BypassRunOutcome.Failed, "network timeout misreported as user cancellation");
        using var afterFiles = new CancellationTokenSource();
        var cancellationSync = new Sync { Before = afterFiles.Cancel };
        var afterWorker = new BypassExecutionService(new NullLogService(), steam, cancellationSync, http,
            Path.Combine(root, "after-files-work"), () => true, _ => Task.CompletedTask);
        result = await afterWorker.RunAsync(Entry(true), game, new Capture(), afterFiles.Token);
        Check(result.Outcome == BypassRunOutcome.Cancelled && result.GameFilesMayHaveChanged, "late cancellation hid changed game files");
    }

    private static async Task CheckSteamAsync(string root)
    {
        var steamRoot = Make(root, "Steam 中文");
        var game = Make(root, "Steam game space");
        Directory.CreateDirectory(Path.Combine(game, "bin"));
        File.WriteAllText(Path.Combine(game, "bin", "launcher.exe"), "not executed");
        var expected = "\"" + Path.Combine(game, "bin", "launcher.exe") + "\" %command%";
        Check(BypassSteamService.BuildLaunchOptions(game, "bin/launcher.exe") == expected, "relative Unicode exe_hint lost");
        Expect<InvalidDataException>(() => BypassSteamService.BuildLaunchOptions(game, "../outside.exe"));
        Expect<FileNotFoundException>(() => BypassSteamService.BuildLaunchOptions(game, "missing.exe"));
        var active = Config(steamRoot, 42, Vdf);
        var other = Config(steamRoot, 99, Vdf);
        File.SetLastWriteTimeUtc(other, DateTime.UtcNow.AddDays(1));
        Check(BypassSteamService.FindLocalConfig(steamRoot, 42) == active, "newest profile overrode active account");
        Expect<FileNotFoundException>(() => BypassSteamService.FindLocalConfig(steamRoot, 77));
        Expect<IOException>(() => BypassSteamService.FindLocalConfig(steamRoot, 0));
        Directory.CreateDirectory(Path.Combine(steamRoot, "config"));
        File.WriteAllText(Path.Combine(steamRoot, "config", "loginusers.vdf"), "\"users\"\n{\n\"76561197960265770\"\n{\n\"MostRecent\"\t\"1\"\n}\n}");
        Check(BypassSteamService.FindLocalConfig(steamRoot, 0) == active, "last-login SteamID conversion wrong");
        var initial = Encoding.UTF8.Preamble.ToArray().Concat(Encoding.UTF8.GetBytes(Vdf.Replace("\n", "\r\n"))).ToArray();
        File.WriteAllBytes(active, initial);
        var process = new Stopper();
        var starts = 0;
        var service = new BypassSteamService(new Steam(steamRoot), process, () => 42, _ => starts++, TimeSpan.FromSeconds(4));
        using (var held = new FileStream(active, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var release = Task.Run(async () => { await Task.Delay(1200); held.Dispose(); });
            await service.SynchronizeAsync(42, game, "bin/launcher.exe");
            await release;
        }
        Check(starts == 1 && process.Calls > 1, "temporary lock did not retry/restart after write");
        Check(File.ReadAllBytes(active + ".backup").SequenceEqual(initial), "backup bytes changed");
        var updated = File.ReadAllBytes(active);
        Check(updated.AsSpan().StartsWith(Encoding.UTF8.Preamble) && Encoding.UTF8.GetString(updated).Contains("LaunchOptions"), "BOM or launch option missing");
        Check(File.ReadAllText(other) == Vdf, "inactive Steam account changed");
        File.SetAttributes(active, FileAttributes.ReadOnly);
        try { await ExpectAsync<IOException>(() => service.SynchronizeAsync(42, game, "launcher.exe")); }
        finally { File.SetAttributes(active, FileAttributes.Normal); }
        Check(starts == 1, "read-only config still restarted Steam");
        using (var held = new FileStream(active, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var bounded = new BypassSteamService(new Steam(steamRoot), process, () => 42, _ => starts++, TimeSpan.FromMilliseconds(250));
            await ExpectAsync<IOException>(() => bounded.SynchronizeAsync(42, game, "launcher.exe"));
            using var cancel = new CancellationTokenSource(200);
            await ExpectAsync<OperationCanceledException>(() => service.SynchronizeAsync(42, game, "launcher.exe", cancel.Token));
        }
        Check(starts == 1 && File.ReadAllBytes(active).SequenceEqual(updated), "failed/cancelled VDF write altered config or restarted Steam");
        File.WriteAllText(active, "invalid VDF");
        await ExpectAsync<InvalidDataException>(() => service.SynchronizeAsync(42, game, "launcher.exe"));
        Check(File.ReadAllText(active) == "invalid VDF" && starts == 1, "malformed VDF corrupted or restarted Steam");
        Check(!Directory.EnumerateFiles(Path.GetDirectoryName(active)!, "*.tmp").Any(), "Steam temporary file leaked");
        var noApps = Vdf.Replace("\"apps\"\n{\n}\n", "");
        File.WriteAllText(active, noApps);
        BypassSteamService.WriteConfiguration(active, 42, expected, default);
        Check(File.ReadAllText(active).Contains("LaunchOptions"), "missing apps block not created");
    }

    private static async Task CheckChildAndGateAsync(string root)
    {
        ProcessStartInfo Child(string mode, string marker = "")
        {
            var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            start.ArgumentList.Add("--bypass-child-fixture"); start.ArgumentList.Add(mode); start.ArgumentList.Add(marker); return start;
        }
        await EmbeddedBypassExtractor.RunProcessAsync(Child("flood"), TimeSpan.FromSeconds(10), default);
        Check(true, "stdout/stderr flood drained");
        await ExpectAsync<IOException>(() => EmbeddedBypassExtractor.RunProcessAsync(Child("exit1"), TimeSpan.FromSeconds(10), default));
        var marker = Path.Combine(root, "child.pid");
        await ExpectAsync<TimeoutException>(() => EmbeddedBypassExtractor.RunProcessAsync(Child("wait", marker), TimeSpan.FromSeconds(2), default));
        if (File.Exists(marker))
        {
            var id = int.Parse(File.ReadAllText(marker));
            bool exited;
            try { using var process = Process.GetProcessById(id); exited = process.HasExited; } catch (ArgumentException) { exited = true; }
            Check(exited, "timed-out extraction process left running");
        }
        var directory = Make(root, "cross-process-gate");
        var signal = Path.Combine(root, "lease.ready");
        var startLease = Child("lease", signal);
        startLease.ArgumentList.Add(directory);
        using var child = Process.Start(startLease)!;
        try
        {
            var timer = Stopwatch.StartNew();
            while (!File.Exists(signal) && !child.HasExited && timer.Elapsed < TimeSpan.FromSeconds(10)) await Task.Delay(25);
            Check(File.Exists(signal), "cross-process lease fixture failed");
            using var competing = GameOperationLease.TryEnter(directory);
            Check(competing is null, "another process bypassed game-operation lock");
        }
        finally { if (!child.HasExited) { child.Kill(); await child.WaitForExitAsync(); } }
        GameOperationLease? released = null;
        var recovery = Stopwatch.StartNew();
        while (released is null && recovery.Elapsed < TimeSpan.FromSeconds(2))
        {
            released = GameOperationLease.TryEnter(directory);
            if (released is null) await Task.Delay(100);
        }
        using var lease = released;
        Check(lease is not null, "process exit did not release game-operation lock");
    }

    private static async Task CheckStreamingAsync(string root)
    {
        var package = Path.Combine(root, "large.zip");
        using (var zip = ZipFile.Open(package, ZipArchiveMode.Create))
        {
            using var output = zip.CreateEntry("large.txt").Open();
            var block = new byte[64 * 1024];
            for (var i = 0; i < 256; i++) output.Write(block);
        }
        using var http = new HttpClient(new Handler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(File.OpenRead(package)) })));
        var worker = new BypassExecutionService(new NullLogService(), new Steam(root), new Sync(), http,
            Path.Combine(root, "large-work"), () => true, _ => Task.CompletedTask);
        var game = Make(root, "large-game");
        var before = GC.GetTotalAllocatedBytes(true);
        var result = await worker.RunAsync(Entry(false), game, new Capture());
        var allocated = GC.GetTotalAllocatedBytes(true) - before;
        Check(result.Outcome == BypassRunOutcome.Applied && new FileInfo(Path.Combine(game, "large.txt")).Length == 16 * 1024 * 1024, "large archive failed");
        Check(allocated < 8 * 1024 * 1024, "large payload retained entirely in managed RAM");
        Console.WriteLine($"Bypass 16 MiB payload: {allocated / 1024:N0} KiB managed allocations.");
    }

    private static string Config(string root, int account, string content)
    { var dir = Make(root, Path.Combine("userdata", account.ToString(), "config")); var path = Path.Combine(dir, "localconfig.vdf"); File.WriteAllText(path, content); return path; }
    private static string Make(string root, string name) { var path = Path.Combine(root, name); Directory.CreateDirectory(path); return path; }
    private static FixEntry Entry(bool sync) => new() { AppId = 42, UseShortcut = sync, ExeHint = "launcher.exe", Files = new[] { new FixFile { Part = 1, Filename = "package.zip", GDriveUrl = "https://fixture.test/package.zip" } } };
    private static byte[] Zip(params (string Name, string Content)[] files)
    { using var memory = new MemoryStream(); using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true)) foreach (var file in files) { using var writer = new StreamWriter(zip.CreateEntry(file.Name).Open()); writer.Write(file.Content); } return memory.ToArray(); }
    private static void Check(bool value, string message) { _checks++; if (!value) throw new Exception("Bypass: " + message); }
    private static void Expect<T>(Action action) where T : Exception { try { action(); } catch (T) { _checks++; return; } throw new Exception("Expected " + typeof(T).Name); }
    private static async Task ExpectAsync<T>(Func<Task> action) where T : Exception { try { await action(); } catch (T) { _checks++; return; } throw new Exception("Expected " + typeof(T).Name); }
    private sealed class Capture : IProgress<BypassProgressState> { internal List<BypassProgressState> Values = []; public void Report(BypassProgressState value) => Values.Add(value); }
    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> route) : HttpMessageHandler { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => route(request, ct); }
    private sealed class Sync : IBypassSteamService { internal int Calls, Stops, Restarts; internal bool Fail; internal Action? Before;
        public Task StopAsync(CancellationToken ct = default) { ct.ThrowIfCancellationRequested(); Stops++; return Task.CompletedTask; }
        public Task RestartAsync(CancellationToken ct = default) { ct.ThrowIfCancellationRequested(); Restarts++; if(Fail) throw new IOException("fixture config lock"); return Task.CompletedTask; }
        public Task SynchronizeAsync(int appId, string path, string hint, CancellationToken ct = default) { Calls++; Before?.Invoke(); ct.ThrowIfCancellationRequested(); if (Fail) throw new IOException("fixture config lock"); return Task.CompletedTask; } }
    private sealed class Stopper : IAddGameSteamService { internal int Calls; public Task StopAsync(string path, CancellationToken ct = default) { ct.ThrowIfCancellationRequested(); Calls++; return Task.CompletedTask; } public Task ClearDownloadCacheAndRestartAsync(string path, CancellationToken ct = default) => throw new NotSupportedException(); }
    private sealed class Steam(string root) : ISteamService
    {
        public string? GetSteamBasePath() => root;
        public IReadOnlyList<string> GetLibraryPaths() => [];
        public IReadOnlyList<InstalledGame> ScanInstalledGames() => [];
        public string? ResolveGameInstallPath(int appId) => root;
        public string? GetGameName(int appId) => null;
        public Task<SteamFinalizeResult> FinalizeBypassAsync(int appId, string? launchOptions) => throw new NotSupportedException();
        public Task RestoreManagedManifestReadOnlyAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RestartAsync() => Task.CompletedTask;
    }
}
