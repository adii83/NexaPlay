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
