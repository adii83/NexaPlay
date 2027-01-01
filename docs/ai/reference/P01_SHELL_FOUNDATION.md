# P01 — Fondasi shell migrasi

Keputusan batch 9 Desember 2026, setelah pengguna meminta melanjutkan checkpoint
P00. Lingkup awal: **P01-01–P01-03**. P01 lainnya dan seluruh P02 tetap menunggu
gate masing-masing. Keputusan ini melanjutkan target Tauri/Rust yang sudah ada.

Batch fondasi kini selesai: [checkpoint build/smoke](../checkpoints/2026-12-09-p01-shell-foundation.md).
Debug/Release x64, format/lint dan 3 tes isolasi lulus; smoke akhir menggunakan
agent-desktop. [P01-04](P01_NAVIGATION_SHELL.md) dan [P01-05](P01_COMMAND_BOUNDARY.md)
serta [P01-06](P01_SHELL_LIFECYCLE.md) selesai. [P01-07](../checkpoints/2026-12-27-p01-package.md)
telah menguji NSIS pada Windows 11. [P01 selesai](../checkpoints/2026-12-27-p01-completion.md)
pada v1.2.0. Uji sistem minimum bersih menjadi P10-08.

## Stack dan workspace

- Tauri 2, Svelte 5, TypeScript dan Vite; SPA asset lokal, tanpa SvelteKit/SSR,
  server Node shipping atau runtime C# pada shell baru. Pilihan Svelte adalah
  keputusan implementasi batch ini, bukan klaim persetujuan frontend pada P00.
- `desktop/`: package frontend dan adapter Tauri `src-tauri/`.
  `crates/nexaplay-profile/`: path/profil Rust tanpa dependency Tauri/DOM.
  Cargo workspace di root; kedua lockfile dicatat. Source WinUI tetap acuan.
- Kandidat yang diperiksa sebelum pemasangan: Rust stable 1.100.1 MSVC x64,
  Node 24.15.0/npm 11.12.1, Tauri CLI/API 2.13.0, Svelte 5.60.2,
  Vite 8.4.2, plugin Svelte 7.3.3, TypeScript 6.0.3, svelte-check 4.7.9.
  TypeScript 7.0.2 terbaru ditolak peer dependency svelte-check; dipilih versi
  6 yang didukung, tanpa `--force` atau `--legacy-peer-deps`.
  Versi crate dan hasil compile aktual dicatat pada checkpoint batch.
- MSVC 14.51.36231, Windows SDK 10.0.26100.0 dan WebView2 158.0.4370.61
  ditemukan. Rustup dipasang dari distribusi resmi dengan SHA256 terverifikasi;
  PATH pengguna tidak diubah. `rust-toolchain.toml` mengunci versi proyek.

## Platform dan distribusi

Kandidat minimum dipertahankan **Windows 10 1809 (17763)**, x64 untuk probe
pertama. Ini mengikuti minimum source C#; bukan bukti kompatibilitas Windows
1809. Build/runtime pada host saat ini tidak membuktikan minimum OS atau x86/
ARM64. P01-07 menguji NSIS dengan identitas migrasi tersendiri, helper dummy,
resource dan simulasi WebView2. Verifikasi minimum nyata P10-08 dan keputusan
P12-03 masih diperlukan sebelum mengklaim dukungan.

Strategi update: pertahankan kontrak manifest NexaPlay existing melalui adapter
Rust pada P12; plugin updater Tauri tidak dipasang. Jangan arahkan updater C# ke
installer migrasi. P01-07 membuktikan jalur side-by-side; perpindahan pengguna
existing adalah installer migrasi terpisah yang dipilih pengguna, tanpa menghapus
aplikasi/data lama. Copy state, signing, upgrade/rollback final dan cutover tetap
gate P12/P13. Manifest publik serta layanan backend tidak diubah.

## Profil runtime

Identifier tetap `org.nexaplay.migration`, nama/binary `NexaPlay Migration` /
`nexaplay-migration`. Root di LocalAppData milik identifier tersebut. Config,
data, cache, license, logs, temp, fixture Steam/plugin dan WebView dipisahkan
di bawah root. Tidak ada opsi memilih profil produksi, penemuan Steam nyata,
service lisensi/provider, download seed atau operasi Defender pada shell ini.
Steam/plugin hanya direktori fixture; belum ada service operasi.

Window dibuat setelah pemeriksaan path dan pembuatan profil berhasil, dengan
WebView data directory eksplisit. Path existing yang berupa symlink/junction
ditolak sebelum menulis. Layout diagnostik dan log startup disimpan backend;
frontend hanya menerima DTO status, tanpa path/kredensial. Startup tidak menunggu
jaringan. Tidak ada plugin filesystem/shell/HTTP/updater atau command operasi.
Pembatasan command/remote content lengkap tetap P01-05/P01-08.

## Hasil probe

- P01-04 selesai: [token/desain acuan, enam tujuan navigasi, Back/fokus](P01_NAVIGATION_SHELL.md).
- P01-05 selesai: AppManifest/ACL, validasi caller/payload dan config backend;
  P01-08 selesai dengan webview terpisah dan akun sintetis. Integrasi penuh di P07.
- P01-06 selesai dengan batas DPI fisik 125% dan temuan close-app.
- P01-07 selesai pada host. P10-08 memuat pengujian offline di Windows minimum.
- P01-09 selesai dengan delapan tes dependensi. Batas setiap kandidat tercatat
  dalam checkpoint penutupan dan ledger P00.

## Sumber primer

- [Prasyarat Tauri](https://v2.tauri.app/start/prerequisites/): MSVC/WebView2/Rust.
- [Konfigurasi Tauri](https://v2.tauri.app/reference/config/): identifier,
  WebView data directory dan asset lokal.
- [Vite](https://vite.dev/guide/): prasyarat Node dan SPA.
- [Rustup Windows](https://rust-lang.org/tools/install/): distribusi toolchain.
- [Installer Windows Tauri](https://v2.tauri.app/distribute/windows-installer/).

Perintah setup/build/test dan bukti runtime aktual ditautkan dari README shell
dan checkpoint; dokumen keputusan ini sendiri bukan bukti gate.
