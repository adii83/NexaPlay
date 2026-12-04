using NexaPlay.Contracts.Services;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Services;
using NexaPlay.Infrastructure.Platform;
using System.ComponentModel;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class PluginChecks
{
    private static int _checks;
    private static void Check(bool value, string message) { _checks++; if (!value) throw new Exception("Plugin: " + message); }
    private static void Put(string path, string text) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); File.WriteAllText(path, text); }
    private static byte[] Dll(byte tail = 0)
    {
        var bytes = new byte[1024]; bytes[0] = 77; bytes[1] = 90; BitConverter.GetBytes(64).CopyTo(bytes, 60);
        BitConverter.GetBytes(0x4550).CopyTo(bytes, 64); BitConverter.GetBytes((ushort)0x8664).CopyTo(bytes, 68);
        BitConverter.GetBytes((ushort)0x2000).CopyTo(bytes, 86); bytes[^1] = tail; return bytes;
    }
    internal static PluginPackage Package(string directory, int count = 10, string version = "1.0.0")
    {
        Directory.CreateDirectory(directory);
        for (var i = 0; i < count; i++) Put(Path.Combine(directory, "part" + i + ".bin"), "component " + i);
        foreach (var name in new[] { "initialize.ps1", "Deploy-Local.ps1" }) Put(Path.Combine(directory, name), "# inert test fixture; never execute");
        Directory.CreateDirectory(Path.Combine(directory, "dll"));
        File.WriteAllBytes(Path.Combine(directory, "dll", "cloud_redirect.dll"), Dll());
        Put(Path.Combine(directory, "dll", "cloud_redirect.dll.sha256"), PluginPaths.Hash(Path.Combine(directory, "dll", "cloud_redirect.dll")));
        var package = new PluginPackage { Schema = 1, Version = version, Directory = directory,
            Package = new() { Asset = "steam-components.zip", Sha256 = new string('a', 64) } };
        foreach (var path in Directory.EnumerateFiles(directory, "part*.bin")) package.Managed[Path.GetFileName(path)] = PluginPaths.Hash(path);
        foreach (var name in PluginPackage.Required) package.Bootstrap[name] = PluginPaths.Hash(PluginPaths.Under(directory, name));
        PluginPaths.Write(Path.Combine(directory, "components-manifest.json"), package); return package;
    }
    internal static async Task RunAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "nexaplay-plugin-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            CheckHelperContext();
            await EngineAsync(root);
            await ServiceAsync(root);
            await ManualRestartChecksAsync(root);
            await PackageChecksAsync(root);
            Console.WriteLine($"Plugin checks passed: {_checks} assertions; fixture-only files, mocked elevation/Defender, startup/toggle UAC boundaries, dynamic packages, rollback and preservation.");
        }
        finally
        {
            var resolved = Path.GetFullPath(root);
            if (Path.GetDirectoryName(resolved) != Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar) || !Path.GetFileName(resolved).StartsWith("nexaplay-plugin-check-")) throw new Exception("Unsafe fixture cleanup");
            Directory.Delete(resolved, true);
        }
    }
    private static void CheckHelperContext()
    {
        var original = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new RejectUiPost());
        try
        {
            var code = PluginMaintenanceProcess.RunDetached(() => ProbeAsync().GetAwaiter().GetResult());
            Check(code == 42, "Headless helper captured a UI synchronization context");
        }
        finally { SynchronizationContext.SetSynchronizationContext(original); }
        static async Task<int> ProbeAsync() { await Task.Delay(1); return SynchronizationContext.Current is null ? 42 : 0; }
    }
    private sealed class RejectUiPost : SynchronizationContext
    { public override void Post(SendOrPostCallback callback, object? state) => throw new Exception("Helper tried posting to a blocked UI thread"); }
    internal static async Task LiveAsync(string root)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        var source = new PluginPackageSource(root, http);
        var package = await source.RefreshAsync(default); package.Verify();
        Console.WriteLine($"Live GitHub package verified: version={package.Version}; managed={package.Managed.Count}; bootstrap={package.Bootstrap.Count}; path={package.Directory}");
    }
    internal static async Task LiveInstallAsync(string root, string cache)
    {
        var steam = Path.Combine(root, "Steam");
        if (Directory.Exists(steam)) throw new IOException("Use a new owned fixture directory.");
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        var source = new PluginPackageSource(cache, http);
        var package = source.Cached() ?? await source.RefreshAsync(default); package.Verify();
        Put(Path.Combine(steam, "steam.exe"), "inert fixture, never execute");
        Put(Path.Combine(steam, "config", "lua", "123.lua"), "inert lua");
        Put(Path.Combine(steam, "config", "stplug-in", "123.lua"), "inert lua");
        Put(Path.Combine(steam, "config", "depotcache", "keep.manifest"), "preserve manifest");
        var job = new PluginJob { Root = Path.Combine(root, "NexaPlayPlugin"), Steam = steam,
            Config = Path.Combine(root, "profile", "CloudRedirect", "config.json"), Payload = package.Directory, Nonce = new string('d', 32), OperationDirectory = Path.Combine(root, "operation-lock") };
        // Real published Deploy-Local.ps1, real DLL bytes, fake Steam/profile, no Defender/elevation.
        var engine = new PluginEngine(() => false, PluginMaintenanceProcess.DeployAsync, (_, _) => throw new Exception("Live fixture must never invoke Defender"));
        var restarts = 0; job.RestoreSteam = true;
        await PluginMaintenanceProcess.ExecuteAsync(job, (_, _) => { restarts++; return Task.CompletedTask; }, default);
        Check(restarts == 1, "Published installation did not restart previously active Steam through parent");
        await PluginMaintenanceProcess.ExecuteAsync(job, (_, _) => { restarts++; return Task.CompletedTask; }, default);
        Check(restarts == 1, "Healthy published package unnecessarily restarted Steam");
        Check(JsonNode.Parse(File.ReadAllText(job.Config))!["auto_update_dll"]!.GetValue<bool>(), "Live deployment auto-update disabled");
        var stamps = package.Managed.Keys.ToDictionary(n => n, n => File.GetLastWriteTimeUtc(PluginPaths.Under(steam, n)));
        await engine.ApplyAsync(job, default);
        foreach (var (name, stamp) in stamps) Check(File.GetLastWriteTimeUtc(PluginPaths.Under(steam, name)) == stamp, "Live unchanged file rewritten");
        var config = JsonNode.Parse(File.ReadAllText(job.Config))!.AsObject(); config["sync_playtime"] = false; config["custom"] = "preserve";
        Put(job.Config, config.ToJsonString());
        await engine.ApplyAsync(job, default);
        Check(JsonNode.Parse(File.ReadAllText(job.Config))!["sync_playtime"]!.GetValue<bool>(), "Live damaged config not repaired");
        var component = package.Managed.Keys.First(); File.Delete(PluginPaths.Under(steam, component));
        await engine.ApplyAsync(job, default);
        Check(File.Exists(PluginPaths.Under(steam, component)), "Live missing component not repaired");
        var cloud = PluginPaths.Under(steam, "cloud_redirect.dll");
        using (var stream = new FileStream(cloud, FileMode.Append)) stream.WriteByte(1);
        var cloudHash = PluginPaths.Hash(cloud);
        await engine.ApplyAsync(job, default);
        Check(PluginPaths.Hash(cloud) == cloudHash, "Live auto-updated DLL was downgraded");
        Put(Path.Combine(steam, "localcloud", "fixture-save.dat"), "preserve save");
        job.Desired = job.Desired with { SteamGames = false }; await engine.ApplyAsync(job, default);
        Check(!File.Exists(Path.Combine(steam, "config", "lua", "123.lua")) && File.Exists(cloud), "Live Steam Games disable damaged cloud");
        job.Desired = job.Desired with { Enabled = false }; await engine.ApplyAsync(job, default);
        Check(!File.Exists(cloud) && package.Managed.Keys.All(n => !File.Exists(PluginPaths.Under(steam, n))), "Live master disable left components active");
        Check(File.ReadAllText(Path.Combine(steam, "localcloud", "fixture-save.dat")) == "preserve save", "Live disable changed saves");
        Check(File.ReadAllText(Path.Combine(steam, "config", "depotcache", "keep.manifest")) == "preserve manifest", "Live disable changed depotcache");
        Check(JsonNode.Parse(File.ReadAllText(job.Config))!["custom"]!.GetValue<string>() == "preserve", "Live disable lost custom config");
        job.Desired = job.Desired with { Enabled = true, SteamGames = true }; await engine.ApplyAsync(job, default);
        Check(PluginPaths.Hash(cloud) == cloudHash && File.Exists(Path.Combine(steam, "config", "lua", "123.lua")), "Live restore failed");
        Console.WriteLine($"Published plugin install checks passed: {_checks} assertions; actual {package.Version} package/deployer, fixture Steam/profile, selective repair, disable/enable, preserved saves/depotcache/auto-updated DLL; no UAC/Defender/live Steam mutation.");
    }
    private static async Task EngineAsync(string fixture)
    {
        var root = Path.Combine(fixture, "engine", "NexaPlayPlugin"); var steam = Path.Combine(fixture, "engine", "Steam");
        var config = Path.Combine(fixture, "engine", "profile", "CloudRedirect", "config.json");
        var package = Package(Path.Combine(fixture, "engine", "payload"));
        Put(Path.Combine(steam, "steam.exe"), "inert"); Put(Path.Combine(steam, "part0.bin"), "original other software");
        Put(Path.Combine(steam, "part1.bin"), "component 1");
        File.WriteAllBytes(Path.Combine(steam, "cloud_redirect.dll"), Dll(8));
        Put(Path.Combine(steam, "config", "stplug-in", "100.lua"), "lua 100");
        Put(Path.Combine(steam, "config", "lua", "100.lua"), "lua 100");
        Put(Path.Combine(steam, "config", "lua", "200.lua"), "lua 200");
        Put(Path.Combine(steam, "config", "stplug-in", "200.lua"), "lua 200");
        Put(Path.Combine(steam, "config", "lua", "999.lua"), "third-party single-folder Lua");
        Put(Path.Combine(steam, "config", "lua", "notes.txt"), "unrelated file");
        Put(Path.Combine(steam, "config", "depotcache", "keep.manifest"), "manifest stays");
        Put(Path.Combine(steam, "localcloud", "game", "save.dat"), "user save");
        Put(config, "{\"provider\":\"folder\",\"sync_playtime\":false,\"custom\":\"keep\"}");
        Put(Path.Combine(steam, "opensteamtool.toml"), "[other]\nvalue=1\n");
        var defenderCalls = 0; var fail = false; var running = false;
        var engine = new PluginEngine(() => running, (job, ct) =>
        {
            var node = JsonNode.Parse(File.ReadAllText(config))!.AsObject();
            node["auto_update_dll"] = true; node["sync_achievements"] = true; node["sync_playtime"] = true;
            Put(config, node.ToJsonString());
            var toml = Path.Combine(steam, "opensteamtool.toml");
            if (!File.ReadAllText(toml).Contains("[cloud]")) File.AppendAllText(toml, "[cloud]\nenabled=true\n");
            if (fail) throw new IOException("Simulated deployment failure");
            return Task.CompletedTask;
        }, (job, ct) =>
        {
            if (defenderCalls == 0) Check(File.ReadAllText(Path.Combine(steam, "part0.bin")) == "original other software", "Defender preparation ran after component writes");
            defenderCalls++; return Task.FromResult("Terverifikasi");
        });
        var job = new PluginJob { Root = root, Steam = steam, Payload = package.Directory, Config = config, Nonce = new string('b', 32), CheckDefender = true };
        var first = await engine.ApplyAsync(job, default);
        Check(first.Success && defenderCalls == 1, "First initialization failed");
        var adopted = PluginPaths.Read<PluginInstallation>(Path.Combine(root, "installations", PluginPaths.SteamId(steam), "installation.json"));
        Check(!adopted.Files["part1.bin"].OriginalExists && !adopted.Files["cloud_redirect.dll"].OriginalExists, "Existing plugin components were not adopted");
        foreach (var (name, hash) in package.Managed) Check(PluginPaths.Hash(Path.Combine(steam, name)) == hash, "Managed not installed: " + name);
        var stamps = package.Managed.Keys.ToDictionary(n => n, n => File.GetLastWriteTimeUtc(Path.Combine(steam, n)));
        await engine.ApplyAsync(job, default);
        foreach (var (name, stamp) in stamps) Check(File.GetLastWriteTimeUtc(Path.Combine(steam, name)) == stamp, "Unchanged component rewritten: " + name);
        job.CheckDefender = false; job.Desired = job.Desired with { SteamGames = false };
        var beforeDefender = defenderCalls;
        await engine.ApplyAsync(job, default);
        Check(defenderCalls == beforeDefender, "Toggle ran Defender maintenance");
        Check(!File.Exists(Path.Combine(steam, "config", "stplug-in", "100.lua")), "Disabled Lua is still active");
        Check(File.ReadAllText(Path.Combine(steam, "config", "lua", "999.lua")) == "third-party single-folder Lua" &&
            File.ReadAllText(Path.Combine(steam, "config", "lua", "notes.txt")) == "unrelated file", "Disable moved unrelated files");
        Check(File.Exists(Path.Combine(steam, "cloud_redirect.dll")), "Games toggle removed cloud dependency");
        var luaRoot = PluginPaths.LuaRoot(root, steam);
        Check(File.ReadAllText(Path.Combine(luaRoot, "config", "stplug-in", "100.lua")) == "lua 100", "Lua backup missing");
        var zipPath = Path.Combine(fixture, "new-game.zip");
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            using (var text = new StreamWriter(zip.CreateEntry("123.lua").Open())) text.Write("addappid(123)\n");
            using (var text = new StreamWriter(zip.CreateEntry("123_456.manifest").Open())) text.Write("fixture manifest");
        }
        AddGameFileInstaller.Install("123", zipPath, steam, default, luaRoot);
        var ownedLuaPath = PluginLuaOwnership.PathFor(root, steam); var ownedLua = PluginPaths.Read<PluginLuaOwnership>(ownedLuaPath);
        ownedLua.AppIds.Add("123"); PluginPaths.Write(ownedLuaPath, ownedLua);
        Check(!File.Exists(Path.Combine(steam, "config", "lua", "123.lua")), "Add Game activated disabled feature");
        Check(File.Exists(Path.Combine(steam, "config", "depotcache", "123_456.manifest")), "Disabled Add Game lost manifest");
        Put(Path.Combine(steam, "config", "stplug-in", "100.lua"), "new conflicting Lua");
        job.Desired = job.Desired with { SteamGames = true }; await engine.ApplyAsync(job, default);
        Check(File.ReadAllText(Path.Combine(steam, "config", "stplug-in", "100.lua")) == "lua 100", "Enable did not restore Lua");
        Check(File.Exists(Path.Combine(steam, "config", "lua", "123.lua")), "New suspended game not restored");
        Check(PluginPaths.Files(Path.Combine(root, "installations")).Any(p => p.Contains("conflicts") && File.ReadAllText(p) == "new conflicting Lua"), "Conflict overwritten without backup");
        var custom = JsonNode.Parse(File.ReadAllText(config))!.AsObject(); custom["custom"] = "changed later"; Put(config, custom.ToJsonString());
        File.WriteAllBytes(Path.Combine(steam, "cloud_redirect.dll"), Dll(25));
        var updatedCloud = PluginPaths.Hash(Path.Combine(steam, "cloud_redirect.dll"));
        job.Desired = job.Desired with { Enabled = false }; await engine.ApplyAsync(job, default);
        Check(File.ReadAllText(Path.Combine(steam, "part0.bin")) == "original other software", "Original component not restored");
        Check(!File.Exists(Path.Combine(steam, "part1.bin")), "Master off left managed component active");
        Check(!File.Exists(Path.Combine(steam, "cloud_redirect.dll")), "Master off left CloudRedirect active");
        var restoredConfig = JsonNode.Parse(File.ReadAllText(config))!.AsObject();
        Check(restoredConfig["custom"]!.GetValue<string>() == "changed later" && !restoredConfig["sync_playtime"]!.GetValue<bool>(), "Config restore destroyed user changes");
        Check(!File.ReadAllText(Path.Combine(steam, "opensteamtool.toml")).Contains("[cloud]") && File.ReadAllText(Path.Combine(steam, "opensteamtool.toml")).Contains("value=1"), "TOML restore damaged other section");
        Check(File.ReadAllText(Path.Combine(steam, "localcloud", "game", "save.dat")) == "user save", "Save data altered");
        Check(File.ReadAllText(Path.Combine(steam, "config", "depotcache", "keep.manifest")) == "manifest stays", "Depotcache altered");
        job.Desired = job.Desired with { Enabled = true }; await engine.ApplyAsync(job, default);
        Check(PluginPaths.Hash(Path.Combine(steam, "cloud_redirect.dll")) == updatedCloud, "Auto-updated DLL downgraded on enable");
        var hashBefore = package.Managed.ToDictionary(p => p.Key, p => PluginPaths.Hash(Path.Combine(steam, p.Key)));
        Put(Path.Combine(package.Directory, "part1.bin"), "new update"); package.Managed["part1.bin"] = PluginPaths.Hash(Path.Combine(package.Directory, "part1.bin"));
        Put(Path.Combine(package.Directory, "plugins", "extra.dat"), "new nested component"); package.Managed["plugins/extra.dat"] = PluginPaths.Hash(Path.Combine(package.Directory, "plugins", "extra.dat"));
        Put(Path.Combine(package.Directory, "extra.bin"), "twelfth component"); package.Managed["extra.bin"] = PluginPaths.Hash(Path.Combine(package.Directory, "extra.bin"));
        package.Version = "2.0.0"; PluginPaths.Write(Path.Combine(package.Directory, "components-manifest.json"), package);
        fail = true; var threw = false;
        try { await engine.ApplyAsync(job, default); } catch (IOException) { threw = true; }
        Check(threw, "Deployment failure was ignored");
        foreach (var (name, hash) in hashBefore) Check(PluginPaths.Hash(Path.Combine(steam, name)) == hash, "Rollback failed: " + name);
        Check(!File.Exists(Path.Combine(steam, "extra.bin")), "Failed transaction left new file");
        fail = false; await engine.ApplyAsync(job, default);
        Check(package.Managed.Count == 12 && File.Exists(Path.Combine(steam, "plugins", "extra.dat")), "Dynamic twelve/nested component install failed");
        package.Managed.Remove("part2.bin"); PluginPaths.Write(Path.Combine(package.Directory, "components-manifest.json"), package);
        await engine.ApplyAsync(job, default); Check(File.Exists(Path.Combine(steam, "part2.bin")), "Manifest removal silently deleted installed component");
        package.Groups["extra.bin"] = "steam_games"; PluginPaths.Write(Path.Combine(package.Directory, "components-manifest.json"), package);
        job.Desired = job.Desired with { SteamGames = false }; await engine.ApplyAsync(job, default);
        Check(!File.Exists(Path.Combine(steam, "extra.bin")) && File.Exists(Path.Combine(steam, "cloud_redirect.dll")), "Dynamic file group not disabled independently");
        job.Desired = job.Desired with { SteamGames = true }; await engine.ApplyAsync(job, default);
        Check(File.Exists(Path.Combine(steam, "extra.bin")), "Dynamic file group not restored");
        running = true; threw = false;
        try { await engine.ApplyAsync(job, default); } catch (IOException) { threw = true; }
        Check(threw, "Running Steam did not defer application"); running = false;
        // Simulate a crash: a durable uncommitted rollback journal restores the original bytes.
        var rollback = Path.Combine(root, "crash-test"); Directory.CreateDirectory(rollback);
        var backup = Path.Combine(rollback, "snapshot.rollback"); Put(backup, "before crash");
        var crashTarget = Path.Combine(steam, "crash.bin"); Put(crashTarget, "partial change");
        PluginPaths.Write(Path.Combine(rollback, "transaction.json"), new PluginTransactionJournal { Id = new string('c', 32), Files = [new() { Target = crashTarget, Backup = backup }] });
        PluginFileTransaction.Recover(rollback, steam, root);
        Check(File.ReadAllText(crashTarget) == "before crash", "Interrupted transaction not recovered");
        var applied = Path.Combine(root, "installations", PluginPaths.SteamId(steam), "applied-package");
        Check(PluginPaths.Hash(Path.Combine(applied, "components-manifest.json")) == PluginPaths.Hash(Path.Combine(package.Directory, "components-manifest.json")), "Applied manifest bytes changed");
        job.Payload = applied; job.Desired = job.Desired with { Enabled = false }; await engine.ApplyAsync(job, default);
        Check(!File.Exists(Path.Combine(steam, "cloud_redirect.dll")) && File.ReadAllText(Path.Combine(steam, "part0.bin")) == "original other software", "Disable failed without source DLL cache");
        var legacySteam = Path.Combine(fixture, "legacy-disabled", "Steam");
        Put(Path.Combine(legacySteam, "steam.exe"), "inert"); File.Copy(Path.Combine(package.Directory, "part1.bin"), Path.Combine(legacySteam, "part1.bin"));
        File.WriteAllBytes(Path.Combine(legacySteam, "cloud_redirect.dll"), Dll());
        Put(Path.Combine(legacySteam, "opensteamtool.toml"), "[cloud]\nenabled=true\ncustom=7\n");
        var inactive = new PluginJob { Root = Path.Combine(fixture, "legacy-disabled", "NexaPlayPlugin"), Steam = legacySteam,
            Config = Path.Combine(fixture, "legacy-disabled", "CloudRedirect", "config.json"), Payload = package.Directory, Desired = new() { Enabled = false } };
        var inactiveEngine = new PluginEngine(() => false, (_, _) => throw new Exception("Disabled cloud invoked deploy"), (_, _) => throw new Exception("Disabled plugin invoked Defender"));
        await inactiveEngine.ApplyAsync(inactive, default);
        Check(!File.Exists(Path.Combine(legacySteam, "part1.bin")) && !File.Exists(Path.Combine(legacySteam, "cloud_redirect.dll")), "First disabled setup left adopted legacy components active");
        var disabledToml = File.ReadAllText(Path.Combine(legacySteam, "opensteamtool.toml"));
        Check(disabledToml.Contains("enabled = false") && disabledToml.Contains("custom=7"), "Legacy cloud loader not disabled or custom config lost");
    }
    private static async Task ServiceAsync(string fixture)
    {
        var payload = Package(Path.Combine(fixture, "service", "payload"));
        using var http = new HttpClient(new ReleaseHandler(payload));
        var root = Path.Combine(fixture, "service", "NexaPlayPlugin"); var steam = Path.Combine(fixture, "service", "Steam");
        Put(Path.Combine(steam, "steam.exe"), "inert");
        var calls = new List<bool>(); var clearRequests = new List<bool>(); var deny = false; var denyNormal = false; var locked = false;
        var config = Path.Combine(fixture, "service", "CloudRedirect", "config.json");
        var engine = new PluginEngine(() => false, (job, ct) =>
        {
            Put(job.Config, "{\"provider\":\"folder\",\"sync_achievements\":true,\"sync_playtime\":true,\"auto_update_dll\":true,\"show_non_steam_game\":true,\"sync_luas\":false,\"parental_ignore_playtime\":false,\"parental_bypass_playtime\":false}");
            Put(Path.Combine(job.Steam, "opensteamtool.toml"), "[cloud]\nenabled=true\n");
            var cloudSettings = JsonNode.Parse(File.ReadAllText(job.Config))!.AsObject();
            cloudSettings["auto_update_prompted"] = true;
            cloudSettings["sync_path"] = Path.Combine(job.Steam, "localcloud");
            Directory.CreateDirectory(Path.Combine(job.Steam, "localcloud")); Put(job.Config, cloudSettings.ToJsonString());
            var pin = Path.Combine(job.Steam, "cloud_redirect", "config.json");
            if (File.Exists(pin)) Put(pin, "{\"cloud_redirect\":true}");
            return Task.CompletedTask;
        }, (_, _) => Task.FromResult("Terverifikasi"));
        async Task<PluginJobResult> Run(PluginJob job, bool elevated, CancellationToken ct)
        {
            calls.Add(elevated); clearRequests.Add(job.ClearCacheOnRestart);
            if (locked) throw new IOException("fixture locked", unchecked((int)0x80070020));
            if (denyNormal && !elevated) throw new UnauthorizedAccessException();
            if (deny && elevated) throw new Win32Exception(1223);
            return await engine.ApplyAsync(job, ct);
        }
        NexaPlayPluginService New() => new(root, config, () => steam, () => false, Run, http, new TestLog());
        var service = New(); await service.CheckStartupAsync();
        Check(calls.Count == 0, "Startup check must wait until Home is ready to apply");
        await service.SetupFirstRunAsync(); await service.SetupFirstRunAsync();
        Check(calls.SequenceEqual(new[] { false }), "Initial setup must try normal permission first");
        var restarted = New(); await restarted.CheckStartupAsync(); await restarted.SetupFirstRunAsync();
        Check(calls.Count == 1 && !restarted.Status.Pending, "Healthy startup repeated maintenance");
        Put(Path.Combine(steam, "part4.bin"), "changed component");
        await restarted.CheckStartupAsync(); Check(restarted.Status.Pending, "Startup did not detect drift");
        await restarted.SetupFirstRunAsync();
        Check(calls.Count == 2 && !calls.Last() && !restarted.Status.Pending && File.ReadAllText(Path.Combine(steam, "part4.bin")) == "component 4", "Startup did not automatically repair");
        Check(!PluginEngine.NeedsApply(new() { Root = root, Steam = steam, Config = config, Payload = payload.Directory }), "Healthy plan requests Steam shutdown");
        Directory.Delete(Path.Combine(steam, "localcloud"));
        await restarted.CheckStartupAsync(); Check(restarted.Status.Pending, "Missing cloud storage directory ignored");
        await restarted.SetupFirstRunAsync(); Check(!restarted.Status.Pending && Directory.Exists(Path.Combine(steam, "localcloud")), "Missing cloud storage not automatically restored");
        Put(Path.Combine(steam, "cloud_redirect", "config.json"), "{\"cloud_redirect\":false}");
        await restarted.CheckStartupAsync(); Check(restarted.Status.Pending, "Cloud loader pin disabled externally was ignored");
        await restarted.SetupFirstRunAsync(); Check(!restarted.Status.Pending && NexaPlayPluginService.CloudSettingsReady(steam, config), "Cloud loader pin not restored");
        await restarted.SetOptionsAsync(false, true, true);
        Check(!calls.Last() && !restarted.Status.Pending, "Normal toggle unexpectedly elevated");
        Check(restarted.Status.SteamGames && restarted.Status.CloudFix && !restarted.Status.Enabled, "Master off lost child preferences");
        Check(restarted.GetLuaRoot(steam) != steam, "Disabled game routing still points to Steam");
        var count = calls.Count; await restarted.CheckStartupAsync(); await restarted.SetupFirstRunAsync();
        Check(calls.Count == count, "Startup restored intentionally disabled features");
        await restarted.CheckHealthAsync(); Check(!calls.Last() && !restarted.Status.Enabled, "Health must use normal access and retain disabled state");
        denyNormal = true; count = calls.Count;
        await restarted.SetOptionsAsync(true, true, true);
        Check(!restarted.Status.Pending && calls.Skip(count).SequenceEqual(new[] { false, true }), "Denied toggle must retry exactly once with UAC");
        denyNormal = false; locked = true; count = calls.Count;
        await restarted.CheckHealthAsync();
        Check(restarted.Status.Pending && calls.Count == count + 1 && !calls.Last(), "Locked file must not trigger elevation");
        locked = false; await restarted.CheckHealthAsync(); Check(!restarted.Status.Pending, "Retry did not recover lock failure");
        var deniedRoot = Path.Combine(fixture, "denied", "NexaPlayPlugin");
        NexaPlayPluginService Denied() => new(deniedRoot, config, () => steam, () => false, Run, http, new TestLog());
        var denied = Denied(); deny = true; denyNormal = true; count = calls.Count;
        await denied.SetupFirstRunAsync(); await denied.SetupFirstRunAsync(); await denied.CheckStartupAsync(); await denied.SetupFirstRunAsync();
        Check(calls.Skip(count).SequenceEqual(new[] { false, true }) && denied.Status.Pending && denied.Status.ElevationDeclined, "Denied UAC repeated automatically");
        Check(denied.Status.Message.Contains("dibatalkan"), "UAC denial message unclear");
        var reloadedDenied = Denied(); await reloadedDenied.SetupFirstRunAsync();
        Check(calls.Count == count + 2, "Next session repeated denied UAC");
        deny = false; await reloadedDenied.CheckHealthAsync();
        Check(!reloadedDenied.Status.Pending && !reloadedDenied.Status.ElevationDeclined, "Health did not recover deferred setup");

        // Settings toggles only persist desired state. No runner, Steam action, or UAC before Restart.
        denyNormal = false; count = calls.Count;
        var cloudHash = PluginPaths.Hash(Path.Combine(steam, "cloud_redirect.dll"));
        await restarted.StageOptionsAsync(false, true, false);
        Check(calls.Count == count && PluginPaths.Hash(Path.Combine(steam, "cloud_redirect.dll")) == cloudHash, "Staged toggle modified Steam files or ran maintenance");
        Check(restarted.Status.Pending && restarted.Status.RestartRequired && !restarted.Status.Enabled && restarted.Status.SteamGames && !restarted.Status.CloudFix, "Staged options or restart notice lost");
        var queued = New(); await queued.CheckStartupAsync(); await queued.SetupFirstRunAsync();
        Check(calls.Count == count && queued.Status.RestartRequired && !queued.Status.Enabled, "Application relaunch automatically applied a manual restart request");
        await queued.StageOptionsAsync(true, false, true);
        Check(calls.Count == count && queued.Status.Enabled && !queued.Status.SteamGames && queued.Status.CloudFix, "Multiple staged feature changes invoked maintenance");
        locked = true;
        await queued.ApplyPendingAndRestartAsync();
        Check(queued.Status.Pending && queued.Status.RestartRequired && !queued.Status.Busy && clearRequests.Last(), "Failed restart cleared pending request or dropped cache intent");
        locked = false; denyNormal = true; count = calls.Count;
        await queued.ApplyPendingAndRestartAsync();
        Check(calls.Skip(count).SequenceEqual(new[] { false, true }) && clearRequests.Skip(count).All(c => c), "Manual restart lost cache intent during elevation retry");
        Check(!queued.Status.Pending && !queued.Status.RestartRequired && !queued.Status.SteamGames && queued.Status.CloudFix, "Successful explicit restart lost options or retained reminder");
        count = calls.Count;
        await queued.StageOptionsAsync(true, false, true);
        Check(calls.Count == count && !queued.Status.RestartRequired, "Unchanged selection requested another restart");
    }

    private static async Task ManualRestartChecksAsync(string fixture)
    {
        var root = Path.Combine(fixture, "manual-restart");
        var package = Package(Path.Combine(root, "payload"));
        var steam = Path.Combine(root, "Steam"); Put(Path.Combine(steam, "steam.exe"), "inert");
        var job = new PluginJob { Root = Path.Combine(root, "NexaPlayPlugin"), Steam = steam,
            Config = Path.Combine(root, "CloudRedirect", "config.json"), Payload = package.Directory,
            Desired = new() { Enabled = false }, OperationDirectory = Path.Combine(root, "lease") };
        var engine = new PluginEngine(() => false, (_, _) => throw new Exception("Disabled fixture must not deploy"),
            (_, _) => throw new Exception("Fixture must not change Defender"));
        await engine.ApplyAsync(job, default);
        Check(!PluginEngine.NeedsApply(job), "Manual restart fixture is not already applied");
        var starts = 0;
        job.ClearCacheOnRestart = true;
        await PluginMaintenanceProcess.ExecuteAsync(job, (clear, ct) =>
        {
            Check(clear && ct.CanBeCanceled, "Manual plugin restart did not request bounded cache clear");
            using var blocked = GameOperationLease.TryEnter(job.OperationDirectory);
            Check(blocked is null, "Manual plugin restart released lease before Steam was ready");
            starts++; return Task.CompletedTask;
        }, default);
        Check(starts == 1, "Manual restart must start Steam once even when closed and no plugin changes remain");
        var failed = false;
        try { await PluginMaintenanceProcess.ExecuteAsync(job, (_, _) => throw new TimeoutException("fixture Steam not ready"), default); }
        catch (TimeoutException) { failed = true; }
        Check(failed, "Cache/start failure was swallowed by maintenance");
        using var released = GameOperationLease.TryEnter(job.OperationDirectory);
        Check(released is not null, "Failed restart retained the operation lock");
    }

    private static async Task PackageChecksAsync(string fixture)
    {
        var package = Package(Path.Combine(fixture, "packages", "payload"), 12);
        using var handler = new ReleaseHandler(package); using var http = new HttpClient(handler);
        var source = new PluginPackageSource(Path.Combine(fixture, "packages", "cache"), http);
        var installed = await source.RefreshAsync(default); installed.Verify();
        Check(installed.Managed.Count == 12, "Twelve-file release not accepted");
        var calls = handler.ZipRequests; await source.RefreshAsync(default); Check(handler.ZipRequests == calls, "Unchanged ZIP downloaded again");
        Put(Path.Combine(installed.Directory, "part0.bin"), "damaged cached component");
        var repaired = await source.RefreshAsync(default); repaired.Verify();
        Check(handler.ZipRequests == calls + 1, "Corrupt cache not downloaded again");
        await source.RefreshAsync(default); Check(handler.ZipRequests == calls + 1, "Repaired cache redownloaded on every check");
        var previousVersion = source.Cached()!.Version;
        package.Version = "1.0.1"; PluginPaths.Write(Path.Combine(package.Directory, "components-manifest.json"), package);
        handler.TamperZip = true; var downloadRejected = false;
        try { await source.RefreshAsync(default); } catch (IOException) { downloadRejected = true; }
        Check(downloadRejected && source.Cached()!.Version == previousVersion, "Bad ZIP replaced valid current package");
        Check(source.Candidate()?.Version == "1.0.1", "Verified metadata unavailable for elevated cache repair");
        Check(!Directory.EnumerateFileSystemEntries(Path.Combine(fixture, "packages", "cache", "packages")).Any(p => Path.GetFileName(p).StartsWith(".stage-")), "Rejected package left staging files");
        handler.TamperZip = false; package.Version = "1.0.0";
        foreach (var name in new[] { "../outside.bin", "C:/outside.bin", "/outside.bin", "config/settings.json", "cloud_redirect.dll", "plugins\\outside.bin", "UnRAR.exe", "bad./x" })
        {
            package.Managed[name] = new string('0', 64); var rejected = false;
            try { package.Validate(package.Directory); } catch (IOException) { rejected = true; }
            Check(rejected, "Unsafe manifest name accepted: " + name); package.Managed.Remove(name);
        }
        var serialized = JsonSerializer.Serialize(package, PluginPaths.Json);
        var duplicate = serialized.Replace("\"part0.bin\":", "\"PART0.bin\": \"" + package.Managed["part0.bin"] + "\", \"part0.bin\":");
        var duplicateRejected = false;
        try { JsonSerializer.Deserialize<PluginPackage>(duplicate, PluginPaths.Json)!.Validate(package.Directory); } catch (IOException) { duplicateRejected = true; }
        Check(duplicateRejected, "Case-insensitive ZIP path collision accepted");
        Check(source.Cached()?.Version == "1.0.0", "Invalid input destroyed current cache");
        using var tooLarge = new MemoryStream(new byte[10]); using var output = new MemoryStream();
        var bounded = false; try { await PluginPackageSource.CopyBoundedAsync(tooLarge, output, 5, default); } catch (IOException) { bounded = true; }
        Check(bounded, "Download size bound not enforced");
    }
    private sealed class TestLog : IAppLogService
    {
        public event EventHandler<string> LogAppended { add { } remove { } }
        public void Log(string message) { }
        public void Log(string category, string message) { }
        public IReadOnlyList<string> GetRecentLogs(int count = 200) => [];
        public Task<string> GetFullLogAsync() => Task.FromResult("");
        public void Clear() { }
    }
    internal sealed class ReleaseHandler : HttpMessageHandler
    {
        private readonly PluginPackage _package;
        private readonly byte[] _zip;
        internal int ZipRequests;
        internal bool TamperZip;
        internal ReleaseHandler(PluginPackage package)
        {
            _package = package;
            using var memory = new MemoryStream();
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
                foreach (var name in package.Managed.Keys.Concat(package.Bootstrap.Keys))
                { using var entry = zip.CreateEntry(name).Open(); using var input = File.OpenRead(PluginPaths.Under(package.Directory, name)); input.CopyTo(entry); }
            _zip = memory.ToArray();
            package.Package.Sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(_zip)).ToLowerInvariant();
            PluginPaths.Write(Path.Combine(package.Directory, "components-manifest.json"), package);
        }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var path = request.RequestUri!.AbsolutePath;
            byte[] bytes;
            if (path.EndsWith("/latest")) bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { draft = false, prerelease = false, assets = new[] { new { name = "components-manifest.json", browser_download_url = "https://github.com/adii83/steam-component/releases/download/1.0.0/components-manifest.json" }, new { name = "steam-components.zip", browser_download_url = "https://github.com/adii83/steam-component/releases/download/1.0.0/steam-components.zip" } } }));
            else if (path.EndsWith(".zip")) { ZipRequests++; bytes = (byte[])_zip.Clone(); if (TamperZip) bytes[^1] ^= 1; }
            else bytes = File.ReadAllBytes(Path.Combine(_package.Directory, "components-manifest.json"));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        }
    }
}
