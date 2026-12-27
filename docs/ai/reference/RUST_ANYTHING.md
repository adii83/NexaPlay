# rust-anything untuk migrasi NexaPlay

## Instalasi dan sumber

Skill [erkamyaman/rust-anything](https://github.com/erkamyaman/rust-anything)
dipasang pada 9 Desember 2026 dengan release **v5.2.0**, commit
`380836253247a1da9d425f5e5593f4c884e9b9c2`. Versi skill disamakan dengan CLI
agar panduan dan perintah sesuai. Kedua salinan menggunakan file upstream yang
sama, tanpa mengubah SKILL.md; lisensi MIT disertakan.

| Lingkup | Lokasi |
| --- | --- |
| Global Codex | `C:\Users\ADMIN\.codex\skills\rust-anything\SKILL.md` |
| Proyek migrasi | [skill proyek](../../../.codex/skills/rust-anything/SKILL.md) |
| CLI Windows x64 | `C:\Users\ADMIN\.local\bin\rust-anything.exe` |

CLI diunduh dari asset resmi
`rust-anything-v5.2.0-x86_64-pc-windows-msvc.zip`; SHA-256 archive sesuai digest
GitHub: `77af8525e705872212eb41e90d4b55f5c3f79eacf26ba16da4054c691d97bff6`.
Direktori `.local\bin` sudah ada di User PATH, sehingga tidak diubah. Binary ini
dapat dipakai lewat CLI; registrasi MCP/config agen lain tidak diperlukan untuk
jalur tersebut dan tidak ditambahkan pada sesi pemasangan ini.

Paket berisi SKILL.md, whole-app.md, new-app.md dan 11 panduan bahasa, termasuk
[C#](../../../.codex/skills/rust-anything/languages/csharp.md) dan
[PowerShell](../../../.codex/skills/rust-anything/languages/powershell.md).
Jumlah lokal 15 file termasuk LICENSE-MIT. Gunakan skill pada giliran berikutnya;
discovery otomatis tetap bergantung daftar skill yang dimuat Codex pada sesi itu.

## Cara memilih workflow

Untuk analisis atau port unit C# ke Rust, baca skill proyek dan panduan C#,
kemudian gunakan CLI sebagai alat bantu discovery, characterization, diff,
benchmark dan gate. Awali tetap dengan Graphify sesuai AGENTS. Pilih satu task
pada [roadmap HTML](rust-migration-roadmap.html) yang prasyaratnya lulus; gunakan
profil/copy/fixture terpisah sesuai [aturan worktree](WORKTREE_AND_CREDENTIALS.md).

Pada sesi migrasi berikutnya, analisis yang terarah dapat memakai:

```powershell
rust-anything --version
rust-anything doctor
rust-anything analyze <folder-sumber-uji> --lang csharp --json
```

`analyze` membaca source; gunakan salinan tersanitasi yang tidak memuat tiga
implementasi kredensial privat untuk analisis penuh. `record` menjalankan kode
asli, sehingga adapter Steam/file/akun/provider harus berupa fixture atau profil
uji. Source harian dan AppData aktif bukan target otomatis perintah ini.

## Kesesuaian dengan target Rust/Tauri

Audit source nyata pada 9 Desember tersedia di
[laporan roadmap](../analysis/2026-12-09-audit-roadmap-rust-anything.md).
Tool mendeteksi 19 kelompok, tetapi menamai desktop WinUI sebagai library dan
tidak mengenali UI/tes pada scope laporan; satu kelompok mempunyai parse error.
Karena itu start_here/ready/tangled tetap petunjuk discovery yang diverifikasi,
bukan izin mengubah scope atau mengerjakan folder besar sekaligus. Roadmap v1.1.0
menambahkan ledger P00, probe awal P01 dan parity satu leaf domain P02.

- Target client bebas C# dan rebuild UI Tauri tetap mengikuti keputusan existing.
  Bridge .NET/PInvoke alat ini dapat membantu karakterisasi unit sementara;
  keberadaannya bukan keputusan mempertahankan runtime C# pada client akhir.
- Analyzer dapat menandai UI/interop/stateful/async sebagai `keep` atau `blocked`.
  Catat sebagai keterbatasan tool dan rencanakan adapter/rebuild sesuai roadmap;
  status itu tidak otomatis mengeluarkan fitur dari scope migrasi.
- Panduan C# menyebut bridge berfokus pada method static dengan tipe yang didukung;
  `Task`, callback/delegate, generic, `ref/out` dan tipe lain dapat tetap di C# pada
  hasil bridge. C# tidak mempunyai `shadow`/`--batch`; profiler bawaan juga tidak
  mendukung C#. Ukuran performa WinUI/Tauri dan process tree memakai baseline P00.
- `gate`/`diff` menambah bukti unit. Penerimaan UI, Windows/helper/UAC, cancel,
  recovery, format data, identitas akun dan installer tetap memakai gate roadmap.
- Whole-app flow upstream ditujukan terutama untuk CLI, server dan library.
  Terapkan bagian yang relevan setelah mencocokkannya dengan rancangan desktop
  Tauri; folder/map tool menjadi bukti tambahan yang ditautkan dari handoff/HTML,
  sedangkan progres resmi tetap pada roadmap yang sudah disepakati.
- Keputusan atau izin yang sudah diberikan pengguna tetap berlaku. Pertanyaan
  tentang first unit/end state mengikuti ruang lingkup izin tersebut; pemasangan
  skill ini saja tidak memulai bridge, record, enable, app lift atau cutover.

## Hasil penggunaan P02

Pada 27 Desember 2026, `SteamSharingCategories.IsSteamCategory` lulus
diff exact 233/233 dan gate CLI 5.2.0. Lihat [prosedur P02](P02_CORE_RUNTIME.md)
untuk corpus, batas fuzz C# dan cara pengujian ulang. Aplikasi memakai fungsi
Rust langsung. Bridge pengujian privat tidak disertakan dalam distribusi.

## Kesiapan mesin pada pemasangan

Pembaruan setelah P00: [batch fondasi P01](../checkpoints/2026-12-09-p01-shell-foundation.md)
memasang/mengaktifkan toolchain Rust/cargo 1.100.1 MSVC dengan rustfmt/clippy dan
berhasil build Debug/Release Tauri x64. `tools/migration.ps1` menambahkan Cargo bin
pada PATH proses; `rust-toolchain.toml` mengunci versi. Bagian berikut mencatat
kondisi saat pemasangan skill pada 9 Desember 2026.

`rust-anything --version` berhasil dan `doctor` mengenali skill Codex sebagai
versi yang cocok. Node, Python, .NET dan PowerShell tersedia; tes `analyze` terhadap
satu unit C# sintetis berhasil. MCP server internal menjawab 31 tools ketika
diperiksa `doctor`, tetapi belum didaftarkan ke konfigurasi Codex.

**Cargo/Rustup belum tersedia.** Compile/build/diff/gate yang membutuhkan Rust
menunggu penyiapan toolchain MSVC dan verifikasi linker pada tahap fondasi.
Tidak memasang compiler, workload Visual Studio, runtime bahasa opsional atau
konfigurasi agen lain dalam sesi ini. `doctor` tetap exit 1 karena prasyarat
tersebut serta registrasi agen opsional belum lengkap; ini bukan hasil port gagal.

## Memperbarui instalasi

Periksa release resmi dan pilih pasangan CLI/skill yang sama. Unduh lewat
skill-installer ke staging, verifikasi hash/source dan lisensi, lalu perbarui
global/proyek bersama. Pertahankan perubahan lokal bila ada; jangan memakai
generator penyusunan roadmap lama untuk menulis ulang HTML. Catat versi, ref,
bukti dan batas kesiapan pada checkpoint serta history HTML. Sebelum menjalankan
`setup`, baca cakupannya: upstream dapat mengubah konfigurasi beberapa agen;
jalur CLI yang sudah tersedia tidak memerlukan langkah itu.
