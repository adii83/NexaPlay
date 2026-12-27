# P01-05 — Batas command dan konfigurasi privat

Status: selesai pada 9 Desember 2026. [Checkpoint native dan bukti](../checkpoints/2026-12-09-p01-command-boundary.md).
Ini fondasi IPC/config shell; operasi file/Steam, Sharing dan kredensial provider
belum dipindahkan atau dihubungkan ke layanan nyata.

## Kontrak command

Build normal hanya mendaftarkan `shell_status`. [build.rs](../../../desktop/src-tauri/build.rs)
mendaftarkan command pada AppManifest agar Tauri menerapkan ACL aplikasi.
[Capability main-local](../../../desktop/src-tauri/capabilities/main-local.json)
hanya memberi `allow-shell-status` ke webview `main`, `local=true`; tidak ada
remote URL grant, wildcard window, `core:default` atau plugin file/shell/HTTP.
Config aplikasi secara eksplisit memilih hanya capability tersebut.

Backend memeriksa label dan URL native webview, bukan nilai `origin`/`label`
dari frontend. URL dokumen dibatasi pada root/index.html asset aplikasi; path
lain, query, userinfo, port lain, file/data URL dan origin lookalike ditolak.
Dev localhost 127.0.0.1:1420 hanya berlaku pada debug, bukan Release. Navigation
memakai policy yang sama; pembuatan window baru melalui konten ditolak.

URL yang dibaca handler adalah URL top-level webview. Provenance frame dan
penolakan remote sebelum handler tetap dijaga runtime authority Tauri/ACL;
frame-src pada CSP normal tetap none. Jangan menganggap cek URL top-level ini
sendiri sebagai otorisasi iframe. Model Sharing/frame lengkap tetap P01-08.

Payload yang sah:

```json
{"request":{"schemaVersion":1}}
```

[boundary.rs](../../../desktop/src-tauri/src/boundary.rs) menolak field tambahan
pada envelope maupun request, tipe/binary yang salah dan versi selain 1.
Envelope JSON dibatasi 1024 byte setelah parsing/serialisasi; ini bukan batas
alokasi transport WebView sebelum parsing. Error hanya mengirim `code` stabil
(`invalid_payload`, `unsupported_schema`, `payload_too_large`, `caller_denied`),
tanpa menggemakan payload, path atau isi konfigurasi.

Response hanya DTO `schemaVersion`, `profile`, `mode`, `version`. Tidak ada
command config read, path arbitrer, dispatcher operasi serbaguna atau akses
filesystem dari frontend. Port fitur berikut harus membuat DTO/use case dan
permission khusus, bukan memperluas grant ke remote/semua command.

## Konfigurasi privat runtime

[private_config.rs](../../../desktop/src-tauri/src/private_config.rs) membaca
`%LOCALAPPDATA%/org.nexaplay.migration/config/secrets.json` sebelum window dibuat.
File opsional: bila belum ada, shell berjalan tanpa kredensial. Salin
[template](../../../desktop/config/secrets.example.json) ke lokasi runtime itu
bila service masa depan memerlukannya. Jangan menaruh file berisi nilai privat
di public/dist, resource bundle, source Rust, build env atau `VITE_*`.

Schema version 1 mempunyai bagian opsional `sharing` (username/password),
`steamGuard` (email/appPassword), `accountReports` (botToken/chatId). Nilai tidak
diambil dari tiga file C# privat, tidak ditulis ulang dan belum dipakai untuk
login/provider. Template menggunakan null, tanpa nilai asli.

Loader membatasi file 16 KiB, menolak file redirect/reparse, schema/field/tipe salah,
nilai kosong, control character atau >4096 byte. Data dipegang pada State backend;
tipe tidak mengimplementasikan Debug/Serialize. Error config menjadi kode generik
`invalid_private_config`; perbaiki JSON mengikuti template jika loader menolaknya.
Ini config lokal privat, bukan enkripsi/secret store atau jaminan perlindungan
dari proses lain milik pengguna yang sama. Pemeriksaan metadata/open bukan
klaim proteksi race filesystem penuh; persistence/Windows gate tetap berlaku.

## Menjalankan probe terpisah

Probe memakai feature `boundary-probe` dan frontendDist khusus `tools/p01/boundary`.
Keduanya harus dipilih bersamaan; tidak masuk build normal:

```powershell
# Di desktop/, Cargo bin tersedia pada PATH proses.
npm run tauri -- build --debug --no-bundle --features boundary-probe --config src-tauri/tauri.boundary.conf.json
```

Salin EXE probe ke folder `.private/` sebelum membuat build normal berikutnya.
Probe membuat profile temp baru dengan credential sintetis runtime dan server
127.0.0.1 ber-port acak untuk panel remote. Command canary
`fixture_file_operation`/`fixture_steam_operation` hanya mengembalikan marker
bila handler tercapai; tidak pernah melakukan operasi file/Steam. Permission
keduanya tidak diberikan, sehingga invoke yang benar harus ditolak ACL.

Panel lokal memeriksa DTO serta payload invalid dan penolakan canary; panel
remote memeriksa penolakan status, canary dan spoofing origin. Bridge invoke
yang hilang dianggap FAIL. Untuk canary terdaftar, error command-not-found
tidak diterima sebagai bukti ACL. Tekan **Jalankan pemeriksaan** melalui
agent-desktop pada halaman lokal untuk membuka panel website sintetis. Tekan
tombol yang sama di panel remote. Kembali ke lokal dan tekan **Periksa penutupan**
setelah kedua navigasi ditolak. Ulangi satu kali lalu Close native pada halaman
lokal. [Bukti P01-08](../checkpoints/2026-12-27-p01-completion.md).

Setelah probe, jalankan build normal Debug/Release tanpa feature/config probe.
build.rs membuang tiga file permission uji (dua canary dan fixture_sharing) yang ditinggalkan
tauri-build saat berganti feature. Hanya file generated bernama tetap yang
dihapus; permission aplikasi lain tidak disentuh. Folder generated di-ignore.
`tools/migration.ps1 Check` kini meliputi test/clippy `--all-features` untuk
memeriksa kode probe juga; akhiri dengan build normal untuk artifact shipping.

## Sumber primer

- [Capabilities Tauri](https://v2.tauri.app/security/capabilities/): scope
  local/remote dan AppManifest untuk custom commands.
- [AppManifest tauri-build](https://docs.rs/tauri-build/2.8.0/tauri_build/struct.AppManifest.html).
- [Runtime authority](https://v2.tauri.app/security/runtime-authority/):
  pemeriksaan origin/permission sebelum handler.

P01-08 membuktikan bridge dua webview dengan identitas sintetis. Pengujian
iframe, autentikasi provider, helper/UAC dan payload operasi tetap terbuka.
