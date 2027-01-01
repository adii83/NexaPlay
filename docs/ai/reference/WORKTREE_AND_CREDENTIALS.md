# Worktree main, migrasi Rust dan kredensial lokal

Panduan ini berlaku ketika memilih workspace, melanjutkan migrasi, menyiapkan
build lokal, atau mengakses implementasi yang memuat kredensial.

## Pilih folder dan branch sebelum mengedit

| Pekerjaan | Folder | Branch |
| --- | --- | --- |
| WinUI existing, perbaikan dan build harian | `D:\My Project\NEXAPLAY\Apps\NexaPlay` | `main` |
| Migrasi bertahap seluruh C# ke Rust/Tauri | `D:\My Project\NEXAPLAY\Apps\NexaPlay-Rust` | `codex/nexaplay-rust-migration` |

Jalankan `git rev-parse --show-toplevel`, `git branch --show-current` dan
`git status --short` di folder target. Ketiganya harus sesuai tugas sebelum
write/build/commit. Tool agent harus memakai working directory absolut yang
benar; cwd chat yang masih menunjuk folder utama bukan alasan menulis migrasi
di main. Buka folder Rust sebagai workspace chat khusus migrasi bila tersedia.

Kedua folder merupakan Git worktree satu repository. Source, perubahan lokal,
index dan output build per folder terpisah; object Git dan daftar branch tetap
bersama. Folder main tetap di main dan folder Rust tetap di branch migrasi.
Update main tidak otomatis mengubah migration; integrasi main ke migration
dilakukan secara sengaja dan diverifikasi. Merge/push migrasi ke main mengikuti
instruksi pengguna, bukan langkah otomatis setelah build.

## Tiga implementasi privat

File berikut adalah lokal, tetap diperlukan untuk build C# existing dan tetap
di-ignore di kedua worktree:

- `NexaPlay/Infrastructure/Services/SteamGuardService.cs`: IMAP/email.
- `NexaPlay/Infrastructure/Services/TelegramAccountReportService.cs`: laporan Telegram.
- `NexaPlay/Core/Constants/SteamSharingWebsiteSettings.cs`: akses website Sharing.

Simpan implementasi contoh tanpa nilai privat pada pasangan `.cs.example`.
Clone/worktree baru tidak otomatis mempunyai file ignored. Ketika diperlukan,
salin file lokal secara langsung hanya setelah path tujuan dipastikan ignored
dan tidak tracked. Periksa dengan `git check-ignore -v -- <path>` serta
`git ls-files -- <path>`; perintah kedua harus kosong. Hash dapat digunakan
untuk memverifikasi copy tanpa mencetak isi. File asli main tetap dipertahankan.

Pada pemisahan 5 Desember 2026, ketiga file tersebut dan seed
`NexaPlay/data/catalog/catalog_seed.sqlite` disalin ke worktree Rust, dengan
hash sumber/salinan sama. Ini salinan independen: perubahan nilai/implementasi
di satu folder tidak otomatis memperbarui folder lain. Perubahan implementasi
privat tetap perlu template yang disanitasi agar clone berikutnya mempunyai
kode yang sesuai.

Nilai kredensial tetap berada di file privat, tidak dalam patch, log, laporan,
Graphify, fixture, source Rust, Cargo.toml atau frontend bundle. Hindari
`git add -f` untuk file privat. Ignore mengatur Git; literal yang dikompilasi
dari source C# masih dapat terbawa binary existing.

## Konfigurasi privat pada port Rust

Source service Rust dapat dilacak selama tidak memuat nilai privat. Baca nilai
dari konfigurasi runtime yang di-ignore, misalnya `.private/runtime/secrets.toml`,
atau environment backend. Template versioned hanya memuat placeholder.
Konfigurasi privat tidak di-embed dengan `include_str!`/`include_bytes!` dan
tidak ditempatkan pada variabel frontend `VITE_*`. Terapkan ini saat mem-port
ketiga service; jangan menyalin literal C# ke file Rust atau TypeScript.

P01-05 kini menyediakan [loader JSON runtime backend](P01_COMMAND_BOUNDARY.md)
di `org.nexaplay.migration/config/secrets.json` pada LocalAppData. Template kosong
versioned berada di desktop/config; nilai tiga source privat tidak disalin dan
belum dipakai layanan nyata. Probe memakai credential sintetis pada profil temp.

## Batas isolasi runtime

Worktree tidak otomatis memisahkan `%LOCALAPPDATA%\NexaPlay`, lisensi/cache
pengguna, `%LOCALAPPDATA%\NexaPlayPlugin`, instalasi Steam, folder game,
endpoint website/IMAP/Telegram, Supabase atau R2.

Sebelum smoke test migration, gunakan profile/app identifier dan direktori data
migrasi tersendiri, misalnya `NexaPlayMigration`, database copy/fixture, serta
adapter simulasi operasi Steam/file/Defender. Nilai contoh adalah target
konfigurasi yang perlu diimplementasikan, bukan isolasi runtime yang sudah aktif.
Port Tauri belum dibuat pada tahap pemisahan folder ini.

Pembaruan 9 Desember 2026: [fondasi P01](P01_SHELL_FOUNDATION.md) kini memakai
identifier `org.nexaplay.migration`, sembilan direktori di LocalAppData identifier
tersebut dan WebView data directory eksplisit. [Checkpoint smoke](../checkpoints/2026-12-09-p01-shell-foundation.md)
membuktikan isolasi shell serta data harian sebelum/sesudah. Steam/plugin masih
fixture roots; integrasi nyata berikutnya tetap harus mengikuti batas ini.

Build C# baseline di folder Rust boleh dilakukan untuk compile parity.
Launcher existing dapat menutup proses `NexaPlay.exe` dan membuka aplikasi
dengan data pengguna existing; jangan menjalankannya sebagai smoke test migrasi
tanpa profile isolasi. Uji akun, kirim laporan, aktivasi lisensi atau operasi
Steam nyata mengikuti permintaan pengguna untuk uji tersebut.

## Melanjutkan pekerjaan AI

1. Tentukan jalur main atau migrasi menggunakan tabel dan verifikasi Git.
2. Baca handoff dan dokumen fitur pada worktree yang dipilih. Untuk migrasi,
   baca juga `docs/ai/analysis/2026-12-05-target-tauri-rust.md` pada worktree Rust.
3. Pertahankan aturan ignore dan batas runtime di atas sebelum mengubah service.
4. Simpan checkpoint pada worktree tugas; catatan migrasi tidak dipindahkan ke
   main sebagai bagian pekerjaan fitur biasa.
5. Sebelum commit, pastikan ketiga file privat tetap ignored/untracked dan
   daftar file yang akan dicatat sesuai ruang lingkup tugas.

Pemisahan source/build selesai ketika folder main berada pada main, folder Rust
pada branch migrasi, seluruh catatan sesi ada di Rust, file privat terjaga, dan
pemeriksaan ignore/hash lulus. Pemisahan runtime harus diverifikasi tersendiri
ketika aplikasi migrasi mulai dapat dijalankan.

