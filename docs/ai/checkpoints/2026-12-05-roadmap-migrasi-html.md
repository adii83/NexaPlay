# Roadmap HTML migrasi — 5 Desember 2026

## Lingkup

Membuat [roadmap HTML mandiri](../reference/rust-migration-roadmap.html) versi
1.0.0 dengan diagram current/target, urutan 14 tahap, kriteria penerimaan,
inventaris capability dan seluruh interface publik, checklist lokal, pencarian,
filter, ekspor JSON, cetak dan riwayat versi. Arahan AI diperbarui agar status,
bukti, versi dan handoff selalu diperbarui bersama batch migrasi.

Analisis urutan ada di [laporan](../analysis/2026-12-05-roadmap-migrasi-bertahap.md).
Aturan pemeliharaan ada di [panduan](../reference/RUST_MIGRATION_ROADMAP.md).
P00-01/P00-02 mengacu bukti workspace/target sesi sebelumnya. P00-03 mencakup
artifact roadmap dan verifikasi sesi ini; seluruh port P01–P13 tetap todo.

## Pemeriksaan artifact

| Pemeriksaan | Hasil |
| --- | --- |
| `python tools/check_migration_roadmap.py` | Lulus: versi 1.0.0, 14 tahap, 91 task (3 persiapan selesai), 31 kelompok fitur, seluruh 30 interface dan 108 rujukan valid. Anggota kontrak dibandingkan source publik. |
| Playwright Chromium headless, URL `file://` | 39 pemeriksaan lulus: render, native keyboard checkbox, persist reload, progres resmi terpisah, reset, ekspor version/ID/status, pencarian fungsi, empty state, filter, deep link, expand/collapse, diagram, tautan source, ID unik dan deskripsi aksesibel. |
| Responsive | Tidak ada overflow horizontal pada 1440, 1024, 768, 390 dan 375 px; screenshot desktop/mobile/tahap diperiksa visual. |
| Storage | localStorage ditolak dan JSON tersimpan rusak tidak menghalangi render/interaksi; fallback warning tersedia. |
| Cetak | Kedua diagram dan semua tahap tercetak meski filter aktif; view dipulihkan setelah cetak. Event print berulang ditangani idempotent. PDF smoke tersimpan lokal, bukan deliverable terpisah. |
| JavaScript | Tidak ada page error saat alur pengujian. CSS/JS/data tertanam tanpa dependency jaringan. |
| `graphify update .` | Lulus AST-only: 4.918 node, 11.551 edge, 286 komunitas. graph.json/HTML/report diperbarui; Markdown semantic baru tidak dibangun ulang oleh perintah AST ini. |
| `git diff --check` | Lulus pada diff tracked yang diperiksa; artifact untracked juga diperiksa whitespace tersendiri. |

Bukti headless dan alat penyusunan awal berada di
`.private/roadmap-20261205/`: `browser-results.json`, `roadmap-desktop.png`,
`roadmap-mobile.png`, `roadmap-stage.png`, `export-check.json`, dan
`roadmap-print.pdf`. Folder ini ignored dan bukan sumber resmi roadmap.
Validator yang dipelihara berada di `tools/check_migration_roadmap.py`.

Graphify melaporkan enam source lama tanpa simbol dan nama komunitas yang berubah;
update tetap sukses. Tidak menjalankan semantic extraction/LLM labeling tambahan.
Pemeriksaan HTML tidak membuktikan port Rust, build C# baru, seluruh kombinasi
browser/screen reader, atau kondisi layanan produksi. Fallback storage diuji,
sedangkan persistence `file://` tetap bergantung browser/path sehingga ekspor
disediakan.

## Batas

Tidak mengubah implementasi aplikasi C#, dependency, data pengguna atau backend;
tidak menjalankan NexaPlay/Steam, build/publish/signing installer, OTP/laporan,
aktivasi lisensi, deployment, commit atau push. HTML/CSS/JS dan validator adalah
artifact dokumentasi lokal. Perubahan awal dokumentasi/Graphify pengguna tetap
dipertahankan. Centang localStorage tidak menulis repository dan tidak menaikkan
persentase port resmi.
