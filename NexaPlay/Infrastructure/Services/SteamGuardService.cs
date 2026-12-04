using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MimeKit;
using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Threading;
using NexaPlay.Contracts.Services;

namespace NexaPlay.Infrastructure.Services
{
    public sealed class SteamGuardService : ISteamGuardService
    {
        private readonly IAppLogService _log;
        private readonly Func<string, CancellationToken, Task<string>> _fetch;
        private readonly TimeSpan _timeout;

        public SteamGuardService(IAppLogService log) : this(log, FetchFromMailAsync, TimeSpan.FromSeconds(30)) { }

        internal SteamGuardService(IAppLogService log, Func<string, CancellationToken, Task<string>> fetch, TimeSpan timeout)
        {
            _log = log;
            _fetch = fetch;
            _timeout = timeout;
        }

        public async Task<string> FetchLatestSteamGuardCodeAsync(string username, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(username)) return NexaPlay.Core.Helpers.SteamSharingNativeRules.NoEmailCodeMessage;
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(_timeout);
            var token = deadline.Token;
            _log.Log("SteamGuard", "Native email lookup started.");
            try
            {
                // Transport setup and continuations must not occupy the WinUI dispatcher.
                var result = await Task.Run(() => _fetch(username, token), token).WaitAsync(token).ConfigureAwait(false);
                _log.Log("SteamGuard", "Native email lookup completed.");
                return result;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                _log.Log("SteamGuard", "Native email lookup timed out.");
                return "Error: Pengambilan kode melewati batas 30 detik. Periksa koneksi, lalu coba lagi.";
            }
        }

        public static Action<string>? Log { get; set; }
        
        private static void LogInfo(string message)
        {
            try { Log?.Invoke($"[SteamGuard] {message}"); } catch { }
        }

        private static async Task<string> FetchFromMailAsync(string targetEmail, CancellationToken cancellationToken)
        {
            // Konfigurasi Email IMAP (HARAP DIGANTI dengan Email Dummy Anda)
            string imapServer = "imap.gmail.com";
            int port = 993;
            
            // TODO: Tulis alamat email akun Gmail Master Anda di sini (Email yang menerima steam guard forward)
            string myEmail = "residentevil83geel@gmail.com"; 
            string appPassword = "ebeycoskkfxjfcgp"; 
            
            // Validasi setup lokal
            if (myEmail == "email_utama_anda@gmail.com")
            {
                return "Error: Harap ganti variabel 'myEmail' dengan email asli Anda di SteamGuardService.cs baris 32!";
            }

            if (appPassword == "ganti_dengan_pass_app") 
            {
                return "Error: Harap isi 'appPassword' Anda pada SteamGuardService.cs baris 33!";
            }

            try
            {
                using (var client = new ImapClient())
                {
                    client.Timeout = 15000;
                    // For demo-purposes, accept all SSL certificates (in case the server supports STARTTLS)
                    client.ServerCertificateValidationCallback = (s, c, h, e) => true;

                    LogInfo($"Menghubungkan ke {imapServer} port {port}...");
                    await client.ConnectAsync(imapServer, port, true, cancellationToken).ConfigureAwait(false);

                    LogInfo($"Login menggunakan {myEmail}...");
                    await client.AuthenticateAsync(myEmail, appPassword, cancellationToken).ConfigureAwait(false);

                    // Buka Inbox (Hanya Baca)
                    var inbox = client.Inbox;
                    if (inbox == null) return "Error: Gagal mengakses Inbox.";
                    await inbox.OpenAsync(FolderAccess.ReadOnly, cancellationToken).ConfigureAwait(false);

                    LogInfo($"Pencarian Email Steampowered...");
                    
                    // Filter: Diterima dari Steampowered dalam 30 menit terakhir
                    var query = SearchQuery.FromContains("noreply@steampowered.com")
                               .And(SearchQuery.DeliveredAfter(DateTime.UtcNow.AddMinutes(-30)));
                               
                    // Filter ekstra: memastikan email memuat username game spesifik yang di-klik
                    if (!string.IsNullOrWhiteSpace(targetEmail))
                    {
                        query = query.And(SearchQuery.BodyContains(targetEmail));
                    }

                    var uids = await inbox.SearchAsync(query, cancellationToken).ConfigureAwait(false);
                    if (uids.Count == 0)
                    {
                        LogInfo("Tidak ada email kode Steam Guard terbaru dalam 30 menit terakhir.");
                        await client.DisconnectAsync(true, cancellationToken).ConfigureAwait(false);
                        return NexaPlay.Core.Helpers.SteamSharingNativeRules.NoEmailCodeMessage;
                    }

                    // Ambil UID terbaru (UID yang paling besar biasanya yang paling baru)
                    var latestUid = uids.OrderByDescending(x => x).First();
                    var message = await inbox.GetMessageAsync(latestUid, cancellationToken).ConfigureAwait(false);

                    LogInfo($"Memeriksa pesan terbaru: {message.Subject}...");

                    // Ekstrak Teks untuk Regex.
                    string bodyText = message.TextBody ?? message.HtmlBody ?? "";

                    var code = ReadCodeForAccount(bodyText, targetEmail);
                    LogInfo(code == NexaPlay.Core.Helpers.SteamSharingNativeRules.NoEmailCodeMessage
                        ? "Kode untuk akun yang dipilih belum tersedia." : "Kode untuk akun yang dipilih ditemukan.");
                    await client.DisconnectAsync(true, cancellationToken).ConfigureAwait(false);
                    return code;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                LogInfo($"Koneksi/Fetch gagal: {ex.Message}");
                return $"Error: Gagal mengakses Gmail ({ex.Message})";
            }
        }

        internal static string ReadCodeForAccount(string body, string username)
        {
            if (string.IsNullOrWhiteSpace(username) || !Regex.IsMatch(body,
                @"(?<![A-Za-z0-9_])" + Regex.Escape(username.Trim()) + @"(?![A-Za-z0-9_])",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return NexaPlay.Core.Helpers.SteamSharingNativeRules.NoEmailCodeMessage;
            var match = Regex.Matches(body, @"\b[A-Z0-9]{5}\b").Cast<Match>()
                .FirstOrDefault(m => !m.Value.Equals(username.Trim(), StringComparison.OrdinalIgnoreCase) && m.Value != "STEAM");
            return match?.Value ?? NexaPlay.Core.Helpers.SteamSharingNativeRules.NoEmailCodeMessage;
        }
    }
}
