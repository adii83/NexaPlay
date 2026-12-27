# Rekomendasi migrasi Rust NexaPlay — 5 Desember 2026

Pembaruan setelah klarifikasi pengguna: targetnya menghapus seluruh C# secara
bertahap. Rekomendasi utama kini mengikuti
[target Tauri dan Rust](2026-12-05-target-tauri-rust.md). Usulan hybrid di bawah
dipertahankan sebagai analisis alternatif, bukan target akhir pengguna.

Status: **usulan untuk pengguna, belum keputusan implementasi yang disetujui**.
Permintaan hanya penilaian dan rekomendasi. Tidak ada port atau penggantian stack
pada sesi ini. Dasar struktur existing ada pada
[peta arsitektur](2026-12-05-peta-arsitektur-menyeluruh.md).

## Keputusan yang direkomendasikan

Untuk produk NexaPlay Windows yang sekarang, pilih **WinUI 3 + C# presentation
tipis + Rust core + SQLite**, dengan Rust helper elevated yang hidup hanya selama
operasi memerlukannya. Pertahankan layanan server dan pipeline admin existing.

Ini keputusan berdasarkan kecocokan arsitektur, kualitas integrasi Windows dan
besarnya perilaku existing yang perlu dipertahankan. Ini bukan hasil benchmark
yang membuktikan kombinasi tersebut paling rendah RAM dibanding semua toolkit.
Rust native core tetap menyisakan biaya .NET/WinUI pada UI process. Sasaran
menghapus .NET sama sekali akan membutuhkan keputusan UI terpisah.

## Mengapa sesuai dengan proyek ini

- Presentation WinUI, navigasi, binding, dialog, DPI, panel akun dan lifecycle
  sudah tersedia; Rust dapat ditempatkan di belakang Contracts melalui adapter.
- Operasi lokal memiliki boundary nyata: katalog/metadata, payload, staging,
  hash, file transaction, Steam dan child worker. Core dapat dibangun sebagai
  library tanpa ketergantungan WinUI.
- SQLite sudah menangani listing 163.267 game dengan paging dan batch lookup.
  Memindahkan wrapper ke Rust tidak otomatis mempercepat query SQL yang sama.
- Server Python, Supabase dan Catalog Builder adalah deployment/domain berbeda;
  menulis ulang mereka tidak menurunkan resident memory UI di perangkat pengguna.
- File transaction, akun/access/revision, target AppID, lisensi, migrasi schema
  dan protokol patch punya kontrak existing serta tes yang harus dibawa.

## Arsitektur target

```mermaid
flowchart TD
    UI[WinUI 3 XAML dan C# ViewModel] --> A[Adapter Contracts C#]
    A -->|C ABI LibraryImport| R[Rust core DLL]
    R --> DB[SQLite katalog dan cache lokal]
    R --> NET[Feed R2 GitHub dan API sharing]
    A -->|IPC saat operasi| W[Rust helper Administrator]
    W --> STEAM[File game plugin dan Steam]
    R -. dipakai juga oleh .-> W
```

ViewModel tetap mengurus state interaksi, binding dan dispatch UI. Rust core
mengurus use case/IO/transformasi dengan job, hasil typed, progres dan cancellation.
Helper elevated berbagi crate operasi yang sama, tidak membawa startup UI/lisensi
kedua, dan tidak berjalan sebagai daemon sepanjang aplikasi hidup. Parent tetap
mengelola pembukaan Steam pada izin pengguna biasa sesuai handshake existing.

DLL menggunakan `cdylib` dan C ABI kecil berversi. Adapter memakai LibraryImport
dan handle/resource lifetime eksplisit. Panggilan FFI dilakukan per operasi atau
batch halaman; hindari panggilan per properti/per kartu dan serialisasi seluruh
katalog bolak-balik. Pekerjaan blocking tidak dijalankan di UI thread atau di
async executor thread. SQLite menggunakan executor/worker blocking terbatas.
Saat subsistem dipindahkan, satu implementasi memiliki state/penulisan subsistem
tersebut; jangan menjalankan dua pengelola refresh/cache/patch independen.

Sumber interop: [Rust linkage](https://doc.rust-lang.org/reference/linkage.html)
dan [Microsoft native interop](https://learn.microsoft.com/en-us/dotnet/standard/native-interop/best-practices).

## Pembagian komponen

| Komponen existing | Rekomendasi |
| --- | --- |
| MainWindow, Pages, dialog, navigation | WinUI 3; sederhanakan pekerjaan UI thread. |
| ViewModel dan Contracts | C# tipis; adapter ke core, tidak menduplikasi business logic yang sudah dipindahkan. |
| Catalog repository, bootstrap dan patch | Rust sebagai satu boundary, database/schema/feed compatible. |
| Metadata, dynamic feed, cache dan listing projection | Rust bertahap bila profil menunjukkan manfaat; pertahankan epoch, ETag, dedup dan stale fallback. |
| Payload preparation, hashing, staging, backup/journal | Kandidat Rust yang kuat; verifikasi byte/hasil dan recovery terhadap fixture existing. |
| Add/Remove/Bypass dan plugin maintenance | Rust core/helper bertahap setelah parity; pertahankan lease, target AppID dan batas izin. |
| Embedded UnRAR | Pertahankan kompatibilitas awal; jangan ganti parser arsip bersamaan dengan port tanpa cakupan fixture setara. |
| Panel akun/panduan/video | WebView2 sesuai kebutuhan existing; lazy creation, disposal dan audit total process memory. |
| Python Steam Sharing dan database servernya | Tetap deployment server terpisah pada migrasi client. |
| Catalog Builder Python, R2, Supabase | Tetap kompatibel; migrasi server/admin perlu alasan dan rencana tersendiri. |

## Kandidat perbaikan yang ditemukan di source

1. `GamesViewModel.cs:166` memanggil repository dari flow UI;
   `SqliteCatalogRepository.cs:165` menggunakan async ADO.NET. Microsoft.Data.Sqlite
   menyatakan async methods berjalan sinkron. Ini kandidat blocking UI thread,
   bukan diagnosis freeze berdasarkan trace. Solusinya executor database terpisah,
   termasuk saat Rust memakai API SQLite blocking. Bisa diperbaiki di C# lebih dulu.
2. `MainWindow.xaml.cs:291` menetapkan minimum overlay 1.200 ms dan animasi warmup.
   Port bahasa tidak menghapus kebijakan penundaan tersebut.
3. Converter `HomePage.xaml.cs:218` dan `GamesPage.xaml.cs:290` membuat BitmapImage
   dari URI tanpa menetapkan batas decode di fungsi itu. Audit ukuran hasil decode,
   reuse/cache gambar dan jumlah kartu hidup lebih relevan daripada hanya ukuran
   file cover di disk. Ini belum membuktikan kebocoran memori.
4. `SteamSharingWebPanel` dan konten detail menggunakan WebView2. Ukur browser,
   renderer/GPU/helper bersama UI process; angka NexaPlay.exe saja tidak lengkap.

Dasar eksternal:
[Microsoft.Data.Sqlite async](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/async),
[WebView2 process model](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/process-model).

## Perbandingan pilihan UI

| Kombinasi | Penilaian untuk NexaPlay existing |
| --- | --- |
| WinUI 3 + C# tipis + Rust | Pilihan utama. Memakai UI Windows existing dan memisahkan core dengan baik; runtime .NET tetap ada. |
| Tauri 2 + frontend web + Rust | Menarik bila UI web/cross-platform menjadi kebutuhan utama. Mengganti semua UI native dengan WebView belum punya bukti keuntungan RAM untuk proyek ini. |
| Rust + Slint | Kandidat utama bila target berubah menjadi client tanpa .NET dan pengguna menerima rewrite UI. Butuh prototype untuk grid, DPI, accessibility, media dan panel sharing. |
| WinUI/C# yang dioptimalkan | Baseline wajib; kandidat Rust harus dibandingkan dengan perbaikan scheduling/cache yang wajar agar hasil tidak hanya mengukur kesalahan implementasi lama. |

Tauri memakai HTML di WebView, dan Windows WebView2 menggunakan browser/renderer/
helper processes. Installer kecil tidak sama dengan resident memory kecil.
Slint mengompilasi UI ke machine code, memiliki virtualized ListView dan pilihan
renderer GPU/software; fitur tersebut belum membuktikan footprint NexaPlay yang
sesungguhnya. Software renderer adalah opsi kompatibilitas yang harus diuji,
bukan otomatis pilihan paling cepat/hemat CPU. Jangan memakai angka runtime
embedded vendor sebagai prediksi RAM aplikasi desktop penuh.

Referensi resmi:
[Tauri architecture](https://v2.tauri.app/concept/architecture/),
[Slint FAQ](https://slint.dev/faqs),
[Slint ListView](https://docs.slint.dev/latest/docs/slint/reference/std-widgets/views/listview/),
[Slint renderers](https://docs.slint.dev/latest/docs/slint/guide/backends-and-renderers/backend_winit/).
Slint menyediakan pilihan royalty-free untuk aplikasi desktop proprietary dengan
ketentuan atribusi; periksa versi/ketentuan yang dipilih sebelum distribusi:
[lisensi resmi](https://slint.dev/agreements/slint-royalty-free-license.pdf).

## Performa dan kualitas UI yang dituju

Premium/elegan datang dari hierarchy, tipografi, konsistensi dan interaksi, bukan
dari bahasa core. Terapkan kartu/layout native sederhana, decode thumbnail sesuai
ukuran tampilan, page/virtualization, lazy media, background work terbatas,
cancellation saat navigasi dan state loading yang tidak menghalangi interaksi.
Efek blur besar, animasi terus-menerus dan preloading seluruh aset bukan syarat
tampilan premium. Sediakan reduced-motion/efek ringan bila dibutuhkan perangkat.

Tidak ada janji RAM absolut, penghematan persentase atau percepatan tertentu;
belum dibuat prototype Rust ataupun benchmark perbandingan pada sesi ini.

## Urutan migrasi yang disarankan

1. Rekam baseline Release tanpa debugger pada perangkat target, termasuk kelas
   dual-core/4 GB/iGPU. Pisahkan cold/warm start, license/network wait dan local UI.
2. Perbaiki blocking UI thread, decoded-image budget dan lifecycle WebView pada
   baseline; ukur kembali agar sumber manfaat jelas.
3. Buat satu irisan Rust: query/filter satu halaman Games dan/atau payload/hash
   fixture. Bandingkan hasil domain serta p50/p95 latency, CPU dan alokasi/memori.
4. Setelah manfaat terukur, pindahkan boundary katalog atau operasi file secara
   utuh. Port fixture dan uji cancel, timeout, file lock, rollback, crash recovery,
   epoch, versi patch dan pilihan akun. Jangan hanya membandingkan happy path.
5. Pindahkan helper/platform setelah kontrak IPC, izin biasa/UAC dan Steam handshake
   lulus parity. Distribusikan dengan versi ABI/core yang cocok dan fallback rilis.
6. Evaluasi penggantian UI hanya jika footprint .NET/WinUI terbukti masih menjadi
   penghalang target. Untuk client full Rust, uji Slint dengan scene NexaPlay nyata,
   bukan window kosong, sebelum keputusan rewrite.

Metrik penerimaan: waktu sampai halaman dapat dipakai, p95 search/filter, frame time
saat scroll, CPU idle, private bytes UI + core + WebView/helper, peak saat load dan
operasi, serta memori setelah navigasi berulang. Catat working set terpisah; jangan
menyamakan working set, private bytes, ukuran installer dan RAM decoded bitmap.

## Batas sesi dan langkah berikutnya

Rekomendasi ini didukung source existing dan dokumentasi resmi yang dibaca pada
5 Desember 2026. Baseline tes proyek dari sesi pembelajaran tetap ada pada
[checkpoint](../checkpoints/2026-12-05-pembelajaran-arsitektur-verifikasi.md), tetapi
tidak ada tes atau benchmark implementasi Rust karena belum ada port.
Langkah implementasi pertama, bila diminta pengguna, adalah baseline performa dan
prototype boundary kecil; usulan ini belum mengotorisasi penggantian stack.
