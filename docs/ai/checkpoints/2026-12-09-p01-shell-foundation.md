# P01 — Build native dan smoke fondasi shell

Tanggal: **9 Desember 2026**, Asia/Bangkok. Worktree `NexaPlay-Rust`, branch
`codex/nexaplay-rust-migration`. Batch **P01-01–P01-03 selesai**, roadmap
**v1.1.2**: P00 8/8, P01 3/9, port/fondasi P01–P13 3/88 task. Gate seluruh
P01 belum lulus; P02 belum dimulai. Ini shell uji, belum parity fitur NexaPlay.

Pengguna meminta melanjutkan checkpoint P00, kemudian menyelesaikan build/smoke
yang terinterupsi. Arahan berhenti pada checkpoint P00 telah digantikan oleh
permintaan tersebut. Preferensi desktop aktif: **gunakan skill agent-desktop;
jangan gunakan Computer Use**. Pemeriksaan akhir di bawah memakai agent-desktop.

## Hasil task

| Task | Perubahan dan bukti |
| --- | --- |
| P01-01 | [Keputusan stack/workspace/platform/update](../reference/P01_SHELL_FOUNDATION.md): Tauri 2 + Svelte 5/TypeScript/Vite, Rust core terpisah, kandidat Windows 1809 x64 dan strategi adapter manifest existing. Minimum OS, installer dan dependency berisiko tetap probe P01. |
| P01-02 | Shell window tunggal dengan asset lokal berhasil dibuild Debug/Release x64 dan dibuka tanpa server Vite/Node shipping. [README](../../../desktop/README.md), [helper build](../../../tools/migration.ps1), Rust/npm lockfile dan [fingerprint EXE](assets/2026-12-09-p01-foundation/artifacts.json). |
| P01-03 | Identifier `org.nexaplay.migration`, 9 store terpisah, WebView directory eksplisit, Steam/plugin sebatas fixture roots. Tiga tes isolasi lulus; manifest runtime, argumen WebView dan hash data harian diperiksa. Operasi Steam/plugin nyata belum diimplementasikan. |

Source baru berada pada `desktop/`, `crates/nexaplay-profile/`, Cargo workspace
root dan `tools/migration.ps1`. Icon disalin identik dari asset existing; source
WinUI tidak diedit. Tidak ada bridge/port unit domain C# dalam batch ini sehingga
tidak ada klaim `rust-anything diff/gate` domain. Corpus P00 tidak diubah.

## Lingkungan dan dependency

- Windows 11 Home Single Language x64, build 10.0.26300; DPI screenshot 125%.
- Rust/cargo 1.100.1, host `x86_64-pc-windows-msvc`, LLVM 23.1.5;
  `rust-toolchain.toml` mengunci versi, rustfmt dan clippy.
- MSVC 14.51.36231; Windows SDK 10.0.26100.0;
  WebView2 Evergreen 158.0.4370.61.
- Node 24.15.0, npm 11.12.1; Tauri CLI/API/crate 2.13.0,
  tauri-build 2.8.0; Svelte 5.60.2, Vite 8.4.2, plugin Svelte 7.3.3,
  TypeScript 6.0.3, svelte-check 4.7.9, @types/node 24.19.4.
- Rustup resmi diverifikasi SHA256
  `38027d51d69a5d05493627a0634dbea52d6cd793c8f072d2373d3f4163eec7db`.
  Shims Cargo/Rustup sebelumnya tidak tersedia melalui PATH sesi. Installer
  menemukan konfigurasi stable lama 1.94.0 dan memperbaruinya ke 1.100.1;
  toolchain bernama versi proyek juga tersedia. PATH pengguna tidak diubah;
  helper menambahkan Cargo bin hanya pada proses yang menjalankannya.
- TypeScript 7 ditolak peer dependency svelte-check; versi 6 yang didukung
  dipilih tanpa force/legacy-peer-deps. Definisi Node dan ESNext.Disposable
  ditambahkan untuk type API/tooling; type checking tidak dilemahkan.

## Build dan pemeriksaan otomatis

| Perintah | Hasil |
| --- | --- |
| `tools/migration.ps1 BuildDebug` | Berhasil, EXE x64 dengan asset lokal. Build pertama memerlukan icon Windows; asset existing disalin, lalu build berhasil. |
| `tools/migration.ps1 BuildRelease` | Berhasil, optimized build 2m21s pada build pertama lengkap. Ini waktu compile, bukan startup. |
| `tools/migration.ps1 Check` | Exit 0: svelte-check 0 error/0 warning, Vite build, cargo fmt, cargo test --workspace --locked dan clippy --workspace --all-targets --locked -D warnings. |
| `tools/migration.ps1 Setup` dari cwd `C:\Users\ADMIN` | Berhasil: toolchain proyek ditemukan, npm ci --ignore-scripts dari lockfile, 51 package audited / 0 vulnerability menurut npm saat dijalankan. |

Tiga tes Rust benar-benar menjalankan pemeriksaan store terpisah, reopen dan
sentinel data harian sintetis; menolak root relatif/file pada posisi direktori;
serta menolak junction WebView menuju data harian sebelum membuat store lain.
Test target shell sendiri memiliki 0 unit test; jangan menghitungnya sebagai
pengujian fitur. Startup GUI diperiksa secara terpisah di bawah.

Asset build: JS 36,36 kB (gzip 14,56 kB), CSS 1,48 kB (gzip 0,69 kB).
EXE Debug 13.079.040 byte, Release 9.155.072 byte. Kedua PE bertipe AMD64 dan
CLR directory kosong. Process tree Release yang diamati hanya shell serta
WebView2; tidak ada proses .NET/Node. Ini bukti shell saat ini, bukan bukti
seluruh client sudah bebas C# atau seluruh dependency sudah lolos packaging.

Log mentah build/setup/check tersimpan lokal pada `.private/p01-20261209/`.
Hash EXE dan keterangan PE berada di JSON artifact yang versioned.

## Smoke native dengan agent-desktop

1. Debug membuka satu window `NexaPlay Migration`; dokumen berasal dari
   `http://tauri.localhost/`, menampilkan **Aplikasi siap.** setelah command Rust.
   [Snapshot](assets/2026-12-09-p01-foundation/debug-agent-desktop.json) dan
   [screenshot](assets/2026-12-09-p01-foundation/debug-agent-desktop.png).
2. Tautan brand diaktifkan secara semantic; dokumen tetap Home. Resize window
   ke 500×680 physical px pada DPI 125% berhasil. Isi tidak terpotong pada
   [capture kecil](assets/2026-12-09-p01-foundation/debug-small.png).
3. Release membuka window yang sama dengan status backend siap:
   [snapshot](assets/2026-12-09-p01-foundation/release-agent-desktop.json),
   [screenshot](assets/2026-12-09-p01-foundation/release-agent-desktop.png).
4. Release dibuka ulang dari cwd berbeda (`C:\Users\ADMIN`), status siap
   kembali terbaca. Klik tombol native **Close** diikuti pemeriksaan proses
   membuktikan exit, lalu siklus normal reopen/Close diulang dan lulus.
   [Reopen akhir](assets/2026-12-09-p01-foundation/release-final-reopen.json),
   [aksi Close](assets/2026-12-09-p01-foundation/release-close.json).
   Tidak ada window/proses shell uji yang sengaja ditinggalkan.
5. Sembilan path runtime tepat di bawah LocalAppData identifier migrasi.
   Process tree membuktikan WebView2 memakai
   `org.nexaplay.migration/webview/EBWebView`; profil WebView benar-benar terbentuk.
6. Hash seluruh **567 file NexaPlay +56 file NexaPlayPlugin** sama sebelum dan
   setelah pengujian. Snapshot nama/hash privat tidak dipublikasikan;
   [ringkasan tersanitasi](assets/2026-12-09-p01-foundation/smoke-summary.json)
   mencatat jumlah dan hasil. Ini melengkapi tes fixture, bukan audit seluruh
   registry/Steam atau semua efek layanan lain pada komputer.

Catatan tool yang tidak disembunyikan: state default agent-desktop ditolak DACL;
dipakai state root baru melalui `AGENT_DESKTOP_HOME`, tanpa mengubah ACL lama.
Satu `wait --text` timeout; snapshot dengan depth 18 dan screenshot kemudian
membuktikan status siap. Satu `close-app` semantic menyisakan proses tanpa window;
setelah executable PID uji dipastikan benar, hanya PID tersebut dihentikan.
Uji berikut melalui tombol native Close membuktikan dua exit normal. Penyebab
perbedaan jalur close-app belum disimpulkan; jangan menyatakan seluruh lifecycle
atau semua metode penutupan telah lulus. P01-06 tetap terbuka.

## Batas dan langkah berikut

**Berikutnya P01-04**: token desain/navigasi Home, Games, Library, Bypass Games,
Sharing, Settings, Back dan fokus keyboard. Shell sekarang hanya halaman Home
persiapan. P01-05/06/07/08/09 tetap `todo`: command/remote boundary, lifecycle
lengkap dan startup failure, minimum OS/installer/offline WebView2, Sharing
bridge serta probe dependency berisiko. Belum ada full DPI matrix, benchmark
startup/RAM setara baseline, perangkat rendah, installer, signing/update,
layanan nyata, port domain/parity atau cutover. P02 tetap menunggu gate P01.

Source WinUI serta tiga file kredensial privat tidak berubah dan tetap
ignored/untracked. Tidak menjalankan launcher harian atau operasi Steam,
Defender, akun/provider nyata; tidak ada commit/push/deploy.

## Verifikasi penutupan

- `python tools/check_migration_roadmap.py` lulus: v1.1.2, 14 tahap,
  96 task (11 done), 31 fitur, 30 interface, 121 referensi valid.
- `git diff --check` pada perubahan selain graph lulus; diff source WinUI kosong.
- Tautan lokal dokumen aktif diperiksa dan artifact diberi fingerprint pada
  [verification.json](assets/2026-12-09-p01-foundation/verification.json).
- `graphify update .` exit 0, AST-only tanpa LLM: **5313 node, 12442 edge,
  291 community**. HTML otomatis memakai tampilan community karena >5000 node.
  Sembilan input kode/config tidak menghasilkan symbol; 50 label community
  disesuaikan ke hub. Ini pembaruan graph kode, bukan semantic refresh seluruh
  dokumen/gambar; tidak menjalankan label refresh berbayar.

Handoff dan indeks aktif sudah diperbarui; tidak ada status yang ditandai selesai
untuk P01-04–P01-09 atau P02. Pemeriksaan terakhir tidak menemukan proses shell
atau WebView2 milik identifier migrasi yang tertinggal.
