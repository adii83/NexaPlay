using NexaPlay.Infrastructure.Services;
using System.Diagnostics;
using System.Text;
using System.Security.Principal;

namespace NexaPlay.Infrastructure.Platform;

internal static class PluginMaintenanceProcess
{
    internal const string Switch = "--plugin-maintenance";
    internal static PluginEngine Engine() => new(PluginEngine.SteamRunning, DeployAsync, DefenderAsync);
    internal static async Task<PluginJobResult> RunAsync(PluginJob job, bool elevated, CancellationToken ct)
    {
        if (!elevated) return await ExecuteAsync(job, async (clear, token) =>
        {
            var processes = new AddGameSteamService();
            if (clear) await processes.ClearDownloadCacheAndRestartAsync(job.Steam, token); else await processes.StartAsync(job.Steam, token);
        }, ct);
        return await NativeOperationProcess.RunAsync<PluginJobResult>("plugin", job, job.Steam, job.OperationDirectory, null, ct);
    }
    internal static async Task<PluginJobResult> ExecuteAsync(PluginJob job, Func<bool, CancellationToken, Task> start, CancellationToken ct)
    {
        using var operation = await GameOperationLease.EnterAsync(job.OperationDirectory, ct);
        var active = job.Desired.Enabled && (job.Desired.SteamGames || job.Desired.CloudFix);
        var package = PluginPaths.Read<PluginPackage>(Path.Combine(job.Payload, "components-manifest.json")); package.Directory = job.Payload;
        package.Validate(job.Payload);
        // Exclusions precede cache repair so downloaded replacements are not
        // immediately removed again. A missing exclusion can request UAC here.
        var defender = job.CheckDefender ? await DefenderAsync(job, ct) : "Belum diperiksa";
        var refreshed = false;
        if (active)
        {
            try { package.Verify(); }
            catch (IOException ex) when (!OperationAccessRules.NeedsElevation(ex) && !OperationAccessRules.IsLocked(ex))
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
                package = await new PluginPackageSource(job.Root, http).RefreshAsync(ct);
                job.Payload = package.Directory;
                if (NativeOperationProcess.IsAdministrator()) await VerifyPublishedManifestAsync(job, ct);
                package.Verify(); refreshed = true;
            }
        }
        else package.Validate(job.Payload);
        if (refreshed && job.CheckDefender) defender = await DefenderAsync(job, ct);
        var needsApply = PluginEngine.NeedsApply(job);
        if (!needsApply && !job.ClearCacheOnRestart) return new() { Success = true, PackageRefreshed = refreshed, Version = package.Version, Nonce = job.Nonce,
            Defender = defender, Message = job.Desired.Enabled ? "Plugin siap digunakan." : "Plugin dinonaktifkan." };
        var running = job.ClearCacheOnRestart || job.RestoreSteam || AddGameSteamService.IsRunning(job.Steam);
        var stopped = false;
        try
        {
            await new AddGameSteamService().StopAsync(job.Steam, ct); stopped = true;
            if (!needsApply) return new() { Success = true, PackageRefreshed = refreshed, Version = package.Version,
                Nonce = job.Nonce, Defender = defender, Message = "Plugin siap digunakan." };
            var engine = new PluginEngine(() => AddGameSteamService.IsRunning(job.Steam), DeployAsync, (_, _) => Task.FromResult(defender));
            PluginJobResult? result = null;
            await OperationAccessRules.RetryLockedAsync(async () => { result = await engine.ApplyAsync(job, ct); }, ct);
            result!.PackageRefreshed = refreshed;
            return result!;
        }
        finally
        {
            if (running && stopped)
            {
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(120));
                await start(job.ClearCacheOnRestart, deadline.Token);
            }
        }
    }
    // WinUI installs a synchronization context before constructing App. A blocking
    // helper entry on that thread would deadlock its HTTP/PowerShell continuations.
    internal static int RunHelper(string path) => RunDetached(() => RunHelperCore(path));
    internal static int RunDetached(Func<int> action) => Task.Run(() =>
    {
        // A scheduler may inline work while its caller blocks. Clear the context
        // explicitly so helper continuations never target the blocked WinUI thread.
        var context = SynchronizationContext.Current;
        try { SynchronizationContext.SetSynchronizationContext(null); return action(); }
        finally { SynchronizationContext.SetSynchronizationContext(context); }
    }).GetAwaiter().GetResult();
    private static int RunHelperCore(string path)
    {
        // Old helper format cannot perform maintenance. All current jobs use the
        // cancellable parent-bound protocol, including normal-user Steam startup.
        return 2;
    }
    internal static string PluginFailureMessage(Exception ex) => ex switch
    {
        OperationCanceledException => "Proses tertunda. Pilih Cek Kesehatan untuk mencoba lagi.",
        UnauthorizedAccessException => "Izin belum cukup. Coba lagi dan setujui Administrator.",
        System.ComponentModel.Win32Exception { NativeErrorCode: 1223 } => "Izin dibatalkan. Pilih Cek Kesehatan saat siap.",
        IOException when ex.Message.StartsWith("Tutup Steam", StringComparison.Ordinal) => "Tutup Steam lalu pilih Cek Kesehatan.",
        IOException when ex.Message.StartsWith("Proses game lain", StringComparison.Ordinal) => "Tunggu proses game selesai lalu coba lagi.",
        IOException when ex.Message.StartsWith("Versi pemasang", StringComparison.Ordinal) => "Perbarui NexaPlay untuk memakai pemasang plugin terbaru.",
        IOException when ex.Message.StartsWith("Penyimpanan cloud", StringComparison.Ordinal) => "Penyimpanan cloud bukan mode lokal. Pengaturan lama dipertahankan.",
        IOException when ex.Message.StartsWith("Pengaturan cloud", StringComparison.Ordinal) => "Pengaturan Steam Cloud bermasalah. Hubungi admin.",
        IOException when ex.Message.StartsWith("Plugin Steam lain", StringComparison.Ordinal) => "Plugin Steam lain terdeteksi. Nonaktifkan plugin tersebut lalu coba lagi.",
        System.Net.Http.HttpRequestException => "Koneksi gagal. Periksa internet lalu coba lagi.",
        System.Text.Json.JsonException => "Pengaturan plugin bermasalah. Hubungi admin.",
        _ when OperationAccessRules.IsLocked(ex) => "File masih digunakan. Tutup aplikasi yang memakainya lalu coba lagi.",
        _ => "Plugin belum dapat diterapkan. Coba lagi melalui Cek Kesehatan."
    };
    private static string Quote(string value) => "'" + value.Replace("'", "''") + "'";
    internal static async Task VerifyPublishedManifestAsync(PluginJob job, CancellationToken ct)
    {
        var digest = "sha256:" + PluginPaths.Hash(PluginPaths.Under(job.Payload, "components-manifest.json"));
        // Initial published package is also usable offline. New packages are anchored
        // to GitHub's HTTPS asset digest again inside the privileged process.
        if (digest == "sha256:a560aaaeb69d817cf680651b9be2b75686d23e8c6f708266b69058ab0ec737af") return;
        using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        using var request = new System.Net.Http.HttpRequestMessage(System.Net.Http.HttpMethod.Get, PluginPackageSource.ReleaseApi);
        request.Headers.UserAgent.ParseAdd("NexaPlay-Plugin/1.0");
        using var response = await http.SendAsync(request, ct); response.EnsureSuccessStatusCode();
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        if (bytes.Length > 512 * 1024) throw new IOException("Metadata rilis tidak valid.");
        using var json = System.Text.Json.JsonDocument.Parse(bytes);
        var asset = json.RootElement.GetProperty("assets").EnumerateArray().Single(a => a.GetProperty("name").GetString() == "components-manifest.json");
        if (asset.GetProperty("digest").GetString() != digest) throw new IOException("Paket tidak cocok dengan rilis resmi. Jalankan Cek Kesehatan kembali.");
    }
    internal static async Task DeployAsync(PluginJob job, CancellationToken ct)
    {
        // The bootstrap deployer is a reviewed policy, unlike the dynamically updated DLLs.
        // Never run an arbitrary script supplied by a modified user-writable cache as admin.
        if (PluginPaths.Hash(PluginPaths.Under(job.Payload, "Deploy-Local.ps1")) != "b2c9dde14c116ad3749381310107ce49116cb7ae097cb2ee6781ab8842cac15b")
            throw new IOException("Versi pemasang plugin belum didukung. Perbarui NexaPlay.");
        var command = "$ErrorActionPreference='Stop';. " + Quote(PluginPaths.Under(job.Payload, "Deploy-Local.ps1")) + ";" +
            "function Stop-TargetSteam {param([string]$Root) $prefix=[IO.Path]::GetFullPath($Root).TrimEnd('\\')+'\\';foreach($p in @(Get-Process -Name steam,steamwebhelper,GameOverlayUI -ErrorAction SilentlyContinue)){try{$exe=$p.Path}catch{throw 'Status Steam belum dapat diperiksa.'};if(-not $exe -or $exe.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)){throw 'Tutup Steam dahulu.'}}};" +
            "Invoke-LocalDeployment -SteamPath " + Quote(job.Steam) + " -DllPath " + Quote(PluginPaths.Under(job.Payload, "dll/cloud_redirect.dll")) + " -ConfigPath " + Quote(job.Config) + " -AutoUpdate Enable | Out-Null;" +
            "$plan=Invoke-LocalDeployment -SteamPath " + Quote(job.Steam) + " -DllPath " + Quote(PluginPaths.Under(job.Payload, "dll/cloud_redirect.dll")) + " -ConfigPath " + Quote(job.Config) + " -AutoUpdate Enable -PlanOnly;if($plan.NeedsChanges){throw 'Konfigurasi belum lengkap.'}";
        await PowerShellAsync(command, ct);
    }
    private static async Task<string> DefenderAsync(PluginJob job, CancellationToken ct)
    {
        if (!job.Desired.Enabled || (!job.Desired.SteamGames && !job.Desired.CloudFix)) return "Tidak diperlukan";
        var package = PluginPaths.Read<PluginPackage>(Path.Combine(job.Payload, "components-manifest.json"));
        var paths = package.Managed.Keys.Where(n => package.Group(n) == "shared" || package.Group(n) == "steam_games" && job.Desired.SteamGames || package.Group(n) == "cloud_fix" && job.Desired.CloudFix)
            .Select(n => PluginPaths.Under(job.Steam, n)).ToList();
        if (job.Desired.SteamGames) paths.AddRange(new[] { "config/stplug-in", "config/lua" }.Select(n => PluginPaths.Under(job.Steam, n)));
        if (job.Desired.CloudFix) { paths.Add(PluginPaths.Under(job.Steam, "cloud_redirect.dll")); paths.Add(job.Config); }
        paths.Add(PluginPaths.Safe(Path.Combine(job.Root, "packages")));
        var command = "$ErrorActionPreference='Stop';" +
            "if(-not(Get-Command Get-MpComputerStatus -ErrorAction SilentlyContinue)){Write-Output 'UNAVAILABLE';exit 0};" +
            "$svc=Get-Service WinDefend -ErrorAction SilentlyContinue;if(-not $svc -or $svc.Status -ne 'Running'){Write-Output 'INACTIVE';exit 0};" +
            "try{$s=Get-MpComputerStatus -ErrorAction Stop;if(-not $s.AntivirusEnabled -or -not $s.AMServiceEnabled -or ($s.PSObject.Properties['AMRunningMode'] -and $s.AMRunningMode -ne 'Normal')){Write-Output 'INACTIVE';exit 0};" +
            "$paths=@(" + string.Join(',', paths.Select(Quote)) + ");$before=@((Get-MpPreference -ErrorAction Stop).ExclusionPath);" +
            // A hidden/empty result is not proof that the machine has no exclusions.
            "$missing=@($paths|Where-Object {$_ -notin $before});if($missing.Count){Add-MpPreference -ExclusionPath $missing -ErrorAction Stop};" +
            "$after=@((Get-MpPreference -ErrorAction Stop).ExclusionPath);if(@($paths|Where-Object {$_ -notin $after}).Count){Write-Output 'UNKNOWN'}else{Write-Output 'VERIFIED'}}catch{if($_.Exception -is [UnauthorizedAccessException] -or $_.Exception.HResult -eq -2147024891 -or $_.Exception.Message -match 'denied|elevation|administrator|0x80070005'){Write-Output 'ACCESS_DENIED'}else{Write-Output 'UNKNOWN'}}";
        var output = await PowerShellAsync(command, ct);
        if (output.Contains("ACCESS_DENIED", StringComparison.Ordinal)) throw new UnauthorizedAccessException("Izin diperlukan untuk pengecualian Defender.");
        return output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Contains("VERIFIED", StringComparer.Ordinal) ? "Terverifikasi" :
            output.Contains("INACTIVE", StringComparison.Ordinal) || output.Contains("UNAVAILABLE", StringComparison.Ordinal) ? "Tidak aktif / tidak tersedia" : "Belum dapat diverifikasi";
    }
    private static async Task<string> PowerShellAsync(string command, CancellationToken ct)
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
        var info = new ProcessStartInfo(path) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var arg in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(command)) }) info.ArgumentList.Add(arg);
        using var process = Process.Start(info) ?? throw new IOException("Pemeliharaan belum dapat dimulai.");
        var stdout = DrainAsync(process.StandardOutput); var stderr = DrainAsync(process.StandardError);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(60));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch { try { process.Kill(true); } catch { } throw; }
        var text = await stdout; var error = await stderr;
        if (process.ExitCode != 0)
        {
            if (error.Contains("LumaCore", StringComparison.OrdinalIgnoreCase)) throw new IOException("Plugin Steam lain terdeteksi. Nonaktifkan plugin tersebut lalu coba lagi.");
            if (error.Contains("denied", StringComparison.OrdinalIgnoreCase) || error.Contains("UnauthorizedAccess", StringComparison.OrdinalIgnoreCase)) throw new UnauthorizedAccessException();
            throw new IOException("Pengaturan cloud belum dapat diterapkan.");
        }
        return text;
    }
    private static async Task<string> DrainAsync(StreamReader reader)
    {
        var output = new StringBuilder(); var buffer = new char[2048]; int read;
        while ((read = await reader.ReadAsync(buffer)) > 0) if (output.Length < 16384) output.Append(buffer, 0, Math.Min(read, 16384 - output.Length));
        return output.ToString();
    }
}
