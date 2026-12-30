# P03-07 — Penggunaan RAM WebView2 dan pencarian AppID

28 Desember 2026, Windows 11 x64 build 26300, WebView2 159.0.4402.78.
Worktree NexaPlay-Rust, branch `codex/nexaplay-rust-migration`. Roadmap v1.2.4.

**P03 tetap 6/7. P03-07 terhambat RAM, P04 menunggu.** Startup dan delapan
query lulus. Penghematan RAM ketika jendela diminimalkan tidak memenuhi
syarat puncak RSS ketika Games aktif. Batas 1,15× P00 tetap berlaku.

## Sepuluh peluncuran Games

[Seri Release terisolasi](assets/2026-12-28-p03/webview/ui-isolated.json)
mengulangi [audit kepemilikan proses](2026-12-28-p03-isolasi-ram.md).
Setiap run memverifikasi executable, PID, waktu pembuatan dan profil.
Satu host Rust dan enam proses WebView2 masuk hitungan. Tujuh proses WebView2
yang berjalan sebelum setiap peluncuran tidak ikut dijumlahkan. Beban CPU
sistem 11,4–14,4% masih bisa memengaruhi hasil. Aplikasi lain tetap berjalan.

Setiap run memakai profil sementara sendiri dan poster lokal. Lima cold
dimulai tanpa DB runtime, lima warm dengan salinan yang sudah disiapkan.
Cache OS dibiarkan. Sebanyak 49–66 sampel per run diambil kira-kira setiap
100 ms sampai tiga detik setelah poster terlihat siap dan dua frame berlalu.
Pengukuran menolak jendela yang diminimalkan. [Baseline WinUI](assets/2026-12-09-p00/ui-baseline.json)
membuka Home 24 kartu sedangkan P03 membuka Games 40 kartu. Perbandingan
lintas layar ini tetap perlu dilengkapi dengan Home ketika tersedia.

| Mode | Startup ms | Batas ms | Puncak RSS MiB | Batas MiB | Puncak USS MiB |
| --- | ---: | ---: | ---: | ---: | ---: |
| Cold | 3.568,10 | 4.037,78 | 384,41 | 235,64 | 99,61 |
| Warm | 1.943,14 | 3.952,90 | 384,53 | 235,71 | 98,23 |

Semua angka pengukuran adalah median dari lima run per mode. RSS menjumlahkan
working set setiap proses sehingga halaman bersama bisa dihitung berulang.
USS hanya menghitung halaman unik per proses. Kedua puncak diukur terpisah.
USS dipakai untuk diagnosis saja. Pada saat puncak RSS, median kontribusi
proses turunan WebView2 sendiri mencapai 354,62 MiB cold dan 354,75 MiB warm.

## Diagnosis saat aktif

[Enam percobaan](assets/2026-12-28-p03/webview/active.json) masing-masing
satu run, di luar seri resmi. Halaman HTML minimal mengganti dokumen utama
pada build uji, tanpa Svelte atau pembukaan katalog. Target Low selama aktif
dan opsi `--disable-gpu` hanya digunakan pada percobaan ini.

| Tampilan | Normal MiB | Low MiB | Low dengan --disable-gpu MiB |
| --- | ---: | ---: | ---: |
| HTML minimal | 328,43 | 308,92 | 280,53 |
| Games | 383,66 | 368,67 | 339,56 |

Dalam percobaan HTML minimal terendah, host memakai 25,30 MiB dan proses
WebView2 sendiri 255,23 MiB pada puncak. Mengurangi jumlah kartu atau
penggunaan SQLite saja tidak cukup untuk mengatasi selisih pada runtime ini.
Percobaan ini tidak menetapkan batas minimum untuk semua versi WebView2.

## Ketika jendela diminimalkan

Build normal memakai [MemoryUsageTargetLevel](https://learn.microsoft.com/en-us/microsoft-edge/webview2/reference/win32/icorewebview2_19?view=webview2-1.0.3537.50)
sesuai [panduan performa Microsoft](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/performance).
Target Low diterapkan pada perubahan ukuran area klien menjadi 0×0 ketika
jendela diminimalkan. Ukuran normal mengembalikan target Normal. Hilang fokus
saja tidak mengubah target. Aplikasi tetap bisa berjalan bila antarmuka COM
tidak tersedia. WebView2 menentukan seberapa jauh memori dikurangi.
Tidak ada pengosongan paksa working set atau perubahan pengaturan sistem.

[Enam percobaan latar belakang](assets/2026-12-28-p03/webview/background.json)
memakai build yang sama. Setiap fase menunggu 800 ms lalu mengambil 15 sampel
dengan jarak sekitar 100 ms. Tabel memakai median per fase lalu median dari
tiga run untuk tiap kelompok.

| Kelompok dan metrik | Sebelum MiB | Diminimalkan MiB | Setelah dipulihkan MiB |
| --- | ---: | ---: | ---: |
| Kontrol RSS | 379,75 | 377,76 | 378,01 |
| Optimasi RSS | 379,61 | 307,66 | 308,62 |
| Kontrol USS | 93,53 | 92,12 | 92,30 |
| Optimasi USS | 93,38 | 72,94 | 73,39 |

Selisih saat diminimalkan sekitar **70,09 MiB RSS (18,6%)** dan **19,18 MiB USS**.
Ketiga run optimasi mengonfirmasi Low lalu Normal. Angka sesaat setelah
dipulihkan bisa naik kembali seiring interaksi dan pemuatan ulang halaman memori.

## AppID dan UI

[Pengukuran sebelum perbaikan](assets/2026-12-28-p03/webview/query-before-appid.json)
mencatat p95 pencarian AppID 0,2510 ms, melampaui batas 0,2112 ms.
Jalur baru menggunakan satu statement SQLite untuk membaca versi serta
paling banyak satu kartu berdasarkan primary key, tanpa count dan sort.
Tes mencakup ID dengan nol di depan, nilai override, filter, offset, ID hilang
serta perubahan versi pada salinan data.

[Pengukuran setelah perbaikan](assets/2026-12-28-p03/webview/query.json)
mencatat p95 AppID **0,0578 ms**. Delapan kasus lulus perbandingan versi,
jumlah, hash hasil terurut dan p95 terhadap [acuan P00](assets/2026-12-09-p00/query-baseline.json).
Setiap kasus memakai tiga pemanasan dan 30 sampel. Beban host dapat berubah
di antara kedua pengukuran.

[Interaksi Games](assets/2026-12-28-p03/webview/interactions.json) menguji
tiga siklus minimize/restore. Pencarian, halaman kedua, kartu pertama dan
posisi scroll tetap sama. Pencarian baru AppID 10 berhasil sesudahnya.
Pencarian dengan debounce 321,46 ms dan filter tier 291,99 ms adalah
observasi tunggal. Dari 686 interval frame, median 6,9 ms, p95 7,1 ms dan
maksimum 69,5 ms. Uji keyboard, Back, hasil terlambat, coba lagi dan emulasi
125%, 150%, 200% lulus. Tangkapan layar [Games](assets/2026-12-28-p03/webview/games.png)
dan [viewport kecil](assets/2026-12-28-p03/webview/games-small.png) memakai logo
fixture. Emulasi tidak memverifikasi perpindahan monitor fisik.

## Verifikasi dan tindak lanjut

- [Panduan pengujian](../../../tools/p03/README.md) memuat langkah reproduksi.
  `migration.ps1 Parity` memverifikasi 326 kasus acuan C#. Ini jumlah kasus
  acuan, bukan cakupan port Rust. `Check` lulus dengan 32 tes Rust, fmt,
  clippy dan svelte-check tanpa error atau warning. Lima tes Python lulus.
- Build Debug, Release probe dan Release normal lulus. SHA-256 probe
  `d9973313fdb76b2d2b6dc7151ab619c96f398c56ef655403721d4590b64ab581`.
  [Smoke Release normal](assets/2026-12-28-p03/webview/release-smoke.json)
  pada profil migrasi memverifikasi tujuh proses, UI siap, target Low dan
  Normal terkonfirmasi serta penutupan native dengan exit 0.
- `python tools/p03/verify.py --memory` lulus 25/27 dan menghasilkan exit 1.
  Hanya `cold-ram` dan `warm-ram` yang gagal. Pemeriksaan arsip awal dan
  audit sebelumnya tetap 21/23 dan 23/25 dengan dua kegagalan yang sama.
- Hanya satu versi runtime terpasang yang ditemukan di lokasi standar.
  Uji kandidat WebView2 lain yang didukung secara terpisah saat tersedia.
  Mulai dengan HTML minimal dan Games, lalu ulangi seluruh seri bila biaya
  dasar turun cukup jauh. Pertahankan isolasi, sandbox dan batas P00.
  Perubahan teknologi UI memerlukan keputusan arsitektur tersendiri.
  Windows 10 1809 x64 dan WebView2 offline tetap di P10-08 dan P12-03.
