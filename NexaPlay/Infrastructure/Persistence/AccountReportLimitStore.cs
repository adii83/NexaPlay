using NexaPlay.Core.Constants;
using NexaPlay.Core.Models;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace NexaPlay.Infrastructure.Persistence;

public sealed class AccountReportLimitStore
{
    public const int MaxReportsPerDay = 3;
    private readonly string _filePath;
    private readonly Func<DateTimeOffset> _clock;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private Dictionary<string, ReportLimitState> _limits = new();
    private readonly bool _unavailable;

    public AccountReportLimitStore() : this(Path.Combine(AppConstants.AppDataPath,
        AppConstants.AccountReportLimitFileName)) { }

    internal AccountReportLimitStore(string path, Func<DateTimeOffset>? clock = null)
    {
        _filePath = path;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (File.Exists(path)) _limits = JsonSerializer.Deserialize<Dictionary<string, ReportLimitState>>(File.ReadAllText(path)) ?? new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { _unavailable = true; }
    }

    public async Task<AccountReportResult> ExecuteAsync(string username,
        Func<CancellationToken, Task<AccountReportResult>> send, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            if (_unavailable || string.IsNullOrWhiteSpace(username))
                return new(false, "Laporan Belum Tersedia", "Riwayat atau identitas laporan belum dapat diperiksa. Buka ulang aplikasi sebelum mencoba lagi.");
            if (File.Exists(_filePath))
                _limits = JsonSerializer.Deserialize<Dictionary<string, ReportLimitState>>(
                    await File.ReadAllTextAsync(_filePath, ct)) ?? new();
            var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("steam:" + username.Trim().ToLowerInvariant())));
            var now = _clock().ToUniversalTime();
            var local = now.ToOffset(TimeSpan.FromHours(7));
            var day = local.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            var reset = new DateTimeOffset(local.Date.AddDays(1), local.Offset);
            _limits.TryGetValue(key, out var previous);
            if (previous?.Date == day && previous.Count >= MaxReportsPerDay)
                return new(false, "Batas Laporan Tercapai", "Maksimal 3 laporan per hari untuk akun Steam ini. Coba lagi besok setelah pukul 00.00 WIB.",
                    Math.Max(1, (int)Math.Ceiling((reset - now).TotalSeconds)));
            if (previous?.LastSentAt is { } last && now < last.AddMinutes(5))
                return new(false, "Tunggu Sebentar", "Laporan akun Steam ini sudah diterima. Tunggu 5 menit sejak laporan terakhir sebelum mengirim lagi.",
                    Math.Max(1, (int)Math.Ceiling((last.AddMinutes(5) - now).TotalSeconds)));

            // Reserve durably before sending, including delivery whose outcome is uncertain.
            _limits[key] = new ReportLimitState { Date = day, Count = previous?.Date == day ? previous.Count + 1 : 1, LastSentAt = now };
            try { await SaveAsync(ct); }
            catch { Restore(key, previous); throw; }
            var result = await send(ct);
            if (!result.Success && !result.DeliveryUncertain)
            {
                Restore(key, previous);
                await SaveAsync(CancellationToken.None);
            }
            return result;
        }
        finally { _lock.Release(); }
    }

    private void Restore(string key, ReportLimitState? previous)
    {
        if (previous is null) _limits.Remove(key);
        else _limits[key] = previous;
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        var tempPath = _filePath + ".tmp";
        await File.WriteAllTextAsync(tempPath, JsonSerializer.Serialize(_limits), ct);
        File.Move(tempPath, _filePath, overwrite: true);
    }

    private sealed class ReportLimitState
    {
        public string Date { get; set; } = "";
        public int Count { get; set; }
        public DateTimeOffset? LastSentAt { get; set; }
    }
}
