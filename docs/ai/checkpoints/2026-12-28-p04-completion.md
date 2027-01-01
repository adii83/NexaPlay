# P04 selesai — Katalog, feed dan cache

28 Desember 2026, Windows x64, worktree `NexaPlay-Rust`, branch
`codex/nexaplay-rust-migration`. [Roadmap v1.2.8](../reference/rust-migration-roadmap.html#P04)
mencatat 6/6 tugas P04 selesai. Total 37/97, termasuk port dan fondasi 29/89.

## Hasil per tugas

| ID | Perilaku dan bukti |
| --- | --- |
| P04-01 | [Bootstrap](2026-12-28-p04-01-catalog-bootstrap.md) memeriksa integritas SQLite, kolom, jumlah baris dan versi positif. Tes menolak seed kosong, rusak, versi nol atau negatif dan kolom yang hilang. Salinan rusak diarsipkan. Publikasi atomik dan migrasi tambahan hanya menyentuh salinan runtime. |
| P04-02 | [Patch](2026-12-28-p04-02-catalog-patches.md) memeriksa asal, path relatif, ukuran, SHA-256, versi minimum dan urutan. Pada fixture HTTP, patch 7 ke 8 tersimpan, patch 9 rusak ditolak. Setelah proses dibuka lagi, hanya patch 9 yang diunduh ulang. Tes kegagalan transaksi memastikan versi dan baris tetap konsisten. |
| P04-03 | Popular, NewFix, FixGames, SteamGames dan website-index berbagi klien HTTP. Setiap body valid disimpan bersama ETag dalam transaksi SQLite. Uji mencakup pengulangan sekali sesudah 304 tanpa body, 304 dengan ETag setelah restart, data rusak, daftar website kosong, pembatalan dan pemakaian data valid terakhir. |
| P04-04 | NewFix dan FixGames memberi proteksi tambahan. Override eksplisit termasuk `false` dan harga nol menang. Pengujian meliputi ID terdampak, perubahan generation, pencarian nama efektif beraksen, pencabutan override setelah patch, pemisahan tier dari flag dan rollback sumber bersama indeks. Pemetaan detail mengubah nama field media ke bentuk R2 saat dibaca, termasuk thumbnail, film, kategori dan latar. |
| P04-05 | Permintaan detail dimulai saat diperlukan. Tes memeriksa satu unduhan untuk pemanggil bersamaan, TTL 7 hari, fallback saat 503, 404, file lokal rusak, batas enam unduhan, ukuran PNG dan pemangkasan file tertua. Detail dipangkas dari lebih dari 100 ke 90 MiB, cover dari lebih dari 250 ke 200 MiB. Pemeriksaan saat membuka cache dan setiap 20 penulisan. |
| P04-06 | Clear Cache menaikkan epoch dan membatalkan permintaan lama. Uji menjalankan reset saat detail dan cover sedang diunduh, memeriksa tidak ada file yang muncul kembali, memastikan katalog dan feed tetap terbaca, dan menolak penulis kedua pada profil yang sama. |

Lihat [tes kontrak HTTP dan SQLite](../../../crates/nexaplay-runtime/src/catalog/p04.rs),
[tes cache](../../../crates/nexaplay-runtime/src/cache.rs) dan
[tes overlay detail](../../../crates/nexaplay-runtime/src/catalog_overlay.rs).
Tabel internal `migration_sources` dan `migration_state` ada pada salinan runtime.
Seed dan format publik Builder/R2 tetap utuh. Pencarian memanfaatkan
`normalized_name` efektif dari SQLite sesuai keputusan P03.

## Uji native Games

[Data pengukuran](assets/2026-12-28-p04/native.json) dan tangkapan layar
[Games](assets/2026-12-28-p04/games.png),
[ukuran kecil](assets/2026-12-28-p04/games-small.png) serta
[setelah pembaruan](assets/2026-12-28-p04/refreshed.png).

- Probe Release dengan WebView2 dan profil sementara menampilkan 40 kartu dari
  18.936 game. Navigasi keyboard, paging, kembali, retry, filter gabungan dan
  penolakan hasil lama lulus pada rangkaian yang mencakup 800×560, 720×540
  dan 360×480. Waktu pencarian termasuk debounce 318,56 ms, filter 147,34 ms.
  Dari 520 frame, median 6,90 ms, p95 7,10 ms dan maksimum 69,40 ms.
- Pada peluncuran terpisah, server menahan respons sampai pencarian AppID 10
  menampilkan Counter-Strike. Sesudah tujuh GET lokal untuk manifest, lima
  feed dan override, kartu berubah menjadi Nexa Fixture Alpha dengan pencarian
  tetap 10. SQLite memiliki enam sumber dan generation 1. Manifest native
  memakai versi 13 tanpa patch. Uji patch berisi perubahan berjalan di Rust.
- Poster native memakai logo fixture lokal. Unduhan dan pemrosesan cover
  diuji dengan server loopback Rust. Pengukuran ini tidak mengulang seri
  anggaran RAM P03.

## Reproduksi

Jalankan dari root migrasi dengan toolchain Rust, dependensi desktop,
WebView2 dan Python Playwright. Skrip smoke menyiapkan salinan seed fixture
dan membuat profil sementara. Bangun kembali Release normal setelah menyalin probe.

```powershell
.\tools\migration.ps1 Parity
.\tools\migration.ps1 Check
cargo fmt --all -- --check
cargo test --workspace --all-features --locked
cargo clippy --workspace --all-targets --all-features --locked -- -D warnings
cargo clippy --locked -p nexaplay-migration --all-targets -- -D warnings
python -m unittest discover -s tools/p03 -v
.\tools\migration.ps1 BuildDebug
Push-Location desktop
try {
    npm.cmd run tauri -- build --no-bundle --features lifecycle-probe -- --locked
    if ($LASTEXITCODE) { throw 'Build probe gagal' }
    Copy-Item ../target/release/nexaplay-migration.exe ../target/release/p04-probe.exe
} finally { Pop-Location }
.\tools\migration.ps1 BuildRelease
python tools/p04/smoke.py
python tools/check_migration_roadmap.py
graphify update .
git diff --check
```

- Rust lulus 48 tes (5 core, 12 desktop, 6 profile, 25 runtime). Format,
  Clippy, lima tes isolasi Python dan build Debug/Release lulus. Svelte
  melaporkan nol error dan peringatan.
- Parity memverifikasi integritas 326 kasus referensi C# dengan hash
  `c19792e43b3a16fc2435150979bdfd72eda3d3846b6f3274517bbdb44e470160`.
  Cakupan port yang diuji mengikuti daftar tugas di atas.
- SHA-256 probe Release `645066e1186bbb784e149fd57e02fef8e58e99aaa0e65f11817daee00c5feab8`.
  Release normal `1d96fea37cd5eafe4e7d4162653a75294b8a26d67c6f4e539bea568afd5d4bfd`.
- Validator roadmap memeriksa 97 tugas dan 146 referensi. Edge headless
  1440×900 dan 390×844 lulus pencarian, centang, reload, ekspor JSON dan
  fallback saat localStorage tidak tersedia.

## Keputusan dan batas verifikasi

- Games membaca data lokal dahulu. Backend membaca sumber opsional dari
  `config/catalog-sources.json` dalam profil migrasi. Tanpa berkas tersebut,
  pembaruan manifest dan feed tidak berjalan. Lihat [contoh fixture](../../../tools/p04/smoke.py)
  untuk `manifest` dan `feeds` dengan `popular`, `new_fix`, `fix_games`,
  `steam_games`, `website_index` serta `overrides` opsional.
- Downloader memakai HTTPS atau HTTP loopback tanpa pengalihan. Batas per
  respons yang dipilih adalah 4 MiB untuk manifest, 256 MiB untuk patch,
  32 MiB untuk setiap feed, 8 MiB untuk detail dan 16 MiB untuk cover.
  Games meminta cover melalui AppID dan lebar 200, 300 atau 400 piksel.
- Uji ini memakai data terisolasi. Layanan produksi, Steam, kredensial privat
  dan profil harian tidak digunakan. Windows 10 1809 x64 bersih dan WebView2
  offline tetap dijadwalkan di P10-08 serta P12-03.
- Clear Cache dan detail diuji di runtime. Layar detail masuk P05 dan tombol
  pengaturan mengikuti tahap UI terkait. Berikutnya P05-01, Home dan urutan feed.
