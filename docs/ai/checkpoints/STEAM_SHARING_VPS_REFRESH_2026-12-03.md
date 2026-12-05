# Steam Sharing — Pembaruan VPS dan NexaPlay, 3 Desember 2026

## Pembaruan lanjutan

Perilaku gabungan feed/indeks dalam catatan ini telah diganti: indeks VPS valid
sekarang menjadi daftar resmi untuk menghormati katalog publik aktif. Lihat
[perbaikan email dan laporan](STEAM_REPORT_EMAIL_FIX_2026-12-03.md) untuk status terbaru.

## Status terbaru

Pengguna menjelaskan kasus akun sebelumnya terjadi karena game belum diklaim,
lalu memperbarui data dan meminta pemeriksaan serta deployment. Permintaan ini
melanjutkan pekerjaan yang sempat ditunda; checkpoint penundaan sebelumnya menjadi
catatan historis. Jangan menyamakan semua kasus akun kosong dengan akses dicabut.

## Data yang diperiksa

- Ekspor lokal `game-access.json` berisi 1.197 AppID unik: 1.191 dengan order/akun,
  enam tanpa akun, dan total 1.202 entri akun (termasuk launcher tertaut).
- Database VPS sudah diperbarui oleh pengguna sebelum deployment ini. Perbandingan
  seluruh 1.197 baris menunjukkan **nol perbedaan** pada order dan akun terhadap
  ekspor lokal. Database tidak diimpor ulang atau diganti salinan lokal.
- VPS mempertahankan 1.254 game, 1.231 akun legacy, lima laporan, 390 akses,
  1.254 pemetaan game–akses dan 402 baris akun akses. Baris historis/tambahan di luar
  ekspor terbaru dipertahankan. Sebelum deployment ada 37 pemetaan tanpa akun aktif;
  ini bukan jaminan semua katalog sudah diklaim. Tidak ada klaim otomatis oleh agent.
- Pemeriksaan GET provider untuk 240, 712100, 2379780, 334210 kini lolos sebagai
  `fulfilled`. Ini hasil terbaru setelah pembaruan data, berbeda dari sampel
  terdahulu yang ditolak. Bukan pemeriksaan provider untuk semua game.

## Perubahan yang dipasang

**VPS web dan API aplikasi:** paket kode/aset terbaru telah dipasang pada service
`nexaplay-sharing` saja, termasuk reason error akses API yang lebih jelas dan
renderer bersama yang mendukung informasi akun JSON tanpa Steam Guard. API tetap
v1; halaman website lama dan halaman aplikasi terpisah tetap tersedia. Tidak ada
perubahan credential, sesi, bot, Nginx, atau database produksi.

**NexaPlay lokal:** `SteamSharingWebsiteSource.GetLegacyGamesAsync` kini menggabungkan
AppID dari feed lokal dengan AppID pada indeks referensi akun VPS. Sebelumnya feed
lama 1.078 AppID membatasi hasil meskipun VPS sudah memiliki game baru. Indeks VPS
berisi 1.254 game, termasuk **176 AppID di luar feed lama**; gabungan menghasilkan
1.254 AppID. Detail tetap terikat ke referensi akun yang tepat, dan daftar tidak
menyimpan kredensial. Feed kosong/hilang dapat memakai indeks VPS/cache. Mode
website legacy tetap memakai feednya. Klasifikasi masih berasal dari katalog,
dengan fallback yang sama untuk AppID tanpa metadata.

Tujuh aset bersama web/native sudah disamakan. Build normal Debug x64 berhasil;
jalankan `run_nexaplay.bat` seperti biasa. Pengguna tetap menguji desktop sendiri.
Tidak ada publikasi installer/EXE publik, commit, atau push pada batch ini.

Aturan sebelumnya tetap berlaku: Standard boleh melihat daftar, semua detail
Steam Sharing khusus Premium, tanpa badge tier kartu, tiga kategori dengan
prioritas 3rd-Party → Denuvo → Reguler, pagination/acakan harian hanya Reguler,
pop-up aturan mengikuti kunjungan area dan pilihan 48 jam, serta backend website
terpisah dari `steam_games.json`. Akun launcher tertaut tetap bersama akun Steam.

## Deployment dan backup

- Waktu pemeriksaan/pembaruan: 3 Desember 2026, Asia/Bangkok.
- Stage root-only: `/var/lib/nexaplay-sharing-upload/release.zVdXn6`.
- Paket: `nexaplay-sharing-update-telegram.tar.gz`, 76 file.
- SHA256: `eb8cfbc1cfd039013d78283ff3445755e7d483afd30112b5b79db9e7e495a895`.
- Backup data sebelum update: `/var/backups/nexaplay-sharing/data-g4qn4m4_`.
- Backup kode untuk rollback: `/var/backups/nexaplay-sharing/code-e1eozq5y`.
- Updater hanya me-restart `nexaplay-sharing`. Dua belas audit pascadeploy lulus:
  Nginx, service/listener lain, konfigurasi privat, game/akun/laporan dipertahankan;
  service aktif, health/proxy gate benar, integrity dan foreign key SQLite valid.
- Bukti privat lokal: `E:/MyProjectt/steam-sharing/.private/deploy-claimed-20261203/`.
  Bukti berisi ringkasan/hash, bukan cetakan username/password/kode OTP.

Rollback kode bila dibutuhkan, setelah meninjau kondisi terbaru:

```bash
sudo python3 /home/nexaplay/nexaplay-sharing/deploy/update_vps.py --rollback /var/backups/nexaplay-sharing/code-e1eozq5y
```

Rollback kode tidak mengembalikan database; jangan memulihkan backup data secara
otomatis. Klaim/data terbaru pengguna harus dipertahankan.

## Hasil verifikasi

- Windows backend: 229 tes dijalankan, 228 lulus, satu dilewati.
- Linux stage VPS: seluruh 229 tes lulus sebelum deployment.
- NexaPlay self-check Steam Sharing Debug dan Release lulus, termasuk tes baru
  game di luar feed lama, identitas pin, feed kosong/hilang, cache offline dan
  isolasi jalur legacy; aturan lisensi, pop-up, JSON no-Guard juga tetap lulus.
- Build NexaPlay Debug x64 pada output normal lulus, nol error.
- 27 smoke HTTPS lulus: web lama, dokumen/API v1, panel, bantuan/instruksi,
  autentikasi, gate endpoint, dan checksum aset server sesuai source.
- 11 pemeriksaan HTTPS tambahan lulus: indeks, lima snapshot dan lima dokumen pin.
  Semua 1.191 AppID ekspor yang memiliki akun mempunyai referensi akun pada indeks
  VPS. Sampel snapshot memiliki kredensial dan kemampuan kode tanpa mencetaknya.
- Aset web/native: tujuh dari tujuh checksum sama. Tidak ada permintaan kode OTP
  nyata, pengiriman laporan Telegram, atau pengujian desktop oleh agent.

Hang desktop adalah masalah terpisah. Mitigasi DispatcherQueue batch terdahulu
sudah ada dalam build ini; belum ada bukti baru yang menyatakan hang selesai.
