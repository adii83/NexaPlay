# P00-04/P00-05/P00-07 — Baseline Release dan penerimaan

Tanggal: 9 Desember 2026, worktree NexaPlay-Rust, branch
`codex/nexaplay-rust-migration`. Hanya P00; tidak ada scaffold atau port P01.

## Profil dan reproduksi

[Tool dan langkah ulang](../../../tools/p00/README.md) membuat snapshot C# privat
dari public source yang sedang ada di worktree, ditambah tiga template
tersanitasi dan salinan seed. Source aplikasi harian tidak diedit. Release x64,
win-x64, self-contained .NET 8 dipublish dengan VS18 MSBuild dan berhasil dibuka.
Fingerprint source/HEAD, patch profil dan binary tersedia pada
[manifest sumber](assets/2026-12-09-p00/source-manifest.json) serta
[sampel UI resmi](assets/2026-12-09-p00/ui-baseline.json).

Lisensi/device/akun, respons update/plugin/provider dan operasi sistem memakai
adapter sintetis. Metadata/bootstrap/SQLite dan pembacaan feed tetap source C#.
Gambar memakai poster lokal; hanya field non-null `library_capsule` pada **seed
publish** diubah. Detail/thumbnail memakai fixture lokal. Runtime setiap run
berada pada root `.private/p00-20261209/runs/<label>/localappdata/NexaPlayP00Baseline`.
Ketiga implementasi privat asli tidak dibaca/disalin ke snapshot. Tidak ada
aktivasi, kirim laporan, Steam/Defender/game mutation atau deploy nyata.

Ini baseline **offline fixture Release**, bukan angka startup entitlement/network
produksi. Seed query tetap asli: SHA256
`52949732ea9f446a3c427860f22b063e17c88a992466e6c14171e09941d4d990`,
171.016.192 bytes, 163.267 rows, versi distribusi 13. Runtime bootstrap dapat
menyiapkan schema efektifnya sendiri; versi distribusi bukan versi paket app.

## Startup, RAM dan CPU

Mesin: Windows 11 build 26300, AMD64, Intel Family 6 Model 186 Stepping 2,
10 physical/16 logical CPU, RAM sekitar 15,61 GiB. Root content default sekitar
1444,8 ×904 DIP, scale 1,25 (125%); raster content 1806 ×1130 px.

Home ready berarti overlay startup sudah hilang, 24 kartu fixture termuat, lalu
dua event render. Lima run cold-data dan lima warm-data resmi selesai tanpa
startup timeout. Sampling 100 ms mencakup PID utama beserta semua anak, sampai
tiga detik setelah ready. Pada profil Home ini jumlah proses maksimum adalah
satu; WebView/helper Rust kelak tetap wajib masuk hitungan pohon proses.

| Mode | n | Median startup/first-card | Median peak tree working set |
| --- | ---: | ---: | ---: |
| Cold-data | 5 | 3670,707 ms | 204,906 MiB |
| Warm-data | 5 | 3593,542 ms | 204,965 MiB |

Cold-data berarti DB runtime belum ada; cache OS tidak di-flush. Warm-data
memakai copy seed pada path runtime. Median CPU cold/warm masing-masing 5,766/5,219 seconds; median peak private
bytes masing-masing 148,355/149,531 MiB. CPU seconds, steady working
set dan semua nilai per-run tersimpan pada JSON; CPU bukan persen utilisasi.
RAM ini mencakup startup/Home, bukan puncak seluruh operasi aplikasi.
Working set per proses dapat menghitung shared page berulang; metode yang sama
wajib dipakai pada kandidat Rust. Tidak ada build/benchmark agent lain pada
rentang sampel resmi; beban workstation di luar agent tidak dikendalikan.

Percobaan eksplorasi disimpan di `.private`: run pertama gagal validasi root
karena prefix Windows `\\?\` belum dinormalisasi pada assertion fixture.
Assertion diperbaiki pada harness, bukan source aplikasi. Capture awal detail
memunculkan error ImageSource dari thumbnail kosong fixture; respons tutorial
lokal diperbaiki dan run native berikutnya tidak menghasilkan crash log.
Run eksplorasi dan capture tidak masuk sepuluh sampel resmi.

## Query dan visual

Hasil delapan case ×3 warmup +30 sampel dicatat pada
[query baseline resmi](assets/2026-12-09-p00/query-baseline.json), termasuk query,
count/order/hash hasil, median dan p95 nearest-rank. Runner memakai actual
`SqliteCatalogRepository.QueryAsync` pada salinan seed utuh, dengan cache hangat.
Ini waktu repository, bukan debounce/render UI. Run query pertama overlap build
GUI dan tetap diarsip sebagai eksplorasi; angka resmi diambil ulang sesudah semua
build/capture/UI measurement selesai.


| Case query | Median ms | p95 ms |
| --- | ---: | ---: |
| default | 140,780 | 150,526 |
| premium | 91,565 | 97,725 |
| standard | 254,395 | 259,229 |
| denuvo/protection | 38,774 | 39,707 |
| genre | 834,429 | 862,695 |
| combined | 788,040 | 794,264 |
| exactappid | 0,160 | 0,192 |
| substring | 72,642 | 74,893 |

V01–V08 direkam dari jendela native, plan Premium sintetis, scale 125%, data
yang sama. V11 merekam Home dan Games pada window fisik 1000 ×700 px. Ini acuan
source existing; hero Home yang tinggi pada ukuran kecil tetap dapat memerlukan
scroll. Tidak ada redesign atau perbaikan tampilan existing pada P00.

| ID | Artifact native yang diperiksa |
| --- | --- |
| V01 | [Home](assets/2026-12-09-p00/home.png) |
| V02 | [Games](assets/2026-12-09-p00/games.png) |
| V03 | [Library](assets/2026-12-09-p00/library.png) |
| V04 | [Bypass](assets/2026-12-09-p00/bypass.png) |
| V05 | [Sharing](assets/2026-12-09-p00/sharing.png) |
| V06 | [Game Detail](assets/2026-12-09-p00/detail.png) |
| V07 | [Bypass Detail](assets/2026-12-09-p00/bypass-detail.png) |
| V08 | [Settings](assets/2026-12-09-p00/settings.png) |
| V11 | [Home kecil](assets/2026-12-09-p00/home-small.png), [Games kecil](assets/2026-12-09-p00/games-small.png) |

`RenderTargetBitmap` awal menghasilkan overlap teks dan tidak menangkap semua
composition/WebView, sehingga bukan oracle visual. Artifact di atas berasal dari
desktop/native window yang PID-nya milik harness dan diverifikasi foreground.
Navigasi capture langsung ke frame fixture; bukan bukti seluruh sidebar/Back
interactions. V09/V10 denial/dialog/operation menggunakan acceptance source dan
fixture pada P00; uji visual lengkap/lifecycle tetap pada tahap pemilik dan P13.

## Ambang dan batas penerimaan

Pengguna menyetujui exact behavior, startup median/query p95 maksimal 1,10× dan
RAM process tree maksimal 1,15×. Metode, pemulihan data, pemicu rollback dan
urutan cutover dibekukan pada
[P00_ACCEPTANCE_AND_CUTOVER.md](../reference/P00_ACCEPTANCE_AND_CUTOVER.md).
Perangkat spek rendah harus dipilih dan diuji terpisah sebelum cutover.

[Matriks fitur](../reference/P00_FEATURE_ACCEPTANCE.md) mencakup 31 capability,
30 interface, happy/empty/error/offline/cancel, plan, Back/reopen, entry point
helper/updater dan efek. [Corpus 326 kasus](2026-12-09-p00-contract-fixtures.md)
menjadi expected C#; bukan klaim semua acceptance sudah dijalankan atau Rust parity.
Layanan nyata, UAC, full feed/Sharing/provider dan operasi sistem mengikuti gate
tahap pemilik. Source C# tetap acuan sampai perubahan perilaku disetujui.

P00-04 selesai sebagai baseline profil ini; P00-05 selesai sebagai bekuan
acceptance beserta capture minimum; P00-07 selesai sebagai ambang awal dan
strategi cutover/rollback. Ini tidak mengizinkan cutover atau membuka P01 otomatis.
