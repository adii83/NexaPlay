using NexaPlay.Presentation.Helpers;

internal static class GameOperationFeedbackChecks
{
    internal static void Run()
    {
        // Real service diagnostics must select the appropriate action, not leak raw details.
        var examples = new (string Diagnostic, string? Phase, string Action)[]
        {
            ("Steam belum berhenti setelah 30 detik. Tutup Steam sepenuhnya lalu coba lagi.", null, "exit Steam"),
            ("Lokasi proses Steam belum dapat diperiksa. Tutup Steam lalu coba lagi.", null, "exit Steam"),
            ("File game sudah terpasang, tetapi penyegaran cache atau pembukaan Steam belum selesai. Steam belum mengonfirmasi Clear Download Cache atau belum siap.", "steam-cache", "exit Steam"),
            ("Steam gagal dibuka. Buka Steam secara manual.", "steam-cache", "buka Steam secara manual"),
            ("steam.exe tidak ditemukan. Periksa pemasangan Steam.", "steam-cache", "Periksa instalasi Steam"),
            ("localconfig.vdf akun Steam aktif tidak ditemukan. Buka Steam dan login terlebih dahulu.", null, "login"),
            ("localconfig.vdf berstatus read-only. Sinkronisasi belum dapat disimpan.", null, "izin tulis"),
            ("Struktur Software/Valve/Steam pada localconfig.vdf tidak valid.", null, "Konfigurasi Steam"),
            ("The process cannot access localconfig.vdf because it is being used by another process.", null, "Tutup Steam dan game"),
            ("Buka NexaPlay sebagai Administrator untuk menjalankan bypass.", null, "Administrator"),
            ("Folder game belum dapat ditambahkan ke pengecualian Defender.", null, "antivirus"),
            ("Proses Add/Remove/Bypass lain sedang berjalan. Tunggu sampai selesai.", null, "Tunggu proses lain"),
            ("Proses sedang berjalan", "start", "Tunggu proses lain"),
            ("Format api.json tidak valid", "start", "Hubungi admin"),
            ("There is not enough space on the disk.", null, "ruang penyimpanan"),
            ("Game masih terinstall di Steam. Uninstall dulu dari Steam sebelum Remove Game.", null, "Uninstall game"),
            ("EXE dari exe_hint tidak ditemukan. Periksa folder instalasi dan katalog bypass.", null, "folder instalasi"),
            ("Semua API gagal atau tidak tersedia", "download", "Coba lagi nanti"),
            ("Koneksi unduhan melewati batas waktu. Periksa koneksi lalu coba lagi.", null, "koneksi internet"),
            ("File game mungkin sudah diganti, tetapi bypass belum selesai. Arsip tidak valid atau password salah.", null, "Hubungi admin"),
            ("Data paket bypass tidak valid atau kategori bukan bypass file.", null, "Hubungi admin"),
            ("Unknown fixture error at C:\\secret\\private-file.exe", null, "Silakan coba lagi")
        };
        foreach (var example in examples)
        {
            var message = GameOperationFeedback.FailureMessage(example.Diagnostic, example.Phase);
            if (!message.Contains(example.Action, StringComparison.OrdinalIgnoreCase))
                throw new Exception("Incorrect recovery action for: " + example.Diagnostic);
            if (message.Length > 85 || message.Contains("C:\\") || message.Contains(".vdf") || message.Contains("Exception"))
                throw new Exception("Feedback exposes technical detail or is too long: " + message);
        }
        if (GameOperationFeedback.FailureMessage(null) != "Silakan coba lagi.")
            throw new Exception("Missing diagnostics should use neutral guidance.");
        Console.WriteLine($"Concise operation feedback passed ({examples.Length + 1} cases).");
    }
}
