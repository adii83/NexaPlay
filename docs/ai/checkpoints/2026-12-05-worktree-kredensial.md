# Pemisahan worktree dan kredensial — 5 Desember 2026

## Hasil

Pengguna ingin main tetap dapat dipakai untuk pengembangan/build harian,
sementara migrasi Rust/Tauri berjalan bertahap dengan tiga implementasi
kredensial tetap lokal/ignored.

- Folder utama: `D:\My Project\NEXAPLAY\Apps\NexaPlay`, branch `main`.
- Folder migrasi: `D:\My Project\NEXAPLAY\Apps\NexaPlay-Rust`,
  branch `codex/nexaplay-rust-migration`.
- Kedua referensi tetap pada `5a55eaa13688d8617599bddcd2ab6f4b32e1cc82`.
- Worktree Git baru dibuat; worktree agent lama tidak diubah.
- Empat tracked edits dan tujuh untracked file pembahasan dipindah ke worktree
  Rust setelah salinan dan backup diverifikasi hash. Berkas asli yang dipindah
  mencakup handoff, learning/cache/reflection Graphify, analisis/checkpoint dan
  tiga memory sesi.
- Backup sebelum pemindahan tetap lokal di folder utama:
  `.private/migration-worktree-20261205-f7143113/`.
- Tiga implementasi kredensial lokal dan seed SQLite disalin ke worktree Rust;
  file asli utama dipertahankan. Keempat hash sumber/salinan identik dan seluruh
  path ignored serta untracked. Nilai kredensial tidak dibaca/dicetak/disalin
  ke catatan atau Git.

Arahan pemilihan folder/branch ditambahkan ke AGENTS dan pointer CLAUDE,
indeks AI serta handoff di kedua worktree. Panduan pemeliharaan:
[worktree dan kredensial](../reference/WORKTREE_AND_CREDENTIALS.md).

## Verifikasi

| Pemeriksaan | Hasil |
| --- | --- |
| Branch dan HEAD kedua folder | Sesuai pasangan di atas; main tidak mendapat commit migrasi. |
| Status source aplikasi, SelfCheck, tools dan scripts | Tidak ada diff implementasi pada kedua folder. |
| Ignore tiga file privat | Cocok tiga aturan spesifik .gitignore di kedua worktree. |
| Tracked tiga file privat | Tidak ada output git ls-files. |
| Seed dan tiga file privat | Hash sama dengan snapshot sebelum pemisahan di main dan Rust. |
| Template konfigurasi Rust privat | .private/runtime/secrets.toml dan .env.local tercakup ignore; tidak dibuat file nilai baru. |
| Transfer catatan baru | Seluruh tujuh file tujuan cocok hash backup; tidak tertinggal di main. |
| Link panduan/indeks/handoff | Target lokal yang baru ditambahkan tersedia di kedua worktree. |
| git diff --check | Lulus; Git hanya memberi pemberitahuan konversi LF/CRLF sesuai konfigurasi existing. |
| Build Debug x64 dari worktree Rust | MSBuild /restore /p:Configuration=Debug /p:Platform=x64 /nologo /v:minimal, exit 0. |

Tidak menjalankan app/launcher, full regression, OTP, laporan Telegram, aktivasi
lisensi atau operasi Steam/Defender. Tidak ada port kode, commit, push, deploy,
perubahan konfigurasi server atau perubahan data runtime pengguna.

## Batas dan tindak lanjut

Worktree mengisolasi source/index/output build, bukan state runtime atau layanan
eksternal. Sebelum menjalankan hasil migrasi, buat profile/data/adapter uji
terpisah. Isolasi runtime belum diimplementasikan karena shell Rust belum dibuat.

Tool Codex create_worktree/attach_worktree mengembalikan
`Worker 'git' is suspended during update preparation`. Worktree dan branch
berhasil dibuat/dipindah memakai Git CLI, tetapi attachment/cwd chat belum dapat
diubah otomatis melalui tool aplikasi. Gunakan path worktree Rust eksplisit untuk
tool, atau buka folder Rust sebagai workspace chat migrasi.

Perubahan dokumentasi pada masing-masing worktree belum di-commit. Simpan hanya
file yang sesuai scope saat pengguna melanjutkan pekerjaan; tiga file privat dan
seed tetap lokal.

