using NexaPlay.Contracts.Services;
using NexaPlay.Core.Constants;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Models;
using System.Collections.Concurrent;
using System.Text.Json;

namespace NexaPlay.Infrastructure.Services;

/// <summary>
/// Add/Remove game script service ported from GameHub AddGameService with parity-focused flow.
/// UI/ViewModel only orchestrates state; IO and API handling stay in this service.
/// </summary>
public sealed class AddGameService : IAddGameService
{
    private readonly IAppLogService _log;
    private readonly ISteamService _steam;
    private readonly IAddGameSteamService _steamOperations;
    private readonly INexaPlayPluginService? _plugin;
    private readonly HttpClient? _http;
    private readonly string? _apiJsonPath;
    private readonly string? _downloadsRoot;
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _running = new(StringComparer.Ordinal);

    public AddGameService(IAppLogService log, ISteamService steam, IAddGameSteamService steamOperations, INexaPlayPluginService? plugin = null)
    {
        _log = log;
        _steam = steam;
        _steamOperations = steamOperations;
        _plugin = plugin;
    }

    internal AddGameService(IAppLogService log, ISteamService steam, HttpClient http, string apiJsonPath, string downloadsRoot,
        IAddGameSteamService steamOperations)
        : this(log, steam, steamOperations)
    {
        _http = http;
        _apiJsonPath = apiJsonPath;
        _downloadsRoot = downloadsRoot;
    }

    public bool IsGameInstalled(string appId)
    {
        try
        {
            if (!IsValidAppId(appId)) return false;
            var steamPath = _steam.GetSteamBasePath();
            if (string.IsNullOrWhiteSpace(steamPath)) return false;

            return LuaRoots(steamPath).Any(root => AddGameFileInstaller.LuaFolders.Any(folder =>
                File.Exists(Path.Combine(root, "config", folder, appId + ".lua")) ||
                File.Exists(Path.Combine(root, "config", folder, appId + ".lua.disabled"))));
        }
        catch
        {
            return false;
        }
    }

    public IReadOnlyList<string> ListLibraryGames()
    {
        try
        {
            var steamPath = _steam.GetSteamBasePath();
            if (string.IsNullOrWhiteSpace(steamPath)) return Array.Empty<string>();

            var files = LuaRoots(steamPath).SelectMany(root => AddGameFileInstaller.LuaFolders.Select(folder => Path.Combine(root, "config", folder)))
                .Where(Directory.Exists)
                .SelectMany(dir => new DirectoryInfo(dir).EnumerateFiles("*.lua", SearchOption.TopDirectoryOnly))
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .ThenByDescending(f => f.CreationTimeUtc)
                .Select(f => Path.GetFileNameWithoutExtension(f.Name));
            var list = files.Where(IsValidAppId).Distinct(StringComparer.Ordinal).ToList();

            LogInfo($"ListLibraryGames menemukan {list.Count} skrip LUA");
            return list;
        }
        catch (Exception ex)
        {
            LogInfo($"ListLibraryGames gagal: {ex.Message}");
            return Array.Empty<string>();
        }
    }

    public void CancelAdd(string appId)
    {
        if (string.IsNullOrWhiteSpace(appId)) return;

        if (_running.TryGetValue(appId, out var cts))
        {
            try { cts.Cancel(); } catch { }
            LogInfo($"Pembatalan Add-Game diminta appid={appId}");
        }
    }

    public Task AddGameAsync(string appId, IProgress<BypassProgressState> progress, CancellationToken ct = default)
        => Task.Run(() => AddGameCoreAsync(appId, progress, ct));

    private async Task AddGameCoreAsync(string appId, IProgress<BypassProgressState> progress, CancellationToken ct)
    {
        string? downloadedZipPath = null;
        string? downloadedProviderDir = null;
        GameOperationLease? operation = null;

        if (!IsValidAppId(appId))
        {
            progress.Report(FailedState("start", "AppID harus berupa angka"));
            return;
        }

        if (_running.ContainsKey(appId))
        {
            progress.Report(FailedState("start", "Proses sedang berjalan"));
            return;
        }

        var localCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (!_running.TryAdd(appId, localCts))
        {
            progress.Report(FailedState("start", "Tidak dapat memulai proses"));
            localCts.Dispose();
            return;
        }

        try
        {
            localCts.Token.ThrowIfCancellationRequested();
            operation = GameOperationLease.TryEnter(OperationDirectory);
            if (operation is null)
            {
                progress.Report(FailedState("start", "Proses Add/Remove/Bypass lain sedang berjalan. Tunggu sampai selesai lalu coba lagi."));
                return;
            }
            LogInfo($"Mulai Add-Game appid={appId}");
            progress.Report(new BypassProgressState
            {
                AppId = ParseAppId(appId),
                Status = BypassStatus.Pending,
                Phase = "start",
                Percent = 0,
                Message = "Starting..."
            });

            var apiJsonPath = ResolveApiJsonPath();
            if (string.IsNullOrWhiteSpace(apiJsonPath) || !File.Exists(apiJsonPath))
            {
                LogInfo("api.json tidak ditemukan");
                progress.Report(FailedState("start", "api.json tidak ditemukan"));
                return;
            }

            JsonElement apiList;
            await using (var fs = File.OpenRead(apiJsonPath))
            using (var doc = await JsonDocument.ParseAsync(fs, cancellationToken: localCts.Token))
            {
                apiList = doc.RootElement.TryGetProperty("api_list", out var list) ? list.Clone() : default;
            }

            if (apiList.ValueKind != JsonValueKind.Array)
            {
                LogInfo("Format api.json tidak valid");
                progress.Report(FailedState("start", "Format api.json tidak valid"));
                return;
            }

            var downloadsRoot = _downloadsRoot ?? Path.Combine(AppConstants.LocalAppDataPath, "GameHub", "downloads");
            Directory.CreateDirectory(downloadsRoot);

            using var ownedHttp = _http is null ? new HttpClient { Timeout = Timeout.InfiniteTimeSpan } : null;
            var http = _http ?? ownedHttp!;
            var sourceIndex = 0;
            foreach (var entry in apiList.EnumerateArray())
            {
                localCts.Token.ThrowIfCancellationRequested();
                sourceIndex++;

                if (entry.ValueKind != JsonValueKind.Object) continue;
                var enabled = !entry.TryGetProperty("enabled", out var en) || en.ValueKind == JsonValueKind.True;
                if (!enabled) continue;

                var name = entry.TryGetProperty("name", out var nm) && nm.ValueKind == JsonValueKind.String ? nm.GetString() ?? "unknown" : "unknown";
                var urlTemplate = entry.TryGetProperty("url", out var ut) && ut.ValueKind == JsonValueKind.String ? ut.GetString() ?? string.Empty : string.Empty;
                var successCode = entry.TryGetProperty("success_code", out var sc) ? sc : default;
                var unavailableCode = entry.TryGetProperty("unavailable_code", out var uc) && uc.ValueKind == JsonValueKind.Number && uc.TryGetInt32(out var uci) ? uci : 404;
                var sourceLabel = $"sumber #{sourceIndex}";
                var url = urlTemplate.Replace("<appid>", appId, StringComparison.Ordinal).Replace("{appid}", appId, StringComparison.Ordinal);
                var preparePayload = entry.TryGetProperty("lua_processing", out var processing);
                string? attemptDir = null;

                LogInfo($"Coba unduh dari {sourceLabel} ({name}) url={RedactUrl(url)}");
                try
                {
                    if (!Uri.TryCreate(url, UriKind.Absolute, out var sourceUri) ||
                        (sourceUri.Scheme != "https" && sourceUri.Scheme != "http") || !string.IsNullOrEmpty(sourceUri.UserInfo))
                        throw new InvalidDataException("Alamat sumber API tidak valid.");
                    var mode = preparePayload
                        ? AddGamePayloadBuilder.ResolveMode(processing.GetString() ?? "auto", url)
                        : null;
                    using var downloadCts = CancellationTokenSource.CreateLinkedTokenSource(localCts.Token);
                    downloadCts.CancelAfter(TimeSpan.FromSeconds(preparePayload ? 135 : 30));
                    using var req = new HttpRequestMessage(HttpMethod.Get, url);
                    req.Headers.UserAgent.ParseAdd(preparePayload ? "Project-Lightning" : "luatools-v61-stplugin-hoe");
                    req.Headers.TryAddWithoutValidation("Accept", "application/zip,application/octet-stream,*/*");
                    req.Headers.TryAddWithoutValidation("Cache-Control", "no-cache");
                    req.Headers.TryAddWithoutValidation("Pragma", "no-cache");
                    using var resp = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, downloadCts.Token);
                    LogInfo($"Respon {sourceLabel} status={(int)resp.StatusCode}");

                    if (!IsSuccessStatus((int)resp.StatusCode, successCode))
                    {
                        if ((int)resp.StatusCode == unavailableCode)
                            LogInfo($"{sourceLabel} melaporkan tidak tersedia");
                        continue;
                    }

                    if (resp.Content.Headers.ContentLength > AddGamePayloadBuilder.MaxZipBytes)
                        throw new InvalidDataException("Unduhan melebihi 128 MiB.");
                    attemptDir = Path.Combine(downloadsRoot, SafeName(name), appId + "-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(attemptDir);
                    var finalPath = Path.Combine(attemptDir, appId + ".zip");
                    var outPath = preparePayload ? Path.Combine(attemptDir, "source.zip") : finalPath;

                    await using var body = await resp.Content.ReadAsStreamAsync(downloadCts.Token);
                    await using (var outFs = File.Create(outPath))
                    {
                        var total = resp.Content.Headers.ContentLength ?? 0L;
                        var read = 0L;
                        var buffer = new byte[81920];
                        var lastPct = -1;
                        var lastReport = Environment.TickCount64 - 250;

                        int n;
                        while ((n = await body.ReadAsync(buffer.AsMemory(0, buffer.Length), downloadCts.Token)) > 0)
                        {
                            read += n;
                            if (read > AddGamePayloadBuilder.MaxZipBytes)
                                throw new InvalidDataException("Unduhan melebihi 128 MiB.");
                            await outFs.WriteAsync(buffer.AsMemory(0, n), downloadCts.Token);

                            if (total > 0)
                            {
                                var pct = (int)Math.Clamp(read * 100.0 / total, 0, 100);
                                if (pct >= lastPct + 5)
                                {
                                    lastPct = pct;
                                    progress.Report(new BypassProgressState
                                    {
                                        AppId = ParseAppId(appId),
                                        Status = BypassStatus.Downloading,
                                        Phase = "download",
                                        Percent = pct,
                                        BytesRead = read,
                                        TotalBytes = total,
                                        Message = $"Downloading from {name}..."
                                    });
                                }
                            }
                            else if (Environment.TickCount64 - lastReport >= 250)
                            {
                                lastReport = Environment.TickCount64;
                                progress.Report(new BypassProgressState
                                {
                                    AppId = ParseAppId(appId),
                                    Status = BypassStatus.Downloading,
                                    Phase = "download",
                                    Percent = -1,
                                    BytesRead = read,
                                    TotalBytes = 0,
                                    Message = $"Downloading from {name}..."
                                });
                            }
                        }
                        if (read == 0 || (total > 0 && read != total))
                            throw new InvalidDataException("Unduhan paket belum lengkap.");
                    }

                    progress.Report(new BypassProgressState
                    {
                        AppId = ParseAppId(appId), Status = BypassStatus.Applying,
                        Phase = "validate", Percent = -1,
                        Message = preparePayload ? "Preparing files..." : "Validating..."
                    });
                    await Task.Run(() =>
                    {
                        if (preparePayload)
                            AddGamePayloadBuilder.Build(outPath, finalPath, mode!, localCts.Token);
                        AddGamePayloadBuilder.ValidateInstallable(finalPath, appId, localCts.Token);
                    }, localCts.Token);
                    if (preparePayload)
                        File.Delete(outPath);
                    downloadedZipPath = finalPath;
                    downloadedProviderDir = attemptDir;
                    attemptDir = null; // The outer finally owns the accepted payload.
                    LogInfo($"Unduhan selesai dari {sourceLabel} file={RedactPath(downloadedZipPath)}");
                    break;
                }
                catch (OperationCanceledException) when (localCts.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    LogInfo($"Gagal unduh dari {sourceLabel}: {ex.Message}");
                }
                finally
                {
                    TryCleanupDownloaded(null, attemptDir);
                }
            }

            if (string.IsNullOrWhiteSpace(downloadedZipPath) || !File.Exists(downloadedZipPath))
            {
                LogInfo("Semua API gagal atau tidak tersedia");
                progress.Report(FailedState("download", "Semua API gagal atau tidak tersedia"));
                return;
            }

            progress.Report(new BypassProgressState
            {
                AppId = ParseAppId(appId),
                Status = BypassStatus.Applying,
                Phase = "validate",
                Percent = 100,
                Message = "Validating..."
            });

            var steamPath = _steam.GetSteamBasePath();
            if (string.IsNullOrWhiteSpace(steamPath))
            {
                LogInfo("Steam tidak ditemukan saat instalasi");
                progress.Report(FailedState("install", "Steam tidak ditemukan"));
                return;
            }

            progress.Report(new BypassProgressState
            {
                AppId = ParseAppId(appId), Status = BypassStatus.Applying,
                Phase = "install", Percent = -1, Message = "Memasang Lua dan manifest..."
            });
            var luaRoot = _plugin?.GetLuaRoot(steamPath);
            _plugin?.RegisterLuaGame(steamPath, appId);
            string installedPath;
            try { installedPath = await Task.Run(() => InstallLuaFromZip(appId, downloadedZipPath, steamPath, localCts.Token, luaRoot), localCts.Token); }
            catch (Exception ex) when (OperationAccessRules.NeedsElevation(ex) && !localCts.IsCancellationRequested)
            {
                var job = new NexaPlay.Infrastructure.Platform.NativeFileJob { Mode = "add", AppId = appId, Source = downloadedZipPath,
                    Sha256 = PluginPaths.Hash(downloadedZipPath), LuaRoots = [luaRoot ?? steamPath], PluginRoot = Path.Combine(AppConstants.LocalAppDataPath, "NexaPlayPlugin") };
                operation?.Dispose(); operation = null;
                installedPath = await NexaPlay.Infrastructure.Platform.NativeFileOperations.ElevateAsync(job, steamPath, OperationDirectory, localCts.Token);
            }
            LogInfo($"Instalasi selesai file={RedactPath(installedPath)}");

            progress.Report(new BypassProgressState
            {
                AppId = ParseAppId(appId),
                Status = BypassStatus.Applied,
                Phase = "done",
                Percent = 100,
                Message = "Game ditambahkan. Silahkan Restart Steam"
            });
        }
        catch (OperationCanceledException)
        {
            LogInfo("Add-Game dibatalkan");
            progress.Report(new BypassProgressState
            {
                AppId = ParseAppId(appId),
                Status = BypassStatus.Cancelled,
                Phase = "cancel",
                Percent = 0,
                Error = "Dibatalkan",
                Message = "Cancelled."
            });
        }
        catch (Exception ex)
        {
            LogInfo($"Add-Game gagal: {ex.Message}");
            progress.Report(FailedState("error", ex.Message));
        }
        finally
        {
            TryCleanupDownloaded(downloadedZipPath, downloadedProviderDir);
            operation?.Dispose();

            if (_running.TryRemove(appId, out var removed))
            {
                try { removed.Dispose(); } catch { }
            }
            else
            {
                try { localCts.Dispose(); } catch { }
            }
        }
    }

    public Task RestartSteamAsync(CancellationToken ct = default) => Task.Run(async () =>
    {
        ct.ThrowIfCancellationRequested();
        var steamPath = _steam.GetSteamBasePath();
        if (string.IsNullOrWhiteSpace(steamPath)) throw new DirectoryNotFoundException("Steam tidak ditemukan.");
        // Manual Restart owns the entire stop/refresh/start sequence, outside Add Game.
        if (_plugin is not null && _plugin.Status.RestartRequired)
        {
            var applied = await _plugin.ApplyPendingAndRestartAsync(ct).ConfigureAwait(false);
            if (applied.Pending || applied.RestartRequired) throw new IOException(applied.Message);
            return;
        }
        await NexaPlay.Infrastructure.Platform.SteamRestartCoordinator.RestartAsync(steamPath, _steamOperations, OperationDirectory, ct).ConfigureAwait(false);
    }, ct);

    public Task<RemoveGameResult> RemoveGameAsync(string appId) => Task.Run(async () =>
    {
        if (!IsValidAppId(appId))
            return new RemoveGameResult { Success = false, Error = "AppID tidak valid." };
        GameOperationLease? operation = null;
        try
        {
            operation = GameOperationLease.TryEnter(OperationDirectory);
            if (operation is null)
                return new RemoveGameResult { Success = false, Error = "Proses Add/Remove/Bypass lain sedang berjalan. Tunggu sampai selesai." };
            var steamPath = _steam.GetSteamBasePath();
            if (string.IsNullOrWhiteSpace(steamPath))
                return new RemoveGameResult { Success = false, Error = "Steam tidak ditemukan." };
            if (IsAppManifestPresent(steamPath, appId))
                return new RemoveGameResult
                {
                    Success = false, BlockedByInstalledGame = true,
                    Error = "Game masih terinstall di Steam. Uninstall dulu dari Steam sebelum Remove Game."
                };
            try
            {
            foreach (var root in LuaRoots(steamPath))
            foreach (var folder in AddGameFileInstaller.LuaFolders)
            foreach (var name in new[] { appId + ".lua", appId + ".lua.disabled" })
            {
                var path = Path.Combine(root, "config", folder, name);
                AddGameFileInstaller.EnsureSafePath(path);
                if (File.Exists(path)) File.Delete(path);
            }
            }
            catch (Exception ex) when (OperationAccessRules.NeedsElevation(ex))
            {
                var job = new NexaPlay.Infrastructure.Platform.NativeFileJob { Mode = "remove", AppId = appId, LuaRoots = LuaRoots(steamPath).ToArray(), PluginRoot = Path.Combine(AppConstants.LocalAppDataPath, "NexaPlayPlugin") };
                operation?.Dispose(); operation = null;
                await NexaPlay.Infrastructure.Platform.NativeFileOperations.ElevateAsync(job, steamPath, OperationDirectory, default);
            }
            return new RemoveGameResult { Success = true };
        }
        catch (Exception ex)
        {
            LogInfo($"Remove-Game gagal: {ex.Message}");
            return new RemoveGameResult { Success = false, Error = "File game belum dapat dihapus. " + ex.Message };
        }
        finally { operation?.Dispose(); }
    });

    private string? OperationDirectory => _downloadsRoot is null ? null :
        Path.Combine(Path.GetDirectoryName(_downloadsRoot)!, "operation-lock");

    private IEnumerable<string> LuaRoots(string steamPath) => _plugin?.GetLuaRoots(steamPath) ?? [steamPath];

    internal static bool IsAppManifestPresent(string steamBasePath, string appId)
    {
        try
        {
            var libraries = new List<string> { steamBasePath };
            var vdf = Path.Combine(steamBasePath, "steamapps", "libraryfolders.vdf");
            if (File.Exists(vdf))
            {
                foreach (var raw in File.ReadAllLines(vdf))
                {
                    var line = raw.Trim();
                    if (!line.StartsWith("\"path\"", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var parts = line.Split('"', StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length < 2)
                        continue;

                    var path = parts[^1].Replace("\\\\", "\\", StringComparison.Ordinal).Trim();
                    if (Directory.Exists(path))
                        libraries.Add(path);
                }
            }

            foreach (var lib in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var manifest = Path.Combine(lib, "steamapps", $"appmanifest_{appId}.acf");
                if (File.Exists(manifest))
                    return true;
            }
        }
        catch
        {
            // ignore
        }

        return false;
    }

    private string? ResolveApiJsonPath()
    {
        if (_apiJsonPath is not null)
            return _apiJsonPath;
        return SelectApiJsonPath(AppContext.BaseDirectory, AppConstants.AppDataPath);
    }

    internal static string? SelectApiJsonPath(string bundledRoot, string appDataRoot)
    {
        // Ship the same ordered registry as Tools; a stale AppData copy must not override it.
        return new[]
        {
            Path.Combine(bundledRoot, "data", "api.json"),
            Path.Combine(bundledRoot, "public", "data", "api.json"),
            Path.Combine(appDataRoot, "api.json")
        }.FirstOrDefault(File.Exists);
    }

    internal static string InstallLuaFromZip(string appId, string zipPath, string steamPath, CancellationToken ct = default, string? luaRoot = null)
    {
        if (!IsValidAppId(appId)) throw new InvalidDataException("AppID tidak valid.");
        return AddGameFileInstaller.Install(appId, zipPath, steamPath, ct, luaRoot);
    }

    private static bool IsValidAppId(string appId) => appId is { Length: > 0 and <= 10 } &&
        appId.All(c => c is >= '0' and <= '9') && uint.TryParse(appId, out var value) && value > 0;

    internal static bool IsSuccessStatus(int status, JsonElement configured)
    {
        if (configured.ValueKind == JsonValueKind.String && configured.GetString() == "2xx")
            return status is >= 200 and < 300;
        return status == (configured.ValueKind == JsonValueKind.Number && configured.TryGetInt32(out var code) ? code : 200);
    }

    private static string SafeName(string name)
    {
        var chars = new List<char>(name.Length);
        foreach (var c in name)
        {
            if (char.IsLetterOrDigit(c) || c is '-' or '_' or '.')
                chars.Add(c);
        }

        return new string(chars.ToArray()).Trim('.', ' ') is { Length: > 0 } safe ? safe : "source";
    }

    private static int ParseAppId(string appId)
        => int.TryParse(appId, out var value) ? value : 0;

    private static void TryCleanupDownloaded(string? zipPath, string? providerDir)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(zipPath) && File.Exists(zipPath))
                File.Delete(zipPath);
        }
        catch { }

        try
        {
            if (!string.IsNullOrWhiteSpace(providerDir) && Directory.Exists(providerDir))
            {
                // providerDir is a private GUID directory created for this attempt.
                Directory.Delete(providerDir, recursive: true);
            }
        }
        catch { }
    }

    private static string RedactUrl(string url)
    {
        try
        {
            var uri = new Uri(url);
            return $"{uri.Scheme}://{uri.Host}/(disamarkan)";
        }
        catch
        {
            return "(url disamarkan)";
        }
    }

    private static string RedactPath(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return "(path disamarkan)";
            var fileName = Path.GetFileName(path);
            var root = Path.GetPathRoot(path);
            var prefix = string.IsNullOrWhiteSpace(root) ? string.Empty : $"{root}...\\";
            return string.IsNullOrWhiteSpace(fileName) ? "(path disamarkan)" : $"{prefix}{fileName}";
        }
        catch
        {
            return "(path disamarkan)";
        }
    }

    private void LogInfo(string message)
    {
        try { _log.Log("AddGame", message); } catch { }
    }

    private static BypassProgressState FailedState(string phase, string error) => new()
    {
        Status = BypassStatus.Failed,
        Phase = phase,
        Error = error,
        Message = error
    };
}
