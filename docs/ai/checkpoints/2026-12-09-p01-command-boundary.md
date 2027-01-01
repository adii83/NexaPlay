# P01-05 — Command dan konfigurasi privat selesai

Tanggal **9 Desember 2026**, Asia/Bangkok. Workspace `NexaPlay-Rust`, branch
`codex/nexaplay-rust-migration`. Roadmap **v1.1.4**: P00 8/8, P01 **5/9**,
port/fondasi P01–P13 **5/88** task. Batch ini hanya menutup **P01-05**;
P01-06–P01-09 dan gate keseluruhan P01 masih terbuka. P02 belum dimulai.

## Perubahan

- AppManifest dan capability lokal `main` mempersempit command aplikasi.
  Normal build hanya memiliki handler/status DTO, tidak ada plugin file/shell/HTTP.
- Handler memvalidasi native webview identity, URL dokumen dan seluruh payload
  raw JSON melalui DTO dengan unknown-fields ditolak. Versi/tipe/ukuran invalid
  mengembalikan kode generik, bukan isi request/config.
- Konfigurasi kredensial opsional dibaca dari file runtime profil migration,
  hanya di State Rust tanpa Debug/Serialize. Template kosong terpisah dari
  frontend. Tidak mengakses atau mem-port nilai tiga source C# privat.
- Probe compile-time terpisah menyediakan panel asset lokal dan panel remote
  loopback serta dua canary tanpa efek sistem. Tidak memberi remote capability.
- Check meliputi all-features test/clippy. Build normal membersihkan metadata
  permission canary hasil build probe agar tidak terbawa ke artifact normal.

[Kontrak, schema, cara menjalankan dan batas](../reference/P01_COMMAND_BOUNDARY.md)
memuat rincian teknis. Tidak ada logika akun/Steam/domain C# yang dipindahkan.
Frontend hanya mengubah request/response shell_status ke schema version 1;
desain/navigasi P01-04 dipertahankan.

## Pemeriksaan otomatis

Lingkungan sama dengan batch sebelumnya: Windows 11 x64/DPI 125%,
Rust/cargo 1.100.1 MSVC, Tauri 2.13/tauri-build 2.8, Node 24.15,
Svelte 5/TypeScript 6/Vite 8, WebView2 158.0.4370.61. Tidak ada dependency baru.

| Pemeriksaan | Hasil |
| --- | --- |
| `tools/migration.ps1 Check` | Exit 0; frontend 0 error/0 warning, fmt, **7 tes Rust** dan clippy all-targets/all-features warnings-as-errors. |
| Unit caller/payload | Origin exact/lookalike/remote/file/data/credentialed URL, label lain, debug vs Release, JSON null/array/missing/unknown field, integer/type/version, binary dan ukuran ditolak sesuai policy. |
| Unit private config | File opsional, tiga bagian credential sintetis, corrupt/unknown/schema/value/size dan error tanpa echo; hanya temp fixture. |
| Unit profil existing | Tiga tes isolasi/junction tetap lulus. Total 7 adalah 4 tes baru +3 profil, bukan jumlah seluruh input negatif. |
| Build probe | Exit 0 dengan feature/config eksplisit; EXE probe disalin terpisah di `.private/p01-05-20261209/`. |
| Build normal Debug/Release | Exit 0 setelah Check/probe; artifact normal tidak memakai frontend probe atau handler canary. |

Saat build awal diperlukan anotasi tipe handler macro. Saat berganti feature,
tauri-build juga meninggalkan file permission canary; build.rs kini menghapus
dua file generated itu untuk normal build. Bukti akhir memakai kode/peraturan
terakhir; penolakan command-not-found tidak dihitung sebagai sukses canary ACL.

## Probe native — agent-desktop

Seluruh otomasi desktop memakai **agent-desktop**, tanpa Computer Use. Native
invoke bridge harus benar-benar ada; ketiadaannya membuat probe FAIL. Window
probe memakai data temp/credential sintetis, bukan profil/user/provider nyata.

| Kasus | Hasil |
| --- | --- |
| Lokal, DTO sah | Response tepat empat field publik dengan schemaVersion 1, profile migration, mode fixture. Tidak mengandung config/path/credential. |
| Lokal, payload invalid | Missing envelope, extra root/inner field, versi, tipe, oversized dan binary: **7 penolakan** dengan kode backend yang diperiksa. |
| Lokal, privilege | Dua canary file/Steam terdaftar ditolak ACL; read_file yang sengaja tidak terdaftar juga ditolak. |
| Remote, privilege/status | Status, canary file, canary Steam dan spoofed origin/label ditolak: **4/4**. Origin dari HTTP loopback terpisah, bukan asset localhost aplikasi. |

Total native **11/11 lokal +4/4 remote**. Untuk command terdaftar, assertion
mewajibkan error ACL `not allowed`; sekadar command tidak ditemukan tidak lolos.
Canary hanya akan mengembalikan marker bila terjangkau, tanpa mutasi sistem.
[Snapshot lokal](assets/2026-12-09-p01-boundary/local-probe.json),
[capture lokal](assets/2026-12-09-p01-boundary/local-probe.png),
[snapshot remote](assets/2026-12-09-p01-boundary/remote-probe.json),
[capture remote](assets/2026-12-09-p01-boundary/remote-probe.png),
[manifest probe](assets/2026-12-09-p01-boundary/probe-acl.json).

Credential canary dibuat di file runtime temp dan dibaca loader native. Nilai
tersebut tidak ditemukan dalam bundle frontend normal atau snapshot UI.
Hanya hasil/boolean/hash tersanitasi yang disimpan; tidak menyalin credential
ke laporan. Profil temp probe bukan migrasi data atau credential produksi.

## Smoke shell normal dan isolasi

Normal Debug/Release menampilkan **Aplikasi siap.** memakai payload baru.
Release Settings→Kembali→Home tetap bekerja. Native Close menutup shell dan
kedua window probe; tidak menggunakan close-app sebagai bukti exit.
[Debug](assets/2026-12-09-p01-boundary/debug-shell.json),
[Release](assets/2026-12-09-p01-boundary/release-shell.json),
[Settings](assets/2026-12-09-p01-boundary/release-settings.json),
[Kembali](assets/2026-12-09-p01-boundary/release-back-home.json).

Hash **567 file NexaPlay +56 file NexaPlayPlugin** tetap identik sebelum/sesudah.
Source WinUI tidak berubah; tiga implementasi credential asli tetap ignored dan
untracked. Tidak ada launcher harian, OTP, laporan, provider, Steam, Defender,
commit/push/deploy atau perubahan main.

## Batas dan langkah berikut

Probe membuktikan boundary command terhadap origin remote sintetis dan payload
yang diuji, bukan audit keamanan seluruh aplikasi. Dua canary bukan implementasi
operasi file/Steam; layanan itu tetap tahap pemilik. Model bridge Sharing/frame
dan lifecycle penuh belum diuji. Cek URL backend memakai top-level webview;
provenance frame otoritatif ditangani ACL Tauri, bukan JSON caller.

Ukuran envelope dibatasi sesudah transport parsing, bukan batas total memori
IPC. Config JSON lokal tidak mengenkripsi credential atau melawan proses lain
pengguna yang sama; metadata/open tidak mengklaim perlindungan race filesystem
penuh. Startup-error UI dan recovery lengkap tetap **P01-06**, berikutnya.
P01-07 platform/installer, P01-08 Sharing dan P01-09 dependency tetap todo.

## Verifikasi penutupan

- Validator roadmap lulus: **v1.1.4**, 14 tahap, 96 task (13 done), 31 fitur,
  30 interface dan **125 referensi** valid. Renderer CSS/JS HTML tidak berubah;
  hanya JSON status, bukti, tanggal/versi dan history yang diperbarui.
- **129 tautan lokal Markdown** valid; 13 artifact diberi fingerprint bersama
  source dan EXE pada [verification.json](assets/2026-12-09-p01-boundary/verification.json).
- Normal manifest hanya memuat allow/deny shell-status; capability yang aktif
  hanya memberi allow-shell-status. Marker canary/asset probe tidak ditemukan
  pada EXE normal Debug/Release. Nilai secret fixture tidak ada pada frontend
  atau bukti UI. Scan ini scoped ke marker sintetis, bukan audit semua rahasia.
- `git diff --check` lulus, diff source WinUI kosong, worktree harian tetap main,
  dan tidak ada proses migration/probe yang tertinggal.
- Graphify AST-only exit 0: **5420 node, 12572 edge, 303 community**; HTML memakai
  community view karena >5000 node. Satu Cargo.toml tidak menghasilkan symbol
  dan 61 label menyesuaikan hub. Tidak melakukan semantic refresh dokumen/LLM.

Handoff, indeks dan panduan shell/runtime diperbarui. P01-06–P01-09 tetap todo;
status P02–P13 dipertahankan. Gate seluruh P01 belum lulus.
