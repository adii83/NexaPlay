using Microsoft.Win32;
using NexaPlay.Contracts.Services;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace NexaPlay.Infrastructure.Platform;

/// <summary>Requests Steam's own download-cache refresh, matching the portable Tools flow.</summary>
public sealed class AddGameSteamService : IAddGameSteamService
{
    private static readonly string[] ClientNames = ["steam", "steamwebhelper", "GameOverlayUI"];
    private readonly Action _schedule;
    private readonly Func<bool> _pending;
    private readonly Action<string> _start;
    private readonly Func<string, bool> _ready;
    private readonly TimeSpan _readyTimeout;

    public AddGameSteamService() : this(@"Software\Valve\Steam", Start, Ready, TimeSpan.FromSeconds(120)) { }

    internal AddGameSteamService(string registrySubkey, Action<string> start, Func<string, bool> ready, TimeSpan readyTimeout)
        : this(() => Schedule(registrySubkey), () => Pending(registrySubkey), start, ready, readyTimeout) { }

    internal AddGameSteamService(Action schedule, Func<bool> pending, Action<string> start,
        Func<string, bool> ready, TimeSpan readyTimeout)
    {
        _schedule = schedule;
        _pending = pending;
        _start = start;
        _ready = ready;
        _readyTimeout = readyTimeout;
    }

    public Task StopAsync(string steamPath, CancellationToken ct = default) => Task.Run(async () =>
    {
        if (!File.Exists(Path.Combine(steamPath, "steam.exe")))
            throw new FileNotFoundException("steam.exe tidak ditemukan. Periksa pemasangan Steam.");
        var timer = Stopwatch.StartNew();
        long? emptySince = null;
        while (timer.Elapsed < TimeSpan.FromSeconds(30))
        {
            ct.ThrowIfCancellationRequested();
            var found = false;
            foreach (var name in ClientNames)
            foreach (var process in Process.GetProcessesByName(name))
            {
                using (process)
                {
                    if (process.HasExited) continue;
                    string? image;
                    try { image = ProcessImagePath(process); }
                    catch (InvalidOperationException) when (process.HasExited) { continue; }
                    catch (System.ComponentModel.Win32Exception) when (process.HasExited) { continue; }
                    if (string.IsNullOrEmpty(image))
                        throw new IOException("Lokasi proses Steam belum dapat diperiksa. Tutup Steam lalu coba lagi.");
                    if (!IsUnderRoot(image, steamPath)) continue;
                    found = true;
                    try { process.Kill(); }
                    catch (InvalidOperationException) when (process.HasExited) { continue; }
                    catch (System.ComponentModel.Win32Exception) when (process.HasExited) { continue; }
                    using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    wait.CancelAfter(TimeSpan.FromSeconds(2));
                    try { await process.WaitForExitAsync(wait.Token).ConfigureAwait(false); }
                    catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
                }
            }
            emptySince = found ? null : emptySince ?? timer.ElapsedMilliseconds;
            if (emptySince.HasValue && timer.ElapsedMilliseconds - emptySince >= 500) return;
            await Task.Delay(250, ct).ConfigureAwait(false);
        }
        throw new IOException("Steam belum berhenti setelah 30 detik. Tutup Steam sepenuhnya lalu coba lagi.");
    }, ct);

    public Task ClearDownloadCacheAndRestartAsync(string steamPath, CancellationToken ct = default) => Task.Run(async () =>
    {
        ct.ThrowIfCancellationRequested();
        // Do not delete cache directories ourselves or remove a pending request on timeout.
        _schedule();
        if (!_pending()) throw new IOException("Permintaan Clear Download Cache belum tersimpan. Coba lagi.");
        _start(steamPath);
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < _readyTimeout)
        {
            ct.ThrowIfCancellationRequested();
            if (!_pending() && _ready(steamPath)) return;
            await Task.Delay(500, ct).ConfigureAwait(false);
        }
        throw new TimeoutException("Steam belum mengonfirmasi Clear Download Cache atau belum siap. Periksa jendela Steam. Permintaan yang tertunda akan diproses saat Steam dibuka kembali.");
    }, ct);

    public Task StartAsync(string steamPath, CancellationToken ct = default) => Task.Run(async () =>
    {
        ct.ThrowIfCancellationRequested(); _start(steamPath);
        var timer = Stopwatch.StartNew();
        while (timer.Elapsed < _readyTimeout)
        {
            ct.ThrowIfCancellationRequested();
            if (_ready(steamPath)) return;
            await Task.Delay(250, ct).ConfigureAwait(false);
        }
        throw new TimeoutException("Steam belum siap setelah dibuka. Periksa jendela Steam.");
    }, ct);

    internal static bool IsRunning(string root)
    {
        foreach (var name in ClientNames)
        foreach (var process in Process.GetProcessesByName(name))
        {
            using (process)
            {
                try { if (!process.HasExited && ProcessImagePath(process) is { } image && IsUnderRoot(image, root)) return true; }
                catch (InvalidOperationException) when (process.HasExited) { }
                catch (System.ComponentModel.Win32Exception) when (process.HasExited) { }
            }
        }
        return false;
    }

    private static bool IsUnderRoot(string image, string root) => Path.GetFullPath(image).StartsWith(
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar,
        StringComparison.OrdinalIgnoreCase);

    private static void Schedule(string subkey)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        using var key = Registry.CurrentUser.CreateSubKey(subkey, writable: true);
        key.SetValue("FlushConfig", 1, RegistryValueKind.DWord);
    }

    private static bool Pending(string subkey)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
        using var key = Registry.CurrentUser.OpenSubKey(subkey);
        return Convert.ToInt32(key?.GetValue("FlushConfig", 0)) != 0;
    }

    internal static void Start(string root)
    {
        var executable = Path.Combine(root, "steam.exe");
        if (!File.Exists(executable)) throw new FileNotFoundException("steam.exe tidak ditemukan. Periksa pemasangan Steam.");
        using var process = Process.Start(new ProcessStartInfo(executable) { UseShellExecute = true, WorkingDirectory = root });
        if (process is null) throw new IOException("Steam gagal dibuka. Buka Steam secara manual.");
    }

    internal static bool Ready(string root)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in new[] { "steam", "steamwebhelper" })
        foreach (var process in Process.GetProcessesByName(name))
        {
            using (process)
            {
                try
                {
                    if (!process.HasExited && ProcessImagePath(process) is { } image && IsUnderRoot(image, root))
                        names.Add(name);
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }
        return names.Count == 2;
    }

    private static string? ProcessImagePath(Process process)
    {
        if (!OperatingSystem.IsWindows()) return process.MainModule?.FileName;
        using var handle = OpenProcess(0x1000, false, process.Id); // QUERY_LIMITED_INFORMATION, no VM/module access.
        if (handle.IsInvalid) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        var text = new StringBuilder(1024);
        var length = text.Capacity;
        if (!QueryFullProcessImageName(handle, 0, text, ref length))
        {
            if (Marshal.GetLastWin32Error() != 122) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            text = new StringBuilder(32768); length = text.Capacity;
            if (!QueryFullProcessImageName(handle, 0, text, ref length)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
        return text.ToString();
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int processId);
    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, int flags, StringBuilder name, ref int size);
}
