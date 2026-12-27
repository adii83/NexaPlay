# P01-04 — Desain dan navigasi shell

Status: selesai pada 9 Desember 2026. [Checkpoint dan bukti native](../checkpoints/2026-12-09-p01-navigation.md).
Ini kontrak kerangka presentasi; integrasi data/use case tetap tahap berikutnya.

## Token dan layout

[tokens.css](../../../desktop/src/tokens.css) membawa palette `NexaPlay/App.xaml`:
surface/sidebar #080808, elevated #121212, hover #1A1A1A, card #101010,
teks utama #FFFFFF, sekunder #A0A0A0 dan garis putih alpha 1F. Alpha XAML ARGB
diubah ke urutan CSS RGBA tanpa mengubah nilainya. #666666 hanya untuk kontrol
disabled. Font Segoe UI Variable/Segoe UI, nav 13,5px, target nav 44px,
radius kontrol 8px dan unit spacing 4px. Icon brand disalin byte-identik dari
asset existing; icon navigasi berupa SVG lokal tanpa font/network dependency.

Sidebar 200px pada layout lebar dan 68px pada viewport <=760 CSS px, mengikuti
ukuran open/compact `MainWindow.xaml`. Ada satu pohon nav untuk kedua ukuran.
Mode compact menyembunyikan label secara visual, tetap mempertahankan nama
aksesibel dan tooltip. Semua tujuan tetap dapat diakses tanpa hover. Area nav
dan konten dapat scroll sendiri bila tinggi jendela tidak cukup.

Warna, hierarki, spacing dan struktur shell mengikuti acuan. Ini bukan klaim
pixel parity XAML atau penerimaan isi halaman fitur; masing-masing masih berupa
kerangka dengan pesan **Halaman sedang disiapkan**.

## Navigasi dan fokus

`navigation.ts` menjadi inventaris tunggal enam tujuan: Home (`#home`), Games,
Library, Bypass Games (`#bypass`), Steam Sharing (`#sharing`) dan Settings.
Bypass dan Sharing memiliki route tersendiri, tanpa menggabungkan identitas.
Tidak ada submenu kategori/akun atau koneksi layanan pada batch ini.

Navigasi memakai link native di dalam `<nav>`, bukan role menu/menubar. Halaman
aktif memakai `aria-current="page"`, permukaan/border aktif, font semibold serta
penanda putih 3px. Status halaman tidak ditunjukkan lewat warna saja.

- Perpindahan halaman menambahkan entry browser History dengan scope/depth shell.
  Kembali menjalankan history.back; disabled pada depth 0. Memilih halaman yang
  sudah aktif tidak membuat entry baru. Forward dan percabangan setelah Back
  mengikuti browser history; reload mempertahankan route/depth entry aktif.
- Title dokumen mengikuti halaman. Setelah navigasi/Back/Forward, fokus berpindah
  ke h1 `tabindex=-1` setelah update Svelte, dan konten kembali ke atas.
  Reload awal tidak memaksa fokus ke judul.
- Hash tidak dikenal menjadi Home. Entry tanpa scope/depth sah dianggap root;
  tombol Kembali tidak digunakan untuk keluar dari riwayat shell.
- Tab/Shift+Tab memakai urutan DOM biasa. Link memakai Enter, tombol memakai
  keyboard native. Skip link **Lewati navigasi** memfokuskan judul tanpa mengubah
  hash route. Outline fokus terlihat, termasuk pengaturan forced-colors CSS.
- Event popstate/hashchange dilepas ketika komponen dilepas. Navigasi tidak
  membuat listener atau memanggil backend baru pada setiap halaman.

## Batas pengujian

Build Debug/Release, native agent-desktop dan keyboard pada Windows 11 x64/DPI
125% lulus sesuai checkpoint. Rule forced-colors tersedia di CSS, tetapi mode
OS tersebut serta screen reader nyata belum diuji. Tidak ada library router,
dependency baru, animasi, popover atau akses network yang ditambahkan.
P01-05 command/private config dan gate P01 lainnya tetap terbuka; state/filter,
akun, operasi/cancel serta isi halaman fitur belum parity.
