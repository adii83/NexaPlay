using NexaPlay.Contracts.Services;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Models;
using System.Diagnostics;
using System.Management;

namespace NexaPlay.Infrastructure.Platform;

/// <summary>Detects AV software via WMI and manages Windows Defender exclusions via PowerShell.</summary>
public sealed class WindowsDefenderService : IWindowsDefenderService
{
    private readonly IAppLogService _log;

    public WindowsDefenderService(IAppLogService log) => _log = log;

    public async Task<IReadOnlyList<AntivirusInfo>> DetectAntivirusAsync()
    {
        return await Task.Run(() =>
        {
            var results = new List<AntivirusInfo>();
            if (!OperatingSystem.IsWindows()) return (IReadOnlyList<AntivirusInfo>)results;
            try
            {
                // WMI Security Center 2 (Windows 8+)
                using var searcher = new ManagementObjectSearcher(
                    @"root\SecurityCenter2",
                    "SELECT * FROM AntiVirusProduct");
                foreach (ManagementObject obj in searcher.Get())
                {
                    var name = obj["displayName"]?.ToString() ?? string.Empty;
                    var stateHex = obj["productState"]?.ToString();
                    bool isActive = false;
                    if (!string.IsNullOrEmpty(stateHex) && uint.TryParse(stateHex, out var state))
                        isActive = ((state >> 12) & 0xF) >= 1;

                    results.Add(new AntivirusInfo
                    {
                        DisplayName = name,
                        Vendor = DetectVendor(name),
                        IsActive = isActive
                    });
                }
            }
            catch (Exception ex) { _log.Log("AV", $"WMI query error: {ex.Message}"); }

            // Always add Windows Defender status
            if (!results.Any(r => r.Vendor == AntivirusVendor.WindowsDefender))
            {
                results.Insert(0, new AntivirusInfo
                {
                    DisplayName = "Windows Defender",
                    Vendor = AntivirusVendor.WindowsDefender,
                    IsActive = true
                });
            }
            _log.Log("AV", $"Detected {results.Count} AV product(s)");
            return (IReadOnlyList<AntivirusInfo>)results;
        });
    }

    public async Task<bool> AddExclusionAsync(string path)
    {
        _log.Log("Defender", $"Adding exclusion for path...");
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -Command \"Add-MpPreference -ExclusionPath '{EscapePs(path)}'\"",
                Verb = "runas",
                UseShellExecute = true,
                CreateNoWindow = true
            };
            var proc = Process.Start(psi);
            if (proc is null) return false;
            await proc.WaitForExitAsync();

            // Verify
            var verified = await IsPathExcludedAsync(path);
            _log.Log("Defender", $"Exclusion {(verified ? "added" : "failed")}");
            return verified;
        }
        catch (Exception ex)
        {
            _log.Log("Defender", $"Exclusion error: {ex.Message}");
            return false;
        }
    }

    public async Task<DefenderExclusionResult> EnsurePathExcludedAsync(string path)
    {
        var result = new DefenderExclusionResult();
        try
        {
            // Keep this non-elevated to detect true "needs admin" condition like GameHub flow.
            var escapedPath = EscapePs(path);
            var command =
                "$p='" + escapedPath + "';" +
                "if (-not (Get-Command Get-MpPreference -ErrorAction SilentlyContinue)) { Write-Output 'DEFENDER_MISSING'; exit 0 };" +
                "$svc=Get-Service WinDefend -ErrorAction SilentlyContinue;if(-not $svc -or $svc.Status -ne 'Running'){Write-Output 'DEFENDER_MISSING';exit 0};" +
                "try { $s=Get-MpComputerStatus -ErrorAction Stop;if(-not $s.AntivirusEnabled -or ($s.PSObject.Properties['AMRunningMode'] -and $s.AMRunningMode -ne 'Normal')){Write-Output 'DEFENDER_MISSING';exit 0};" +
                "$existing=@((Get-MpPreference -ErrorAction Stop).ExclusionPath);if($existing -contains $p){Write-Output 'ALREADY';exit 0};" +
                "Add-MpPreference -ExclusionPath $p -ErrorAction Stop;$after=@((Get-MpPreference -ErrorAction Stop).ExclusionPath);if($after -contains $p){Write-Output 'ADDED';exit 0};Write-Output 'UNVERIFIED';exit 1 } catch { if($_.Exception -is [UnauthorizedAccessException] -or $_.Exception.HResult -eq -2147024891){Write-Output 'ACCESS_DENIED'};Write-Output ('ADD_FAILED:' + $_.Exception.Message); exit 1 }";

            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"{command}\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var proc = Process.Start(psi);
            if (proc is null)
            {
                result.Error = "Gagal memulai proses PowerShell.";
                return result;
            }

            var stdout = proc.StandardOutput.ReadToEndAsync();
            var stderr = proc.StandardError.ReadToEndAsync();
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            try { await proc.WaitForExitAsync(deadline.Token); }
            catch { try { proc.Kill(true); } catch { } throw; }
            var output = await stdout; var error = await stderr;
            var merged = $"{output}\n{error}".Trim();

            if (merged.Contains("DEFENDER_MISSING", StringComparison.OrdinalIgnoreCase))
            {
                result.Success = true;
                result.DefenderMissing = true;
                return result;
            }

            if (merged.Contains("ALREADY", StringComparison.OrdinalIgnoreCase) ||
                merged.Contains("ADDED", StringComparison.OrdinalIgnoreCase))
            {
                result.Success = true;
                return result;
            }

            var lower = merged.ToLowerInvariant();
            if (lower.Contains("access_denied") || lower.Contains("0x80070005") || lower.Contains("access is denied") ||
                lower.Contains("requested operation requires elevation") ||
                lower.Contains("administrator") ||
                lower.Contains("unauthorizedaccess"))
            {
                result.NeedsAdmin = true;
                result.Error = "Izin Administrator diperlukan untuk pengecualian Defender.";
                return result;
            }

            _log.Log("Defender", $"EnsurePathExcluded gagal type=PowerShell exit={proc.ExitCode}");
            result.Error = "Gagal menambahkan folder game ke pengecualian Windows Defender.";
            return result;
        }
        catch (Exception ex)
        {
            _log.Log("Defender", $"EnsurePathExcluded error type={ex.GetType().Name}");
            result.Error = "Gagal menambahkan folder game ke pengecualian Windows Defender.";
            return result;
        }
    }

    public async Task<bool> IsPathExcludedAsync(string path)
    {
        return await Task.Run(() =>
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -NonInteractive -Command \"(Get-MpPreference).ExclusionPath\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                if (proc is null) return false;
                var output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit();
                return output.Contains(path, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        });
    }

    public async Task<IReadOnlyList<string>> GetExclusionsAsync()
    {
        return await Task.Run(() =>
        {
            var list = new List<string>();
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -NonInteractive -Command \"(Get-MpPreference).ExclusionPath\"",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                if (proc is null) return (IReadOnlyList<string>)list;
                var output = proc.StandardOutput.ReadToEnd();
                proc.WaitForExit();
                list.AddRange(output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                                    .Select(l => l.Trim())
                                    .Where(l => !string.IsNullOrEmpty(l)));
            }
            catch (Exception ex) { _log.Log("Defender", $"GetExclusions error: {ex.Message}"); }
            return list;
        });
    }

    private static AntivirusVendor DetectVendor(string name)
    {
        if (string.IsNullOrEmpty(name)) return AntivirusVendor.Unknown;
        var n = name.ToLowerInvariant();
        if (n.Contains("defender") || n.Contains("windows security")) return AntivirusVendor.WindowsDefender;
        if (n.Contains("avast"))       return AntivirusVendor.Avast;
        if (n.Contains("avg"))         return AntivirusVendor.AVG;
        if (n.Contains("kaspersky"))   return AntivirusVendor.Kaspersky;
        if (n.Contains("norton") || n.Contains("symantec")) return AntivirusVendor.Norton;
        if (n.Contains("bitdefender")) return AntivirusVendor.Bitdefender;
        if (n.Contains("mcafee"))      return AntivirusVendor.McAfee;
        if (n.Contains("eset"))        return AntivirusVendor.ESET;
        if (n.Contains("malwarebytes"))return AntivirusVendor.Malwarebytes;
        return AntivirusVendor.Unknown;
    }

    private static string EscapePs(string s) => s.Replace("'", "''");
}
