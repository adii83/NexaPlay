# NexaPlay Migration — shell P01 dan fondasi Rust P02

Shell Windows Tauri yang memakai profil uji sendiri. Source WinUI di `../NexaPlay`
adalah acuan. Fitur katalog, akun, operasi Steam dan layanan produksi belum
dihubungkan. [Panduan P02](../docs/ai/reference/P02_CORE_RUNTIME.md) menjelaskan
aturan domain, executor bersama, penyimpanan profil dan pengujian parity.

Keputusan, target minimum dan probe yang belum lulus:
[P01_SHELL_FOUNDATION](../docs/ai/reference/P01_SHELL_FOUNDATION.md).
[Hasil fondasi](../docs/ai/checkpoints/2026-12-09-p01-shell-foundation.md) dan
[hasil navigasi](../docs/ai/checkpoints/2026-12-09-p01-navigation.md) menutup
P01-01–P01-04; [batas command/config P01-05](../docs/ai/reference/P01_COMMAND_BOUNDARY.md)
dan [lifecycle P01-06](../docs/ai/reference/P01_SHELL_LIFECYCLE.md) juga selesai.
[P01 selesai](../docs/ai/checkpoints/2026-12-27-p01-completion.md) pada v1.2.0.
Uji Windows minimum pada mesin bersih dijadwalkan di P10-08. Otomasi desktop proyek
menggunakan skill agent-desktop, sesuai preferensi pengguna.

Sidebar menyediakan Home, Games, Library, Bypass Games, Steam Sharing dan
Settings sebagai kerangka halaman. Kembali/Forward dan reload memakai history
lokal; fokus menuju judul setelah navigasi. Tab/Enter, skip link dan sidebar
compact tersedia. [Kontrak token dan navigasi](../docs/ai/reference/P01_NAVIGATION_SHELL.md).
Halaman fitur masih menampilkan pesan sedang disiapkan.

Build normal hanya memberi permission shell_status pada webview lokal main.
Frontend mengirim envelope schema version 1 dan hanya menerima DTO publik.
Kredensial opsional dibaca backend dari config/secrets.json pada profil runtime,
sesuai [template tanpa nilai privat](config/secrets.example.json); file bukan
asset frontend dan tidak di-embed. Check kini mencakup `--all-features` agar
kode probe ikut dites/lint. Sesudah Check/probe, buat BuildDebug/BuildRelease
normal tanpa feature/config probe untuk artifact aplikasi.

## Prasyarat

Windows x64 dengan MSVC C++ build tools, Windows SDK dan WebView2 Evergreen.
Pasang [Rustup MSVC](https://rust-lang.org/tools/install/) serta Node 24.15+
sebelum setup. Versi Rust/components dikunci `../rust-toolchain.toml`; npm dan
Cargo memakai lockfile. Node diperlukan saat build, tidak untuk menjalankan EXE.

Di root repository (atau gunakan path absolut skrip dari cwd lain):

```powershell
.\tools\migration.ps1 Setup
.\tools\migration.ps1 Parity
.\tools\migration.ps1 Check
.\tools\migration.ps1 BuildDebug
.\tools\migration.ps1 BuildRelease
.\tools\migration.ps1 Dev
```

Parity membutuhkan .NET 8 SDK untuk memverifikasi acuan C# di mesin pengembang.
Tes murni Rust dapat dijalankan terpisah dengan `cargo test --locked -p nexaplay-core`.
Setup menambahkan Cargo bin hanya pada PATH proses, mengunduh toolchain proyek
bila belum ada, lalu `npm ci --ignore-scripts`. Hook instalasi dependency tidak
diperlukan. Semua perintah gagal bila langkah sebelumnya gagal. BuildDebug dan
BuildRelease menghasilkan EXE dengan asset lokal di
`../target/{debug,release}/nexaplay-migration.exe` tanpa installer.
Dev menjalankan Vite hanya pada `127.0.0.1:1420` dan window Tauri profil migration.

### Paket uji P01-07

Dari root, jalankan `./tools/migration.ps1 PackageProbe` untuk membuat NSIS x64
di `target/release/bundle/nsis/`. Jalankan `./tools/p01/package/test-platform.ps1`
untuk memeriksa syarat platform dengan NSIS 3.13 milik Tauri. Skrip menerima
`-MakeNsis` untuk lokasi kompiler lain. Kasus host mengharapkan Windows x64
build 17763 atau lebih baru dan WebView2 terdaftar.

Paket **NexaPlay Migration Probe** memakai profil migration, berisi helper dummy
dan tidak mengunduh WebView2. Hanya gunakan pada lingkungan uji. Pilih direktori
kosong terpisah dan pertahankan data aplikasi saat uninstall. Jangan aktifkan
`/DELETEAPPDATA`. Kembalikan build normal setelah probe. Lihat
[prosedur dan batas verifikasi](../docs/ai/checkpoints/2026-12-27-p01-package.md).

Pratinjau tampilan browser (`npm run dev` di folder ini) menampilkan **Pratinjau
tampilan.** tanpa mengaku berhasil menghubungkan backend Rust. EXE menampilkan
**Aplikasi siap.** sesudah command DTO Rust berhasil.

### Uji Sharing dan dependensi

Jalankan `./tools/migration.ps1 SharingProbe` hanya untuk build Debug sintetis.
Ikuti [urutan panel](../docs/ai/reference/P01_COMMAND_BOUNDARY.md) dan bangun
kembali Debug/Release normal setelahnya. `./tools/migration.ps1 DependencyProbe`
memakai workspace terpisah, PowerShell 7 dan 7-Zip lokal. Baca
[batas dan prasyarat](../docs/ai/checkpoints/2026-12-27-p01-completion.md).

## Isolasi

Identifier `org.nexaplay.migration`; semua state di
`%LOCALAPPDATA%\org.nexaplay.migration\`. Sembilan direktori: config, data, cache,
license, logs, temp, steam-fixture, plugin-fixture, webview. Layout diagnostik
backend di `config/profile-layout.json`, log lifecycle JSONL terbatas di
`logs/lifecycle.jsonl` (+satu file sebelumnya). Lihat
[startup, recovery dan probe lifecycle](../docs/ai/reference/P01_SHELL_LIFECYCLE.md).
WebView2 memakai data directory eksplisit dalam profil ini.

Root/profile directory yang dialihkan symlink/junction atau berisi file pada
posisi direktori ditolak sebelum pembuatan store. Tes Rust memakai temp root dan
sentinel data harian sintetis, termasuk junction negatif pada Windows. Shell
tidak menerima path/profil dari frontend atau memuat konfigurasi privat C#.
Belum ada plugin sistem, endpoint layanan atau command operasi pada shell ini.

Jangan memakai launcher harian untuk pengujian migrasi. Build/preview tidak
membuktikan dukungan Windows minimum, installer/offline WebView2, parity fitur,
atau performa perangkat rendah. Gunakan tombol Close native dan verifikasi PID untuk
smoke; `agent-desktop close-app` memiliki temuan timeout yang belum diselesaikan.
