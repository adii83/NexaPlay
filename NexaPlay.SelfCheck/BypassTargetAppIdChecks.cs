using System.IO.Compression;
using System.Net;
using System.Text;
using NexaPlay.Contracts.Services;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Services;
using NexaPlay.Infrastructure.Platform;

internal static class BypassTargetAppIdChecks
{
    private const int CatalogueId = 4435490;
    private const int InstalledId = 1938090;
    private static int _checks;

    public static async Task RunAsync()
    {
        _checks = 0;
        var entry = CheckParsingAndRoutes();
        var root = Path.Combine(Path.GetTempPath(), "NexaPlayTargetChecks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            await CheckWorkerAsync(root, entry);
            await CheckSteamConfigurationAsync(root, entry);
            await CheckAddGameAsync(root, entry);
            Console.WriteLine($"Bypass target AppID self-check passed ({_checks} assertions).");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static FixEntry CheckParsingAndRoutes()
    {
        var entry = Parse("1938090").Single();
        Check(entry.AppId == CatalogueId && entry.TargetAppId == InstalledId, "numeric mapping lost catalogue or target identity");
        Check(Parse("\"1938090\"").Single().EffectiveTargetAppId == InstalledId, "string target unsupported");
        Check(Parse(null).Single().EffectiveTargetAppId == CatalogueId, "missing target changed legacy ID");
        Check(Parse("null").Single().EffectiveTargetAppId == CatalogueId, "null target changed legacy ID");
        foreach (var invalid in new[] { "0", "-1", "true", "{}", "[]", "\"invalid\"", "\"\"", "2147483648", "1.5" })
            Check(Parse(invalid).Count == 0, "invalid target accepted: " + invalid);
        var mixed = BypassGamesDataService.ParseFixGamesJson("{\"games\":[{\"appid\":1,\"target_appid\":false},{\"appid\":2,\"target_appid\":3},{\"appid\":4}]}");
        Check(mixed.Count == 2 && mixed[0].EffectiveTargetAppId == 3 && mixed[1].EffectiveTargetAppId == 4, "malformed mapping discarded valid siblings");
        Check(entry.CopyForListing("cover", true).TargetAppId == InstalledId, "listing hydration dropped target");
        Check(entry.Files.Single().GDriveUrl == "https://fixture.test/4435490.zip" && entry.Password == "fixture-password", "mapping changed package/password");
        Check(BypassAppIdRules.Find([entry], CatalogueId) == entry, "catalogue ID cannot resolve package");
        Check(BypassAppIdRules.Find([entry], InstalledId) == entry, "installed ID cannot resolve package");
        var exact = new FixEntry { AppId = InstalledId };
        Check(BypassAppIdRules.Find([entry, exact], InstalledId) == exact, "alias overrode exact catalogue match");
        Check(BypassAppIdRules.Find([exact, entry], InstalledId) == exact, "lookup depends on ordering");
        Check(BypassAppIdRules.Find([entry], 999) is null, "unrelated game matched");
        Check(BypassAppIdRules.HasAvailableRoute(CatalogueId, [entry], []), "Denuvo gate blocked catalogue ID");
        Check(BypassAppIdRules.HasAvailableRoute(InstalledId, [entry], []), "Denuvo gate blocked installed ID");
        Check(!BypassAppIdRules.HasAvailableRoute(999, [entry], []), "Denuvo gate allowed unavailable game");
        Check(BypassAppIdRules.HasAvailableRoute(999, [], [new FixEntry { AppId = 999, Category = GameCategory.SteamSharing }]), "Steam Sharing route blocked");
        var sharing = new FixEntry { AppId = CatalogueId, TargetAppId = InstalledId, Category = GameCategory.SteamSharing };
        Check(BypassAppIdRules.Find([sharing], InstalledId) is null &&
            !BypassAppIdRules.HasAvailableRoute(InstalledId, [], [sharing]), "Steam Sharing ID incorrectly aliased");
        var chained = new FixEntry { AppId = InstalledId, TargetAppId = 999 };
        Check(BypassAppIdRules.Find([entry, chained], 999) == chained && entry.EffectiveTargetAppId == InstalledId, "mapping recursively redirected package");
        return entry;
    }

    private static IReadOnlyList<FixEntry> Parse(string? target)
    {
        var field = target is null ? "" : ",\"target_appid\":" + target;
        return BypassGamesDataService.ParseFixGamesJson("{\"games\":[{\"appid\":4435490" + field +
            ",\"password\":\"fixture-password\",\"use_shortcut\":true,\"exe_hint\":\"launcher.exe\",\"files\":[{\"part\":1,\"filename\":\"4435490.zip\",\"gdrive_url\":\"https://fixture.test/4435490.zip\"}]}]}");
    }

    private static async Task CheckWorkerAsync(string root, FixEntry entry)
    {
        var game = Path.Combine(root, "installed-game");
        Directory.CreateDirectory(game);
        var steam = new Steam(game);
        var sync = new SteamOperations();
        var urls = new List<string>();
        using var http = new HttpClient(new Handler(request =>
        {
            urls.Add(request.RequestUri!.AbsoluteUri);
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent(Zip("launcher.exe", "text fixture, never executed")) };
        }));
        var worker = new BypassExecutionService(new NullLogService(), steam, sync, http,
            Path.Combine(root, "work"), () => true, _ => Task.CompletedTask);
        Check(await worker.FindGamePathAsync(entry) == game && steam.ResolvedId == InstalledId, "installation discovery did not use target");
        var states = new Capture();
        var result = await worker.RunAsync(entry, game, states);
        Check(result.Outcome == BypassRunOutcome.Applied && File.ReadAllText(Path.Combine(game, "launcher.exe")) == "text fixture, never executed", "mapped extraction failed: " + result.Message);
        Check(sync.SyncedId == InstalledId && sync.SyncedPath == game && sync.Hint == "launcher.exe", "Launch Options did not use installed ID/path/hint");
        Check(urls.SequenceEqual(new[] { "https://fixture.test/4435490.zip" }), "target changed package URL");
        Check(states.Items.Count > 0 && states.Items.All(state => state.AppId == CatalogueId) && states.Items.Last().Percent == 100, "progress changed catalogue identity");
        var legacy = Parse(null).Single();
        await worker.FindGamePathAsync(legacy);
        result = await worker.RunAsync(legacy, game, new Capture());
        Check(result.Outcome == BypassRunOutcome.Applied && steam.ResolvedId == CatalogueId && sync.SyncedId == CatalogueId, "legacy worker changed IDs");
        var invalid = new FixEntry { AppId = CatalogueId, TargetAppId = 0, Files = entry.Files, UseShortcut = true };
        var before = urls.Count;
        Check(await worker.FindGamePathAsync(invalid) is null, "invalid target used for discovery");
        result = await worker.RunAsync(invalid, game, new Capture());
        Check(result.Outcome == BypassRunOutcome.Failed && !result.GameFilesMayHaveChanged && urls.Count == before, "invalid target downloaded/wrote a package");
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        try { await worker.FindGamePathAsync(entry, cancelled.Token); throw new Exception("cancelled discovery executed"); }
        catch (OperationCanceledException) { _checks++; }
    }

    private static async Task CheckSteamConfigurationAsync(string root, FixEntry entry)
    {
        var steamRoot = Path.Combine(root, "target-steam");
        var config = Path.Combine(steamRoot, "userdata", "42", "config", "localconfig.vdf");
        Directory.CreateDirectory(Path.GetDirectoryName(config)!);
        const string original = "\"UserLocalConfigStore\"\n{\n\"Software\"\n{\n\"Valve\"\n{\n\"Steam\"\n{\n\"apps\"\n{\n\"4435490\"\n{\n\"LaunchOptions\"\t\t\"catalogue-unchanged\"\n}\n}\n}\n}\n}\n}\n";
        File.WriteAllText(config, original);
        var starts = 0;
        var sync = new BypassSteamService(new Steam(steamRoot), new SteamOperations(), () => 42, _ => starts++, TimeSpan.FromSeconds(2));
        using var http = new HttpClient(new Handler(_ => new(HttpStatusCode.OK)
        { Content = new ByteArrayContent(Zip("launcher.exe", "text fixture")) }));
        var worker = new BypassExecutionService(new NullLogService(), new Steam(steamRoot), sync, http,
            Path.Combine(root, "vdf-work"), () => true, _ => Task.CompletedTask);
        var game = Path.Combine(root, "installed-game");
        var result = await worker.RunAsync(entry, game, new Capture());
        var updated = File.ReadAllText(config);
        Check(result.Outcome == BypassRunOutcome.Applied && starts == 1, "real Steam sync failed for mapped worker");
        Check(updated.Contains("\"1938090\"") && updated.Contains("%command%"), "mapped ID missing from real localconfig.vdf");
        Check(updated.Contains("\"LaunchOptions\"\t\t\"catalogue-unchanged\""), "catalogue Launch Options overwritten");
        Check(File.ReadAllText(config + ".backup") == original, "mapped VDF backup changed");
    }

    private static async Task CheckAddGameAsync(string root, FixEntry entry)
    {
        Check(BypassAppIdRules.HasAvailableRoute(entry.AppId, [entry], []), "mapped game did not pass Add Game gate");
        var config = Path.Combine(root, "api.json");
        File.WriteAllText(config, "{\"api_list\":[{\"name\":\"fixture\",\"url\":\"https://fixture.test/add/<appid>.zip\",\"success_code\":200}]}");
        var urls = new List<string>();
        using var http = new HttpClient(new Handler(request =>
        {
            urls.Add(request.RequestUri!.AbsoluteUri);
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent(Zip("4435490.lua", "addappid(4435490)")) };
        }));
        var steamRoot = Path.Combine(root, "add-steam");
        Directory.CreateDirectory(steamRoot);
        var service = new AddGameService(new NullLogService(), new Steam(steamRoot), http, config,
            Path.Combine(root, "add-downloads"), new SteamOperations());
        var states = new Capture();
        await service.AddGameAsync(entry.AppId.ToString(), states);
        Check(states.Items.Last().Status == BypassStatus.Applied, "Add Game failed");
        Check(urls.SequenceEqual(new[] { "https://fixture.test/add/4435490.zip" }), "Add Game API redirected to installed ID");
        foreach (var directory in new[] { "stplug-in", "lua" })
        {
            var folder = Path.Combine(steamRoot, "config", directory);
            Check(File.ReadAllText(Path.Combine(folder, "4435490.lua")) == "addappid(4435490)", "catalogue Lua changed in " + directory);
            Check(!File.Exists(Path.Combine(folder, "1938090.lua")), "target Lua unexpectedly installed");
        }
    }

    private static byte[] Zip(string name, string value)
    {
        using var memory = new MemoryStream();
        using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
        { using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false)); writer.Write(value); }
        return memory.ToArray();
    }
    private static void Check(bool condition, string message)
    { _checks++; if (!condition) throw new Exception("Target AppID: " + message); }
    private sealed class Capture : IProgress<BypassProgressState>
    { internal List<BypassProgressState> Items { get; } = []; public void Report(BypassProgressState value) => Items.Add(value); }
    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    { protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(respond(request)); }
    private sealed class SteamOperations : IBypassSteamService, IAddGameSteamService
    {
        internal int SyncedId; internal string? SyncedPath, Hint;
        public Task StopAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RestartAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task SynchronizeAsync(int appId, string path, string hint, CancellationToken ct = default)
        { SyncedId = appId; SyncedPath = path; Hint = hint; return Task.CompletedTask; }
        public Task StopAsync(string path, CancellationToken ct = default) => Task.CompletedTask;
        public Task ClearDownloadCacheAndRestartAsync(string path, CancellationToken ct = default) => Task.CompletedTask;
    }
    private sealed class Steam(string root) : ISteamService
    {
        internal int ResolvedId;
        public string? GetSteamBasePath() => root;
        public IReadOnlyList<string> GetLibraryPaths() => [root];
        public IReadOnlyList<InstalledGame> ScanInstalledGames() => [];
        public string? ResolveGameInstallPath(int appId) { ResolvedId = appId; return root; }
        public string? GetGameName(int appId) => null;
        public Task<SteamFinalizeResult> FinalizeBypassAsync(int appId, string? launchOptions) => throw new NotSupportedException();
        public Task RestoreManagedManifestReadOnlyAsync(CancellationToken ct = default) => Task.CompletedTask;
        public Task RestartAsync() => Task.CompletedTask;
    }
}
