namespace NexaPlay.Presentation.Helpers;

/// <summary>Short user guidance; technical diagnostics stay in service logs.</summary>
public static class GameOperationFeedback
{
    public const string Processing = "Sedang memproses...";
    public const string Success = "Berhasil.";
    public const string RestartSteamSuccess = "Berhasil Restart Steam.";
    public const string Cancelled = "Proses dibatalkan.";

    public static string FailureMessage(string? detail, string? phase = null)
    {
        var message = detail ?? string.Empty;
        bool Has(params string[] values) => values.Any(value => message.Contains(value, StringComparison.OrdinalIgnoreCase));

        if (Has("Steam belum berhenti", "proses Steam belum dapat diperiksa", "Steam masih berjalan"))
            return "Steam masih berjalan. Silakan exit Steam lalu coba lagi.";
        if (Has("Steam gagal dibuka"))
            return "Silakan buka Steam secara manual, lalu coba lagi.";
        if (Has("steam.exe tidak ditemukan", "Steam tidak ditemukan", "Instalasi Steam tidak ditemukan"))
            return "Steam tidak ditemukan. Periksa instalasi Steam.";
        if (Has("akun Steam aktif", "login terlebih dahulu"))
            return "Buka Steam dan login, lalu coba lagi.";
        if (Has("read-only", "hanya-baca"))
            return "Periksa izin tulis folder, lalu coba lagi.";
        if (Has("Izin dibatalkan")) return "Izin dibatalkan. Coba lagi saat siap.";
        if (Has("Administrator", "Access to the path", "Access is denied", "akses ditolak"))
            return "Izin belum cukup. Coba lagi dan setujui Administrator.";
        if (Has("Defender", "antivirus"))
            return "Izinkan NexaPlay di antivirus, lalu coba lagi.";
        if (Has("lain sedang berjalan", "Proses sedang berjalan", "operasi lain", "another operation"))
            return "Tunggu proses lain selesai, lalu coba lagi.";
        if (Has("being used by another process", "digunakan proses lain", "file sedang dipakai", "sharing violation", "File masih digunakan"))
            return "Tutup Steam dan game, lalu coba lagi.";
        if (Has("disk full", "not enough space", "ruang disk", "ruang penyimpanan"))
            return "Kosongkan ruang penyimpanan, lalu coba lagi.";
        if (Has("localconfig.vdf", "loginusers.vdf"))
            return "Konfigurasi Steam bermasalah. Buka Steam lalu coba lagi.";
        if (Has("Clear Download Cache", "penyegaran cache", "Penantian Steam dibatalkan") || phase == "steam-cache")
            return "Steam belum siap. Silakan exit Steam lalu coba lagi.";
        if (Has("masih terinstall", "masih terpasang"))
            return "Uninstall game dari Steam terlebih dahulu.";
        if (Has("folder instalasi", "exe_hint", "EXE dari"))
            return "Periksa folder instalasi game, lalu coba lagi.";
        if (Has("Semua API gagal", "tidak tersedia", "belum tersedia"))
            return "Unduhan belum tersedia. Coba lagi nanti.";
        if (Has("koneksi", "timeout", "timed out", "HttpRequest", "No such host", "host is known", "network"))
            return "Periksa koneksi internet, lalu coba lagi.";
        if (Has("api.json"))
            return "Data aplikasi bermasalah. Hubungi admin.";
        if (Has("arsip", "archive", "password", "CRC", "paket", "AppID", "target_appid", "UnRAR"))
            return "Paket game bermasalah. Hubungi admin.";
        return "Silakan coba lagi.";
    }
}
