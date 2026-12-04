using System.ComponentModel;

namespace NexaPlay.Infrastructure.Services;

internal static class OperationAccessRules
{
    internal static async Task RetryLockedAsync(Func<Task> action, CancellationToken ct, int timeoutMilliseconds = 10000)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            try { await action(); return; }
            catch (Exception ex) when (IsLocked(ex) && timer.ElapsedMilliseconds < timeoutMilliseconds)
            { await Task.Delay(250, ct); }
        }
    }
    internal static bool IsLocked(Exception error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
            if ((current.HResult & 0xffff) is 32 or 33 or 1224 || current is Win32Exception { NativeErrorCode: 32 or 33 or 1224 }) return true;
        return false;
    }
    internal static bool NeedsElevation(Exception error)
    {
        if (IsLocked(error)) return false;
        for (Exception? current = error; current is not null; current = current.InnerException)
            if (current is UnauthorizedAccessException || current is Win32Exception { NativeErrorCode: 5 or 740 or 1314 } ||
                (current.HResult & 0xffff) is 5 or 740 or 1314) return true;
        return false;
    }
    internal static string Message(Exception error)
    {
        if (error is Win32Exception { NativeErrorCode: 1223 }) return "Izin dibatalkan. Coba lagi saat siap.";
        if (IsLocked(error)) return "File masih digunakan. Tutup aplikasi yang memakainya lalu coba lagi.";
        if (NeedsElevation(error)) return "Izin belum cukup. Setujui permintaan Administrator lalu coba lagi.";
        if (error is TimeoutException) return "Proses belum selesai setelah batas tunggu. Coba lagi.";
        return error.Message;
    }
}
