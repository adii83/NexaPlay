# Kontrol NexaPlay Plugin — 4 Desember 2026

Perubahan lanjutan: toggle Settings kini menyimpan pilihan dan meminta restart manual;
lihat [alur terbaru](PLUGIN_MANUAL_RESTART_2026-12-04.md).

Halaman Settings memakai tombol power bulat untuk kontrol utama NexaPlay Plugin.
Status ON/OFF berada di bawah tombol. Steam Games dan Steam Cloud Fix tetap
memakai ToggleSwitch native, dengan status ON/OFF terpisah di bawah dan track
diratakan ke tepi kanan baris. Status fitur menampilkan OFF bila master OFF.

Warna aktif putih dengan knob/ikon hitam. Hover, pressed, disabled, serta indikator
proses memakai warna netral. Styling dibatasi pada panel plugin melalui resource
WinUI; template switch, fokus keyboard, dan animasi bawaan dipertahankan. Template
switch menyediakan jarak 12px untuk label inline; offset mengompensasi ruang label
kosong agar track tetap sejajar dengan sisi kanan konten.

Kontrol master adalah ToggleButton dengan nama aksesibel Daya NexaPlay Plugin.
Klik tetap melalui ChangePluginAsync/UpdatePluginAsync; guard busy, pending,
penanganan izin, dan service plugin sebelumnya tetap dipakai. Refresh menyamakan
IsChecked dengan status service, termasuk setelah perubahan gagal atau ditunda.
Tidak ada operasi filesystem/network baru pada ViewModel.

Ikon judul memakai [Lucide Plug Zap](https://lucide.dev/icons/plug-zap), disimpan
lokal sebagai Assets/Icons/plug-zap.svg. Lisensi ISC disertakan di direktori yang
sama dan disalin ke output build. Tidak ada dependensi ikon online saat aplikasi
dijalankan. Pencarian plugin/plug pada database UI/UX Pro Max tidak menghasilkan
kecocokan; pilihan ikon memakai sumber Lucide langsung. Panduan stack WinUI yang
cocok adalah lightweight styling dengan resource override.

Validasi: build Debug x64 lulus. Regresi plugin lulus 104 assertion dengan file
fixture dan simulasi elevation/Defender, termasuk batas UAC, toggle, rollback,
serta preservasi konfigurasi. Tidak membuat tes baru untuk perubahan visual ini.
Log dan backup sebelum perubahan ada di .private/plugin-controls-20261204/.
Aplikasi hasil build dapat diluncurkan dan tetap merespons. Pemeriksaan desktop
dibatasi pada peluncuran; perubahan state layanan diuji dengan fixture, sehingga
tidak mengubah pilihan plugin pengguna yang sedang dipakai.
