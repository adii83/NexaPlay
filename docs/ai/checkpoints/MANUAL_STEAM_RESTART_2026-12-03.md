# Clear cache dipindahkan ke Restart Steam — 3 Desember 2026

Add Game sekarang mengunduh/menyiapkan payload dan menulis Lua pada dua folder
serta manifest secara atomik. Add Game tidak memanggil Stop Steam, clear cache,
atau restart. API berurutan dan pemetaan target AppID tetap sama.

Pesan akhir Add Game:

- Judul: `Berhasil`
- Isi: `Game ditambahkan. Silahkan Restart Steam`

Tombol Restart Steam memanggil `IAddGameService.RestartSteamAsync` secara terpisah:
ambil kunci operasi bersama, temukan Steam, hentikan client pada instalasi tujuan,
jadwalkan `FlushConfig`, buka Steam kembali, lalu tunggu konfirmasi cache/client
dengan batas waktu yang sudah ada. Pekerjaan dijalankan di worker.

Dialog Restart Steam:

- Proses: `Sedang Memproses` / `Mohon tunggu...` dengan indikator sibuk.
- Sukses: `Berhasil` / `Berhasil Restart Steam.` (teks terkini 4 Desember 2026).
- Gagal: `Restart Steam Gagal` / petunjuk pendek sesuai penyebab.

Tombol pemasangan lain dan penutupan dialog ditahan selama Restart aktif.
AsyncRelayCommand mencegah klik ganda; kunci bersama mencegah benturan dengan
Add/Remove/Bypass. Hasil UI dikirim melalui DispatcherQueue. Cache/restart gagal
tidak mengubah hasil pemasangan Lua sebelumnya. Jika file pemasangan terkunci,
Add Game mengikuti penanganan kegagalan/rollback tanpa menutup Steam otomatis.

Verifikasi:

- Seluruh self-check Debug dan Release lulus.
- 69 assertion Add Game safety mencakup Add Game tanpa operasi Steam, penulisan
  Lua ganda/manifest, manual Restart dengan urutan stop → cache/start, kegagalan
  stop/cache, pembatalan, benturan operasi, pelepasan kunci, rollback/file lock,
  marker registry sementara, dan proses fixture terisolasi.
- Regresi 58 assertion worker Bypass, 47 target AppID, 23 pesan ringkas dan
  213 Online-Fix tetap lulus.
- Smoke UI Debug lokal: Home → detail Phantom Blade Zero, tombol Remove Game,
  Online-Fix dan Restart Steam tampil, lalu aplikasi ditutup normal.

Pengujian memakai file/proses/registry fixture; tombol restart tidak ditekan pada
Steam pengguna. Log: `.private/manual-steam-restart-*.log`. Belum dipush/deploy.
