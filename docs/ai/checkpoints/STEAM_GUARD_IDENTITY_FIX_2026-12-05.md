# Steam Guard acak pada NexaPlay 1.1.0

Tanggal: 5 Desember 2026. Perbaikan backend Steam Sharing sudah dipasang di VPS.

Pesan `Data akun berubah. Muat ulang lalu pilih akun kembali.` dapat muncul
meskipun login tetap sama. Penyebab yang direproduksi adalah pemeriksaan server
yang memperlakukan perubahan label dan status ketersediaan Steam Guard sebagai
perubahan identitas akun. Pembacaan order kedua juga membandingkan kemampuan
kode, sehingga hasil bisa berselang-seling. Ini berbeda dari email belum masuk
atau sesi provider kedaluwarsa.

Server sekarang membandingkan platform, username, password dan linked ID untuk
identitas. Penghapusan/penambahan kembali akun tetap menaikkan revision.
Metadata kemampuan kode tetap diperbarui. TOTP yang secara eksplisit tidak
tersedia masih ditolak sebelum POST; perubahan login nyata masih menghasilkan
409. Tidak ada auto-pilih akun lain atau pelemahan pencocokan account/access ID.
Akun manual dengan AppID sama tetap memakai akses yang dipilih. Jalur akun JSON
tidak diubah. Aplikasi/bundled UI tidak perlu diubah atau dibuild untuk fix ini.

Sumber server: `E:\MyProjectt\steam-sharing\sharing_db.py` dan `playfast_client.py`.
Sebelas tes regresi baru lulus, termasuk dua pembacaan order, email, kartu yang
tetap terbuka, perubahan login nyata dan akun manual AppID sama. Suite lengkap
273 tes: 272 lulus, satu khusus Linux dilewati pada Windows. Enam kegagalan
sebelum fix berhasil direproduksi. Seluruh request kode pengujian memakai fixture.

Deployment hanya layanan `/home/nexaplay/nexaplay-sharing`. Dua file runtime dan
hash/ukuran di manifest diperbarui; template unit identik. Backup data:
`/var/backups/nexaplay-sharing/data-9mnx46qh`; rollback kode:
`/var/backups/nexaplay-sharing/code-2p1t9u8t`. Service aktif, SQLite sehat,
health internal 200, indeks aplikasi 200 (1.191 kartu), aset desktop.js 200.
HTTPS tanpa autentikasi tetap 401 sesuai Basic Auth. Konfigurasi environment,
Nginx dan systemd yang diperiksa identik sebelum/sesudah; proyek VPS lain tidak
dideploy. Database/sesi/token tidak ditimpa. Bukti lokal ada di proyek server:
`.private/guard-revision-20261205/`; catatan lengkap:
`E:\MyProjectt\steam-sharing\STEAM_GUARD_IDENTITY_FIX_2026-12-05.md`.

Pengguna cukup tutup dan buka kembali kartu sekali untuk mendapatkan revision
terbaru. NexaPlay 1.1.0 menerima perbaikan server tanpa instal ulang; tidak perlu
membuka Playfast sebagai langkah rutin. Jika login benar-benar berubah, memuat
ulang kartu tetap diperlukan. Pengguna menguji desktop serta kode akun nyata.
Tidak ada POST OTP nyata, klaim baru, laporan Telegram, commit atau push.
