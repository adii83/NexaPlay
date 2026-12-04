using NexaPlay.Contracts.Services;
using NexaPlay.Core.Constants;
using NexaPlay.Core.Enums;
using NexaPlay.Core.Models;
using NexaPlay.Infrastructure.Persistence;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace NexaPlay.Infrastructure.Services;

public sealed class TelegramAccountReportService : IAccountReportService
{
    private const string BotToken = "8122332462:AAEI6rjePyDkKiSzIl6XpLRSp1H36xVUfaw";
    private const string ChatId = "8491267458";

    private readonly AccountReportLimitStore _limitStore;
    private readonly IAppLogService _log;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };

    public TelegramAccountReportService(AccountReportLimitStore limitStore, IAppLogService log)
    {
        _limitStore = limitStore;
        _log = log;
    }

    public Task<AccountReportResult> ReportAsync(FixEntry entry, CancellationToken ct = default) =>
        ReportDetailsAsync(entry,"credentials_invalid",string.Empty,ct);

    public async Task<AccountReportResult> ReportDetailsAsync(FixEntry entry,string reason,string note,CancellationToken ct=default)
    {
        if (!entry.IsSteamType
            || entry.AppId <= 0
            || string.IsNullOrWhiteSpace(entry.Title)
            || string.IsNullOrWhiteSpace(entry.Username)
            || string.IsNullOrWhiteSpace(entry.Password))
        {
            return new(false, "Laporkan Akun", "Data akun Steam tidak ditemukan. Coba buka ulang halaman ini.");
        }

        var text = string.Join('\n',
            "🚨 Laporan Akun Steam",
            $"AppID : {entry.AppId} ",
            $"Game  : {entry.Title} ",
            $"User  : {entry.Username} ",
            $"Pass  : {entry.Password} ",
            $"Kendala: {ReasonLabel(reason)} (dilaporkan user)",
            string.IsNullOrWhiteSpace(note)?"":$"Catatan: {note}");

        try
        {
            return await _limitStore.ExecuteAsync(entry.Username, async token =>
            {
            using var response = await _http.PostAsJsonAsync(
                $"https://api.telegram.org/bot{BotToken}/sendMessage",
                new { chat_id = ChatId, text },
                token);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<TelegramResponse>(cancellationToken: token);
            if (result?.Ok != true)
            {
                throw new HttpRequestException("Telegram menolak laporan.");
            }

            _log.Log("AccountReport", $"Telegram report sent appid={entry.AppId} category={entry.Category}");
            return new(true, "Laporan Terkirim", "Laporan akun sudah dikirim. Admin akan segera memeriksa.");
            }, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _log.Log("AccountReport", $"Telegram report failed appid={entry.AppId} category={entry.Category} error={ex.GetType().Name}");
            return new(false, "Status Laporan Belum Pasti", "Status pengiriman laporan belum dapat dipastikan. Tunggu 5 menit sebelum mencoba lagi.",
                DeliveryUncertain: true);
        }
    }

    internal static string ReasonLabel(string reason) => reason switch
    {
        "credentials_invalid" => "Username atau password tidak sesuai",
        "guard_code_failed" => "Kode verifikasi tidak berfungsi",
        "locked" => "Akun terkunci",
        "banned" => "Akun diblokir",
        "password_changed" => "Password berubah",
        "slow_response" => "Respons lambat",
        _ => "Kendala lain"
    };

    private sealed class TelegramResponse
    {
        [JsonPropertyName("ok")]
        public bool Ok { get; init; }
    }
}
