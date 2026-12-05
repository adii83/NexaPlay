# Akun manual, pemetaan kode website, dan kesamaan UI — 4 Desember 2026

## Cara menambah akun

Jalankan `E:\MyProjectt\steam-sharing\scripts/launchers/tambah_akun_steam_sharing.bat`, atau pintasan
`D:\My Project\NEXAPLAY\Apps\NexaPlay\scripts/launchers/tambah_akun_steam_sharing.bat`.
Wizard meminta AppID, username Steam, password tersembunyi, lalu kategori:
1 Denuvo, 2 3rd-Party, 3 Reguler. Sumber Steam Guard otomatis `website`.
Tidak perlu mengisi UUID, ID akses/akun, atau order website pada alur biasa.

Akun tersebut harus sudah ada dalam hasil sinkronisasi akses website yang dikelola
VPS, dengan username/password yang cocok dan akses provider masih aktif. Wizard
tidak membuat kotak email atau sumber Steam Guard dari username/password saja,
tidak mengklaim game, dan tidak mengambil kode saat menambahkan akun.

Master pribadi berada di `.private/manual_accounts.json`, bukan `steam_games.json`.
Input normal disimpan lokal sebelum upload agar dapat dicoba kembali jika jaringan
gagal. Keberhasilan VPS memperbarui referensi order internal di master. Entri dengan
AppID dan username yang sama diperbarui memakai UUID lama; username lain pada AppID
yang sama mendapat kartu tersendiri. Jangan mengganti UUID untuk memperbarui entri.

BAT mengirim satu entri lewat SSH/SCP memakai key lokal yang sudah dikonfigurasi.
Password tidak menjadi argumen proses atau output konsol. Setelah validasi, VPS
membuat backup database/config privat, lalu melakukan transaksi SQLite sebagai
user service. Tidak perlu deploy aplikasi/service ulang setiap menambah akun.
Muat ulang daftar atau restart NexaPlay setelah pesan berhasil.

Untuk pemeriksaan tanpa menambah akun: `scripts/launchers/tambah_akun_steam_sharing.bat --dry-run`.
Jika ada beberapa order dengan launcher tertaut berbeda, wizard menolak menebak;
operator dapat memakai `--order-id ANGKA`. Perubahan sumber order pada UUID yang
sudah terikat juga ditolak. Input AppID baru memakai metadata minimal sampai
metadata game tersedia di aplikasi.

## Field dan identitas

| Field | Pengisian | Makna |
| --- | --- | --- |
| `appid` | Pengguna | Game/kartu, bukan identitas kotak kode |
| `username`, `password` | Pengguna | Harus cocok dengan akun Steam website |
| `category` | Pilihan wizard | `denuvo`, `third-party`, atau `regular`, per kartu |
| `steam_guard_source` | Otomatis | `website`; tidak menerima fallback JSON |
| `id` | Otomatis | UUID entri stabil |
| `website_order_id` | Hasil validasi | Ikatan internal ke mekanisme kode yang sesuai |

Tabel tambahan `manual_accesses` menyimpan kategori dan identitas entri. Akun/akses
tetap memakai `accesses`, `game_accesses`, dan `access_accounts`. Namespace terdaftar
`playfast:manual` memakai client website yang sama; namespace tidak dikenal tetap
ditolak. Permintaan kode mengirim AppID, access_id, account_id, revision, dan metode;
server memeriksa ulang order serta identitas akun yang dipilih. AppID yang sama
tidak menyebabkan kode mengikuti akun default game. Launcher tertaut disalin
bersama akun Steam induknya.

Kategori opsional pada indeks kartu v1 mengatur tampilan per kartu di NexaPlay,
tanpa mengubah klasifikasi kartu lain dengan AppID yang sama. Impor koleksi provider
berikutnya tidak menghapus akun manual. Game di luar koleksi otomatis dapat muncul
bila mempunyai akses manual aktif dan kredensial lengkap.

## UI yang diperbaiki

Kartu JSON selalu memakai renderer akun lokal bersama, termasuk saat opsi halaman
VPS tidak aktif. Website memakai halaman aplikasi v1 secara default pada Release;
escape Debug lama tetap tersedia. Keduanya menggunakan aset `game.html` dan
`account-ui.js` yang sama: ikon kunci, shield dengan tanda silang, tombol kode,
salin/tampilkan password, dan form laporan. Mekanisme pengambilan kode tetap sesuai
sumber masing-masing. Jangan membuat ulang ikon ini dengan glyph XAML alternatif.

Panel Kendala Denuvo tersedia sebelum pesan siap WebView, tetap menyediakan Semua
Panduan bila daftar topik belum diterima. JSON dan website Denuvo menampilkan
bantuan melalui overlay terpusat. 3rd-Party/Reguler memakai bantuan renderer penuh.
Teks “Mohon Dibaca Sampai Tuntas” dan catatan video/panduan yang diminta sudah dihapus.
Aturan lisensi Premium, popup persetujuan 48 jam, dan batas laporan sebelumnya tetap.
Pemisah label akun laporan dan umur email dibetulkan dari karakter encoding rusak
menjadi titik tengah yang dirender konsisten.

Modern Web Guidance `icons`: SVG dekoratif diberi `aria-hidden="true"`, nama kontrol
tetap tersedia untuk aksesibilitas. UI/UX Pro Max dipakai untuk review konsistensi;
pencarian spesifik ikon tidak menghasilkan kecocokan, sehingga bentuk ikon mengikuti
SVG asli website, bukan rekomendasi database yang tidak ditemukan.

## Pengujian dan bukti

14 tes manual mencakup AppID sama dengan akun/kategori berbeda, ID stabil, update
kategori, order yang dipilih berbeda dari default, launcher/sumber, reimport, akses
dicabut, kredensial salah, sesi 401, dry-run, file master, dan argumen SSH tanpa
kredensial. Regresi Linux terbaru: 252 tes lulus. Regresi browser: 36 pemeriksaan
lulus, termasuk kode tiruan, laporan Selesai tanpa POST ulang, bantuan, scroll,
isolasi sumber, dan akun tanpa Guard. Self-check Steam Sharing Debug/Release dan
build WinUI Debug x64 lulus.

Desktop langsung memakai agent-desktop, bukan CUA: dua kartu Black Myth: Wukong
dari JSON dan website memiliki ikon/tombol yang sama; Kendala dan artikel Steam
Guard terbuka; Panduan Teks terpusat; form laporan dapat dibuka/ditutup; scroll dan
Back berfungsi. Daftar Denuvo, 3rd-Party, Reguler serta detail A Way Out dan
Battlefield: Bad Company 2 dibuka. Aplikasi tetap merespons selama alur tersebut.
Screenshot privat: `.private/manual-ui-20261204/` di repo NexaPlay.
Ini tidak membuktikan semua kemungkinan hang native telah selesai.
Uji desktop fixture tambahan: pencarian Lokal menampilkan dua kartu yang sesuai;
kode TESTA tampil untuk order pertama dengan launcher tertaut tetap bersama Steam.
Laporan fixture tersimpan, tombol berubah menjadi Selesai dan menutup modal;
aplikasi tetap merespons. Fixture memakai database sementara dan pengiriman
Telegram nonaktif. Server fixture dihentikan, aplikasi dikembalikan ke Home mode
VPS normal setelah pengujian.

## Deploy dan batas pengujian produksi

Hanya service `nexaplay-sharing` diperbarui. Paket kode 80 file, SHA256
`4b14375a1fb8ade4c686b398cee415819e54253ca0550ae4ae4c829a648adf56`.
Stage `/var/lib/nexaplay-sharing-upload/release.zuskU4`.
Backup data `/var/backups/nexaplay-sharing/data-04tpn7hq`;
backup kode tepat sebelum versi final `/var/backups/nexaplay-sharing/code-ekye7wez`.
Backup kode sebelum seluruh sesi: `/var/backups/nexaplay-sharing/code-o2952b30`.
Versi antara sebelum perbaikan pesan sesi memiliki backup `code-kf8tdv0j`.

14 pemeriksaan isolasi/data lulus: Nginx, service/listener proyek lain dan konfigurasi
privat utuh; health aktif; 1.254 game, 1.231 akun lama dan 5 laporan dipertahankan;
integrity dan foreign key bersih; tabel manual tersedia. 27 pemeriksaan HTTPS pada
versi final lulus. Windows menjalankan 252 tes: 251 lulus, satu khusus Linux dilewati.

Uji transport wizard nyata berhasil mencapai CLI VPS, tetapi validasi provider
terhalang **sesi kedaluwarsa (Token has expired)**. Wizard sekarang menjelaskan
agar Cookie diperbarui melalui pengelolaan sesi Steam Sharing. Tidak ada akun
percobaan ditambahkan ke produksi. Jalur upsert berhasil pada database fixture;
keberhasilan penambahan akun nyata belum diklaim sebelum sesi provider diperbarui.
Tidak ada OTP atau laporan Telegram nyata dikirim oleh agent.

Rollback kode memakai mekanisme `deploy/rollback_vps.py` dengan backup yang dipilih;
pastikan apakah ingin versi sebelum seluruh sesi atau hanya sebelum perbaikan pesan.
Migrasi manual bersifat tambahan, sehingga rollback kode tidak memerlukan restore
data otomatis. Jangan menimpa database aktif dengan backup tanpa menghitung akun
atau laporan yang masuk sesudah backup. Tidak ada commit/push GitHub dalam pekerjaan ini.
