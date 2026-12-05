# NexaPlay Plugin — penerapan lokal, 4 Desember 2026

Settings menampilkan NexaPlay Plugin di atas Actions, dengan sakelar utama,
Steam Games, Steam Cloud Fix, Cek Kesehatan, status singkat, dan versi komponen.
Semua IO berjalan melalui service; ViewModel tidak membaca file atau jaringan.

## Penyiapan dan izin

- Startup memeriksa file/config, lalu setelah Home siap menerapkan perbaikan atau
  paket terbaru secara otomatis. Instalasi sehat tidak menutup/restart Steam.
  Fitur yang sengaja dimatikan tetap mati. Probe ukuran/waktu menghindari hash ulang.
- Penyiapan pertama, sakelar, dan Cek Kesehatan mencoba izin biasa dahulu.
  Hanya akses ditolak/elevation required yang membuka UAC satu kali. Bypass adalah
  pengecualian: Mulai Bypass selalu memasuki pekerja Administrator sebelum unduhan.
- Child memakai EXE yang sama dengan `--operation-worker`, tanpa window/lisensi
  ulang atau relaunch aplikasi utama. Konteks sinkronisasi dibersihkan secara
  eksplisit; progres/hasil, pembatalan, dan startup Steam memakai IPC berbatas waktu.
- UAC dibatalkan tidak diulang otomatis saat startup. Cek Kesehatan atau perubahan
  sakelar dapat mencoba lagi. Tidak ada service/scheduled task permanen.
- Steam aktif ditutup otomatis dan ditunggu benar-benar berhenti sebelum perubahan
  plugin. Steam yang sebelumnya aktif dibuka kembali oleh parent dengan izin biasa.
  Cache tidak dibersihkan oleh pemeliharaan plugin.
- File terkunci dicoba ulang sampai 10 detik, tidak dianggap kekurangan izin.
  Penutupan Steam dibatasi 30 detik dan menunggu keadaan kosong stabil 500 ms.
  Pesan manual hanya muncul jika proses masih tersangkut, izin ditolak, atau gagal.
- Pemeriksaan rilis startup dibatasi sekali per enam jam dengan tenggat delapan
  detik. Cek Kesehatan memeriksa ulang tanpa cooldown. Persiapan/perbaikan memiliki
  tenggat sendiri dan tidak menjalankan loop pemantauan permanen.
- Parent/child dan operasi game memakai lease bersama. Parent melepaskan lease
  sebelum handoff UAC; child memegangnya selama penulisan dan pemulihan Steam.
- Add Game tetap hanya menulis Lua ganda/manifest. Clear cache ada pada tombol
  Restart Steam, yang sekarang memakai pengontrol proses yang sama di semua halaman.

## Sumber paket dan file dinamis

Rilis stabil terbaru dari `https://api.github.com/repos/adii83/steam-component/releases/latest`
adalah sumber resmi. Asset diunduh melalui API GitHub dengan octet-stream, SHA-256
manifest/ZIP/file diverifikasi, lalu staging lengkap dipublikasikan atomik.
Cache rusak diunduh ulang. Paket gagal tidak mengganti cache valid.
Metadata terverifikasi disimpan terpisah sebagai kandidat sebelum ekstraksi. Jika
file cache hilang/ditarik antivirus, Cek Kesehatan tetap dapat meminta izin, menyiapkan
exclusion lokasi komponen/cache, lalu mengunduh ulang sebelum pemasangan. Pemeriksaan
Defender elevated dilakukan sebelum penulisan komponen, bukan setelahnya.

Schema 1 dan paket 1.0.0 yang sudah dipublikasikan tetap kompatibel. managed_files
dibaca dinamis, tanpa daftar sepuluh nama di aplikasi. file_groups opsional berisi
shared/steam_games/cloud_fix; default shared. Pembuat paket lokal di folder Data
mendukung component-groups.json untuk menghasilkan kelompok tersebut.

Skrip Deploy-Local.ps1 merupakan kebijakan yang disetujui aplikasi, bukan skrip
arbitrer yang boleh diganti melalui cache lokal. Hash deployer diverifikasi.
Manifest awal 1.0.0 dipin untuk penggunaan offline; manifest baru dicocokkan lagi
dengan digest asset GitHub dari dalam child elevated. Perubahan kebijakan deployer
memerlukan dukungan versi aplikasi; komponen rutin tetap bisa diperbarui dinamis.
UnRAR tetap milik worker Bypass dan tidak ikut paket/manajemen plugin.

## Menu versi pembuat paket (5 Desember 2026)

Pembuat paket berada di `D:\My Project\NEXAPLAY\Apps\NexaPlay\Data\steam-components`.
Jalankan `Build-Package.bat` atau `Build-Package.cmd`: keduanya membuka menu
`Build-Package.ps1 -Interactive`, menampilkan versi tersimpan (`version.txt`)
dan versi build lokal terakhir (`release/components-manifest.json`) jika tersedia.
Pilih versi tersimpan, masukkan versi manual berformat `X.Y.Z`, atau batalkan.
Versi manual disimpan untuk build berikutnya hanya setelah paket berhasil dibuat.
Pembatalan/kegagalan build tidak mengubah versi tersimpan. Jika penyimpanan versi
gagal setelah paket selesai, hasil paket tetap tersedia disertai peringatan.

Pemanggilan PowerShell tanpa `-Interactive` tetap tanpa prompt; `-Version` hanya
mengubah versi build itu, tidak menyimpan `version.txt`. Versi paket terpisah dari
versi DLL CloudRedirect. Unggah ZIP dan manifest dari build yang sama ke rilis
baru dengan versi paket baru. Menu tidak memasang komponen atau memublikasikan
rilis; tidak ada perubahan mekanisme plugin native dari penambahan menu ini.

Validasi menu: `python tests/test_build_menu.py` dari folder pembuat paket,
tujuh tes lulus melalui rantai BAT/CMD/Windows PowerShell 5.1 pada folder tiruan
yang namanya mengandung spasi dan `&`. Cakupan: tetap/default, validasi versi
manual dan persistensi pada build berikutnya, batal, kegagalan checksum tanpa
mengubah versi/hasil lama, pilihan tidak valid/kembali, version.txt belum ada,
serta kompatibilitas `-Version` tanpa prompt. Versi manifest, hash ZIP, dan hash
setiap entri ikut diverifikasi. Tidak mengubah release asli atau Steam pengguna.

## Backup dan sakelar

Data disimpan di `%LOCALAPPDATA%\NexaPlayPlugin`, di luar folder Steam dan folder
Clear Data aplikasi: settings, packages, installations, original/disabled backups,
konflik, rollback journal, suspended-lua, dan registri kepemilikan Lua.

- Steam Games mengatur Lua pada config/stplug-in dan config/lua, bukan depotcache.
  Add Game mencatat AppID miliknya. Untuk kompatibilitas lama, pasangan Lua AppID
  numerik dengan nama dan isi identik pada kedua folder diadopsi sebagai format
  legacy Tools/NexaPlay. Lua tunggal dan file lain yang tidak dikenali tidak dipindah.
- Add Game saat fitur dimatikan menulis Lua ke suspended-lua; manifest tetap ke
  Steam. Library/Remove tetap mengenali Lua aktif maupun yang dicadangkan.
- Enable memulihkan Lua terkelola. File tujuan berbeda dicadangkan sebagai konflik
  sebelum diganti. Disable menyalin dan memverifikasi backup sebelum mengeluarkannya
  dari lokasi aktif. Backup berupa file biasa agar tidak memerlukan kompresi/RAM besar.
- Steam Cloud Fix mengatur cloud_redirect.dll, aktivasi loader, dan field konfigurasi
  yang dikelola. DLL valid hasil auto-update dipertahankan, termasuk setelah off/on.
  Loader dinonaktifkan saat fitur dimatikan; field pengguna lain tetap dipertahankan.
  localcloud/save/achievement data, userdata, dan depotcache tidak dipindahkan/dihapus.
- Komponen yang cocok dengan paket atau proxy OST yang dikenali dari instalasi lama
  diadopsi agar master-off benar-benar menonaktifkannya. File berbeda yang sebelumnya
  ada dicadangkan dan dipulihkan. File yang dihapus dari manifest tidak otomatis
  dihapus dari Steam; rekam kepemilikannya tetap dipakai saat pengguna menonaktifkan.
- Master-off menonaktifkan kedua fitur dan komponen bersama. Pilihan masing-masing
  fitur tetap tersimpan untuk master-on. Fitur off tidak diperbaiki kembali oleh startup.
- Penerapan menggunakan rollback di disk. Journal yang terputus dipulihkan sebelum
  penulisan berikutnya. Sumber/tujuan, reparse point, ukuran data, dan hash diperiksa.
- Cek Kesehatan memeriksa/menambah exclusion yang diperlukan komponen aktif. Defender
  tidak tersedia/nonaktif dilewati. Kegagalan membaca/verifikasi tetap berstatus belum
  dapat diverifikasi; proteksi Defender dan exclusion lain tidak dimatikan/dihapus.

## Validasi

Self-check plugin mencakup izin biasa dahulu, UAC bersyarat/pembatalan, startup otomatis,
perubahan file/config, jumlah dinamis, kelompok fitur, ownership/adopsi legacy,
backup/konflik, disable/enable, rollback/recovery, cache rusak dan paket ditolak.
Fixture GitHub memakai paket/deployer asli pada folder Steam/profile tiruan.
Smoke UI menggunakan profil plugin sementara, tanpa mengubah plugin/Steam asli.
Regresi penuh Debug/Release dan pengujian satu CPU/heap managed 128 MiB dijalankan.

Hasil lokal: build Debug/Release x64 dan seluruh self-check lulus; 99 assertion
plugin pada kedua konfigurasi, 20 assertion pemasangan paket GitHub asli pada
fixture, dan 454 assertion pembuat paket Windows PowerShell 5.1/PowerShell 7.
Uji 99 kasus pada satu CPU dengan batas heap managed 128 MiB lulus, dengan sampled
working set proses fixture sekitar 51,2 MiB (bukan pengukuran seluruh UI aplikasi).
Entry native helper menolak job tidak valid dan keluar tanpa membuka aplikasi.
Smoke UI Settings berhasil memeriksa tiga sakelar, child disabled, pilihan yang
tersimpan, status pending, dan responsivitas. Buka ulang terakhir mencapai halaman
validasi lisensi dengan pesan server timeout; tahap UI itu tidak diteruskan.

Pengujian unit memakai runner elevasi/Defender simulasi. Dialog UAC dan perubahan
exclusion Defender asli tidak dijalankan otomatis pada mesin pengguna. Uji sumber
GitHub, deployer asli, dan backup/pemulihan menggunakan file nyata di fixture.
Hasil tes bukan jaminan untuk seluruh perangkat dengan RAM/disk berbeda.
Tidak ada push, publikasi, atau perubahan release GitHub dari pekerjaan ini.
