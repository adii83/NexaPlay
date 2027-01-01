# P00 — Persiapan selesai

Tanggal: 9 Desember 2026. Roadmap **v1.1.1**, P00 **8/8 done**, port P01–P13
**0/88**. Pengguna meminta menyelesaikan P00 lalu berhenti. Tidak ada scaffold,
dependency Rust baru, port, cutover, commit, push atau perubahan aplikasi harian.

| Task | Bukti selesai |
| --- | --- |
| P00-04 | [Release baseline](2026-12-09-p00-baseline-release.md): 5 cold-data +5 warm-data, first-card, CPU/RAM process tree, 8 query ×30 sampel, fingerprint dan DPI. |
| P00-05 | [Matriks 31 capability/30 interface](../reference/P00_FEATURE_ACCEPTANCE.md), 8 native page captures serta Home/Games pada ukuran kedua. |
| P00-06 | [326 observed C# cases](2026-12-09-p00-contract-fixtures.md), 12 keluarga, 57 fingerprint; immutable replay dan negative controls. |
| P00-07 | [Ambang disetujui dan strategi cutover/rollback](../reference/P00_ACCEPTANCE_AND_CUTOVER.md). |
| P00-08 | [Ledger unit/dependency](2026-12-09-p00-unit-dependency-ledger.md), owner/end state/jalur uji dan keputusan terbuka. |

P00-01–P00-03 tetap memakai bukti workspace/target/roadmap sebelumnya. Status
resmi, checkpoint, tanggal, versi dan riwayat JSON HTML diperbarui; catatan centang
browser tetap usulan lokal. Handoff aktif dan indeks AI menautkan hasil ini.

## Verifikasi

- Private snapshot C# Release x64 publish dan runtime Home/capture berhasil;
  source shipping tetap tidak diedit.
- Recorder net8 Release: 0 warning/error. Replay ulang di batch induk:
  `Verified 326 frozen C# cases`, corpus SHA256
  `c19792e43b3a16fc2435150979bdfd72eda3d3846b6f3274517bbdb44e470160`;
  manifest source/fixture terverifikasi. Negative controls menolak expected salah
  dan overwrite oracle.
- Query resmi diulang setelah pekerjaan build/capture/UI selesai; 8 case ×30
  measured +3 warmup pada 163.267 rows; original seed unchanged.
- `python tools/check_migration_roadmap.py`: v1.1.1, 14 phase, 96 task,
  8 done, 31 fitur, 30 interface, 118 referensi valid.
- [39 pemeriksaan browser](assets/2026-12-09-p00/browser-results.json) lulus:
  progres 8/8 dan port 0%, centang keyboard/reload/ekspor/reset, filter/deep-link,
  diagram, print, no-overflow 375–1440 px serta denied/corrupt storage. Screenshot
  desktop/mobile diperiksa. Test harness membuka fase P01 untuk centang usulan
  lokal; tidak mengubah status resmi atau mengerjakan task P01.
- 167 tautan lokal dokumen P00 serta SHA256 sepuluh capture diperiksa; source
  shipping `git diff --numstat -- NexaPlay` kosong dan private originals tidak
  muncul dalam manifest baseline. Dua skrip Python lulus compile syntax check.
- `graphify update .` berhasil tanpa LLM: 5201 node, 12220 edge, 304 community.
  Graph HTML memakai tampilan agregat karena lebih dari 5000 node; nama community
  yang berubah berasal dari hub AST, tanpa meminta refresh label berbayar.

## Batas dan langkah berikut

Baseline ini profil fixture offline pada komputer ini. Tidak mengklaim produksi,
perangkat spek rendah, semua skenario acceptance telah dijalankan, atau Rust
parity. Full five-feed/Sharing, live entitlement/provider, UAC, UI interaction,
archive matrix lengkap dan packaging tetap mengikuti gate tahap pemilik/P13.
Tidak ada perubahan oracle untuk meluluskan port. Keputusan frontend/dependency
tetap terbuka di ledger; P00 tidak memilihnya secara diam-diam.

**Berhenti setelah P00.** P01 menunggu instruksi pengguna. Bila kemudian
diizinkan, baca ulang HTML/handoff, pilih satu batch P01 yang prasyaratnya lulus,
dan implementasikan profil Tauri terpisah sebelum runtime test. Jangan memakai
launcher harian atau profil AppData/Steam nyata sebagai jalan pintas.
