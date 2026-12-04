using NexaPlay.Core.Constants;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Services;
using System.Diagnostics;
using System.Security.Principal;
using System.Text.Json;

namespace NexaPlay.Infrastructure.Platform;

internal sealed class NativeOperationRequest
{
    public string Root { get; set; } = "";
    public string Nonce { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Steam { get; set; } = "";
    public string OperationDirectory { get; set; } = "";
    public int ParentId { get; set; }
    public long ParentStarted { get; set; }
    public bool AwaitPayload { get; set; }
    public JsonElement Payload { get; set; } = JsonSerializer.SerializeToElement((object?)null);
}
internal sealed class NativeOperationResponse
{
    public bool Success { get; set; }
    public string Nonce { get; set; } = "";
    public string Error { get; set; } = "";
    public string Failure { get; set; } = "";
    public JsonElement Payload { get; set; } = JsonSerializer.SerializeToElement((object?)null);
}
internal sealed class NativeSteamStart { public bool Success { get; set; } public bool ClearCache { get; set; } public string Error { get; set; } = ""; }

/// <summary>One short-lived elevated child; the normal parent owns interactive Steam startup.</summary>
internal static class NativeOperationProcess
{
    internal const string Switch = "--operation-worker";
    internal static void RequestCancellation(string path)
    {
        // Multiple cancellation paths may signal together; only the marker's existence matters.
        try { using var marker = File.Open(PluginPaths.Safe(path + ".cancel"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    internal static bool IsAdministrator()
    {
        if (!OperatingSystem.IsWindows()) return false;
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
    internal static async Task<T> RunAsync<T>(string kind, object payload, string steam, string operationDirectory,
        IProgress<BypassProgressState>? progress, CancellationToken ct, string? root = null,
        Func<ProcessStartInfo, Process?>? launch = null, Func<bool, CancellationToken, Task>? startSteam = null,
        Func<CancellationToken, Task<object>>? preparePayload = null)
    {
        ct.ThrowIfCancellationRequested();
        root ??= Path.Combine(AppConstants.LocalAppDataPath, "NexaPlayOperations");
        Directory.CreateDirectory(PluginPaths.Safe(Path.Combine(root, "jobs")));
        using var parent = Process.GetCurrentProcess();
        var request = new NativeOperationRequest { Root = root, Kind = kind, Steam = steam, OperationDirectory = operationDirectory,
            Nonce = Guid.NewGuid().ToString("N"), ParentId = parent.Id, ParentStarted = parent.StartTime.ToUniversalTime().Ticks,
            Payload = JsonSerializer.SerializeToElement(payload, PluginPaths.Json), AwaitPayload = preparePayload is not null };
        var path = Path.Combine(root, "jobs", request.Nonce + ".json");
        PluginPaths.Write(path, request);
        var keepFiles = false;
        using var cancellation = ct.Register(() => RequestCancellation(path));
        try
        {
            var info = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
            info.ArgumentList.Add(Switch); info.ArgumentList.Add(path);
            // Do not cancel the ShellExecute task: it may already be showing UAC.
            using var child = await Task.Run(() => launch is null ? Process.Start(info) : launch(info)) ?? throw new IOException("Pekerja berizin belum dapat dibuka.");
            keepFiles = true;
            var timer = Stopwatch.StartNew(); var lastProgress = DateTime.MinValue;
            var prepared = false;
            while (!child.HasExited)
            {
                if (timer.Elapsed > TimeSpan.FromMinutes(kind == "bypass" ? 60 : 8))
                { RequestCancellation(path); throw new TimeoutException("Pekerja belum selesai. Tunggu proses sebelumnya berhenti lalu coba lagi."); }
                if (!prepared && preparePayload is not null && File.Exists(path + ".ready"))
                {
                    // The child confirms its privileges before the normal parent opens any folder dialog.
                    prepared = true;
                    try
                    {
                        var preparedPayload = await preparePayload(ct);
                        ct.ThrowIfCancellationRequested();
                        if (child.HasExited) throw new IOException("Proses berhenti. Coba mulai Bypass lagi.");
                        PluginPaths.Write(path + ".payload", preparedPayload);
                    }
                    catch
                    {
                        RequestCancellation(path);
                        try { await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(5)); keepFiles = false; }
                        catch (TimeoutException) { /* Keep this nonce's files while the child is still exiting. */ }
                        throw;
                    }
                }
                try
                {
                    var progressPath = path + ".progress";
                    if (progress is not null && File.Exists(progressPath) && File.GetLastWriteTimeUtc(progressPath) != lastProgress)
                    { lastProgress = File.GetLastWriteTimeUtc(progressPath); progress.Report(PluginPaths.Read<BypassProgressState>(progressPath)); }
                    if (File.Exists(path + ".start") && !File.Exists(path + ".start-result"))
                    {
                        var command = PluginPaths.Read<NativeSteamStart>(path + ".start");
                        var acknowledgement = new NativeSteamStart();
                        try
                        {
                            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(120));
                            if (startSteam is not null) await startSteam(command.ClearCache, deadline.Token);
                            else
                            {
                                var processes = new AddGameSteamService();
                                if (command.ClearCache) await processes.ClearDownloadCacheAndRestartAsync(steam, deadline.Token);
                                else await processes.StartAsync(steam, deadline.Token);
                            }
                            acknowledgement.Success = true;
                        }
                        catch (Exception ex) { acknowledgement.Error = OperationAccessRules.Message(ex); }
                        PluginPaths.Write(path + ".start-result", acknowledgement);
                    }
                }
                catch (IOException) { /* A progress file may be replaced while being read. */ }
                await Task.Delay(150);
            }
            if (!File.Exists(path + ".result")) throw new IOException("Pekerja berhenti sebelum hasil tersimpan. Periksa proses lalu coba lagi.");
            keepFiles = false;
            var response = PluginPaths.Read<NativeOperationResponse>(path + ".result");
            if (response.Nonce != request.Nonce) throw new IOException("Hasil pekerja tidak cocok.");
            if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
            if (!response.Success)
            {
                if (response.Failure == "permission") throw new UnauthorizedAccessException(response.Error);
                if (response.Failure == "locked") throw new IOException(response.Error, unchecked((int)0x80070020));
                throw new IOException(response.Error);
            }
            return response.Payload.Deserialize<T>(PluginPaths.Json) ?? throw new IOException("Hasil pekerja tidak valid.");
        }
        finally
        {
            // Only files belonging to this exact nonce, no directory traversal/deletion.
            foreach (var suffix in keepFiles ? Array.Empty<string>() : new[] { "", ".result", ".progress", ".cancel", ".start", ".start-result", ".ready", ".payload" })
                try { if (File.Exists(PluginPaths.Safe(path + suffix))) File.Delete(path + suffix); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
    internal static int RunHelper(string path, Func<NativeOperationRequest, NativeOperationContext, CancellationToken, Task<JsonElement>> dispatch,
        bool requireAdministrator = true) => PluginMaintenanceProcess.RunDetached(() => RunCoreAsync(path, dispatch, requireAdministrator).GetAwaiter().GetResult());
    private static async Task<int> RunCoreAsync(string path, Func<NativeOperationRequest, NativeOperationContext, CancellationToken, Task<JsonElement>> dispatch, bool requireAdministrator)
    {
        path = PluginPaths.Safe(path);
        var request = PluginPaths.Read<NativeOperationRequest>(path);
        if (request.Nonce.Length != 32 || !request.Nonce.All(Uri.IsHexDigit) || Path.GetFileName(request.Root.TrimEnd('\\')) != "NexaPlayOperations" ||
            !Path.GetFullPath(path).Equals(Path.GetFullPath(Path.Combine(request.Root, "jobs", request.Nonce + ".json")), StringComparison.OrdinalIgnoreCase)) return 2;
        var response = new NativeOperationResponse { Nonce = request.Nonce };
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(request.Kind == "bypass" ? 55 : 7));
        void Cancel() { try { cancellation.Cancel(); } catch (ObjectDisposedException) { } }
        using var monitor = new Timer(_ =>
        {
            try
            {
                using var parent = Process.GetProcessById(request.ParentId);
                if (File.Exists(path + ".cancel") || parent.HasExited || parent.StartTime.ToUniversalTime().Ticks != request.ParentStarted) Cancel();
            }
            catch { Cancel(); }
        }, null, 0, 500);
        try
        {
            if (requireAdministrator && !IsAdministrator()) throw new UnauthorizedAccessException("Izin Administrator belum diberikan.");
            if (request.AwaitPayload)
            {
                if (request.Kind != "bypass") throw new IOException("Persiapan operasi tidak valid.");
                File.WriteAllText(path + ".ready", request.Nonce);
                while (!File.Exists(path + ".payload")) await Task.Delay(150, cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                request.Payload = JsonSerializer.Deserialize<JsonElement>(PluginPaths.ReadText(path + ".payload"), PluginPaths.Json);
            }
            response.Payload = await dispatch(request, new NativeOperationContext(path), cancellation.Token);
            response.Success = true;
        }
        catch (Exception ex)
        { response.Error = OperationAccessRules.Message(ex); response.Failure = OperationAccessRules.NeedsElevation(ex) ? "permission" : OperationAccessRules.IsLocked(ex) ? "locked" : "other"; }
        PluginPaths.Write(path + ".result", response);
        return response.Success ? 0 : 1;
    }
}
internal sealed class NativeOperationContext
{
    private readonly string _path;
    internal NativeOperationContext(string path) => _path = path;
    internal void Report(BypassProgressState state) { try { PluginPaths.Write(_path + ".progress", state); } catch (IOException) { } }
    internal async Task StartSteamAsync(bool clearCache, CancellationToken ct)
    {
        PluginPaths.Write(_path + ".start", new NativeSteamStart { ClearCache = clearCache });
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(125));
        while (!File.Exists(_path + ".start-result")) await Task.Delay(150, timeout.Token);
        var result = PluginPaths.Read<NativeSteamStart>(_path + ".start-result");
        if (!result.Success) throw new IOException("Steam belum dapat dibuka. " + result.Error);
    }
}
