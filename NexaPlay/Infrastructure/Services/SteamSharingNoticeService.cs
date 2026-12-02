using NexaPlay.Contracts.Services;
using NexaPlay.Core.Constants;
using NexaPlay.Core.Helpers;
using NexaPlay.Core.Models;
using System.Text.Json;

namespace NexaPlay.Infrastructure.Services;

public sealed class SteamSharingNoticeService : ISteamSharingNoticeService
{
    private readonly string _path;
    private readonly TimeProvider _time;
    private readonly IAppLogService _log;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _acceptedVisitVersion = -1;
    private int _visitVersion;

    public SteamSharingNoticeService(TimeProvider time, IAppLogService log)
        : this(Path.Combine(AppConstants.AppDataPath, "steam-sharing-notice.json"), time, log) { }

    public SteamSharingNoticeService(string path, TimeProvider time, IAppLogService log)
    {
        _path = Path.GetFullPath(path);
        _time = time;
        _log = log;
    }

    public bool IsVisitAccepted => Volatile.Read(ref _acceptedVisitVersion) == Volatile.Read(ref _visitVersion);

    public void EndVisit()
    {
        Interlocked.Increment(ref _visitVersion);
    }

    public async Task<bool> NeedsAcknowledgementAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (IsVisitAccepted) return false;
        var visit = _visitVersion;
        await _lock.WaitAsync(ct);
        try
        {
            if (visit == _visitVersion && IsVisitAccepted) return false;
            SteamSharingNoticeState? state = null;
            try
            {
                if (File.Exists(_path))
                    state = JsonSerializer.Deserialize<SteamSharingNoticeState>(await File.ReadAllTextAsync(_path, ct));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                _log.Log("SharingNotice", $"Reminder could not be read ({ex.GetType().Name}); acknowledgement required.");
            }
            ct.ThrowIfCancellationRequested();
            if (visit != _visitVersion) return true;
            var show = SteamSharingNoticeRules.ShouldShow(state, _time.GetUtcNow());
            if (!show) Volatile.Write(ref _acceptedVisitVersion, visit);
            return show;
        }
        finally { _lock.Release(); }
    }

    public async Task<bool> AcknowledgeAsync(bool hasRead, bool suppressTwoDays, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (!hasRead) return false;
        var visit = _visitVersion;
        await _lock.WaitAsync(ct);
        string? temporary = null;
        try
        {
            ct.ThrowIfCancellationRequested();
            if (visit != _visitVersion) return false;
            Volatile.Write(ref _acceptedVisitVersion, visit);
            if (!suppressTwoDays)
            {
                if (File.Exists(_path)) File.Delete(_path);
                return true;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            temporary = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            var state = new SteamSharingNoticeState(SteamSharingNoticeRules.CurrentVersion, _time.GetUtcNow());
            await File.WriteAllTextAsync(temporary, JsonSerializer.Serialize(state), ct);
            ct.ThrowIfCancellationRequested();
            if (visit != _visitVersion) return false;
            File.Move(temporary, _path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _log.Log("SharingNotice", $"Reminder could not be saved ({ex.GetType().Name}); current visit remains acknowledged.");
            return false;
        }
        finally
        {
            if (temporary is not null)
            {
                try { File.Delete(temporary); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            _lock.Release();
        }
    }
}
