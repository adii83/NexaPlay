# P00-08 — Ledger unit dan dependency — 9 Desember 2026

## Hasil

[Ledger resmi](../reference/P00_UNIT_DEPENDENCY_LEDGER.md) menyelesaikan pemetaan
P00-08: seluruh 31 capability, 30 interface publik, 19 kelompok analyzer ditambah
resource/harness/external boundaries, 16 dependency/gap items dan 10 keputusan
terbuka dengan owner tahap serta acceptance. End state client bebas C# tetap;
bridge sementara hanya scaffold bila unit dipilih, tanpa binding .NET permanen.

Jalur verifikasi dibedakan antara V1 CLI static leaf, V2 differential fixture,
V3 Windows/IPC simulator/integrasi terkontrol, V4 UI/lifecycle dan V5 packaging.
Tugas ini tidak memilih seluruh crate atau menjalankan probe kelayakan P01.

## Bukti yang diperiksa

- Root/branch sesuai worktree migrasi; perubahan pengguna yang sudah ada
  dipertahankan. Graphify query dijalankan sebelum pencarian/source read.
- Composition root, project manifest WinExe/UseWinUI, roadmap JSON 31 fitur/
  30 kontrak, source/reference yang ditemukan graph dan laporan analyzer
  `.private/roadmap-audit-20261209/analysis.json` diperiksa.
- Rekonsiliasi statis: 159 source files, 19 kelompok, 11 ready/8 caution,
  satu parse error pada ViewModels; library/UI/test detection tidak mewakili
  keseluruhan produk. Test project saudara dan GUI tetap dalam scope.
- Delapan PackageReference aktual dipetakan beserta BCL/interop/WebView2/AES/
  filesystem/UnRAR/resource/signing/external-contract gaps yang tidak tampak
  sebagai paket langsung.
- Sumber primer Tauri capabilities/updater, rusqlite, SQLite FTS5, IMAP/MIME,
  SharpCompress/RARLAB dan Microsoft Windows/WMI/AES dibaca; tautan dan
  konsekuensi riset berada di ledger. Tidak menganggap shortlist sebagai hasil
  compile, corpus pass atau lisensi redistribusi yang sudah disetujui.
- Target P00-07 yang disetujui pengguna dicatat: exact behavior, startup median
  dan query p95 maksimum 1,10×, RAM process tree maksimum 1,15× baseline; setup
  harus sebanding dan uji perangkat rendah tetap gate terpisah.

## Verifikasi artifact

Coverage F01–F31 dan seluruh 30 nama interface dicocokkan terhadap JSON roadmap;
seluruh source/Markdown links lokal pada dua dokumen diperiksa; whitespace
diperiksa. Validator lokal menghasilkan: 31 fitur, 30 kontrak, 22 kelompok source,
16 dependency/gap, 10 keputusan; **38 tautan lokal valid**, whitespace OK.
Hasil rinci disampaikan ke parent agent untuk checkpoint gabungan P00.
HTML/handoff tidak diedit oleh subtask ini.

## Batas

Tidak membaca isi tiga implementasi `.cs` privat, mengakses mailbox/provider,
menjalankan app/Steam/Defender, build C#/Rust, install toolchain, atau membuat
bridge/record/port. Hanya dua dokumen ini ditulis. Riset ini menutup planning
criterion P00-08; dependency choices dan feasibility/runtime proof tetap terbuka
pada task owner P01/P03/P06–P13. P01 tidak dimulai.
