# Dokumentasi pengembangan AI

Baca [handoff aktif](AI_HANDOFF_PROMPT.md) untuk posisi pekerjaan terakhir,
kemudian [checkpoint penataan workspace dan Graphify](checkpoints/2026-12-05-project-layout-graphify.md).
Aturan kerja aplikasi berada di [AGENTS project](../../NexaPlay/AGENTS.md);
aturan penempatan dokumen berada di [AGENTS root](../../AGENTS.md).

| Folder | Isi |
| --- | --- |
| `analysis/` | Analisis, audit dan temuan teknis; termasuk [audit alur data](analysis/DATA_FLOW_AUDIT.md). |
| `checkpoints/` | Perubahan per sesi, hasil pengujian, deployment dan batas verifikasi. |
| `reference/` | Panduan teknis yang dipelihara lintas sesi. |
| `history/` | Riwayat handoff dan catatan lama. |

Referensi yang sering dipakai:

- [P11 target AppID, izin, arsip multipart dan perubahan parsial](checkpoints/2026-12-30-p11-bypass.md).
- [Panduan distribusi, signing dan rollback P12](reference/RUST_DISTRIBUTION.md)
- [P12 updater, handoff dan copy-first](checkpoints/2026-12-30-p12-updater.md).
- [P10 Online-Fix, pengujian arsip dan pemulihan](checkpoints/2026-12-30-p10-online-fix.md).

- [Penutupan P08-03 dan P09-01, helper Windows dan verifikasi rilis resmi](checkpoints/2026-12-30-p08-p09-verification.md).
- [Operasi Windows, plugin, Add/Remove dan Restart pada profil uji P08–P09](checkpoints/2026-12-30-p08-p09-operations.md).
- [P07 Steam Sharing, hasil WebView2 dan batas verifikasi](checkpoints/2026-12-30-p07-sharing.md).
- [Checkpoint P07 sementara, Steam Sharing dan akun](checkpoints/2026-12-29-p07-paused.md).
- [Penutupan P06, lisensi, akses dan Settings](checkpoints/2026-12-29-p06-completion.md).
- [Penutupan P05, Home, Library, detail dan navigasi](checkpoints/2026-12-29-p05-completion.md).
- [Penutupan P04, katalog, feed dan cache](checkpoints/2026-12-28-p04-completion.md).
- [Penutupan P03, Games dan anggaran memori](checkpoints/2026-12-28-p03-07-budget-final.md).
- [Penutupan P02, core runtime dan parity](checkpoints/2026-12-27-p02-completion.md). P02 7/7, lanjut P03.

- [Penutupan P01, Sharing dan dependensi](checkpoints/2026-12-27-p01-completion.md).
  P01 9/9. Pengujian nyata Windows minimum dan WebView2 offline masuk P12-03.
- [P01-07 dan audit tool proyek](checkpoints/2026-12-27-p01-package.md).
  Paket NSIS dan recovery WebView2 diuji pada Windows 11.

- [P01-06: lifecycle, startup/recovery dan reflow native](checkpoints/2026-12-09-p01-lifecycle.md)
  serta [kontrak log/probe](reference/P01_SHELL_LIFECYCLE.md).
  Batas DPI/close-app dicatat eksplisit.

- [P01-05: command/config privat dan probe local/remote](checkpoints/2026-12-09-p01-command-boundary.md)
  serta [kontrak IPC/config](reference/P01_COMMAND_BOUNDARY.md). Bukti P01-05.

- [P01-04: token desain dan navigasi shell](checkpoints/2026-12-09-p01-navigation.md)
  dan [kontrak navigasi](reference/P01_NAVIGATION_SHELL.md). Bukti P01-04.

- [Fondasi P01: build Debug/Release dan smoke native](checkpoints/2026-12-09-p01-shell-foundation.md),
  [keputusan stack/profil/platform](reference/P01_SHELL_FOUNDATION.md) dan
  [README shell](../../desktop/README.md). Bukti fondasi P01-01–P01-03.

- [P00 selesai: baseline, fixture dan acceptance](checkpoints/2026-12-09-p00-completion.md), [matriks fitur](reference/P00_FEATURE_ACCEPTANCE.md), [ambang/cutover](reference/P00_ACCEPTANCE_AND_CUTOVER.md), dan [ledger dependency](reference/P00_UNIT_DEPENDENCY_LEDGER.md).

- [Roadmap interaktif migrasi Rust/Tauri](reference/rust-migration-roadmap.html), [aturan pembaruan setiap batch](reference/RUST_MIGRATION_ROADMAP.md), dan [analisis urutan](analysis/2026-12-05-roadmap-migrasi-bertahap.md).
- [Skill/CLI rust-anything dan integrasi NexaPlay](reference/RUST_ANYTHING.md), dengan [bukti instalasi global/proyek](checkpoints/2026-12-09-install-rust-anything.md).
- [Audit ulang roadmap setelah rust-anything](analysis/2026-12-09-audit-roadmap-rust-anything.md) dan [checkpoint koreksi v1.1.0](checkpoints/2026-12-09-audit-roadmap.md).

- [Pemisahan main/migrasi dan kredensial lokal](reference/WORKTREE_AND_CREDENTIALS.md).

- [Onboarding](reference/ONBOARDING_ZERO_TO_PARITY.md).
- [Status migrasi dan fitur](reference/MIGRATION_PARITY_MATRIX.md).
- [Steam Sharing](reference/STEAM_SHARING.md).
- [NexaPlay Plugin](reference/NEXAPLAY_PLUGIN.md).
- [Add Game](reference/ADD_GAME_PAYLOAD.md) dan [Online-Fix](reference/ONLINE_FIX.md).
- [Riwayat Home](history/AI_HANDOFF_HOME_HISTORY.md).

Catatan baru memakai nama `YYYY-MM-DD-topik.md`. Satu laporan rinci cukup ditautkan
dari handoff aktif dan dokumen fitur terkait. Jalur seperti `NexaPlay/...`,
`docs/...`, `scripts/...` dan `tools/...` pada teks dihitung dari root workspace;
jalur source lama yang diawali `Core/`, `Contracts/`, `Infrastructure/` atau
`Presentation/` dihitung dari project `NexaPlay/`. Tautan Markdown relatif selalu
dihitung dari file yang memuat tautan itu.

Panduan untuk pengelola tetap di [README rilis](../../NexaPlay/release/README.md).
Hasil Graphify aktif tetap di `graphify-out/`; snapshot, memory dan cache lama
dipertahankan sebagai arsip dan bukan arahan lokasi dokumen terbaru.

