# P06 — Lisensi, akses dan Settings

29 Desember 2026, Windows x64, worktree `NexaPlay-Rust`, branch
`codex/nexaplay-rust-migration`. [Roadmap](../reference/rust-migration-roadmap.html#P06).
Prasyarat [P05](2026-12-29-p05-completion.md) selesai 6/6.

## Perubahan dan cara kerja

| ID | Perilaku dan bukti |
| --- | --- |
| P06-01 | [Layanan lisensi](../../../crates/nexaplay-runtime/src/license.rs) menggabungkan nilai pertama ProcessorId, SerialNumber baseboard dan UUID dari WMI. Nilai di-trim, dengan pengganti missing_cpu, missing_mb dan missing_uuid, dipisahkan dengan karakter pipa lalu di-hash SHA-256 UTF-8 heksadesimal huruf kecil. POST ke /rest/v1/rpc/activate_license mengirim p_license_key dan p_device_id. [Tes](../../../crates/nexaplay-runtime/src/license/tests.rs) dan server lokal memeriksa bentuk permintaan, hasil sukses, banned, reset, not_found, perangkat berbeda, HTTP gagal, timeout 10 detik dan koneksi putus. |
| P06-02 | [Store](../../../crates/nexaplay-runtime/src/license/store.rs) memakai format LicenseStore. [Vektor .NET](../../../tools/p06/vector.ps1) dan Rust menghasilkan byte yang sama untuk JSON UTF-8 sintetis, kunci SHA-256 dari rahasia uji, AES-256 CBC, padding PKCS7, IV 16 byte di depan ciphertext lalu Base64. IV tetap hanya pada tes, setiap penyimpanan aplikasi memakai IV acak. Record lokal hanya memasok kandidat kunci. Sesi baru membutuhkan jawaban server yang valid. |
| P06-03 | [Backend detail](../../../crates/nexaplay-runtime/src/catalog/browse.rs) memeriksa sesi, generation, indeks dan AppID. Standard boleh melihat daftar Sharing. Membuka pilihan Steam dari daftar atau detail game menampilkan dialog Premium. Premium dapat melihat detail. Label proteksi dan peringatan mengikuti hasil akhir katalog, termasuk override. Tes mencakup proteksi aktif dan nonaktif. |
| P06-04 | Debug dengan `NEXAPLAY_LICENSE_PROFILE=standard` membaca `NEXAPLAY_STANDARD_KEY_FILE`. Format NXP dan empat kelompok empat huruf atau angka diverifikasi. Jalur RPC yang sama harus mengembalikan Standard. Tes menolak Premium, lalu memeriksa validasi ulang. Direktori lisensi dan identitas terpisah di `license/development-licenses/standard`. Release mengabaikan dua variabel tersebut. |
| P06-05 | [Settings](../../../desktop/src/SettingsPanel.svelte) dan [perintah Tauri](../../../desktop/src-tauri/src/account.rs) menyediakan informasi paket, versi, sistem, WebView2, manifest Steam uji, pilihan tampilan ringkas dan pemuatan ulang sumber game. Clear Cache menghapus gambar dan detail sementara. Clear Data meminta konfirmasi, memulihkan katalog dari seed baca saja dalam transaksi SQLite, membatalkan pilihan lama, mengatur ulang preferensi dan menghapus lisensi serta cache ID profil aktif. Konfigurasi, Steam dan plugin tetap ada. Nonaktifkan hanya menghapus salinan lisensi lokal dan mengakhiri sesi. |
| P06-06 | [Aktivasi](../../../desktop/src/LicenseGate.svelte) mendahului akses katalog. Pembacaan perangkat dan disk berjalan di luar thread UI. Home merender data lokal sebelum pembaruan latar belakang. Dialog versi muncul sekali setelah Home siap bila `config/update-status.json` memuat SemVer lebih baru, misalnya `{"latest":"2.5.0"}`. Pemasangan pembaruan dijadwalkan di P12. |

## Konfigurasi dan isolasi

Gunakan [panduan worktree](../reference/WORKTREE_AND_CREDENTIALS.md).
Pada build biasa, objek `license` dalam `config/secrets.json` profil migrasi
dengan `schemaVersion` 1 berisi `url` dasar HTTPS proyek Supabase,
`anonKey` dan `storeSecret`. Untuk kompatibilitas, rahasia penyimpanan
harus sama dengan milik penyimpanan asal. [Contoh publik](../../../desktop/config/secrets.example.json)
membiarkannya kosong. Tanpa konfigurasi valid, aplikasi menahan akses.
Tidak ada kredensial produksi di fixture, frontend atau paket uji.

Migrasi membaca salinan eksplisit `license/gamehub-copy.dat` bila
`license/license.dat` belum ada. Setelah validasi dan penyimpanan sukses,
salinan lama di profil migrasi dihapus. Identitas dari record harus cocok
dengan ID profil atau hasil perhitungan perangkat. Record rusak tidak
memberi akses. Banned, reset dan not_found menghapus salinan yang divalidasi.
Gangguan jaringan dan perangkat berbeda mempertahankan salinan tanpa
membuka sesi. Aplikasi tidak mencari berkas lisensi di profil harian.

## Parity C# dan Rust

Acuan DeviceIdHelper, LicenseService, LicenseStore, StandardLicenseLauncher,
DevelopmentLicenseProfile, SettingsViewModel dan alur MainWindow.
Analisis rust-anything 5.2.0 atas lima unit yang disanitasi menghasilkan
3 ready, 2 caution dan 0 parse error. Hanya StoreDirectory yang dapat
diuji langsung sebagai ekspor. Di workspace privat `.private/p06/leaf`,
gunakan proyek net8.0 seperti [P05](2026-12-29-p05-completion.md),
`bridge DevelopmentLicenseProfile.cs --end-state scaffold --name profile-rs`,
`record` dengan [masukan tambahan](../../../tools/p06/paths.jsonl) dan
adapter untuk [modul Rust](../../../crates/nexaplay-runtime/src/license/development.rs).
Build, diff exact dan gate lulus 219/219 rekaman, tanpa kasus dibuang.
CLI tidak menyediakan fuzz tambahan untuk dispatcher C#. Dispatcher dan
.NET hanya dipakai dalam pengujian.

## Reproduksi di Windows

Jalankan dari root migrasi setelah setup [P05](2026-12-29-p05-completion.md).
Gunakan Python dengan Playwright, FFmpeg dan WebView2. Probe harus disalin
sebelum build biasa menggantikan executable di target.

```powershell
& ./tools/p06/vector.ps1
& ./tools/migration.ps1 Parity
& ./tools/migration.ps1 Check
cargo test -p nexaplay-migration --locked
cargo clippy -p nexaplay-migration --locked --all-targets -- -D warnings
python -m unittest discover -s tools/p03 -v
Push-Location desktop
try {
    npm.cmd run tauri -- build --no-bundle --features lifecycle-probe -- --locked
    if ($LASTEXITCODE) { throw 'Release probe' }
    Copy-Item ../target/release/nexaplay-migration.exe ../target/release/p06-probe.exe
    npm.cmd run tauri -- build --debug --no-bundle --features lifecycle-probe -- --locked
    if ($LASTEXITCODE) { throw 'Debug probe' }
    Copy-Item ../target/debug/nexaplay-migration.exe ../target/debug/p06-probe.exe
} finally { Pop-Location }
python tools/p06/smoke.py
python tools/p06/regression.py
python tools/p06/development.py
& ./tools/migration.ps1 BuildDebug
& ./tools/migration.ps1 BuildRelease
python tools/check_migration_roadmap.py
```

## Hasil pengujian

- Parity memverifikasi 326 kasus C# yang dibekukan. Check lulus 65 tes Rust
  (6 core, 13 desktop, 6 profile, 40 runtime), format, Clippy, Svelte dan
  Vite. Konfigurasi desktop biasa lulus 12 tes dan Clippy, termasuk validasi
  perintah account yang tidak dikompilasi saat boundary-probe aktif. Kedua
  set tes saling tumpang tindih. Lima tes isolasi Python lulus.
- [WebView2 Release](assets/2026-12-29-p06/native.json) lulus aktivasi,
  pembatalan, kegagalan jaringan, penolakan IPC sebelum login, penghapusan
  lisensi dicabut, migrasi salinan .NET, penolakan data rusak, perbedaan
  akses dan startup. Load Games meminta ulang enam sumber. Clear Cache
  mempertahankan semuanya. Membatalkan Clear Data tidak mengubah data.
  Konfirmasi mengembalikan jumlah sumber ke nol dan menutup sesi.
  Pada percobaan awal, pemilih tombol ambigu dan waktu tunggu 12 detik
  untuk reset terlewati. Uji akhir memilih tombol dialog yang tampak,
  memulihkan seed dengan poster lokal dan memberi batas 90 detik. Reset
  tercatat 9,66 detik pada host uji.
- [Regresi P05](assets/2026-12-29-p06/p05/native.json) melewati gate Premium
  dengan validasi lokal. Home, Library, Bypass, detail, navigasi, pemutar,
  fallback dan respons terlambat lulus. Games menampilkan 40 kartu awal
  dari 18.936 game. Emulasi 800×560, 720×540 dan 360×480 lulus.
- [WebView2 Debug](assets/2026-12-29-p06/development.json) menolak paket Premium
  pada profil pengembangan Standard. Coba lagi dengan respons Standard
  membuka Settings dan menyimpan lisensi serta identitas terpisah. Salinan
  utama tetap identik. Build Debug dan Release biasa juga lulus tanpa probe.
- SHA-256 Release biasa `0736dc4d41855d50eafea59781e064fd1b742643242942689adaaf49bff0ce42`.
  Probe Release `ae6a95cdb9133c77bf1025107166e9ef178337f337b19dbed2033ebb50b5e9ad`.
- Roadmap 1.2.10 lulus validator dan uji Edge 1440 dan 390 piksel.
  Pencarian, centang lokal, muat ulang, ekspor dan kondisi penyimpanan
  browser nonaktif mempertahankan 49/97 tugas resmi, 41/89 port dan
  fondasi. Berikutnya P07-01.

[Aktivasi](assets/2026-12-29-p06/activation.png) ·
[Dialog versi](assets/2026-12-29-p06/update.png) ·
[Akses Premium](assets/2026-12-29-p06/premium-required.png) ·
[Settings](assets/2026-12-29-p06/settings.png) ·
[Ukuran kecil](assets/2026-12-29-p06/settings-small.png)

## Batas verifikasi

Probe memakai profil sementara, ID perangkat sintetis, HTTP loopback,
data game salinan dan fixture Steam. Pengujian tidak membaca WMI perangkat
asli, membuka lisensi harian, mengaktivasi layanan produksi atau mengaudit
implementasi RPC server. Pengujian Windows minimum dan WebView2 offline
tetap di P10-08 dan P12-03. Batas RAM P03 belum diukur ulang.
