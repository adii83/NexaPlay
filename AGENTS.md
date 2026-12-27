## Branch, worktree, dan kredensial

- Sebelum mengedit, cocokkan `git rev-parse --show-toplevel`, `git branch --show-current` dan `git status --short` dengan tugas pengguna.
- Pengerjaan WinUI/rilis harian: `D:\My Project\NEXAPLAY\Apps\NexaPlay`, branch `main`. Migrasi Rust/Tauri: `D:\My Project\NEXAPLAY\Apps\NexaPlay-Rust`, branch `codex/nexaplay-rust-migration`. Jalankan tool dengan working directory yang sesuai; jangan mengganti branch folder harian untuk mengerjakan migrasi.
- Untuk migrasi, perpindahan workspace atau akses tiga implementasi kredensial lokal, baca [panduan worktree dan kredensial](docs/ai/reference/WORKTREE_AND_CREDENTIALS.md) dahulu. Tiga file `.cs` privat tetap di-ignore; nilai asli hanya pada file lokal privat, termasuk selama port Rust.
- Sebelum menjalankan aplikasi migrasi, gunakan data/konfigurasi uji terpisah sesuai panduan. Worktree memisahkan source/build, bukan otomatis AppData, Steam atau layanan produksi.

## Roadmap migrasi Rust

- Untuk perencanaan, implementasi, pengujian atau handoff migrasi C#/WinUI ke Rust/Tauri, baca [roadmap HTML](docs/ai/reference/rust-migration-roadmap.html) dan ikuti [panduan pemeliharaan](docs/ai/reference/RUST_MIGRATION_ROADMAP.md). Pilih satu batch pada tahap yang prasyaratnya lulus.
- Sebelum menutup setiap batch migrasi, perbarui task ID/status, bukti checkpoint, tanggal, versi dan riwayat pada JSON tertanam HTML, lalu handoff aktif. Tandai `done` setelah kriteria penerimaan serta gate terpenuhi; centang browser hanya catatan lokal. Jalankan `python tools/check_migration_roadmap.py`.
- Untuk analisis atau port unit ke Rust, gunakan [skill rust-anything proyek](.codex/skills/rust-anything/SKILL.md), panduan bahasa sumbernya, dan [integrasi NexaPlay](docs/ai/reference/RUST_ANYTHING.md). Gunakan sebagai alat bantu parity sesuai tahap roadmap; gate tool tetap dilengkapi validasi UI/Windows dan target client bebas C#.

## graphify

This project has a knowledge graph at graphify-out/ with god nodes, community structure, and cross-file relationships.

When the user types `/graphify`, use the installed graphify skill or instructions before doing anything else.

Rules:
- When graphify-out/graph.json exists, run `graphify query "<question>"` before your first grep, search or source-file read for a codebase question, and put this rule in every subagent prompt that explores code. Read raw files only for lines the graph or an earlier read already located. Use `graphify path "<A>" "<B>"` for relationships and `graphify explain "<concept>"` for focused concepts. When the answer is under a Markdown heading, `graphify section "<heading>"` prints that section's text, so the .md need not be opened. These return a scoped subgraph, usually much smaller than GRAPH_REPORT.md or raw grep output.
- Dirty graphify-out/ files are expected after hooks or incremental updates; dirty graph files are not a reason to skip graphify. Only skip graphify if the task is about stale or incorrect graph output, or the user explicitly says not to use it.
- If graphify-out/wiki/index.md exists, use it for broad navigation instead of raw source browsing.
- Read graphify-out/GRAPH_REPORT.md only for broad architecture review or when query/path/explain do not surface enough context.
- After modifying code, run `graphify update .` to keep the graph current (AST-only, no API cost).
- A committed graphify-out/graph.json is rewritten whole on every build, so a large diff to it in a pull request is expected. Do not flag it as churn or suggest skipping the graph rebuild or its hooks.

## Dokumentasi AI dan launcher

- Mulai sesi pengembangan dari [indeks AI](docs/ai/README.md), lalu baca [handoff aktif](docs/ai/AI_HANDOFF_PROMPT.md) dan referensi fitur yang relevan.
- Simpan analisis/audit baru di `docs/ai/analysis/`, catatan hasil kerja/pengujian bertanggal di `docs/ai/checkpoints/`, panduan teknis berkelanjutan di `docs/ai/reference/`, dan riwayat lama di `docs/ai/history/`. Gunakan nama `YYYY-MM-DD-topik.md` untuk catatan baru.
- Perbarui handoff aktif dengan hasil, bukti pengujian, batas verifikasi dan langkah selanjutnya; tautkan catatan rinci agar handoff tidak menumpuk salinan laporan.
- README pengguna/rilis/aset/fixture tetap dekat dengan project atau komponen terkait. `AGENTS.md` dan `CLAUDE.md` tetap pada lokasi penemuan otomatis. Ikuti pola dokumen komponen saat memang memerlukan lokasi khusus.
- Root hanya menyimpan launcher harian `run_nexaplay.bat` dan `run_nexaplay_standard.bat`. Simpan BAT tambahan di `scripts/launchers/` dan helper PowerShell di `tools/`; hitung path dari lokasi skrip, bukan current working directory.
- Setelah memindahkan dokumen atau skrip, perbaiki tautan, perintah, indeks, dan arahan AI yang merujuknya, lalu periksa target serta perbarui graph. Biarkan snapshot/memory/cache Graphify sebagai arsip, dengan rujukan aktif mengikuti layout terbaru.

## Pesan antarmuka pengguna

- Tulis status proses dan hasil secara ringkas, berorientasi pada aksi/hasil yang dipahami pengguna. Jangan menyebut mekanisme internal seperti clear cache, ekstraksi, sinkronisasi, API, worker, atau path pada pesan status/sukses.
- Pesan sukses Restart Steam wajib `Berhasil Restart Steam.`; gunakan `GameOperationFeedback.RestartSteamSuccess` agar konsisten antarhalaman.
- Pesan gagal cukup menyebut kendala dan satu langkah pemulihan singkat yang relevan. Simpan diagnostik serta mekanisme teknis di log/dokumentasi pengembang.
