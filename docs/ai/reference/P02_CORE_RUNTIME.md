# P02 — kontrak domain, pekerjaan dan penyimpanan

## Batas pemanggil

- [nexaplay-core](../../../crates/nexaplay-core/src/lib.rs) menerima data bertipe
  tanpa Tauri, DOM, profil atau runtime. `Listings` menyediakan dua daftar berurutan.
  `resolve` mengembalikan entri asli. Pencarian langsung, pencarian target dan
  prioritas rute memiliki aturan berbeda. Jangan deduplikasi kartu berdasarkan AppID.
- [Model katalog](../../../crates/nexaplay-core/src/catalog.rs) memisahkan ID paket
  dan target, tier dan harga, protection serta override, kategori, Denuvo dan
  third-party. Nilai kategori tak dikenal atau angka di luar i32 gagal saat decode.
  Properti turunan dihitung ulang. Salinan listing mempertahankan Arc file dan akses.
  Proyeksi P02 hanya mencakup data yang dipakai aturan. Metadata lengkap dan
  pemetaan feed tetap mengikuti pemilik fitur.
- [Sharing](../../../crates/nexaplay-core/src/sharing.rs) membentuk referensi
  native sementara dengan urutan byte Guid .NET. Nama pengguna hanya input
  fungsi backend. `selected_details` membandingkan kartu terpilih milik backend
  dengan permintaan sebelum memanggil `AccountDetails`. AppID, access, account,
  revision dan method harus cocok. P07 masih perlu mengikatnya pada sesi, origin,
  izin dan sumber data sebenarnya. Jangan gunakan ID sebagai bukti otorisasi.
- [Setup Tauri](../../../desktop/src-tauri/src/main.rs) mendaftarkan snapshot kosong
  dan satu executor bersama. Webview normal tetap hanya memanggil `shell_status`.
  Tambahkan DTO dan izin per operasi sesuai [batas IPC](P01_COMMAND_BOUNDARY.md).
  Hindari mengirim objek domain mentah atau menerima nama fungsi/path arbitrer.

## Siklus pekerjaan

[Executor](../../../crates/nexaplay-runtime/src/lib.rs) meminjam handle Tokio
Tauri. Konfigurasi awal dua worker blocking, delapan tempat tambahan, maksimum
sepuluh job aktif/menunggu secara bersamaan. Batas ini keputusan implementasi
awal untuk diuji ulang pada beban P03. Saat penuh, `start` mengembalikan
`Busy` dan tidak mengganti job yang diterima sebelumnya.

1. Simpan satu `Page` untuk setiap tampilan atau slot query independen.
   Panggil `leave` saat navigasi atau invalidasi walaupun pekerjaan pengganti
   belum tersedia. `start` yang berhasil membatalkan job lama otomatis.
2. Operasi async memeriksa `Context::check` atau menunggu `cancelled`.
   Gunakan `blocking` untuk SQLite, hash, scan dan dekompresi. Permit tetap
   di worker sampai closure berhenti, termasuk saat penunggu dilepas.
   Periksa `Worker::check` antarhalaman, file atau blok. Satu panggilan OS
   yang sedang berjalan dapat selesai lebih dahulu. Untuk query panjang P03,
   siapkan interrupt atau pembagian kerja yang sesuai dengan driver.
3. `progress` mengirim jenis kerja dan penghitung tanpa data sensitif.
   Kanal menampung delapan pesan. Saat penuh, pembaruan berikutnya dilepas
   agar worker dapat berhenti. `finish` mendapat hasil akhir lewat handle
   terpisah. Lepas Job yang tidak diperlukan untuk membatalkan pekerjaan.
4. Serahkan setiap pesan ke `Page::accept` tepat saat menerapkan hasil
   pada halaman pemilik. Jangan menahan lock halaman selama await.
   Pesan dari job lama, halaman lain atau job yang dibatalkan menghasilkan
   `None`. Gunakan ID job saat membatalkan agar aksi terlambat tidak
   mengganggu job baru. Ulangi pemeriksaan generasi di sisi UI jika
   pengiriman IPC tertunda.

[Pengujian executor](../../../crates/nexaplay-runtime/src/tests.rs) memakai
runtime tes satu thread dan worker blocking dengan sinyal deterministik.
rusqlite bundled dan flate2 untuk pengujian ini berada di dev-dependencies.
Pemilihan driver produksi, query nyata dan ambang performa mengikuti P03.

## Profil dan diagnostik

[Store](../../../crates/nexaplay-profile/src/store.rs) hanya bekerja melalui
`MigrationProfile`. Setiap transaksi memvalidasi direktori profil. Layout
diagnostik P01 tetap dalam format asli. Penulisan memakai file sementara
pada direktori tujuan, sync lalu persist. Jaminan ini mencakup penggantian
file lokal, tanpa klaim ketahanan terhadap listrik padam dan perubahan
direktori oleh proses lain di tengah operasi.

`data/preferences.json` schema 1 adalah kontrak preferensi tampilan
nonrahasia yang diuji terpisah. Pengaitan UI mengikuti fase fitur.
Lock mencegah dua penulis kooperatif bersamaan. Data hilang memakai default.
Data rusak disalin ke `preferences.corrupt` sebelum penggantian. Simpan satu
salinan kerusakan terakhir. Versi berbeda dan ukuran di atas 16 KiB ditolak
tanpa penggantian. Gunakan kode kegagalan saja pada [log lifecycle](../../../desktop/src-tauri/src/lifecycle.rs).
Jangan catat input, path, kredensial, identitas akun, isi file atau pesan mentah parser.

## Menjalankan parity

Dari root worktree migrasi dengan Rust MSVC yang dikunci dan .NET 8 SDK
untuk acuan C#.

```powershell
cargo test --locked -p nexaplay-core
.\tools\migration.ps1 Parity
.\tools\migration.ps1 Check
.\tools\migration.ps1 BuildDebug
.\tools\migration.ps1 BuildRelease
```

`Parity` membangun ulang acuan C# dan menjalankan `--verify` terhadap seluruh
corpus serta manifest P00. Berikutnya rustfmt, tes dan Clippy berjalan pada
tiga crate tanpa Tauri. [Pembanding](../../../crates/nexaplay-core/tests/parity.rs)
memeriksa SHA-256, ID unik, semua ID ber-owner P02 dan empat kasus identity.
Perbandingan struktural JSON mencakup nama dan nilai field, null, urutan array
serta jenis dan pesan error. Urutan key objek tidak bermakna dalam pembanding
ini. CLI unit memakai diff exact. Jangan mengubah expected untuk mengatasi
kegagalan. Setelah Check dengan semua feature, bangun ulang artifact normal.

### Reproduksi unit static

Gunakan folder privat baru yang diabaikan Git. Salin bagian
[SteamSharingCategories.cs](../../../NexaPlay/Core/Helpers/SteamSharingCategories.cs)
mulai namespace sampai sebelum deklarasi `Matches`, lalu tutup kurung kurawal
kelas. Konstanta dan metode tetap persis. Definisikan Leaf.csproj net8.0 dengan
ImplicitUsings dan Nullable enable, kecualikan `rust/**/*.cs` dari Compile.
Dari root, isi `$leaf` dengan path absolut direktori tersebut.

```powershell
$assets = 'docs/ai/checkpoints/assets/2026-12-27-p02'
rust-anything analyze $leaf --lang csharp --json
rust-anything bridge $leaf SteamSharingCategories.cs --end-state scaffold --name category-rs
$crate = Join-Path $leaf 'rust/category-rs'
Add-Content -LiteralPath "$crate/Cargo.toml" -Value "`n[workspace]"
rust-anything record $crate --inputs "$assets/inputs.jsonl"
```

Salin [category.rs](../../../crates/nexaplay-core/src/category.rs) ke src
dalam scaffold dan isi src/port.rs dengan adapter sementara berikut.

```rust
#[path = "category.rs"]
mod category;

pub fn is_steam_category(category_id: Option<String>) -> Result<bool, String> {
    Ok(category::is_steam_category(category_id.as_deref()))
}
```

```powershell
cargo fmt --manifest-path "$crate/Cargo.toml"
rust-anything build $crate
rust-anything diff $crate
rust-anything bench $crate
rust-anything gate $crate
```

Pertahankan [rekaman asli](../checkpoints/assets/2026-12-27-p02/cases.jsonl)
untuk regresi. Generator dapat menghasilkan masukan lain pada pengulangan.
Jangan menyalin scaffold, binding atau DLL ke client. CLI 5.2.0 tidak
menjalankan held-out fuzz untuk dispatcher C#. Bandingkan waktu antarproses
atau FFI secara terpisah dari kinerja fungsi Rust langsung.

### Metode di luar cakupan CLI

Ikuti [ledger P00](P00_UNIT_DEPENDENCY_LEDGER.md) per kapabilitas.

| Jalur | Cara membandingkan |
| --- | --- |
| V2 instance dan async | Jalankan adapter acuan dan Rust pada fixture yang direset, jam dan respons terkontrol. Cocokkan DTO, error, urutan, efek file/database sebelum dan sesudah, cancel, konkurensi serta restart. P02 memproyeksikan properti instance dari Program.cs. P03 menambah copy SQLite dan urutan hasil halaman. |
| V3 Windows dan IPC | Gunakan helper sintetis, direktori sementara serta jejak request/progres/hasil. Uji timeout, perubahan parsial dan cleanup. Catat pengujian Windows asli terpisah dari simulasi. |
| V4 UI | Gunakan agent-desktop, ukuran dan skala tetap, pohon aksesibilitas serta tangkapan layar acuan untuk navigasi, fokus, empty/error, cancel dan hasil terlambat. Bedakan bukti shell dan alur fitur. |
| V5 distribusi | Periksa manifest, hash, signature, resource serta process tree pada artifact Release yang sama. Jalankan install, upgrade, rollback dan uninstall sesuai fase. |

Export yang hilang, Windows minimum yang belum diuji serta layanan yang belum
dihubungkan tetap terbuka pada pemilik fitur. P10-08 menyimpan uji offline
pada Windows 10 1809 x64.
