# Steam Sharing — Pesan Email dan Batas Laporan (3 Desember 2026)

## Hasil

Pengguna meminta pesan kode email yang belum tersedia disamakan dan melaporkan
bahwa tombol laporan terlihat macet setelah pengiriman. Pengguna memilih batas
**per akun Steam yang dilaporkan**, bukan per pengguna atau per kartu game.
Perubahan web/API sudah dideploy ke VPS. Build native dan pengujian otomatis telah
diselesaikan; pengguna tetap menguji desktop secara langsung.

## Pesan kode email

Pesan yang digunakan pada kondisi belum ada kode email yang valid untuk akun yang
dipilih, termasuk email yang tidak berisi format kode yang diharapkan:

> Belum ada kode yang masuk. Minta kode saat login Steam, lalu coba lagi.

- Jalur email native, respons pending API v1, renderer bersama, dan website lama
  memakai teks yang sama. Pesan format internal tidak ditampilkan kepada pengguna.
- Pencarian native tetap mengikuti username akun yang dipilih. Pemeriksaan isi
  pesan memastikan username cocok utuh, bukan potongan username akun lain.
  Username lima karakter dan teks STEAM tidak diperlakukan sebagai kode.
- Kondisi koneksi gagal, timeout, akses dicabut atau sesi tidak valid tetap
  merupakan error layanan tersendiri; tidak disamarkan sebagai email kosong.
- Informasi JSON tanpa Steam Guard tetap berbeda: **Tidak Diperlukan Kode Steam
  Guard Untuk Mengakses Akun Ini.** Tidak ada perubahan mekanisme OTP backend.

## Laporan akun

- Saat pengiriman: tombol **Mengirim…**, permintaan ganda diblokir.
- Setelah laporan tersimpan: tombol aktif **Selesai** menutup popup tanpa POST ulang.
  Pengguna tetap dapat memakai tombol Tutup. Hasil diumumkan melalui status form.
- Saat gagal/terkena batas: pesan ditampilkan dan tombol menjadi **Coba Lagi**.
- Alasan kendala, catatan, dan identitas akun tetap diteruskan kepada mekanisme
  backend masing-masing. Bot/chat tujuan tidak diganti. Tidak ada laporan nyata
  yang dikirim agent untuk menguji perubahan ini.
- Pemeriksaan kode menemukan tombol sebelumnya sengaja tetap nonaktif setelah
  tersimpan dengan umpan balik selesai yang kurang jelas. Ini dapat terlihat
  seperti macet. Tes browser lulus; tidak ada klaim bahwa crash native sudah
  berhasil direproduksi atau semua hang desktop telah teratasi.

## Kebijakan batas

**Satu laporan tiap 5 menit, maksimal 3 laporan per hari per akun Steam.** Hari
berganti pukul **00.00 WIB (UTC+7)**; jeda 5 menit tetap berlaku melintasi tengah
malam. Kartu game berbeda dengan login Steam yang sama berbagi hitungan. Akun Steam
berbeda punya hitungan sendiri, termasuk dua akun Steam dalam satu akses.
Laporan launcher tertaut mengikuti akun Steam induknya.

**Website/API:** pemeriksaan ada di server, persisten pada SQLite dan atomik dengan
pembuatan laporan. Website biasa dan halaman aplikasi v1 menggunakan hitungan yang
sama. Laporan yang sudah disimpan tetap dihitung walaupun pengiriman Telegram
belum pasti, untuk mencegah kiriman ganda. HTTP 429 menyertakan `report_limit` dan
`retry_after_seconds`. Laporan historis tetap dihitung tanpa menulis ulang isinya.

**Akun JSON native:** penyimpanan batas berada pada profil data NexaPlay lokal,
memakai hash login Steam dan timestamp persisten. Reservasi dibuat sebelum mengirim;
hasil pengiriman yang belum pasti tetap dihitung. Penolakan pasti melalui callback
dapat melepas reservasi. Transport Telegram dibatasi 8 detik. Format lama berisi
hitungan per AppID tanpa identitas login; entri lama dipertahankan, sedangkan
hitungan per-login baru dimulai saat format baru dipakai.

Penyimpanan server dan penyimpanan native adalah dua penyimpanan terpisah, mengikuti
pemisahan backend yang sudah ada. Quota JSON native bukan pembatas global antar
perangkat atau gabungan dengan quota server. Penyatuan global membutuhkan tahap
layanan quota pusat tersendiri; perubahan ini tidak mengalihkan backend laporan
JSON atau emailnya ke website.

## Kesesuaian katalog aktif

Proyek web sudah mempunyai aturan `public_catalog_appids` yang menyembunyikan game
di luar koleksi aktif atau tanpa login lengkap. AppID contoh lama 525480 sekarang
mengembalikan 404 sesuai aturan tersebut. Smoke HTTPS menggunakan AppID aktif 240.
NexaPlay kini menganggap indeks VPS/cache yang valid sebagai sumber daftar resmi:
feed AppID lama tidak memunculkan kembali kartu website yang sudah ditarik.
Indeks kosong yang berhasil dibaca tetap kosong. Feed lama dipakai jika tidak ada
indeks live maupun cache; mode legacy tetap memakai feednya.

Indeks HTTPS terbaru berisi **1.191 AppID**, semuanya mempunyai referensi akun.
Database fisik tetap 1.254 game dan tidak dibersihkan. Panduan fallback AppID
3751950 melalui API tetap merespons 200. Akun JSON terpisah, kategori, akses Premium,
serta pengingat 48 jam tidak diubah. Restart melalui BAT biasa memuat indeks baru.

## Deployment, migrasi dan rollback

- Stage: `/var/lib/nexaplay-sharing-upload/release.1nOTAN`.
- Paket kode/aset: 77 file, SHA256
  `2a09da869c58094bb01f9b2d3d02cb2b624ef90847793e1246ec88b29a9d8ff0`.
- Backup data: `/var/backups/nexaplay-sharing/data-_wefbhj4`.
- Backup kode: `/var/backups/nexaplay-sharing/code-plkdpwpt`.
- SQLite menambahkan kolom metadata nullable `reports.report_scope` dan indeks
  `reports_scope_time`. Migrasi diuji pada snapshot sebelum dijalankan. Isi akun,
  game dan lima laporan sebelumnya dipertahankan. Tidak mengimpor ulang akun.
- Hanya service `nexaplay-sharing` diperbarui/restart. Nginx, service/listener lain,
  sesi, token dan konfigurasi privat tetap sama berdasarkan audit pascadeploy.
- Bukti privat: `E:/MyProjectt/steam-sharing/.private/deploy-report-email-20261203/`
  dan `.private/report-email-fix-20261203/` pada proyek native.

Rollback kode bila diperlukan:

```bash
sudo python3 /home/nexaplay/nexaplay-sharing/deploy/update_vps.py --rollback /var/backups/nexaplay-sharing/code-plkdpwpt
```

Kolom tambahan kompatibel dengan kode lama. Jangan mengembalikan database atau
menghapus laporan hanya untuk rollback kode.

## Validasi

- Windows backend: 238 tes dijalankan, 237 lulus dan satu dilewati.
- Linux stage VPS: seluruh 238 tes lulus.
- Browser headless: 36 pemeriksaan lulus, termasuk pesan pending yang persis,
  Selesai tanpa kiriman ulang, popup/close/retry, batas server dan dialog-size
  handshake yang berhenti stabil saat teks hasil berubah.
- Self-check native Debug/Release lulus: quota serentak, identitas Steam, restart,
  batas tepat 5 menit, reset WIB, penolakan/pengiriman tak pasti, hash privat,
  pencocokan username email, no-Guard, lisensi, cache dan katalog aktif.
- Build normal native Debug x64: lulus, nol error, setelah penyesuaian indeks resmi VPS.
- 13 audit produksi lulus, termasuk schema quota, integritas SQLite dan data lama.
- 27 smoke HTTPS lulus pada game aktif; checksum aset sama dengan source. Dua GET
  tambahan memvalidasi indeks aktif dan panduan fallback tanpa meminta OTP/laporan.
- Tidak ada pengujian desktop, OTP nyata, pengiriman laporan Telegram nyata,
  aktivasi lisensi asli, commit, atau push oleh agent pada batch ini.

Panduan formulir memakai skill `modern-web-guidance` (`forms`): tombol diblokir
hanya selama pengiriman, hasil diumumkan melalui status, dan tersedia tindakan
selesai yang jelas. Pengujian browser memakai skill `webapp-testing` secara headless.
