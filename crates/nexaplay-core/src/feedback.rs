//! Match the first applicable recovery action. Raw diagnostics stay in the backend.
pub fn failure_message(detail: Option<&str>, phase: Option<&str>) -> &'static str {
    let message = detail.unwrap_or_default().to_ascii_lowercase();
    let has = |keys: &[&str]| keys.iter().any(|key| message.contains(key));
    if has(&[
        "steam belum berhenti",
        "proses steam belum dapat diperiksa",
        "steam masih berjalan",
    ]) {
        return "Steam masih berjalan. Silakan exit Steam lalu coba lagi.";
    }
    if has(&["steam gagal dibuka"]) {
        return "Silakan buka Steam secara manual, lalu coba lagi.";
    }
    if has(&[
        "steam.exe tidak ditemukan",
        "steam tidak ditemukan",
        "instalasi steam tidak ditemukan",
    ]) {
        return "Steam tidak ditemukan. Periksa instalasi Steam.";
    }
    if has(&["akun steam aktif", "login terlebih dahulu"]) {
        return "Buka Steam dan login, lalu coba lagi.";
    }
    if has(&["read-only", "hanya-baca"]) {
        return "Periksa izin tulis folder, lalu coba lagi.";
    }
    if has(&["izin dibatalkan"]) {
        return "Izin dibatalkan. Coba lagi saat siap.";
    }
    if has(&[
        "administrator",
        "access to the path",
        "access is denied",
        "akses ditolak",
    ]) {
        return "Izin belum cukup. Coba lagi dan setujui Administrator.";
    }
    if has(&["defender", "antivirus"]) {
        return "Izinkan NexaPlay di antivirus, lalu coba lagi.";
    }
    if has(&[
        "lain sedang berjalan",
        "proses sedang berjalan",
        "operasi lain",
        "another operation",
    ]) {
        return "Tunggu proses lain selesai, lalu coba lagi.";
    }
    if has(&[
        "being used by another process",
        "digunakan proses lain",
        "file sedang dipakai",
        "sharing violation",
        "file masih digunakan",
    ]) {
        return "Tutup Steam dan game, lalu coba lagi.";
    }
    if has(&[
        "disk full",
        "not enough space",
        "ruang disk",
        "ruang penyimpanan",
    ]) {
        return "Kosongkan ruang penyimpanan, lalu coba lagi.";
    }
    if has(&["localconfig.vdf", "loginusers.vdf"]) {
        return "Konfigurasi Steam bermasalah. Buka Steam lalu coba lagi.";
    }
    if has(&[
        "clear download cache",
        "penyegaran cache",
        "penantian steam dibatalkan",
    ]) || phase == Some("steam-cache")
    {
        return "Steam belum siap. Silakan exit Steam lalu coba lagi.";
    }
    if has(&["masih terinstall", "masih terpasang"]) {
        return "Uninstall game dari Steam terlebih dahulu.";
    }
    if has(&["folder instalasi", "exe_hint", "exe dari"]) {
        return "Periksa folder instalasi game, lalu coba lagi.";
    }
    if has(&["semua api gagal", "tidak tersedia", "belum tersedia"]) {
        return "Unduhan belum tersedia. Coba lagi nanti.";
    }
    if has(&[
        "koneksi",
        "timeout",
        "timed out",
        "httprequest",
        "no such host",
        "host is known",
        "network",
    ]) {
        return "Periksa koneksi internet, lalu coba lagi.";
    }
    if has(&["api.json"]) {
        return "Data aplikasi bermasalah. Hubungi admin.";
    }
    if has(&[
        "arsip",
        "archive",
        "password",
        "crc",
        "paket",
        "appid",
        "target_appid",
        "unrar",
    ]) {
        return "Paket game bermasalah. Hubungi admin.";
    }
    "Silakan coba lagi."
}
