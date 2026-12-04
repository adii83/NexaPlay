using NexaPlay.Core.Constants;

namespace NexaPlay.Infrastructure.Services;

/// <summary>One Add/Remove/Bypass per Windows profile, without thread-affine mutex ownership.</summary>
internal sealed class GameOperationLease : IDisposable
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private readonly FileStream _file;
    private GameOperationLease(FileStream file) => _file = file;

    internal static GameOperationLease? TryEnter(string? directory = null)
    {
        if (!Gate.Wait(0)) return null;
        try
        {
            directory ??= AppConstants.AppDataPath;
            Directory.CreateDirectory(directory);
            return new(new FileStream(Path.Combine(directory, "game-operation.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
        }
        catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33)
        { Gate.Release(); return null; }
        catch { Gate.Release(); throw; }
    }

    public void Dispose() { _file.Dispose(); Gate.Release(); }
    internal static async Task<GameOperationLease> EnterAsync(string? directory, CancellationToken ct, int timeoutMilliseconds = 30000)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var lease = TryEnter(directory);
            if (lease is not null) return lease;
            if (timer.ElapsedMilliseconds >= timeoutMilliseconds) throw new IOException("Proses lain belum selesai. Tunggu lalu coba lagi.");
            await Task.Delay(150, ct).ConfigureAwait(false);
        }
    }
}
