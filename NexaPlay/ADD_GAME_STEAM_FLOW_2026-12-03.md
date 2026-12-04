# Add Game — dua folder Lua, API berurutan, dan cache Steam

Checkpoint 3 Desember 2026. Diterapkan pada NexaPlay WinUI; source bot/Tools tidak diubah.

Revisi terbaru: clear cache dan restart sekarang hanya dijalankan lewat tombol
Restart Steam. Add Game tidak menutup Steam. Rincian pengujian terbaru:
[MANUAL_STEAM_RESTART_2026-12-03.md](MANUAL_STEAM_RESTART_2026-12-03.md).

## Alur aktif

```mermaid
flowchart TD
    A[Klik Add Game] --> B[Validasi AppID dan ambil kunci Add/Remove aplikasi]
    B --> C[API aktif dicoba berurutan dari atas]
    C --> D{Unduhan dan payload valid?}
    D -->|Tidak| E[Coba API berikutnya]
    E --> C
    D -->|Ya| F[Temukan lokasi Steam tanpa menghentikan proses]
    F --> G[Stage Lua ganda dan manifest tanpa mengubah file lama]
    G --> H[Commit file dengan backup dan rollback bila gagal]
    H --> S[Berhasil - Game ditambahkan. Silahkan Restart Steam]
    R[Klik Restart Steam secara terpisah] --> T[Ambil kunci operasi dan hentikan Steam tujuan]
    T --> I[FlushConfig DWORD 1 pada HKCU Software Valve Steam]
    I --> J[Buka Steam dan tunggu marker dikonsumsi serta client/helper siap]
    J --> K[Restart berhasil setelah tahap Steam terkonfirmasi]
```

- Registry API bawaan `data/api.json` berisi 11 sumber dan sama persis dengan
  `bot_tele_nexaplay/api.json` pada pemeriksaan ini. Sumber paling atas didahulukan;
  sumber nonaktif dilewati; HTTP gagal, timeout, ZIP rusak, Lua tidak valid, dan
  unduhan terpotong beralih ke sumber berikutnya. Berhenti pada payload valid pertama.
- Konfigurasi yang dibundel didahulukan daripada salinan AppData lama. AppData hanya
  fallback bila konfigurasi bundle tidak ada. Placeholder `<appid>` dan `{appid}`
  didukung. Pemilihan mode SPIN0ZAi tidak membedakan kapitalisasi URL.
- Pemilihan Lua tetap berdasarkan AppID, dengan fallback Lua numerik lama. Byte Lua
  siap-pasang, BOM dan newline dipertahankan. Lua yang sama dipasang ke
  `Steam/config/stplug-in/<appid>.lua` dan `Steam/config/lua/<appid>.lua`.
- Manifest baru dipasang ke `Steam/config/depotcache`. Manifest lama pada root
  `Steam/depotcache` tidak dimigrasikan/dihapus manual. Lokasi baru mengikuti Tools
  agar paket manifest baru berada di luar cache root yang dibersihkan Steam.
- Seluruh byte distage dahulu. Kegagalan commit memulihkan file yang sudah diganti;
  jika rollback ikut terhalang, backup dipertahankan dan error dijelaskan. Ini bukan
  jaminan transaksi lintas-file bila proses/Windows berhenti paksa saat commit.
- Clear Download Cache memakai mekanisme Tools: marker `FlushConfig`, lalu Steam
  melakukan pembersihannya sendiri. Tidak ada penghapusan direktori cache manual.
- Penghentian hanya menyasar `steam`, `steamwebhelper`, dan `GameOverlayUI` di bawah
  instalasi tujuan, menunggu exit dan keadaan kosong 500 ms. SteamService tidak
  dihentikan. Batas stop 30 detik, polling berjeda; batas tunggu cache 120 detik.
- Add Game melaporkan sukses sesudah commit, dengan instruksi Restart Steam.
  Cache/restart pada tombol terpisah memiliki hasil sukses/gagal sendiri; marker
  tertunda dipertahankan bila timeout. Pembatalan sebelum commit tidak dianggap
  sukses; commit yang gagal/batal melakukan rollback.
- Remove, deteksi pemasangan dan Library mengenali kedua folder. Daftar game
  dideduplikasi; Remove menghapus `<appid>.lua` dan `.lua.disabled` di kedua folder,
  mempertahankan manifest, dan tetap memblokir game yang masih terinstall.
- Checkpoint lanjutan: Add/Remove/Bypass kini memakai `GameOperationLease` bersama,
  termasuk file lock lintas proses. Lihat [alur Bypass worker](BYPASS_WORKER_TOOLS_2026-12-03.md).

## Batas beban kerja

Tidak ada pekerjaan startup baru. Unduhan memakai stream ke disk, buffer 80 KiB,
ukuran ZIP/ekstraksi tetap berbatas, provider dicoba berurutan, dan pekerjaan file
berjalan di worker. Callback/finalisasi dialog Add Game dikirim ke DispatcherQueue;
callback lama diabaikan setelah operasi selesai atau game berubah. Tidak ada busy-wait.

Pengukuran pemasangan manifest 16 MiB: sekitar **460 KiB alokasi managed**, karena
installer menyalin stream. Ini bukan penggunaan RAM seluruh aplikasi; pemrosesan Lua
GitHub dan gambar/UI tetap memakai memori. Uji batas heap tidak mensimulasikan seluruh
RAM Windows, GPU, antivirus, koneksi, atau disk PC pengguna.

## Bukti verifikasi checkpoint awal

- Seluruh self-check Debug dan Release lulus, termasuk regresi katalog, Home,
  cache/feed, Steam Sharing dan 213 assertion Online-Fix.
- Add Game safety: 53 assertion lulus: byte Lua ganda, manifest baru, file lock
  Windows nyata, rollback/retry, Remove/disabled/instalasi lama, izin pemasangan,
  urutan stop-install-cache, timeout, cancel, benturan Add/Remove, API fallback,
  registry fixture, serta proses anak `steam.exe`/`steamwebhelper.exe` nyata.
- Tes proses membuktikan proses pada instalasi fixture lain tetap hidup. Registry
  fixture menggunakan subkey khusus SelfCheck; registry Steam pengguna tidak diubah.
- Uji Add Game lulus dengan `DOTNET_PROCESSOR_COUNT=1` dan
  `DOTNET_GCHeapHardLimit=0x08000000` (heap managed 128 MiB).
- Unduhan API nyata AppID 570: sumber 1 dan 2 mengembalikan 404; sumber 3 menghasilkan
  payload valid. Byte Lua kedua folder identik. Seluruh pemasangan ke Steam fixture
  sementara, memakai operasi stop/cache pengganti; Steam pengguna tidak disentuh.
- Smoke desktop Debug: Home, Games, pencarian 570, detail Dota 2; unduhan loopback
  lambat dibatalkan, dialog ditutup, kemudian respons 503 menghasilkan pesan tidak
  tersedia dan kembali ke detail. Tidak terjadi crash yang teramati pada skenario ini.
  Provider accessibility kadang tidak dapat membaca modal; screenshot dan interaksi
  tombol membuktikan pemulihan. Timeout lisensi awal pulih melalui Coba Lagi.
- Build aplikasi Debug x64 dan Release x64 pada output normal lulus, tanpa error.
  Build pertama hanya gagal karena output EXE dikunci proses lama. Log ada di `.private/`.

Cache Steam asli setelah Add Game nyata dan performa semua PC low-spec belum diuji.
Jangan menyatakan bebas crash pada seluruh perangkat. Installer, feed publik,
server lisensi dan VPS tidak diterbitkan/diubah. Steam Sharing tetap ditunda sesuai
checkpoint sebelumnya.
