# P03-07 — Kandidat batas working set WebView2

28 Desember 2026, worktree `NexaPlay-Rust`, branch
`codex/nexaplay-rust-migration`. Pengguna meminta pencatatan checkpoint
dan pembaruan Graphify, lalu menjeda pekerjaan sampai ada instruksi baru.
P03 tetap **6/7** dengan P03-07 **blocked**. P04 menunggu.

## Perubahan yang sudah ada di worktree

- `desktop/src-tauri/src/webview_budget.rs` menerapkan batas working set
  40 MiB per proses turunan WebView2 yang teridentifikasi. Kode memeriksa
  nama executable, relasi induk dan waktu pembuatan, lalu memakai handle
  yang sama untuk menerapkan dan membaca kembali batas Windows melalui
  `SetProcessWorkingSetSizeEx`. Host Rust tidak diberi batas.
- `desktop/src-tauri/src/main.rs` memulai penemuan proses sebelum controller
  WebView2 dibuat dan memasang callback `ProcessInfosChanged` untuk perubahan
  berikutnya. Kandidat terhubung ke build normal Windows. Build probe dapat
  melepas batas melalui `NEXAPLAY_PROBE_MEMORY=unbounded`.
  Dependensi Windows ditambahkan ke manifest dan lockfile. Event
  `webview_budget` mencatat jumlah konfirmasi dan kegagalan.
- `tools/p03/measure.py` menambahkan pembacaan batas aktual per proses,
  CPU seconds, page faults dan read bytes. `tools/p03/webview_memory.py`
  menambahkan perbandingan dengan dan tanpa batas pada binary yang sama.
  `tools/p03/games_ui.py --budget` menambahkan pengukuran 360 interval frame
  saat scroll serta pencatatan biaya proses. Rencana hasil berada di
  `docs/ai/checkpoints/assets/2026-12-28-p03/budget/`.

## Bukti yang tersedia saat dijeda

- Acuan terakhir yang lengkap berasal dari build sebelum kandidat. Lima cold
  dan lima warm menghasilkan median puncak RSS 384,41 MiB dan 384,53 MiB,
  dengan batas P00 masing-masing 235,64 MiB dan 235,71 MiB. Startup dan
  delapan query lulus. [Checkpoint pengukuran sebelumnya](2026-12-28-p03-webview-memory.md)
- Eksperimen eksternal satu kali pada probe terdahulu memberi puncak RSS
  218,93 MiB dengan batas 40 MiB dan 205,75 MiB dengan batas 36 MiB.
  Batas diterapkan selama startup oleh skrip eksperimen. Percobaan dengan
  penerapan 40 MiB setelah window dibuat mencapai puncak 273,09 MiB.
  Angka ini berasal dari keluaran eksperimen dan belum menjadi bukti
  kelulusan implementasi kandidat.
- `cargo check --offline -p nexaplay-migration` berhasil sebelum build.
  Dua executable Release tersedia di `target/release/` pada saat
  pencatatan. SHA-256 `p03-budget.exe` adalah
  `65dcacaf9ac2d0f8ce67a81e5742fa2543414fcb3cc8373bc39e863b7aac1ada`.
  SHA-256 `nexaplay-migration.exe` adalah
  `838fa5b52d3da32cc52622ee7dd4e556652f10f12d2e977c6eca781e9989122f`.
- Belum ada hasil kandidat dalam folder bukti `budget/`. Efek saat scroll
  dan startup, biaya CPU dan page faults, serta perilaku setelah proses
  WebView2 dibuat ulang masih perlu diverifikasi. Batas working set
  dapat meningkatkan page faults. Memori alokasi dan RSS perlu dibaca
  sesuai metrik masing-masing.

## Saat pengguna meminta lanjut

Mulai dari kandidat yang sudah dibangun dan artefak yang tersedia. Audit
pemilihan proses dan kegagalan penerapan batas, lalu jalankan perbandingan,
seri foreground lima cold dan lima warm, serta interaksi UI secara berurutan
dengan profil sementara. Perintah yang sudah disiapkan mencakup
`python tools/p03/webview_memory.py compare --budget`,
`python tools/p03/webview_memory.py series --budget` dan
`python tools/p03/games_ui.py --budget`. Verifikasi batas aktual dan hitung
seluruh pohon proses berdasarkan acuan P00 yang dibekukan. Verifier
`verify.py --memory` masih memakai bukti build sebelumnya di folder
`webview/`. Kandidat memerlukan pemeriksaan buktinya sendiri. Lengkapi
validasi build normal, query dan UI sesuai gate sebelum menandai P03-07
selesai. Windows 10 1809 x64 bersih dan WebView2 offline tercatat di
P10-08 dan P12-03.
