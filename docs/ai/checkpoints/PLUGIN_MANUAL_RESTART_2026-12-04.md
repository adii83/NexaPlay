# Restart Steam manual dari panel plugin — 4 Desember 2026

## Alur pengguna

Pada Settings, tombol Restart Steam berada di kanan, sejajar dengan Cek Kesehatan.
Perubahan tombol power, Steam Games, dan Steam Cloud Fix disimpan dahulu. Pesan
inline “Silakan restart Steam untuk menerapkan perubahan plugin.” muncul di bawah
baris tombol. Tidak ada ContentDialog ketika mengubah toggle atau menekan restart.

Restart menampilkan ProgressRing putih di dalam tombol selama proses. Kontrol
plugin, Cek Kesehatan, dan Restart dikunci selama proses agar tidak ada klik ganda
atau perubahan setting di tengah restart. Hasil sukses atau gagal muncul sebagai
teks di panel. Pengingat hilang sesudah penerapan/restart berhasil; kegagalan tetap
menyimpan perubahan dan pengingat untuk dicoba kembali.

## Mekanisme

Settings memakai IAddGameService.RestartSteamAsync yang juga dipakai detail game,
menggantikan jalur Settings lama ISteamService.RestartAsync tanpa clear cache.
Tanpa perubahan plugin tertunda, SteamRestartCoordinator menghentikan Steam lalu
menjalankan ClearDownloadCacheAndRestartAsync. Dengan perubahan tertunda, runner
plugin memegang lease operasi, menghentikan Steam, menerapkan plugin, lalu memakai
ClearDownloadCacheAndRestartAsync satu kali. Tidak melakukan restart plugin lalu
restart cache kedua kali. Cache menggunakan mekanisme request milik Steam yang
sudah ada; keberhasilan menunggu Steam siap dan request cache selesai.

StageOptionsAsync hanya menulis preferensi NexaPlay. Flag RestartRequired dan
Pending bertahan setelah aplikasi ditutup. CheckStartupAsync/SetupFirstRunAsync
tidak menerapkan perubahan manual tersebut diam-diam saat NexaPlay dibuka ulang.
Pilihan anak tetap tersimpan ketika master OFF. Refresh UI menyelaraskan ketiga
kontrol dengan status service, termasuk bila penulisan perubahan gagal.

SetOptionsAsync langsung tetap tersedia untuk pemanggil lama. Cek Kesehatan tetap
merupakan tindakan perbaikan eksplisit yang dapat menerapkan pilihan tersimpan.
UAC bersyarat bila izin benar-benar ditolak mengikuti kebijakan yang sama dengan
detail game; penghapusan popup hanya untuk dialog aplikasi, bukan izin Windows.
Flag ClearCacheOnRestart diteruskan juga melalui helper terpisah dan handshake
pembukaan Steam sebagai pengguna biasa.

## Validasi

Build Debug x64 lulus. Tes plugin: 118 assertion lulus, termasuk staging tanpa
runner/perubahan file Steam, persistensi tanpa auto-apply, perubahan fitur
berurutan, kegagalan/retry, clear-cache saat retry UAC, no-op restart yang tetap
membersihkan cache, satu startup saja, dan pelepasan lease setelah kegagalan.

Regresi Add Game lulus, termasuk 72 assertion safety: jalur restart tanpa plugin,
restart dengan pending plugin tanpa startup kedua, propagasi kegagalan, urutan
stop/cache/start, registry cache dan proses Steam tiruan. Tes native operation:
42 pemeriksaan lulus, termasuk penerusan flag cache-clear melalui IPC ke parent.
Pengujian memakai fixture/simulasi izin; tidak menghentikan Steam pengguna.

Backup kode dan log: `.private/plugin-restart-20261204/`. Tidak ada perubahan VPS,
katalog, lisensi, atau data akun Steam Sharing dalam pekerjaan ini.

Verifikasi desktop melalui agent-desktop dalam profil plugin preview terisolasi:
tombol Restart terlihat di kanan Cek Kesehatan; klik power menjadi OFF menulis
Pending=true dan RestartRequired=true pada berkas sementara. Profil plugin asli
dan sesi Steam pengguna tidak dipakai untuk pengujian perubahan toggle.
