using NexaPlay.Contracts.Services;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Models;
using System.Diagnostics;
using System.Security.Principal;
using System.Text.RegularExpressions;

namespace NexaPlay.Infrastructure.Services;

public sealed class BypassExecutionService : IBypassExecutionService
{
    private readonly ISteamService _steam;
    private readonly IBypassSteamService _sync;
    private readonly IAppLogService _log;
    private readonly BypassArchiveDownloader _downloader;
    private readonly Func<bool> _administrator;
    private readonly Func<string, Task> _exclude;
    private readonly string _workRoot;
    private readonly string? _operationDirectory;
    private readonly Func<FixEntry, Func<CancellationToken, Task<string?>>, IProgress<BypassProgressState>, CancellationToken, Task<BypassRunResult>>? _elevate;

    public BypassExecutionService(IAppLogService log, ISteamService steam, IBypassSteamService sync, IWindowsDefenderService defender)
        : this(log, steam, sync, new HttpClient { Timeout = TimeSpan.FromSeconds(45) },
            Path.Combine(Path.GetTempPath(), "NexaPlayBypass"), IsAdministrator, async path =>
            {
                var result = await defender.EnsurePathExcludedAsync(path).ConfigureAwait(false);
                if (!result.Success && !result.DefenderMissing)
                    throw new IOException("Pengecualian Defender belum dapat diterapkan. Periksa izin atau kebijakan Windows Security.");
            }, isolated: false)
    { _elevate = (entry, path, progress, ct) => NexaPlay.Infrastructure.Platform.NativeOperationWorker.RunBypassAsync(entry, path, steam.GetSteamBasePath(), progress, ct); }

    internal BypassExecutionService(IAppLogService log, ISteamService steam, IBypassSteamService sync, HttpClient http,
        string workRoot, Func<bool> administrator, Func<string, Task> exclude, bool isolated = true,
        Func<FixEntry, Func<CancellationToken, Task<string?>>, IProgress<BypassProgressState>, CancellationToken, Task<BypassRunResult>>? elevate = null, string? operationDirectory = null)
    { _log = log; _steam = steam; _sync = sync; _downloader = new(http); _workRoot = workRoot; _administrator = administrator; _exclude = exclude;
      _operationDirectory = operationDirectory ?? (isolated ? Path.Combine(workRoot, "operation-lock") : null); _elevate = elevate; }

    public Task<string?> FindGamePathAsync(FixEntry entry, CancellationToken ct = default) =>
        Task.Run(() => entry.AppId > 0 && entry.EffectiveTargetAppId > 0 && !entry.IsSteamType
            ? _steam.ResolveGameInstallPath(entry.EffectiveTargetAppId) : null, ct);

    public Task<BypassRunResult> RunAsync(FixEntry entry, string gamePath, IProgress<BypassProgressState> progress, CancellationToken ct = default)
        => RunPreparedAsync(entry, _ => Task.FromResult<string?>(gamePath), progress, ct);

    public Task<BypassRunResult> RunPreparedAsync(FixEntry entry, Func<CancellationToken, Task<string?>> prepareGamePath,
        IProgress<BypassProgressState> progress, CancellationToken ct = default) => Task.Run(async () =>
    {
        ct.ThrowIfCancellationRequested();
        if (_elevate is not null) return await _elevate(entry, prepareGamePath, progress, ct);
        var path = await prepareGamePath(ct);
        return string.IsNullOrWhiteSpace(path) ? new(BypassRunOutcome.Cancelled, "Proses dibatalkan.") : await RunCoreAsync(entry, path, progress, ct);
    }, ct);

    private async Task<BypassRunResult> RunCoreAsync(FixEntry entry, string gamePath, IProgress<BypassProgressState> progress, CancellationToken ct)
    {
        string? work = null;
        var changed = false;
        var timer = Stopwatch.StartNew();
        long lastReport = -250;
        void Report(int percent, string message, bool force = false)
        {
            if (!force && timer.ElapsedMilliseconds - lastReport < 250) return;
            lastReport = timer.ElapsedMilliseconds;
            progress.Report(new() { AppId = entry.AppId, Status = BypassStatus.Applying, Phase = "bypass", Percent = percent, Message = message });
        }
        try
        {
            ct.ThrowIfCancellationRequested();
            if (entry.AppId <= 0 || entry.EffectiveTargetAppId <= 0 || entry.IsSteamType || entry.Files.Count is 0 or > 100)
                throw new InvalidDataException("Data paket bypass tidak valid atau kategori bukan bypass file.");
            if (!_administrator()) throw new UnauthorizedAccessException("Izin Administrator belum diberikan untuk bypass.");
            if (!Directory.Exists(gamePath)) throw new DirectoryNotFoundException("Folder instalasi game tidak ditemukan.");
            AddGameFileInstaller.EnsureSafePath(gamePath);
            using var operation = GameOperationLease.TryEnter(_operationDirectory);
            if (operation is null) throw new IOException("Proses Add/Remove/Bypass lain sedang berjalan. Tunggu sampai selesai.");
            var files = entry.Files.OrderBy(f => f.Part).ToArray();
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in files)
            {
                if (file.Part <= 0 || string.IsNullOrWhiteSpace(file.Filename) || Path.GetFileName(file.Filename) != file.Filename ||
                    file.Filename.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || !names.Add(file.Filename) ||
                    !(file.Filename.EndsWith(".rar", StringComparison.OrdinalIgnoreCase) || file.Filename.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("Nama atau urutan part bypass tidak valid.");
            }
            Report(5, "Menyiapkan folder game...", true);
            await _exclude(gamePath).WaitAsync(ct).ConfigureAwait(false);
            work = Path.Combine(_workRoot, "job-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            var packages = new List<string>();
            for (var index = 0; index < files.Length; index++)
            {
                var file = files[index];
                var target = Path.Combine(work, file.Filename);
                Report(10 + 55 * index / files.Length, $"Mengunduh part {file.Part}...", true);
                for (var attempt = 0; ; attempt++)
                {
                    try
                    {
                        await _downloader.DownloadAsync(file.GDriveUrl, target, (read, total) =>
                        {
                            var fraction = total > 0 ? Math.Clamp((double)read / total, 0, 1) : (double)read / (read + 1024 * 1024);
                            Report(10 + (int)(55 * (index + fraction) / files.Length), $"Mengunduh part {file.Part}...");
                        }, ct).ConfigureAwait(false);
                        break;
                    }
                    catch (Exception ex) when (attempt < 2 && !ct.IsCancellationRequested && (ex is HttpRequestException or IOException or TimeoutException or OperationCanceledException))
                    { await Task.Delay(TimeSpan.FromSeconds(attempt + 1), ct).ConfigureAwait(false); }
                }
                packages.Add(target);
            }
            var groups = packages.GroupBy(p => Regex.Replace(Path.GetFileName(p), @"\.part\d+\.rar$", ".rar", RegexOptions.IgnoreCase), StringComparer.OrdinalIgnoreCase)
                .Select(g => (IReadOnlyList<string>)g.ToArray()).ToArray();
            Report(67, "Memeriksa seluruh arsip bypass...", true);
            foreach (var group in groups) EmbeddedBypassExtractor.Validate(group, gamePath, entry.Password, ct);
            var tool = groups.Any(g => g[0].EndsWith(".rar", StringComparison.OrdinalIgnoreCase))
                ? EmbeddedBypassExtractor.PrepareTool(Path.Combine(work, "tool")) : null;
            Report(69, "Menutup Steam...", true);
            await _sync.StopAsync(ct).ConfigureAwait(false);
            Report(70, "Mengekstrak file bypass ke folder game...", true);
            foreach (var group in groups)
            {
                ct.ThrowIfCancellationRequested();
                changed = true; // Extracting directly can replace part of a game before an error/cancel.
                await OperationAccessRules.RetryLockedAsync(async () =>
                {
                    if (group[0].EndsWith(".rar", StringComparison.OrdinalIgnoreCase))
                        await EmbeddedBypassExtractor.ExtractAsync(tool!, group[0], gamePath, entry.Password, ct).ConfigureAwait(false);
                    else EmbeddedBypassExtractor.ExtractZip(group[0], gamePath, entry.Password, ct);
                }, ct).ConfigureAwait(false);
            }
            if (entry.UseShortcut && !string.IsNullOrWhiteSpace(entry.ExeHint))
            {
                Report(92, "Menyinkronkan Launch Options Steam...", true);
                try { await _sync.SynchronizeAsync(entry.EffectiveTargetAppId, gamePath, entry.ExeHint ?? "", ct).ConfigureAwait(false); }
                catch
                {
                    // A bad hint/configuration must not strand a closed client.
                    try { await _sync.RestartAsync(ct).ConfigureAwait(false); }
                    catch (Exception restart) { _log.Log("Bypass", "Steam recovery: " + restart.GetType().Name); }
                    throw;
                }
            }
            else
            {
                Report(92, "Merestart Steam...", true);
                await _sync.RestartAsync(ct).ConfigureAwait(false);
            }
            Report(100, "Bypass berhasil diselesaikan.", true);
            return new(BypassRunOutcome.Applied, "Bypass dipasang. Steam direstart.", true);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        { return new(BypassRunOutcome.Cancelled, changed ? "Bypass dibatalkan. Sebagian file game mungkin sudah diganti; ulangi bypass untuk menyelesaikannya." : "Bypass dibatalkan sebelum file game diganti.", changed); }
        catch (Exception ex)
        {
            try { _log.Log("Bypass", $"Operation failed appid={entry.AppId} type={ex.GetType().Name}"); } catch { }
            return new(BypassRunOutcome.Failed, (changed ? "File game mungkin sudah diganti, tetapi bypass belum selesai. " : "") +
                (ex is OperationCanceledException ? "Koneksi unduhan melewati batas waktu. Periksa koneksi lalu coba lagi." : ex.Message), changed);
        }
        finally
        {
            if (work is not null)
            {
                try
                {
                    var root = Path.GetFullPath(_workRoot) + Path.DirectorySeparatorChar;
                    if (Path.GetFullPath(work).StartsWith(root, StringComparison.OrdinalIgnoreCase)) Directory.Delete(work, recursive: true);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    private static bool IsAdministrator()
    {
        if (!OperatingSystem.IsWindows()) return false;
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}
