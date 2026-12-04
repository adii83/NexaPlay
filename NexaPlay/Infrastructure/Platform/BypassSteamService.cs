using Microsoft.Win32;
using NexaPlay.Contracts.Services;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace NexaPlay.Infrastructure.Platform;

public sealed class BypassSteamService : IBypassSteamService
{
    private readonly ISteamService _steam;
    private readonly IAddGameSteamService _processes;
    private readonly Func<uint> _activeUser;
    private readonly Action<string> _start;
    private readonly TimeSpan _retryTimeout;

    public BypassSteamService(ISteamService steam, IAddGameSteamService processes)
        : this(steam, processes, ActiveUser, root => processes.StartAsync(root).GetAwaiter().GetResult(), TimeSpan.FromSeconds(10)) { }

    internal BypassSteamService(ISteamService steam, IAddGameSteamService processes,
        Func<uint> activeUser, Action<string> start, TimeSpan retryTimeout)
    { _steam = steam; _processes = processes; _activeUser = activeUser; _start = start; _retryTimeout = retryTimeout; }

    public Task StopAsync(CancellationToken ct = default) =>
        _processes.StopAsync(_steam.GetSteamBasePath() ?? throw new IOException("Steam tidak ditemukan."), ct);
    public async Task RestartAsync(CancellationToken ct = default)
    {
        var root = _steam.GetSteamBasePath() ?? throw new IOException("Steam tidak ditemukan.");
        await _processes.StopAsync(root, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested(); _start(root);
    }

    public Task SynchronizeAsync(int appId, string gamePath, string exeHint, CancellationToken ct = default) => Task.Run(async () =>
    {
        if (appId <= 0) throw new InvalidDataException("AppID tidak valid.");
        var options = BuildLaunchOptions(gamePath, exeHint);
        var root = _steam.GetSteamBasePath() ?? throw new IOException("Instalasi Steam tidak ditemukan.");
        var config = FindLocalConfig(root, _activeUser());
        await _processes.StopAsync(root, ct).ConfigureAwait(false);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(_retryTimeout);
        try
        {
            while (true)
            {
                budget.Token.ThrowIfCancellationRequested();
                try { WriteConfiguration(config, appId, options, budget.Token); break; }
                catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33 or 1224)
                {
                    await Task.Delay(100, budget.Token).ConfigureAwait(false);
                    await _processes.StopAsync(root, budget.Token).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new IOException("Konfigurasi Steam masih dipakai setelah batas tunggu. Tutup aplikasi yang menguncinya lalu ulangi bypass."); }
        // Launch only after the configuration has been saved successfully. Do not change appmanifest attributes.
        _start(root);
    }, ct);

    internal static string BuildLaunchOptions(string gamePath, string exeHint)
    {
        if (string.IsNullOrWhiteSpace(exeHint)) throw new InvalidDataException("exe_hint belum diisi pada katalog bypass.");
        var hint = exeHint.Trim().Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(hint) || hint.Split(Path.DirectorySeparatorChar).Any(p => p == ".."))
            throw new InvalidDataException("exe_hint harus menunjuk file di dalam folder game.");
        var direct = Path.Combine(gamePath, hint);
        var executable = File.Exists(direct) ? direct : Directory.EnumerateFiles(gamePath, "*.exe",
            new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint })
            .FirstOrDefault(p => Path.GetFileName(p).Equals(Path.GetFileName(hint), StringComparison.OrdinalIgnoreCase));
        if (executable is null) throw new FileNotFoundException("EXE dari exe_hint tidak ditemukan. Periksa folder instalasi dan katalog bypass.");
        return $"\"{Path.GetFullPath(executable)}\" %command%";
    }

    internal static string FindLocalConfig(string steamRoot, uint activeUser)
    {
        var userdata = Path.Combine(steamRoot, "userdata");
        string Config(uint id)
        {
            var config = Path.Combine(userdata, id.ToString(System.Globalization.CultureInfo.InvariantCulture), "config", "localconfig.vdf");
            if (!File.Exists(config)) throw new FileNotFoundException("localconfig.vdf akun Steam aktif tidak ditemukan. Buka Steam dan login terlebih dahulu.");
            return config;
        }
        if (activeUser != 0) return Config(activeUser);
        var login = Path.Combine(steamRoot, "config", "loginusers.vdf");
        if (File.Exists(login))
        {
            if (new FileInfo(login).Length > 4 * 1024 * 1024) throw new InvalidDataException("loginusers.vdf terlalu besar.");
            var text = File.ReadAllText(login);
            foreach (Match user in Regex.Matches(text, "\"([0-9]{17})\"\\s*\\{([^}]+)\\}", RegexOptions.None, TimeSpan.FromSeconds(1)))
                if (Regex.IsMatch(user.Groups[2].Value, "\"MostRecent\"\\s*\"1\"", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)))
                    return Config((uint)(ulong.Parse(user.Groups[1].Value) & uint.MaxValue));
        }
        var candidates = Directory.Exists(userdata) ? Directory.EnumerateDirectories(userdata)
            .Where(d => uint.TryParse(Path.GetFileName(d), out _))
            .Select(d => Path.Combine(d, "config", "localconfig.vdf")).Where(File.Exists).Take(2).ToArray() : [];
        if (candidates.Length == 1) return candidates[0];
        throw new IOException("Akun Steam aktif belum dapat ditentukan. Buka Steam dan login ke akun yang akan dipakai.");
    }

    internal static void WriteConfiguration(string path, int appId, string options, CancellationToken ct)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0)
            throw new IOException("localconfig.vdf berstatus read-only. Sinkronisasi belum dapat disimpan.");
        if (new FileInfo(path).Length > 16 * 1024 * 1024) throw new InvalidDataException("localconfig.vdf melebihi batas 16 MiB.");
        byte[] bytes;
        using (var input = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
        {
            if (input.Length > 16 * 1024 * 1024) throw new InvalidDataException("localconfig.vdf terlalu besar.");
            bytes = new byte[checked((int)input.Length)]; input.ReadExactly(bytes);
        }
        var bom = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble);
        var text = Encoding.UTF8.GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
        var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        if (!SteamLaunchConfiguration.UpsertLaunchOptions(lines, appId.ToString(), options))
            throw new InvalidDataException("Struktur Software/Valve/Steam pada localconfig.vdf tidak valid.");
        var temporary = path + ".nexaplay-" + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            ct.ThrowIfCancellationRequested();
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                if (bom) output.Write(Encoding.UTF8.Preamble);
                output.Write(Encoding.UTF8.GetBytes(string.Join(newline, lines)));
                output.Flush(flushToDisk: true);
            }
            ct.ThrowIfCancellationRequested();
            File.Replace(temporary, path, path + ".backup");
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    internal static uint ActiveUser()
    {
        if (!OperatingSystem.IsWindows()) return 0;
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess");
        return key?.GetValue("ActiveUser") is int value ? unchecked((uint)value) : 0;
    }
    private static void Start(string root)
    {
        var executable = Path.Combine(root, "steam.exe");
        if (!File.Exists(executable)) throw new FileNotFoundException("steam.exe tidak ditemukan.");
        using var process = Process.Start(new ProcessStartInfo(executable) { UseShellExecute = true, WorkingDirectory = root });
        if (process is null) throw new IOException("Launch Options tersimpan, tetapi Steam gagal dibuka. Buka Steam secara manual.");
    }
}
