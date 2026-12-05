# Otomatisasi Steam dan izin — 4 Desember 2026

Implementasi lokal; tidak ada commit/push/publikasi.

## Perilaku

- Startup: cek berkas/config dan rilis, Home siap, perbaiki/terapkan otomatis bila
  diperlukan. Instalasi sehat tidak merestart Steam. Fitur off tetap off. Penolakan
  UAC disimpan agar startup tidak terus meminta izin; tindakan pengguna dapat mencoba lagi.
- Penyiapan, sakelar dan Cek Kesehatan mencoba izin biasa dahulu. Akses ditolak
  (UnauthorizedAccess/Win32 5, 740, 1314) baru handoff satu pekerja Administrator.
  NexaPlay utama tetap terbuka. Defender tidak aktif/tidak tersedia dilewati;
  akses/verifikasi yang gagal tidak dinyatakan sebagai Defender tidak tersedia.
- Plugin memakai daftar dinamis manifest, cache terverifikasi, perbaikan konfigurasi
  CloudRedirect dan backup/rollback yang sudah ada. Folder cloud hilang dan toggle
  loader nonaktif juga terdeteksi. DLL valid hasil auto-update tetap dipertahankan.
- Perubahan plugin menutup Steam otomatis, menunggu berhenti, baru menulis file.
  Steam dibuka kembali bila sebelumnya aktif. Pemeriksaan sehat tidak menutup Steam.
- Mulai Bypass meminta UAC setelah akses lisensi lolos, sebelum pencarian/pemilihan
  folder game (diperbarui 5 Desember 2026). Worker menunggu folder di proses yang
  sama; menolak UAC atau membatalkan folder menghentikan proses tanpa unduhan.
  Rincian: [BYPASS_EARLY_UAC_2026-12-05.md](BYPASS_EARLY_UAC_2026-12-05.md).
  Setelah folder dikonfirmasi, proses mengecualikan folder game dan
  Steam bila Defender aktif, memvalidasi arsip, menutup Steam, menunggu, mengekstrak,
  kemudian membuka Steam lagi. Pemetaan target_appid tetap dipakai untuk instalasi
  dan Launch Options; AppID katalog tetap untuk Add Game.
- Seluruh kombinasi use_shortcut true/false dan exe_hint ada/tidak ada merestart
  Steam. Launch Options ditulis hanya untuk use_shortcut=true dengan hint terisi.
  Kegagalan sinkronisasi mencoba memulihkan Steam, tetapi tetap dilaporkan gagal.
- Add Game tetap menulis Lua ganda dan manifest tanpa menutup/restart/cache Steam.
  Akses ditolak dapat menjalankan pemasang berizin tanpa mengunduh ulang paket.
  Remove memeriksa manifest terpasang lagi di pekerja dan menjaga depotcache.
- Restart Steam dari Library, Settings dan Detail memakai pengontrol yang sama:
  tunggu proses tertutup, minta Steam membersihkan download cache, buka, tunggu siap.
  Hasil/gagal ditampilkan ringkas, tanpa instruksi membuka ulang NexaPlay.
- Online-Fix memakai lease bersama, menutup Steam saat mutasi, backup/rollback,
  dan memulihkan Steam bila sebelumnya aktif. Elevasi hanya jika izin kurang.

## Batas proses dan sumber daya

Hanya steam/steamwebhelper/GameOverlayUI di instalasi Steam yang dipilih dihentikan;
game EXE dan SteamService tidak dibunuh. Penutupan dibatasi 30 detik, dengan jeda
250 ms dan keadaan kosong stabil 500 ms. Sharing violation 32/33/1224 berbeda dari
izin dan mendapat retry berbatas 10 detik pada penerapan; tidak memicu UAC.
Steam siap dibatasi 120 detik. Pekerja 8 menit; Bypass hingga 60 menit termasuk
unduhan. Progres dibatasi dan polling IPC 150 ms, pemantauan parent 500 ms.

Pekerja memegang lease lintas proses, terikat PID/waktu mulai parent, nonce dan
pembatalan. Steam selalu diluncurkan kembali oleh parent berizin biasa. Tidak ada
daemon, scheduled task, atau elevasi aplikasi utama. Aktivitas berat di worker;
arsip/file disalin streaming, backup di disk. Pemeriksaan rilis startup tetap enam
jam dan tenggat delapan detik; Cek Kesehatan memeriksa ulang sesuai permintaan.

## Validasi

Hasil akhir: build native Debug/Release dan build SelfCheck tanpa error/warning.
Seluruh regresi Debug/Release lulus; setelah penanganan race proses keluar,
suite Add Game Debug dan seluruh regresi Release dijalankan kembali dan lulus.
Angka utama: operasi/IPC 39, plugin 104, Bypass 66, target AppID 47, Add Game safety
69, Online-Fix 213, pesan 23, kondisi Denuvo 95 assertion/kasus. Paket asli:
22 assertion. Helper native Debug/Release menolak job tidak valid dan keluar tanpa
deadlock. Uji plugin 104 assertion dengan satu inti CPU dan heap 128 MiB lulus;
sampling working set tertinggi 50,5 MiB dan paged memory 21,7 MiB (proses fixture).

Regresi meliputi IPC child nyata tanpa elevasi, handoff startup Steam, pembatalan,
lease, klasifikasi izin/lock, Add/Remove berizin, transaksi Online-Fix, empat kondisi
Bypass, target AppID, startup sehat/rusak, sakelar/rollback, dan paket dinamis.
Paket GitHub 1.0.0 dan Deploy-Local.ps1 asli diuji di Steam/profile tiruan, termasuk
perbaikan dan memastikan pemeriksaan sehat tidak melakukan restart.

Build native Debug/Release, regresi SelfCheck, hasil uji sumber daya dan log ada
di `.private/automatic-*`. Smoke desktop memakai profil plugin sementara: Home,
Settings dan master-off/child-disabled terverifikasi. UAC/Defender dan start Steam
untuk handoff disimulasikan; dialog keamanan tidak disetujui otomatis dan instalasi
Steam/Defender asli tidak diubah. Uji satu CPU/heap 128 MiB mengukur suite fixture,
bukan jaminan untuk seluruh perangkat pengguna atau arsip game arbitrer.
