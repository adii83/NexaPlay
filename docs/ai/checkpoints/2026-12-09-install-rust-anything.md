# Instalasi rust-anything — 9 Desember 2026

## Permintaan dan hasil

Pengguna meminta skill dari `erkamyaman/rust-anything` dipasang global dan pada
proyek NexaPlay-Rust untuk membantu migrasi Rust. Skill dipasang lengkap dengan
helper resmi `skill-installer` pada kedua lokasi `.codex/skills/rust-anything`.
Versi akhir mengikuti **v5.2.0**, commit
`380836253247a1da9d425f5e5593f4c884e9b9c2`, agar cocok dengan CLI Windows rilis
terbaru yang dipasang sebagai dependensi penggunaan skill.

Awalnya branch main ditinjau dan dipasang pada kedua lokasi; sebelum penyelesaian
kedua salinan disamakan kembali dengan release v5.2.0 setelah `doctor` mendeteksi
perbedaan versi main/CLI. Tidak ada salinan skill pengguna sebelumnya yang ditimpa:
keduanya belum ada pada awal sesi. Lisensi MIT upstream ikut disertakan.

CLI berada di `C:\Users\ADMIN\.local\bin\rust-anything.exe`. Folder tersebut
sudah ada pada User PATH; PATH pengguna tidak berubah. Tidak menjalankan setup
yang mengubah konfigurasi agen, serta tidak menambahkan MCP ke Codex.

Panduan penggunaan dan batas integrasi ada di [referensi](../reference/RUST_ANYTHING.md).
AGENTS diberi pointer untuk tugas Rust; handoff/indeks dan history HTML diperbarui.
Roadmap menjadi **v1.0.1**, tanpa menandai task port selesai: tetap 3/7 persiapan,
0/84 port, 91 task total. Pemasangan tooling bukan bukti kemajuan implementasi.

## Pemeriksaan

- Kedua lokasi mempunyai 15 file: 14 file skill upstream dan satu LICENSE-MIT.
  Daftar file dan seluruh SHA-256 global/proyek identik; 14 file skill cocok
  dengan staging upstream v5.2.0. Frontmatter serta tautan lokal panduan diperiksa.
- SHA-256 archive Windows sesuai digest release GitHub:
  `77af8525e705872212eb41e90d4b55f5c3f79eacf26ba16da4054c691d97bff6`.
  SHA-256 binary terpasang:
  `9b5077d6ef0b41e265d97843f3dc5e2a7e6826edd36696c1c9f1af5fbbcb4fb2`.
- `rust-anything --version`: `rust-anything 5.2.0`; command ditemukan di PATH.
- `analyze` pada satu fixture C# privat menghasilkan schema
  `rust-anything/analyze@1`, satu source/unit siap dengan satu export bridgeable,
  dan nol parse error. Fixture hanya method Clamp sintetis, bukan source NexaPlay.
- `doctor`: skill Codex cocok dengan versi CLI; Node/Python/.NET/PowerShell tersedia;
  MCP server internal menjawab 31 tools. **Cargo/Rustup belum ada**, Codex MCP belum
  diregistrasi, serta beberapa runtime/konfigurasi agen opsional belum ada. Exit 1
  dicatat sebagai kesiapan yang belum lengkap, bukan dianggap semua prasyarat lulus.
- Validator roadmap v1.0.1 lulus: 14 tahap, 91 task, 31 fitur, 30 interface dan
  108 rujukan valid; seluruh status task tetap. `git diff --check` lulus dan diff
  source `NexaPlay`/`NexaPlay.SelfCheck` kosong.
- `graphify update .` lulus: 5.012 node, 11.648 edge, 309 komunitas. Graph HTML
  otomatis memakai tampilan agregasi karena melewati 5.000 node. Ini update AST;
  semantic Markdown dan penamaan ulang LLM tidak dijalankan.

Receipt JSON, staging release, smoke fixture dan unduhan berada di
`.private/tool-installs/2026-12-09-rust-anything/`, tetap ignored. Folder runtime
global dan file konfigurasi privat tidak ditambahkan ke repository.

## Batas dan langkah berikutnya

Tidak mengubah implementasi C#/Rust, tidak membuat scaffold port, tidak melakukan
analisis source NexaPlay dengan CLI baru, dan tidak menjalankan record/bridge/
enable/lift. Tidak menjalankan aplikasi/Steam/Defender, akun/provider/produksi,
build/publish installer, commit atau push. Perubahan dokumentasi/Graphify yang
sudah ada tetap dipertahankan. Langkah roadmap berikut masih P00-04 sampai P00-07;
compiler Rust dipersiapkan pada tahap tooling yang relevan sebelum port dijalankan.
