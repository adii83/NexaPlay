using NexaPlay.Core.Models;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace NexaPlay.Infrastructure.Services;

internal sealed class PluginJob
{
    public string Root { get; set; } = "";
    public string Steam { get; set; } = "";
    public string Config { get; set; } = "";
    public string Payload { get; set; } = "";
    public NexaPlayPluginStatus Desired { get; set; } = new();
    public bool CheckDefender { get; set; }
    public string Nonce { get; set; } = "";
    public string OperationDirectory { get; set; } = "";
    public bool RestoreSteam { get; set; }
    public bool ClearCacheOnRestart { get; set; }
}
internal sealed class PluginJobResult
{
    public bool PackageRefreshed { get; set; }
    public bool Success { get; set; }
    public string Message { get; set; } = "Plugin belum dapat diterapkan. Pilih Cek Kesehatan.";
    public string Defender { get; set; } = "Belum diperiksa";
    public string Version { get; set; } = "";
    public string Nonce { get; set; } = "";
}
internal sealed class PluginInstalledFile
{
    public string Group { get; set; } = "shared";
    public bool Active { get; set; }
    public bool OriginalExists { get; set; }
    public string? OriginalHash { get; set; }
}
internal sealed class PluginInstallation
{
    public Dictionary<string, PluginInstalledFile> Files { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public bool CloudCaptured { get; set; }
    public JsonObject CloudOriginal { get; set; } = new();
    public string TomlOriginal { get; set; } = "";
    public JsonObject? PinOriginal { get; set; }
    public bool CloudActive { get; set; }
}
internal sealed class PluginLuaOwnership
{
    public HashSet<string> AppIds { get; set; } = new(StringComparer.Ordinal);
    internal static string PathFor(string root, string steam) => Path.Combine(root, "lua-owned", PluginPaths.SteamId(steam) + ".json");
    internal static bool ValidId(string id) => id.Length is > 0 and <= 10 && id.All(c => c is >= '0' and <= '9') && uint.TryParse(id, out var value) && value > 0;
    internal static string? IdFromFile(string name)
    {
        var id = name.EndsWith(".lua.disabled", StringComparison.OrdinalIgnoreCase) ? name[..^13] :
            name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase) ? name[..^4] : "";
        return ValidId(id) ? id : null;
    }
}

internal sealed class PluginEngine
{
    private readonly Func<bool> _steamRunning;
    private readonly Func<PluginJob, CancellationToken, Task> _deploy;
    private readonly Func<PluginJob, CancellationToken, Task<string>> _defender;
    internal PluginEngine(Func<bool> steamRunning, Func<PluginJob, CancellationToken, Task> deploy,
        Func<PluginJob, CancellationToken, Task<string>> defender)
    { _steamRunning = steamRunning; _deploy = deploy; _defender = defender; }
    internal static bool SteamRunning()
    {
        foreach (var name in new[] { "steam", "steamwebhelper", "GameOverlayUI" })
            foreach (var process in Process.GetProcessesByName(name)) using (process) { try { if (!process.HasExited) return true; } catch { return true; } }
        return false;
    }
    internal static bool NeedsApply(PluginJob job)
    {
        var installation = Path.Combine(job.Root, "installations", PluginPaths.SteamId(job.Steam));
        var statePath = Path.Combine(installation, "installation.json");
        if (!File.Exists(statePath) || File.Exists(Path.Combine(installation, "rollback", "transaction.json"))) return true;
        var state = PluginPaths.Read<PluginInstallation>(statePath);
        var package = PluginPaths.Read<PluginPackage>(Path.Combine(job.Payload, "components-manifest.json"));
        var games = job.Desired.Enabled && job.Desired.SteamGames;
        var cloud = job.Desired.Enabled && job.Desired.CloudFix;
        bool Active(string group) => group == "shared" ? games || cloud : group == "steam_games" ? games : cloud;
        if (state.CloudActive != cloud) return true;
        foreach (var (name, hash) in package.Managed.Concat(new[] { new KeyValuePair<string, string>("cloud_redirect.dll", package.Bootstrap["dll/cloud_redirect.dll"]) }))
        {
            var group = name == "cloud_redirect.dll" ? "cloud_fix" : package.Group(name);
            if (!state.Files.TryGetValue(name, out var record) || record.Active != Active(group)) return true;
            if (!Active(group)) continue;
            var file = PluginPaths.Under(job.Steam, name);
            if (!File.Exists(file) || (name == "cloud_redirect.dll" ? !NativeDll(file) : PluginPaths.Hash(file) != hash)) return true;
        }
        if (state.Files.Values.Any(record => record.Active && !Active(record.Group))) return true;
        if (cloud && !NexaPlayPluginService.CloudSettingsReady(job.Steam, job.Config)) return true;
        var owned = PluginPaths.Read<PluginLuaOwnership>(PluginLuaOwnership.PathFor(job.Root, job.Steam));
        var source = games ? PluginPaths.LuaRoot(job.Root, job.Steam) : job.Steam;
        return AddGameFileInstaller.LuaFolders.Any(folder => PluginPaths.Files(Path.Combine(source, "config", folder)).Any(file =>
            PluginLuaOwnership.IdFromFile(Path.GetFileName(file)) is { } id && owned.AppIds.Contains(id)));
    }
    internal async Task<PluginJobResult> ApplyAsync(PluginJob job, CancellationToken ct)
    {
        var root = PluginPaths.Safe(job.Root); var steam = PluginPaths.Safe(job.Steam).TrimEnd('\\');
        if (!File.Exists(PluginPaths.Under(steam, "steam.exe")) || steam == Path.GetPathRoot(steam)?.TrimEnd('\\')) throw new IOException("Steam tidak ditemukan.");
        if (_steamRunning()) throw new IOException("Tutup Steam lalu pilih Cek Kesehatan.");
        ct.ThrowIfCancellationRequested();
        var package = PluginPaths.Read<PluginPackage>(Path.Combine(PluginPaths.Safe(job.Payload), "components-manifest.json"));
        var cloud = job.Desired.Enabled && job.Desired.CloudFix;
        var games = job.Desired.Enabled && job.Desired.SteamGames;
        var shared = cloud || games;
        package.Directory = job.Payload;
        if (shared) package.Verify(); else package.Validate(job.Payload);
        var configPath = PluginPaths.Safe(job.Config);
        var config = cloud ? ReadObject(configPath) : new JsonObject();
        if (cloud && config["provider"] is JsonValue provider && provider.GetValue<string>() is not ("local" or "folder"))
            throw new IOException("Penyimpanan cloud bukan mode lokal. Pengaturan lama dipertahankan.");
        Directory.CreateDirectory(root);
        using var engineLock = new FileStream(Path.Combine(root, "maintenance.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var installationRoot = Path.Combine(root, "installations", PluginPaths.SteamId(steam));
        Directory.CreateDirectory(installationRoot);
        using var transaction = new PluginFileTransaction(Path.Combine(installationRoot, "rollback"), steam, root, configPath, configPath + ".cloudredirect.bak");
        var statePath = Path.Combine(installationRoot, "installation.json");
        var state = PluginPaths.Read<PluginInstallation>(statePath);
        var originalRoot = Path.Combine(installationRoot, "original");
        var disabledRoot = Path.Combine(installationRoot, "disabled");
        var defender = job.CheckDefender ? await _defender(job, ct) : "Belum diperiksa";
        var adoptedCloudActive = false;
        bool Active(string group) => group switch { "shared" => shared, "steam_games" => games, "cloud_fix" => cloud, _ => throw new IOException("Kelompok plugin tidak valid.") };
        var wanted = package.Managed.ToDictionary(p => p.Key, p => (Hash: p.Value, Source: PluginPaths.Under(package.Directory, p.Key), Group: package.Group(p.Key)), StringComparer.OrdinalIgnoreCase);
        wanted["cloud_redirect.dll"] = (package.Bootstrap["dll/cloud_redirect.dll"], PluginPaths.Under(package.Directory, "dll/cloud_redirect.dll"), "cloud_fix");
        // Keep the original baseline once; disabled backups capture the latest active bytes.
        foreach (var name in wanted.Keys.Concat(state.Files.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToArray())
        {
            ct.ThrowIfCancellationRequested();
            var target = PluginPaths.Under(steam, name);
            if (!state.Files.TryGetValue(name, out var record))
            {
                var exists = File.Exists(target);
                // Adopt matching components from Tools/earlier installations. Restoring
                // an identical baseline would leave the plugin active after master-off.
                var owned = exists && (PluginPaths.Hash(target).Equals(wanted[name].Hash, StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("cloud_redirect.dll", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && NativeDll(target) && HasOpenSteamToolMarker(target));
                record = new() { Group = wanted[name].Group, OriginalExists = exists && !owned, Active = owned };
                if (owned && name.Equals("cloud_redirect.dll", StringComparison.OrdinalIgnoreCase)) adoptedCloudActive = true;
                if (record.OriginalExists)
                {
                    record.OriginalHash = PluginPaths.Hash(target);
                    transaction.Copy(target, PluginPaths.Under(originalRoot, name));
                }
                state.Files[name] = record;
            }
            if (wanted.TryGetValue(name, out var item)) record.Group = item.Group;
            // Dropping an entry from a newer manifest is not permission to delete it.
            // Keep the ownership record so an explicit feature disable can restore it.
            if (!wanted.ContainsKey(name) && Active(record.Group)) continue;
            var shouldRun = wanted.ContainsKey(name) && Active(record.Group);
            var original = PluginPaths.Under(originalRoot, name);
            var disabled = PluginPaths.Under(disabledRoot, name);
            if (shouldRun)
            {
                var source = item.Source;
                if (name.Equals("cloud_redirect.dll", StringComparison.OrdinalIgnoreCase))
                {
                    if (File.Exists(target) && NativeDll(target)) { record.Active = true; continue; }
                    if (File.Exists(disabled) && NativeDll(disabled)) source = disabled;
                }
                if (!File.Exists(target) || !string.Equals(PluginPaths.Hash(target), PluginPaths.Hash(source), StringComparison.OrdinalIgnoreCase))
                    transaction.Copy(source, target);
                record.Active = true;
            }
            else if (record.Active)
            {
                if (File.Exists(target)) transaction.Copy(target, disabled);
                if (record.OriginalExists)
                {
                    if (!File.Exists(original) || PluginPaths.Hash(original) != record.OriginalHash) throw new IOException("Backup asli plugin tidak lengkap.");
                    transaction.Copy(original, target);
                }
                else transaction.Delete(target);
                record.Active = false;
            }
        }
        var ownershipPath = PluginLuaOwnership.PathFor(root, steam);
        var ownership = PluginPaths.Read<PluginLuaOwnership>(ownershipPath);
        if (ownership.AppIds.Count > 20000 || ownership.AppIds.Any(id => !PluginLuaOwnership.ValidId(id))) throw new IOException("Daftar Lua plugin tidak valid.");
        // Legacy Tools/NexaPlay write the same Lua to both destinations. Adopt only
        // matching numeric pairs; single-folder/unknown third-party files stay put.
        var legacyFirst = PluginPaths.Under(steam, "config/stplug-in");
        var legacySecond = PluginPaths.Under(steam, "config/lua");
        foreach (var file in PluginPaths.Files(legacyFirst))
        {
            if (!string.Equals(Path.GetDirectoryName(file), legacyFirst, StringComparison.OrdinalIgnoreCase)) continue;
            var name = Path.GetFileName(file); var id = PluginLuaOwnership.IdFromFile(name);
            var other = PluginPaths.Under(legacySecond, name);
            if (id is not null && !ownership.AppIds.Contains(id) && new FileInfo(file).Length <= 1024 * 1024 &&
                File.Exists(other) && new FileInfo(other).Length == new FileInfo(file).Length && PluginPaths.Hash(file) == PluginPaths.Hash(other)) ownership.AppIds.Add(id);
        }
        transaction.Write(ownershipPath, JsonSerializer.Serialize(ownership, PluginPaths.Json));
        foreach (var folder in AddGameFileInstaller.LuaFolders.Select(n => "config/" + n))
        {
            var activeDirectory = PluginPaths.Under(steam, folder);
            var suspendedDirectory = PluginPaths.Under(PluginPaths.LuaRoot(root, steam), folder);
            var from = games ? suspendedDirectory : activeDirectory;
            var to = games ? activeDirectory : suspendedDirectory;
            foreach (var source in PluginPaths.Files(from).ToArray())
            {
                ct.ThrowIfCancellationRequested();
                var relative = Path.GetRelativePath(from, source).Replace('\\', '/');
                var appId = PluginLuaOwnership.IdFromFile(relative);
                if (appId is null || !ownership.AppIds.Contains(appId)) continue;
                var target = PluginPaths.Under(to, relative);
                if (File.Exists(target) && PluginPaths.Hash(target) != PluginPaths.Hash(source))
                    transaction.Copy(target, PluginPaths.Under(Path.Combine(installationRoot, "conflicts", Guid.NewGuid().ToString("N")), folder + "/" + relative));
                transaction.Copy(source, target); transaction.Delete(source);
            }
        }
        var toml = PluginPaths.Under(steam, "opensteamtool.toml");
        var pinPath = PluginPaths.Under(steam, "cloud_redirect/config.json");
        if (cloud)
        {
            if (!state.CloudCaptured)
            {
                state.CloudOriginal = (JsonObject)config.DeepClone(); state.TomlOriginal = File.Exists(toml) ? File.ReadAllText(toml) : "";
                state.PinOriginal = File.Exists(pinPath) ? ReadObject(pinPath) : null; state.CloudCaptured = true;
            }
            foreach (var path in new[] { configPath, toml, pinPath }) { transaction.Track(path); transaction.Track(path + ".cloudredirect.bak"); }
            await _deploy(job, ct);
            state.CloudActive = true;
        }
        else if (state.CloudActive || adoptedCloudActive)
        {
            if (state.CloudActive)
            {
                var current = ReadObject(configPath);
                foreach (var key in CloudKeys)
                    if (state.CloudOriginal.TryGetPropertyValue(key, out var value)) current[key] = value?.DeepClone(); else current.Remove(key);
                if (current.Count == 0) transaction.Delete(configPath); else transaction.Write(configPath, current.ToJsonString(PluginPaths.Json));
            }
            if (File.Exists(toml))
            {
                var text = PluginPaths.ReadText(toml, 1024 * 1024);
                var section = CloudSection.Match(text).Value;
                var hasOtherSettings = section.Split('\n').Skip(1).Any(line => !string.IsNullOrWhiteSpace(line) &&
                    !line.TrimStart().StartsWith('#') && !Regex.IsMatch(line, @"^\s*enabled\s*=", RegexOptions.IgnoreCase));
                var removeCreatedSection = state.CloudCaptured && !CloudSection.IsMatch(state.TomlOriginal) && !hasOtherSettings;
                var replacement = removeCreatedSection ? "" : Regex.Replace(section, @"(?im)^\s*enabled\s*=[^\r\n]*", "enabled = false");
                if (!removeCreatedSection && section.Length > 0 && !Regex.IsMatch(section, @"(?im)^\s*enabled\s*=")) replacement += "\nenabled = false\n";
                var restored = section.Length > 0 ? CloudSection.Replace(text, _ => replacement, 1) : text;
                if (string.IsNullOrWhiteSpace(restored)) transaction.Delete(toml); else transaction.Write(toml, restored);
            }
            if (File.Exists(pinPath))
            {
                var pin = ReadObject(pinPath);
                if (pin.ContainsKey("cloud_redirect")) pin["cloud_redirect"] = false;
                transaction.Write(pinPath, pin.ToJsonString(PluginPaths.Json));
            }
            state.CloudActive = false;
        }
        if (_steamRunning()) throw new IOException("Steam terbuka saat penerapan. Tutup Steam lalu coba kembali.");
        transaction.Copy(Path.Combine(job.Payload, "components-manifest.json"), Path.Combine(installationRoot, "applied-package", "components-manifest.json"));
        transaction.Write(statePath, JsonSerializer.Serialize(state, PluginPaths.Json));
        transaction.Commit();
        return new() { Success = true, Version = package.Version, Nonce = job.Nonce, Defender = defender,
            Message = job.Desired.Enabled ? "Plugin siap digunakan." : "Plugin dinonaktifkan." };
    }
    internal static readonly string[] CloudKeys = ["provider", "sync_path", "auto_update_dll", "auto_update_prompted", "sync_achievements", "sync_playtime", "sync_luas", "show_non_steam_game", "parental_ignore_playtime", "parental_bypass_playtime"];
    private static readonly Regex CloudSection = new(@"(?ims)^\s*\[\s*cloud\s*\][^\r\n]*(?:\r?\n|$).*?(?=^\s*\[|\z)", RegexOptions.Compiled);
    private static JsonObject ReadObject(string path)
    {
        if (!File.Exists(PluginPaths.Safe(path))) return new();
        if (new FileInfo(path).Length > 1024 * 1024) throw new IOException("Pengaturan cloud terlalu besar. File lama dipertahankan.");
        return JsonNode.Parse(File.ReadAllText(path)) as JsonObject ?? throw new IOException("Pengaturan cloud tidak valid. File lama dipertahankan.");
    }
    internal static bool NativeDll(string path)
    {
        using var stream = File.OpenRead(PluginPaths.Safe(path));
        if (stream.Length < 1024) return false;
        using var reader = new BinaryReader(stream);
        if (reader.ReadUInt16() != 0x5a4d) return false;
        stream.Position = 60; var offset = reader.ReadInt32();
        if (offset < 64 || offset > stream.Length - 24) return false;
        stream.Position = offset;
        if (reader.ReadUInt32() != 0x4550 || reader.ReadUInt16() != 0x8664) return false;
        stream.Position = offset + 22; return (reader.ReadUInt16() & 0x2000) != 0;
    }
    private static bool HasOpenSteamToolMarker(string path)
    {
        using var stream = File.OpenRead(path);
        var buffer = new byte[81920]; var tail = ""; var total = 0; int read;
        while ((read = stream.Read(buffer)) > 0 && (total += read) <= 64 * 1024 * 1024)
        {
            var text = tail + System.Text.Encoding.ASCII.GetString(buffer, 0, read);
            if (text.Contains("OpenSteamTool", StringComparison.Ordinal)) return true;
            tail = text[^Math.Min(16, text.Length)..];
        }
        return false;
    }
}
