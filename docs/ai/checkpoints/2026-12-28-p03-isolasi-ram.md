# P03-07 — audit proses dan RAM Games

28 Desember 2026, NexaPlay-Rust, branch `codex/nexaplay-rust-migration`,
Windows 11 x64 build 26300. P03 tetap 6/7. P03-07 masih terhambat
batas RAM 1,15× P00. P04 menunggu.

## Lingkup pengukuran

Pengguna meminta pengukuran yang khusus menghitung aplikasi uji saat banyak
aplikasi lain sedang terbuka. [Seri awal](2026-12-28-p03-games.md) sudah
menghitung proses induk dan turunannya. Audit ini menambahkan pemeriksaan
identitas serta pengukuran memori unik. Data asli dan ambang P00 dipertahankan.

- [Seri audit](assets/2026-12-28-p03/ui-isolated.json) memakai hash binary
  Release dan fixture yang sama dengan [seri awal](assets/2026-12-28-p03/ui.json).
  Aplikasi membuka Games dengan 40 kartu dan poster lokal. Profil sementara
  baru setiap peluncuran. Lima cold tanpa DB runtime, lima warm dengan DB
  disalin lebih dulu. Cache OS dibiarkan. Sampel sekitar 100 ms hingga tiga
  detik setelah siap, 43–52 sampel per run. Baseline WinUI P00 membuka Home.
- Tiap run mendeteksi **7 proses WebView2 yang sudah berjalan** sebelum
  peluncuran. Semuanya di luar perhitungan. Setiap run memverifikasi tujuh
  proses baru, terdiri dari satu host dan enam proses WebView2 dengan profil
  khusus proses uji. Pengukuran ditolak bila identitas atau profil berbeda.
  Laporan menyimpan peran dan ukuran memori tanpa command line maupun PID.
- Tidak menutup aplikasi lain, mengubah prioritas sistem atau mengosongkan
  working set. CPU sistem rata-rata per run berkisar 11,5–21,4%. RAM tersedia
  sebelum tes berkisar 5,99–6,12 GiB. Beban host tetap dapat memengaruhi
  waktu dan jumlah halaman memori yang tersedia.

## Hasil

| Mode | Startup ms | RSS awal MiB | RSS audit MiB | Batas P00 MiB | USS audit MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| Cold | 2.130,75 | 385,75 | 383,84 | 235,64 | 97,66 |
| Warm | 1.229,91 | 382,36 | 382,20 | 235,71 | 98,46 |

Angka memori adalah median puncak per run. RSS menjumlahkan working set
seluruh proses milik aplikasi sesuai P00. Satu halaman bersama dapat masuk
ke beberapa working set. USS menjumlahkan halaman yang unik per proses,
sehingga halaman yang hanya dibagi antarproses NexaPlay juga tidak masuk.
USS tidak menggambarkan seluruh biaya aplikasi. Kedua puncak dihitung
terpisah dan dapat terjadi pada waktu berbeda. Selisihnya tidak boleh
dianggap sebagai RAM aplikasi lain.

Selisih RSS dari seri awal hanya 1,91 MiB cold dan 0,16 MiB warm.
Pemeriksaan identitas memperkuat kesimpulan bahwa proses aplikasi lain
tidak ikut dijumlahkan. Pengujian ini tidak membuktikan berapa besar
pengaruh beban latar terhadap kinerja.

## Diagnosis WebView2

[Percobaan tambahan](assets/2026-12-28-p03/ram-isolated.json) masing-masing
satu run di luar seri utama. Semua memakai pemeriksaan profil yang sama.

| Uji | Puncak RSS MiB | Puncak USS MiB |
| --- | ---: | ---: |
| Shell kosong sebelum mengakses SQLite | 354,57 | 82,68 |
| Games default | 382,89 | 98,37 |
| Games dengan --enable-low-end-device-mode | 382,61 | 98,85 |
| Games dengan opsi di atas dan --disable-gpu | 352,96 | 77,75 |

Pada puncak RSS shell kosong, host Rust memakai 27,73 MiB. Proses browser
dan GPU masing-masing memakai 103,99 dan 93,30 MiB. Seluruh konfigurasi
masih melewati ambang. Tidak ada flag eksperimen diterapkan pada build normal.
Pertahankan P03-07 terbuka. Kandidat optimasi berikutnya perlu menunjukkan
penurunan biaya dasar WebView2 pada shell, lalu lulus seluruh seri P00.

## Verifikasi

Ikuti [panduan uji](../../../tools/p03/README.md). Tiga tes unit audit lulus.
`measure.py --isolated` dan `ram.py --isolated` selesai. Pemeriksaan ulang
`verify.py --isolated` lulus 23/25, seri awal `verify.py` tetap 21/23.
Keduanya menghasilkan exit 1 untuk `cold-ram` dan `warm-ram` saja. Kasus
query memakai kembali bukti P03 pada build yang sama. Tidak ada perubahan
kode aplikasi maupun penilaian ulang kompatibilitas Windows minimum.

