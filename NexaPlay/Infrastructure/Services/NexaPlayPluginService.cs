using NexaPlay.Contracts.Services;
using NexaPlay.Core.Constants;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Platform;
using System.Net.Http;

namespace NexaPlay.Infrastructure.Services;

public sealed class NexaPlayPluginService : INexaPlayPluginService
{
    internal const int SetupRevision = 1;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _root;
    private readonly string _config;
    private readonly string _operationDirectory;
    private readonly Func<string?> _steam;
    private readonly Func<bool> _steamRunning;
    private readonly Func<PluginJob, bool, CancellationToken, Task<PluginJobResult>> _run;
    private readonly PluginPackageSource _packages;
    private readonly IAppLogService _log;
    private bool _loaded;
    private bool _updateVerified;
    private bool _preview = false;
    public NexaPlayPluginStatus Status { get; private set; } = new();
    public event Action? Changed;
    public NexaPlayPluginService(ISteamService steam, IAppLogService log)
        : this(DefaultRoot(),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CloudRedirect", "config.json"),
            steam.GetSteamBasePath, () => steam.GetSteamBasePath() is { } root && AddGameSteamService.IsRunning(root), PluginMaintenanceProcess.RunAsync,
            new HttpClient { Timeout = TimeSpan.FromSeconds(30) }, log, AppConstants.AppDataPath)
    {
#if DEBUG
        _preview = !_root.Equals(Path.Combine(AppConstants.LocalAppDataPath, "NexaPlayPlugin"), StringComparison.OrdinalIgnoreCase);
#endif
    }
    private static string DefaultRoot()
    {
#if DEBUG
        // UI smoke tests isolate plugin preferences without changing license/catalog profiles.
        var preview = Environment.GetEnvironmentVariable("NEXAPLAY_PLUGIN_PREVIEW");
        if (!string.IsNullOrWhiteSpace(preview))
        {
            var full = PluginPaths.Safe(preview).TrimEnd('\\');
            if (Path.GetDirectoryName(full)?.Equals(Path.GetTempPath().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) == true &&
                Path.GetFileName(full).StartsWith("nexaplay-plugin-preview-", StringComparison.Ordinal) && File.Exists(Path.Combine(full, "preview.marker")))
                return Path.Combine(full, "NexaPlayPlugin");
        }
#endif
        return Path.Combine(AppConstants.LocalAppDataPath, "NexaPlayPlugin");
    }
    internal NexaPlayPluginService(string root, string config, Func<string?> steam, Func<bool> steamRunning,
        Func<PluginJob, bool, CancellationToken, Task<PluginJobResult>> run, HttpClient http, IAppLogService log, string? operationDirectory = null)
    { _root = root; _config = config; _steam = steam; _steamRunning = steamRunning; _run = run; _packages = new(root, http); _log = log; _operationDirectory = operationDirectory ?? Path.Combine(root, "operation-lock"); }
    private void Load()
    {
        if (_loaded) return;
        Status = PluginPaths.Read<NexaPlayPluginStatus>(Path.Combine(_root, "settings.json")); _loaded = true;
    }
    private void Publish(NexaPlayPluginStatus status, bool save = true)
    {
        if (save) PluginPaths.Write(Path.Combine(_root, "settings.json"), status with { Busy = false });
        Status = status; Changed?.Invoke();
    }
    public string GetLuaRoot(string steamPath)
    {
        // Also works before the startup worker has loaded the preferences.
        var state = _loaded ? Status : PluginPaths.Read<NexaPlayPluginStatus>(Path.Combine(_root, "settings.json"));
        return state.Enabled && state.SteamGames ? steamPath : PluginPaths.LuaRoot(_root, steamPath);
    }
    public IReadOnlyList<string> GetLuaRoots(string steamPath) => [steamPath, PluginPaths.LuaRoot(_root, steamPath)];
    public void RegisterLuaGame(string steamPath, string appId)
    {
        if (!PluginLuaOwnership.ValidId(appId)) throw new IOException("AppID tidak valid.");
        var path = PluginLuaOwnership.PathFor(_root, steamPath);
        var owned = PluginPaths.Read<PluginLuaOwnership>(path);
        owned.AppIds.Add(appId); PluginPaths.Write(path, owned);
    }
    public Task CheckStartupAsync(CancellationToken ct = default) => Task.Run(async () =>
    {
        await _gate.WaitAsync(ct);
        try
        {
            Load();
            if (_preview || Status.RestartRequired) return;
            var steam = _steam();
            var package = _packages.Cached();
            if (package is null && !string.IsNullOrWhiteSpace(steam))
            {
                var applied = Path.Combine(_root, "installations", PluginPaths.SteamId(steam), "applied-package", "components-manifest.json");
                if (File.Exists(applied)) { package = PluginPaths.Read<PluginPackage>(applied); package.Validate(_root); }
            }
            var missing = !string.IsNullOrEmpty(Status.SteamPath) && !string.Equals(Status.SteamPath, steam, StringComparison.OrdinalIgnoreCase);
            if (!Status.Pending && Status.SetupRevision == SetupRevision && !string.IsNullOrWhiteSpace(steam) && Status.Enabled)
            {
                if (package is not null && (Status.SteamGames || Status.CloudFix))
                    missing |= InspectManaged(package, steam);
                if (Status.CloudFix)
                {
                    var dll = PluginPaths.Under(steam, "cloud_redirect.dll");
                    missing |= !File.Exists(dll) || !PluginEngine.NativeDll(dll) || !CloudSettingsReady(steam, _config);
                }
            }
            if (missing) Publish(Status with { Pending = true, Message = Status.ElevationDeclined ? Status.Message : "Perlu perbaikan." });
            await LatestAsync(false, ct);
            if (Status.LatestVersion.Length > 0 && Status.LatestVersion != Status.InstalledVersion)
                Publish(Status with { Pending = true, Message = Status.ElevationDeclined ? Status.Message : "Pembaruan siap diterapkan." });
            // Application runs after Home is ready through SetupFirstRunAsync.
        }
        catch (Exception ex) { _log.Log("Plugin", "Startup check: " + ex.GetType().Name); Publish(Status with { Pending = true, Message = "Plugin belum dapat diperiksa. Pilih Cek Kesehatan." }, false); }
        finally { _gate.Release(); }
    }, ct);
    private bool InspectManaged(PluginPackage package, string steam)
    {
        var path = Path.Combine(_root, "probes", PluginPaths.SteamId(steam) + ".json");
        Dictionary<string, PluginProbe> previous;
        try { previous = PluginPaths.Read<Dictionary<string, PluginProbe>>(path); } catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException) { previous = new(); }
        var updated = new Dictionary<string, PluginProbe>(StringComparer.OrdinalIgnoreCase); var missing = false;
        foreach (var (name, expected) in package.Managed)
        {
            if (package.Group(name) == "steam_games" && !Status.SteamGames || package.Group(name) == "cloud_fix" && !Status.CloudFix) continue;
            var file = new FileInfo(PluginPaths.Under(steam, name));
            if (!file.Exists) { missing = true; continue; }
            if (name.Equals("cloud_redirect.dll", StringComparison.OrdinalIgnoreCase) && PluginEngine.NativeDll(file.FullName)) continue;
            var stamp = file.LastWriteTimeUtc.Ticks;
            var hash = previous.TryGetValue(name, out var probe) && probe.Length == file.Length && probe.Stamp == stamp ? probe.Hash : PluginPaths.Hash(file.FullName);
            updated[name] = new() { Length = file.Length, Stamp = stamp, Hash = hash };
            missing |= !string.Equals(hash, expected, StringComparison.OrdinalIgnoreCase);
        }
        PluginPaths.Write(path, updated);
        return missing;
    }
    internal static bool CloudSettingsReady(string steam, string configPath)
    {
        if (!File.Exists(configPath) || !File.Exists(PluginPaths.Under(steam, "opensteamtool.toml"))) return false;
        using var config = System.Text.Json.JsonDocument.Parse(PluginPaths.ReadText(configPath, 1024 * 1024));
        var root = config.RootElement;
        if (!root.TryGetProperty("provider", out var provider) || provider.ValueKind != System.Text.Json.JsonValueKind.String || provider.GetString() is not ("folder" or "local")) return false;
        if (!root.TryGetProperty("auto_update_prompted", out var prompted) || prompted.ValueKind is not (System.Text.Json.JsonValueKind.True or System.Text.Json.JsonValueKind.False)) return false;
        if (provider.GetString() == "folder")
        {
            if (!root.TryGetProperty("sync_path", out var path) || path.ValueKind != System.Text.Json.JsonValueKind.String ||
                path.GetString() is not { Length: > 0 } directory || !Path.IsPathFullyQualified(directory) ||
                directory.StartsWith("\\\\", StringComparison.Ordinal) || !Directory.Exists(directory)) return false;
        }
        foreach (var key in new[] { "sync_achievements", "sync_playtime", "auto_update_dll", "show_non_steam_game" })
            if (!root.TryGetProperty(key, out var value) || value.ValueKind != System.Text.Json.JsonValueKind.True) return false;
        foreach (var key in new[] { "sync_luas", "parental_ignore_playtime", "parental_bypass_playtime" })
            if (!root.TryGetProperty(key, out var value) || value.ValueKind != System.Text.Json.JsonValueKind.False) return false;
        var toml = PluginPaths.ReadText(PluginPaths.Under(steam, "opensteamtool.toml"), 1024 * 1024);
        var pinPath = PluginPaths.Under(steam, "cloud_redirect/config.json");
        if (File.Exists(pinPath))
        {
            using var pin = System.Text.Json.JsonDocument.Parse(PluginPaths.ReadText(pinPath, 1024 * 1024));
            if (pin.RootElement.TryGetProperty("cloud_redirect", out var toggle) && toggle.ValueKind != System.Text.Json.JsonValueKind.True) return false;
        }
        var section = System.Text.RegularExpressions.Regex.Match(toml, @"(?ims)^\s*\[\s*cloud\s*\][^\r\n]*(?:\r?\n|$).*?(?=^\s*\[|\z)").Value;
        return System.Text.RegularExpressions.Regex.IsMatch(section, @"(?im)^\s*enabled\s*=\s*true\s*(?:#.*)?$");
    }
    private sealed class PluginProbe { public long Length { get; set; } public long Stamp { get; set; } public string Hash { get; set; } = ""; }
    private async Task<PluginPackage?> LatestAsync(bool force, CancellationToken ct)
    {
        var cached = _packages.Cached();
        if (!force && Status.LastUpdateCheck is { } last && DateTimeOffset.UtcNow - last < TimeSpan.FromHours(6)) return cached;
        Publish(Status with { LastUpdateCheck = DateTimeOffset.UtcNow });
        _updateVerified = false;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(force ? 60 : 8));
        try
        {
            var latest = await _packages.RefreshAsync(timeout.Token);
            _updateVerified = true;
            var update = Status.InstalledVersion.Length > 0 && latest.Version != Status.InstalledVersion;
            Publish(Status with { LatestVersion = latest.Version, Message = update && !Status.ElevationDeclined ? "Pembaruan tersedia." : Status.Message });
            return latest;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { _log.Log("Plugin", "Package refresh timeout; existing installation retained."); return cached ?? _packages.Candidate(); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        { _log.Log("Plugin", "Package refresh: " + ex.GetType().Name); return cached ?? _packages.Candidate(); }
    }
    public Task SetupFirstRunAsync(CancellationToken ct = default) => Task.Run(async () =>
    {
        await _gate.WaitAsync(ct);
        try
        {
            Load();
            if (_preview || Status.RestartRequired || Status.ElevationDeclined || Status.SetupRevision >= SetupRevision && !Status.Pending) return;
            Publish(Status with { SetupAttempted = true, AttemptedRevision = SetupRevision, Pending = true });
            await ApplyAsync(false, false, ct);
        }
        catch (Exception ex) { Failed(ex); }
        finally { _gate.Release(); }
    }, ct);
    public Task<NexaPlayPluginStatus> StageOptionsAsync(bool enabled, bool steamGames, bool cloudFix, CancellationToken ct = default) => Task.Run(async () =>
    {
        await _gate.WaitAsync(ct);
        try
        {
            Load();
            if (Status.Enabled == enabled && Status.SteamGames == steamGames && Status.CloudFix == cloudFix) return Status;
            Publish(Status with { Enabled = enabled, SteamGames = steamGames, CloudFix = cloudFix,
                Pending = true, RestartRequired = true, Message = "Pengaturan plugin disimpan." });
            return Status;
        }
        finally { _gate.Release(); }
    }, ct);
    public Task<NexaPlayPluginStatus> ApplyPendingAndRestartAsync(CancellationToken ct = default) => Task.Run(async () =>
    {
        await _gate.WaitAsync(ct);
        try
        {
            Load();
            if (_preview) { Publish(Status with { Pending = false, RestartRequired = false, Message = "Pratinjau restart selesai." }); return Status; }
            await ApplyAsync(false, false, ct, restartWithCache: true);
            return Status;
        }
        catch (Exception ex) { Failed(ex); return Status; }
        finally { _gate.Release(); }
    }, ct);
    public Task<NexaPlayPluginStatus> SetOptionsAsync(bool enabled, bool steamGames, bool cloudFix, CancellationToken ct = default) => Task.Run(async () =>
    {
        await _gate.WaitAsync(ct);
        try
        {
            Load(); Publish(Status with { Enabled = enabled, SteamGames = steamGames, CloudFix = cloudFix, ElevationDeclined = false, Pending = true, Message = "Memproses…" });
            if (_preview) { Publish(Status with { Pending = false, RestartRequired = false, Message = "Pratinjau pengaturan." }); return Status; }
            await ApplyAsync(false, false, ct); return Status;
        }
        catch (Exception ex) { Failed(ex); return Status; }
        finally { _gate.Release(); }
    }, ct);
    public Task<NexaPlayPluginStatus> CheckHealthAsync(CancellationToken ct = default) => Task.Run(async () =>
    {
        await _gate.WaitAsync(ct);
        try { Load(); if (_preview) return Status; Publish(Status with { ElevationDeclined = false }); await ApplyAsync(false, true, ct); return Status; }
        catch (Exception ex) { Failed(ex); return Status; }
        finally { _gate.Release(); }
    }, ct);
    private async Task ApplyAsync(bool elevated, bool refresh, CancellationToken ct, bool restartWithCache = false)
    {
        Publish(Status with { Busy = true, Message = "Memproses…" }, false);
        var steam = _steam();
        if (string.IsNullOrWhiteSpace(steam)) throw new IOException("Steam tidak ditemukan.");
        var package = refresh ? await LatestAsync(true, ct) : _packages.Cached() ?? await LatestAsync(true, ct);
        var active = Status.Enabled && (Status.SteamGames || Status.CloudFix);
        if (package is null && !active)
        {
            var fallback = Path.Combine(_root, "installations", PluginPaths.SteamId(steam), "applied-package");
            if (File.Exists(Path.Combine(fallback, "components-manifest.json")))
            { package = PluginPaths.Read<PluginPackage>(Path.Combine(fallback, "components-manifest.json")); package.Directory = fallback; }
        }
        if (package is null) { Publish(Status with { Busy = false, Pending = true, Message = "Paket plugin belum tersedia. Periksa koneksi lalu Cek Kesehatan." }); return; }
        package.Validate(package.Directory);
        // Runner owns the cross-process lease. Release it before retrying with UAC.
        var job = new PluginJob { Root = _root, Steam = steam, Config = _config, Payload = package.Directory,
            Desired = Status with { Busy = false }, CheckDefender = true, Nonce = Guid.NewGuid().ToString("N"), OperationDirectory = _operationDirectory,
            ClearCacheOnRestart = restartWithCache };
        PluginJobResult result;
        var inspected = false;
        try { job.RestoreSteam = _steamRunning(); inspected = true; result = await _run(job, false, ct); }
        catch (Exception ex) when (OperationAccessRules.NeedsElevation(ex) && !ct.IsCancellationRequested)
        { elevated = true; if (!inspected) job.RestoreSteam = true; result = await _run(job, true, ct); }
        _updateVerified |= result.PackageRefreshed;
        Publish(Status with { Busy = false, Pending = !result.Success, RestartRequired = !result.Success && Status.RestartRequired,
            SetupAttempted = true, ElevationDeclined = false,
            SetupRevision = result.Success ? SetupRevision : Status.SetupRevision,
            SteamPath = result.Success ? steam : Status.SteamPath,
            InstalledVersion = result.Success ? result.Version : Status.InstalledVersion,
            LatestVersion = result.Success && result.PackageRefreshed ? result.Version : Status.LatestVersion,
            Defender = result.Defender,
            Message = result.Success && result.Defender == "Belum dapat diverifikasi" ? "Plugin siap. Defender belum dapat diverifikasi." :
                result.Success && refresh && !_updateVerified ? "Plugin siap. Pembaruan belum dapat diperiksa." : result.Message });
    }
    private void Failed(Exception ex)
    {
        _log.Log("Plugin", "Operation failed: " + ex.GetType().Name + ": " + ex.Message);
        Publish(Status with { Busy = false, Pending = true, ElevationDeclined = ex is System.ComponentModel.Win32Exception { NativeErrorCode: 1223 } || Status.ElevationDeclined,
            Message = ex.Message == "Steam tidak ditemukan." ? ex.Message : PluginMaintenanceProcess.PluginFailureMessage(ex) }, _loaded);
    }
}
