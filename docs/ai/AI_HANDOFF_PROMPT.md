# Handoff migrasi Rust dan Tauri

## P12 berjalan pada profil uji ? 30 Desember 2026

P11 6/6 selesai. P12-01 adapter manifest, cooldown/force, metadata, P12-02
unduhan terisolasi/hash/cancel, handoff helper, copy-first rehearsal dan
runbook distribusi sudah dibuat. P12-03 belum selesai karena host bukan Windows
10 1809 bersih dan WebView2 offline resmi belum diuji.

P12-04 signing menunggu pemilik sertifikat. P12-05 fixture copy-first tersedia.
P12-06/07 masih perlu RC terpasang dan keputusan publikasi.


## P11 selesai pada profil uji — 30 Desember 2026

[Roadmap v1.4.2](reference/rust-migration-roadmap.html#P11) mencatat 80/96
tugas dan 72/88 butir port serta fondasi. [Bukti dan batas P11](checkpoints/2026-12-30-p11-bypass.md).
P12-01 dan P12-02 selesai di fixture. P12-03 tetap menunggu Windows bersih.

## Riwayat P10 — 30 Desember 2026

[Roadmap v1.4.1](reference/rust-migration-roadmap.html#P10) mencatat 74/96
tugas dan 66/88 butir port serta fondasi. [Bukti P10 dan batas uji](checkpoints/2026-12-30-p10-online-fix.md).
Uji Windows minimum dan WebView2 offline sepenuhnya di
P12-03 sesuai arahan pengguna. P07-03 dan P07-05 masih terbuka sebelum P13.

## Riwayat P08 dan P09 selesai — 30 Desember 2026

[Roadmap v1.3.1](reference/rust-migration-roadmap.html#P09) mencatat 67/97
tugas selesai dan 59/89 butir port serta fondasi. P08 6/6 dan P09 7/7.
[Bukti, perintah dan batas pengujian](checkpoints/2026-12-30-p08-p09-verification.md).

- P08-03 lulus dengan helper terpisah satu kali untuk pemeriksaan izin,
  autentikasi kedua proses, progres, pembatalan dan pemantauan proses parent.
  Proses UI tetap berjalan dengan izin biasa.
- P09-01 memverifikasi rilis resmi 1.0.2, 14 anggota ZIP dan cache terpisah.
  Jalur simulator UI tetap memakai data uji. Tidak ada instalasi, pemuatan DLL
  atau eksekusi skrip paket. Integrasi installer dan pengujian produksi belum dilakukan.
- Batas permintaan pengguna sampai P08-03 dan P09-01. P10-01 berikutnya,
  belum dimulai. P07-03 dan P07-05 masih menunggu keputusan otorisasi
  pemilik sebelum P13. Windows minimum dan WebView2 offline tetap di P10-08
  dan P12-03.

## Riwayat P08 dan P09 pada profil uji — 30 Desember 2026

[Roadmap v1.3.0](reference/rust-migration-roadmap.html#P08) mencatat 65/97
tugas selesai dan 57/89 butir port serta fondasi. P07 5/7, P08 5/6 dan P09 6/7.
[Checkpoint, perintah dan bukti](checkpoints/2026-12-30-p08-p09-operations.md).

- Pengguna mengizinkan penundaan. P07-03 dan P07-05 tetap terhambat sampai
  keputusan otorisasi pemilik. P07 tetap wajib sebelum P13.
- Lease lintas proses, kebijakan Windows, operasi file dengan rollback, paket
  simulasi, Add/Remove dan Restart manual diuji di profil sementara. Adapter
  hanya memakai fixture. P05–P07 tetap mempunyai pengujian regresi terpisah.
- Lanjut P08-03 untuk otentikasi dan pembatasan helper elevated. Contoh
  operation_helper hanya menguji pipe biasa dan lease. P09-01 masih memerlukan
  sumber dan pin resmi. P10 menunggu P08 dan P09.
- Jangan arahkan simulator ke Steam, Defender, akun atau endpoint harian.
  Windows minimum dan WebView2 offline tetap di P10-08 dan P12-03.

## Riwayat P07 Steam Sharing dan akun — 30 Desember 2026

[Roadmap v1.2.11](reference/rust-migration-roadmap.html#P07) mencatat 54/97
tugas selesai, termasuk 46/89 butir port dan fondasi. P00–P06 selesai.
[Bukti dan langkah reproduksi P07](checkpoints/2026-12-30-p07-sharing.md)
menggantikan [catatan jeda](checkpoints/2026-12-29-p07-paused.md).

- P07-01, P07-02, P07-04, P07-06 dan P07-07 selesai pada fixture.
  Ketiga regresi indeks lama dan kegagalan awal panel sudah teratasi.
  Rust, Svelte, rust-anything 220/220, WebView2 P07 dan regresi P06/P05 lulus.
- P07-03 dan P07-05 terhambat. Panel menampilkan identitas terbatas, status
  verifikasi dan laporan. Aplikasi tidak mengambil atau membagikan sandi dan
  OTP akun bersama. Konfigurasi website hanya untuk autentikasi layanan.
- Keputusan berikutnya menyangkut persyaratan akses akun. Tinjau alur otorisasi
  resmi oleh pemilik melalui aplikasi Steam dengan pengguna. Perubahan kriteria
  perlu dicatat di roadmap sebelum menilai ulang dua tugas tersebut. P08 menunggu.
- Gunakan worktree Rust dan profil sementara. Jangan menjalankan probe dengan
  data harian, kredensial asli, laporan nyata atau aktivasi produksi. Sesuai
  arahan pengguna, Windows minimum dan WebView2 offline tetap di P10-08 dan P12-03.

## Riwayat P02 selesai — 27 Desember 2026

Roadmap v1.2.1 mencatat P00 8/8, P01 9/9 dan P02 7/7.
Port dan fondasi 16/89, total 24/97.
Checkpoint P02 memuat rincian, hash corpus, hasil gate dan batas host.

- nexaplay-core adalah domain murni. nexaplay-runtime memakai satu Tokio
  handle milik Tauri dengan job ID, bounded progress, cancellation kooperatif,
  worker blocking terbatas dan penolakan hasil stale. nexaplay-profile memiliki
  penulisan atomic, schema preferences, recovery corrupt, lock dan redaksi.
- Rust mereplay 278 case owner P02 dan 4 supplementary identity dari corpus
  immutable 326 case. Leaf IsSteamCategory lulus rust-anything exact 233/233.
  Tidak ada klaim bahwa seluruh 326 case sudah dipindahkan.
- Parity, Check, Debug/Release normal dan smoke agent-desktop Release lulus.
  Aplikasi memakai profile migration. Tidak ada provider, Steam, credential atau
  data produksi yang digunakan.
- Verifikasi Windows 10 1809 x64 dan WebView2 offline tetap ditunda ke P10-08,
  lalu bukti batas minimum harus dipakai pada P12-03. Jangan menanyakan VM lagi
  sebelum tahap tersebut.

## Riwayat P01-07 sebelum penjadwalan ulang — 27 Desember 2026

[Roadmap v1.1.6](reference/rust-migration-roadmap.html) mencatat P00 8/8,
P01 6/9 dan port/fondasi 6/88. **P01-07 blocked**. P02 belum dimulai.
[Checkpoint dan bukti](checkpoints/2026-12-27-p01-package.md) memuat audit
versi, perintah, hasil native, batas pengujian dan prosedur Windows minimum.

- Tauri 2.13.1, frontend dan kedua lockfile diperbarui. Skill Graphify proyek
  cocok dengan CLI 0.9.132. rust-anything tetap 5.2.0 melalui CLI.
- Windows 11 x64 lulus install/uninstall NSIS per pengguna, helper/resource
  dummy, 7 kasus platform termasuk 6 sintetis, dan tiga uji native paket akhir.
  WebView2 tidak tersedia kini menghasilkan satu dialog dan exit 1. Recovery
  dan proxy gagal siap 478/437 ms. Check, 8 tes Rust dan build normal lulus.
  Data harian 587 file identik. Gunakan agent-desktop dengan state terisolasi
  dan Close native. Jangan gunakan Computer Use atau launcher harian.
- Lanjutkan P01-07 bila ada Windows 10 1809 x64 bersih untuk uji offline tanpa
  dan dengan WebView2. Tanpa mesin itu, batch independen berikutnya **P01-08**
  memakai akun sintetis. Jangan tandai P01-07 done dari simulasi. P01-09
  juga terbuka. Pertahankan gate P01 sebelum P02.

## Riwayat P01-06 selesai — 9 Desember 2026

Instruksi aktif: selesaikan P01-06 sesuai roadmap, uji memakai **agent-desktop**,
perbarui checkpoint/HTML/handoff. Jangan gunakan Computer Use.
[Roadmap v1.1.5](reference/rust-migration-roadmap.html): P00 **8/8**, P01 **6/9**,
port/fondasi **6/88**. P01-01–06 done; gate seluruh P01 belum lulus, P02 belum dimulai.

- Startup failure ditangani dengan dialog native statis, kode backend dan exit 1;
  `run_return` mencatat cleanup/exit. Log JSONL dibatasi 256 KiB +satu file lama,
  tidak memuat path/request/config/credential. Shell tidak menunggu katalog/provider.
- Check akhir, normal Debug/Release lulus: frontend bersih, fmt, **8 tes Rust**,
  clippy all-features. Probe fault/zoom terpisah; normal binary bebas marker
  probe dan ACL tetap hanya shell_status. Tiga credential C# tidak diakses.
- **12 run native** sesuai ekspektasi, **36 snapshot valid**: resize/maximize/
  minimize/restore, Close/reopen native, tiga startup failure +recovery, reflow
  zoom 100–200%. Fixture inert 64 MiB +proxy eksternal gagal tetap siap 910 ms.
  623 file data harian identik; pemeriksaan akhir tanpa proses migration tersisa.
- **Batas:** DPI Windows fisik hanya **125%**, zoom bukan DPI. `close-app` timeout
  meninggalkan satu run aktif dan memerlukan cleanup PID terverifikasi; hasil itu
  tidak lulus/tidak termasuk 12 run. Dua Release baru dengan tombol Close native
  exit 0. Gunakan Close native +cek PID, investigasi kompatibilitas close-app
  sebelum QA rilis P13; penyebab belum dipastikan.

[Checkpoint dan bukti](checkpoints/2026-12-09-p01-lifecycle.md),
[kontrak startup/log/probe](reference/P01_SHELL_LIFECYCLE.md).
Penutupan: validator v1.1.5 /127 referensi lulus; graph kode AST-only
5485 node/12682 edge/303 komunitas diperbarui, fingerprint artifact tersimpan.
Berikutnya **P01-07**: kemasan/install, Windows/arsitektur minimum,
WebView2 tersedia/hilang/offline, resource/helper dummy dan jalur upgrade.
P01-08–09 tetap terbuka. Gunakan tools/migration.ps1/profil migration;
jangan menjalankan launcher harian atau melompat ke P02.

## Riwayat P01-05 selesai — 9 Desember 2026

Instruksi aktif: selesaikan P01-05, uji dengan **agent-desktop**, perbarui
checkpoint/HTML/handoff. Jangan gunakan Computer Use. [Roadmap v1.1.4](reference/rust-migration-roadmap.html):
P00 **8/8**, P01 **5/9**, port/fondasi **5/88** task. P01-01–P01-05 done;
gate seluruh P01 belum lulus, P02 belum dimulai.

- Normal app hanya mendaftarkan shell_status, dengan AppManifest dan permission
  lokal webview main. Handler memeriksa identitas/URL native, envelope/schema,
  tipe/field/ukuran dan mengirim DTO publik atau kode error tanpa echo.
- Loader config runtime backend opsional tersedia, tipe tanpa Debug/Serialize;
  tidak memakai literal/nilai tiga C# privat atau VITE_*. Belum ada layanan
  provider/Steam yang dihubungkan. [Kontrak dan setup](reference/P01_COMMAND_BOUNDARY.md).
- Build/check normal dan probe terpisah lulus: 7 tes Rust, frontend bersih,
  fmt/clippy all-features. Probe native **11 lokal +4 remote** lulus, termasuk
  dua canary file/Steam tanpa efek yang wajib ditolak ACL, bukan command-not-found.
- Shell normal tetap siap, navigasi/Back/Close lulus; 623 file harian tetap sama.
  Probe memakai loopback dan temp profile sintetis. Build normal membersihkan
  sisa permission generated canary; jangan ship feature/config boundary-probe.

[Checkpoint/capture dan batas verifikasi](checkpoints/2026-12-09-p01-command-boundary.md).
Penutupan: validator v1.1.4 /125 referensi, 129 tautan Markdown, fingerprint
artifact dan checksum data harian lulus; graph kode AST-only diperbarui
(5420 node/12572 edge). Tidak ada proses uji tertinggal.
Berikutnya **P01-06**: resize/DPI, close/reopen, startup-error/log dan startup
ringan secara lengkap. P01-07–P01-09 tetap terbuka; jangan melompat P02.
Gunakan helper tools/migration.ps1 dan profil migration, bukan launcher harian.

## Riwayat P01-04 selesai — 9 Desember 2026

Permintaan aktif: selesaikan P01-04, uji dengan **agent-desktop**, perbarui
checkpoint/roadmap/handoff. Jangan gunakan Computer Use. [Roadmap v1.1.3](reference/rust-migration-roadmap.html):
P00 **8/8**, P01 **4/9**, port/fondasi **4/88** task. P01-01–P01-04 `done`;
gate seluruh P01 belum lulus dan P02 belum dimulai.

- Token warna/typography/spacing dari App.xaml dan ukuran sidebar 200/68px dibawa
  ke `desktop/src/tokens.css`; SVG brand identik. Enam kerangka tujuan tersedia
  di sidebar; Games/Library/Bypass/Sharing/Settings belum terhubung ke fitur nyata.
- History native memberi Kembali/Forward, dedup halaman aktif, percabangan dan
  reload route. Focus h1 setelah navigasi, skip link, Tab/Enter/Shift+Tab dan
  tampilan compact diuji native melalui agent-desktop.
- Debug/Release serta Check (frontend 0 error/warning, fmt, 3 tes profil,
  clippy warnings-as-errors) exit 0. Release seluruh tujuan/Back lulus; Close
  Debug/Release mengakhiri proses. 623 file profil harian tetap identik.

[Checkpoint lengkap dan capture](checkpoints/2026-12-09-p01-navigation.md),
[kontrak desain/navigasi](reference/P01_NAVIGATION_SHELL.md).
Penutupan: validator v1.1.3 /123 referensi lulus, 43 snapshot native diverifikasi,
link/fingerprint tersimpan; graph kode AST-only 5368 node/12475 edge diperbarui.
Berikutnya **P01-05**: batas command/private config dan validasi payload/origin.
P01-06–P01-09 tetap terbuka. Gunakan profil migrasi dan helper `tools/migration.ps1`;
jangan menjalankan launcher harian atau melompat ke P02.

## Riwayat fondasi P01 selesai — 9 Desember 2026

Instruksi aktif pengguna: lanjutkan checkpoint, selesaikan build native/smoke
fondasi P01, lalu perbarui checkpoint, HTML dan handoff. Arahan berhenti setelah
P00 di bawah adalah riwayat yang sudah digantikan. **Gunakan skill agent-desktop
untuk otomasi desktop; jangan gunakan Computer Use**, sesuai preferensi terbaru.

[Roadmap v1.1.2](reference/rust-migration-roadmap.html): **P00 8/8**, **P01 3/9**,
port/fondasi P01–P13 **3/88** task. P01-01–P01-03 `done`; gate keseluruhan P01
belum lulus, P02 belum dimulai. [Checkpoint dan bukti](checkpoints/2026-12-09-p01-shell-foundation.md).

- Stack dipilih: Tauri 2.13, Svelte 5/TypeScript 6/Vite 8; Cargo workspace
  `crates/nexaplay-profile` + `desktop/src-tauri`, lockfile npm/Rust.
  [Keputusan platform/updater dan probe](reference/P01_SHELL_FOUNDATION.md).
- Debug/Release x64 berhasil. `tools/migration.ps1 Check` exit 0: frontend
  tanpa error/warning, fmt, 3 tes profil, clippy warnings-as-errors. Setup dari
  cwd berbeda berhasil. Rust/cargo 1.100.1 MSVC sekarang tersedia melalui helper;
  catatan lama “Cargo belum tersedia” adalah kondisi sebelum batch ini.
- Smoke native akhir memakai agent-desktop: Debug/Release status **Aplikasi siap.**,
  resize 500×680 physical px /125%, reopen dari cwd berbeda, tombol Close dan
  exit proses dua kali. Satu close-app semantic menyisakan proses tanpa window;
  hanya PID uji yang sudah diverifikasi dihentikan. Jangan mengklaim seluruh
  lifecycle lulus; P01-06 tetap terbuka.
- Root `org.nexaplay.migration` berisi sembilan direktori terpisah termasuk
  fixture Steam/plugin dan WebView2. 623 file data harian identik sebelum/sesudah.
  Belum ada service Steam/plugin/akun nyata. Source WinUI dan kredensial privat
  tidak diedit. Tidak ada port domain C#, installer/cutover atau push.

Penutupan: validator roadmap v1.1.2 /121 referensi lulus; graph kode diperbarui
AST-only (5313 node/12442 edge), HTML graph memakai community view. Tautan aktif
dan fingerprint artifact diperiksa; hasil rinci tersimpan pada checkpoint.

Berikutnya **P01-04** (token desain/navigasi/Back/fokus), lalu gate P01-05–P01-09.
Jangan melompat ke P02/Games sebelum gate P01 lengkap. Jalankan shell melalui
`tools/migration.ps1`, baca [README](../../desktop/README.md); jangan launcher harian.

## Riwayat P00 selesai — 9 Desember 2026

Instruksi aktif pengguna: selesaikan P00 bertahap, perbarui HTML/handoff, lalu
**berhenti; jangan langsung lanjut P01**. P00 kini **8/8 done**, roadmap
[v1.1.1](reference/rust-migration-roadmap.html), port **0/88**.
[Checkpoint penutupan P00](checkpoints/2026-12-09-p00-completion.md) menautkan
seluruh bukti dan batas verifikasi.

- P00-04: Release x64 offline fixture dengan profil data terpisah; 5 cold-data
  median 3670,707 ms, 5 warm-data median 3593,542 ms, peak tree RAM median sekitar
  205 MiB; CPU/first-card/DPI/fingerprint dan 8 query ×30 sampel tersimpan.
- P00-05: acceptance 31 capability/30 interface, 8 screenshot native serta
  Home/Games ukuran kedua. Capture langsung frame fixture belum membuktikan semua
  Back/dialog/cancel interactions atau layanan nyata.
- P00-06: 326 observed C# input+expected pada 12 keluarga; replay immutable dan
  57 source/fixture fingerprints lulus. [Harness](../../tools/p00/README.md)
  menggunakan template privat tersanitasi, fake HTTP/Steam dan temp roots.
- P00-07: [ambang pengguna dan cutover/rollback](reference/P00_ACCEPTANCE_AND_CUTOVER.md):
  exact behavior, startup/query p95 maksimum +10%, RAM seluruh proses +15%.
  Perangkat spek rendah tetap gate sebelum cutover; ini bukan izin cutover.
- P00-08: [ledger unit/dependency](reference/P00_UNIT_DEPENDENCY_LEDGER.md)
  memetakan end state, risiko, owner dan cara uji; pilihan frontend/crate tetap
  terbuka. Cargo/Rustup belum dipasang; belum ada scaffold/port Rust.

Verifikasi akhir: roadmap 118 referensi valid, 39 pemeriksaan browser lulus,
replay 326 kasus lulus, dan Graphify AST diperbarui (5201 node/12220 edge).

Jangan menjalankan launcher harian/profil produksi. Source shipping, private
originals dan Steam/Defender/provider nyata tidak diubah. Baca kembali roadmap,
[panduan pemeliharaan](reference/RUST_MIGRATION_ROADMAP.md) dan
[batas runtime](reference/WORKTREE_AND_CREDENTIALS.md) bila pengguna nanti
mengizinkan batch P01. Bagian di bawah merupakan riwayat sesi sebelumnya;
arahan berhenti setelah audit sudah digantikan oleh permintaan P00 ini.

## Audit roadmap setelah rust-anything — 9 Desember 2026

Pengguna meminta audit dan koreksi rencana, lalu berhenti. Urutan 14 tahap
dipertahankan; [roadmap HTML v1.1.0](reference/rust-migration-roadmap.html)
menambah P00-08 ledger unit/dependency, P01-07/P01-08/P01-09 probe awal kemasan,
bridge Sharing/dependency berisiko, dan P02-07 parity satu leaf domain sebelum
Games. Kriteria schema runtime, device/license, updater dan coverage diperjelas.
Kini 96 task: 3/8 persiapan, 0/88 port; seluruh status lama tetap. Analyzer pada
snapshot source tersanitasi berhasil tetapi WinUI salah dibaca sebagai library,
UI/tes tidak dikenali dalam scope laporan dan satu kelompok parse error; jangan
mengikuti ready/start_here/tangled secara otomatis. Cargo/Rustup tetap belum ada.
[Analisis dan sumber resmi](analysis/2026-12-09-audit-roadmap-rust-anything.md),
[bukti pemeriksaan](checkpoints/2026-12-09-audit-roadmap.md). Tidak ada scaffold,
record/bridge/port/runtime atau install dependency baru. **Berhenti setelah audit;
jangan otomatis melanjutkan implementasi.** Bila pengguna melanjutkan nanti,
mulai task P00 yang terbuka; keputusan yang sudah disetujui tetap berlaku.
Validator v1.1.0 (111 rujukan) dan 39 pemeriksaan browser lulus. Source aplikasi
tidak berubah; bukti snapshot/analyzer bukan build atau hasil parity runtime.

## Skill rust-anything global/proyek — 9 Desember 2026

Atas permintaan pengguna, skill rust-anything lengkap dipasang di global Codex
dan `.codex/skills/rust-anything` proyek, release v5.2.0 yang cocok dengan CLI
Windows pada `C:\Users\ADMIN\.local\bin\rust-anything.exe`. Kedua salinan
diverifikasi identik dengan upstream; SHA archive, CLI/version dan analyze pada
fixture C# lulus. Cargo/Rustup belum ada; `doctor` belum seluruhnya hijau dan
MCP Codex tidak didaftarkan. Gunakan CLI sebagai fallback, bukan menganggap
toolchain/registrasi sudah lengkap. [Referensi](reference/RUST_ANYTHING.md),
[checkpoint](checkpoints/2026-12-09-install-rust-anything.md).
AGENTS kini menunjuk skill dan panduan C# untuk analisis/port yang relevan.
Roadmap resmi naik ke v1.0.1 hanya untuk catatan tooling; progres port tetap 0%.
P00-04 sampai P00-07 tetap berikutnya. Tidak ada bridge/record/scaffold/runtime
atau source aplikasi yang diubah. Arahan whole-app tool dipakai sesuai target
desktop Tauri, bukan mempertahankan UI atau runtime C# secara otomatis.

## Roadmap HTML migrasi bertahap — 5 Desember 2026

Pengguna meminta rencana migrasi lengkap dalam HTML dengan diagram, inventaris
fitur/fungsi, urutan bertahap dan centang progres. Sumber resmi kini
[roadmap HTML v1.0.0](reference/rust-migration-roadmap.html); pemeliharaannya wajib
mengikuti [panduan](reference/RUST_MIGRATION_ROADMAP.md) pada setiap batch migrasi.
Status/bukti, tanggal/versi/riwayat HTML dan handoff harus diperbarui sebelum batch
ditutup. Centang browser adalah usulan lokal, bukan bukti implementasi selesai.
P00 mengunci acuan; P01–P13 bergerak dari shell/profil uji, core, Games end-to-end,
data/cache, halaman, lisensi, Sharing, Windows/helper, plugin/Add/Remove,
Online-Fix, bypass, updater/rilis hingga parity dan cutover. Port kode tetap 0%.
Langkah berikut: P00-04 baseline Release, P00-05 acceptance, P00-06 fixture dan
P00-07 ambang penerimaan; frontend Svelte masih usulan. Belum ada scaffold/port.
Analisis dan bukti: [urutan](analysis/2026-12-05-roadmap-migrasi-bertahap.md),
[checkpoint](checkpoints/2026-12-05-roadmap-migrasi-html.md). Arahan native lama
berlaku untuk baseline existing; target client akhir mengikuti klarifikasi Tauri.
Validator cakupan/tautan dan 39 pemeriksaan browser lulus; responsive 375–1440 px
serta fallback storage/cetak terverifikasi. Graphify AST diperbarui. Tidak ada
build/runtime C# baru atau port Rust pada sesi roadmap ini.

## Worktree migrasi Rust — 5 Desember 2026

Pengguna meminta main tetap dipakai untuk build/pengerjaan harian dan seluruh
migrasi bertahap terpisah. Worktree ini adalah
`D:\My Project\NEXAPLAY\Apps\NexaPlay-Rust`, branch `codex/nexaplay-rust-migration`.
Folder asli `D:\My Project\NEXAPLAY\Apps\NexaPlay` kembali pada `main`.
Analisis dan perubahan Graphify sesi dipindah setelah backup serta hash salinan
diverifikasi. Tiga source kredensial privat dan seed disalin sebagai file lokal
yang tetap di-ignore; nilai tidak dicetak/dimasukkan dokumentasi. Baca
[panduan worktree](reference/WORKTREE_AND_CREDENTIALS.md) sebelum melanjutkan,
terutama pemisahan AppData/Steam dan konfigurasi privat Rust. Belum ada commit,
push, port kode atau perubahan runtime/Steam. Catatan branch sebelumnya di bawah
adalah riwayat sebelum folder kerja dipisahkan.
Build Debug x64 di worktree Rust lulus, hash/ignore dan link baru terverifikasi.
Aplikasi/Steam tidak dijalankan. Bukti serta batas attachment chat:
[checkpoint](checkpoints/2026-12-05-worktree-kredensial.md).

## Branch migrasi Rust — 5 Desember 2026

Atas permintaan pengguna, branch lokal `codex/nexaplay-rust-migration` dibuat dari
`main` pada commit `5a55eaa13688d8617599bddcd2ab6f4b32e1cc82` dan kini aktif di
workspace utama. Semua pekerjaan migrasi bertahap berikutnya ditujukan ke branch
ini; jangan commit atau merge migrasi ke main tanpa instruksi pengguna.
Referensi main tetap pada commit yang sama. Catatan analisis/handoff dan output
Graphify lokal dari pembahasan tetap utuh, belum di-commit; perubahan uncommitted
masih milik working tree dan dapat ikut saat berpindah branch. Belum ada push atau
scaffold Tauri/Rust pada tahap penyiapan branch ini.

## Klarifikasi target bebas C# dan Tauri — 5 Desember 2026

Pengguna menegaskan seluruh C# ingin dipindahkan bertahap ke Rust; menyetujui
SQLite katalog, Python Sharing/Builder dan kontrak R2/Supabase tetap. Mengajukan
Tauri/WebView, Tokio, Reqwest, SQLite+FTS5 dan windows-rs. Rekomendasi kini mengikuti
target Tauri 2 + Rust core, dengan Svelte/TypeScript/Vite sebagai usulan frontend.
UI XAML existing tidak dapat dipakai langsung di WebView; desain/aset/perilaku
dipertahankan lewat rebuild. Hybrid WinUI/C# sebelumnya bukan target akhir lagi.
Rincian: [target Tauri](analysis/2026-12-05-target-tauri-rust.md), termasuk FTS5
effective-name/patch, Tokio blocking/cancel, helper elevated dan migrasi parity.
Supabase tetap domain lisensi; database SQLite server Sharing tidak dipindahkan.
Belum ada permintaan scaffold/port atau persetujuan frontend tertentu; tidak ada
perubahan source, dependency, benchmark, build atau deploy pada pembahasan ini.

## Usulan migrasi Rust — 5 Desember 2026

Pengguna meminta rekomendasi migrasi besar untuk desktop premium/responsif pada
perangkat spek rendah. Rekomendasi yang diajukan: WinUI 3 + C# presentation tipis +
Rust core + SQLite; helper elevated Rust on-demand, server Python/Builder/R2/
Supabase tetap terpisah. Slint menjadi kandidat jika targetnya juga menghapus .NET;
Tauri belum punya bukti lebih hemat daripada UI native existing untuk proyek ini.
Rincian, sumber resmi, kandidat blocking SQLite/UI, startup minimum 1.200 ms,
gambar/WebView, rencana parity dan benchmark ada pada
[analisis migrasi](analysis/2026-12-05-rekomendasi-migrasi-rust.md).
Status hanya usulan; belum ada persetujuan stack atau implementasi Rust, benchmark
perbandingan, perubahan source, dependency, build/deploy/rilis pada pembahasan ini.
Langkah berikutnya bila diminta adalah profiling Release dan satu prototype core.

## Pembelajaran seluruh arsitektur — 5 Desember 2026

Atas permintaan pengguna, client WinUI, database/pipeline katalog, frontend,
service Windows, lisensi, update/plugin, backend Python Steam Sharing dan feed
metadata dipetakan. Lihat [peta menyeluruh](analysis/2026-12-05-peta-arsitektur-menyeluruh.md)
dan [bukti verifikasi](checkpoints/2026-12-05-pembelajaran-arsitektur-verifikasi.md).
Build Debug x64, SelfCheck penuh dan sharing tambahan lulus; Builder 55 tes dan
backend 273 tes (272 lulus, satu Linux-only skip di Windows) lulus. Seed/master
v13 berisi 163.267 game; quick_check OK dan seluruh baris games/catalog_meta sama.
Perhatikan dua jenis manifest berbeda, lima dynamic feed saat ini, serta tabel
parity historis yang tertinggal dari source/checkpoint terbaru. Tidak ada perubahan
implementasi/deploy/rilis; GUI desktop, akun/provider nyata dan backend Supabase
belum diverifikasi live. Selanjutnya ikuti permintaan fitur pengguna dengan peta
ini sebagai navigasi, bukan klaim audit setiap baris atau seluruh produksi.

## Penataan workspace dan Graphify — 5 Desember 2026

Graphify global dan skill Codex proyek kini 0.9.126, sebelumnya 0.9.46. Backup
penuh graph/skill/config sebelum perubahan ada di .private/project-cleanup-20261205/.
Handoff ini pindah dari NexaPlay/ ke docs/ai/. Baca docs/ai/README.md untuk indeks
dan AGENTS root untuk aturan penyimpanan dokumen baru. Catatan checkpoint berada
di docs/ai/checkpoints/, analisis di docs/ai/analysis/, referensi di
docs/ai/reference/, riwayat di docs/ai/history/. README rilis/aset/fixture dan
AGENTS/CLAUDE tetap pada lokasi komponen/penemuan otomatis.
BAT harian tetap run_nexaplay.bat dan run_nexaplay_standard.bat di root. BAT mode
lokal/VPS dan tambah akun berada di scripts/launchers/, helper tetap tools/.
Folder gamehub adalah referensi opsional dan tidak diperlukan untuk build/run.
Rincian: docs/ai/checkpoints/2026-12-05-project-layout-graphify.md.

## Ketiga kelompok kredensial lokal sementara — 5 Desember 2026

Pengguna memperjelas: ketiganya, bukan hanya website. SteamSharingWebsiteSettings.cs,
SteamGuardService.cs dan TelegramAccountReportService.cs di-ignore dan dilepas
dari index Git, tetapi seluruh file/isi lokal dipertahankan. Ada template
.cs.example untuk masing-masing, dengan AccessUserName/AccessPassword,
myEmail/appPassword, BotToken/ChatId kosong. Clone baru perlu menyalin ketiganya
ke .cs dan mengisi kredensial lokal sebelum build. Jika mengedit implementasi
lokal, perbarui template dengan implementasi yang sama tanpa kredensial.
Jangan tambahkan file .cs privat tersebut kembali ke Git atau menyalin nilainya
ke graph/docs. Migrasi ke server dan rotasi ditunda. Source lama di GitHub/history
dan installer publik tidak terhapus dengan ignore; belum ada commit/push atau
perubahan VPS. Backup/bukti: .private/all-credentials-ignore-20261205/.
Build Debug x64 lulus dan hash ketiga file asli tetap identik. Ketiga template
kosong dilacak; implementasinya cocok dengan source lokal setelah sanitasi.
Audit kandidat Git termasuk graph/cache tidak menemukan email, App Password,
token bot, Chat ID atau password website yang sama; username website dikecualikan
dari pola karena mungkin sama dengan nama publik proyek. Ignore, penghapusan
source privat dan template sudah di-stage; docs/perubahan lain tidak di-stage.
Graph kode diperbarui dan node file privat dipangkas; arsip tetap dipertahankan.

## Steam Guard acak — 5 Desember 2026

Fix server sudah dipasang hanya ke nexaplay-sharing. Status kemampuan OTP dan
label sumber sebelumnya ikut mengubah revision/pemeriksaan identitas walau login
sama, menyebabkan 409 acak. sharing_db.py kini memakai platform/username/password/
linked_id dan remove/re-add; Client.code mengabaikan capability saat membandingkan
identitas, tetap menolak TOTP yang eksplisit unavailable. Jangan auto-rebind kartu,
reset revision, atau melemahkan pencocokan akun. 11 tes baru lulus; suite 273 tes
(272 pass, 1 Linux-only skip Windows). VPS health/SQLite/index/aset terverifikasi;
backup data data-9mnx46qh, kode code-2p1t9u8t di /var/backups/nexaplay-sharing.
Nginx/environment/systemd identik, proyek lain tidak dideploy. Native tidak diubah,
tidak perlu installer baru; pengguna reopen kartu sekali dan uji desktop sendiri.
Tidak ada OTP/klaim/laporan nyata atau commit/push. Rincian:
docs/ai/checkpoints/STEAM_GUARD_IDENTITY_FIX_2026-12-05.md; bukti privat ada di proyek server.

## Pop-up pembaruan ringkas — 5 Desember 2026

Pengguna menunjukkan pop-up 1.0.6 yang terlalu panjang saat menawarkan 1.1.0.
AppUpdateDialogContent menjadi renderer bersama pop-up startup dan pop-up Settings:
header singkat, bullet berkolom, spacing 5 px, wrap, scroll vertikal berbatas tinggi
jendela, pembersihan baris kosong/spasi berulang/bullet manual. Kartu Release Notes
SettingsPage.xaml tidak diubah. Build Debug x64 lulus; desktop diuji pengguna.
Manifest aktif lokal dan generated 1.1.0 kini enam poin pendek: 1.000+ akun sharing,
tab Denuvo, Steam Cloud/Achievement, plugin/restart, akun/panduan/laporan, bug fixes.
Semua field selain releaseNotes dipertahankan; dua JSON valid dan hash installer
lokal masih cocok. Tidak ada push, build installer baru atau penggantian asset.
Teks dapat diterima versi lama setelah cek update; layout baru membutuhkan rilis
aplikasi berikutnya (misal 1.1.1), jangan overwrite installer publik 1.1.0.
Rincian di release/README.md; backup/bukti: .private/update-dialog-20261205/.

## Perbaikan manifest generated 1.1.0 — 5 Desember 2026

update-stable.generated.json tadinya invalid karena seluruh release notes berupa
string multiline mentah. Kini sembilan poin terpisah, UTF-8 JSON valid dan lolos
parser Python/PowerShell. SHA-256 cocok dengan installer lokal yang diberikan
pengguna. Version/URL/hash/publishedAt/mandatory=false dipertahankan; manifest
aktif update-stable.json masih 1.0.6, tidak disalin/di-push otomatis. File generated
tetap di-ignore. Mandatory=true di kode saat ini hanya label Settings "Update wajib
tersedia"; tombol Nanti tetap ada dan belum ada enforcement. Jangan menyebutnya
force update/install otomatis. Panduan format JSON/mandatory ditambahkan ke
release/README.md. Backup lokal: .private/release-notes-fix-20261205/.

## Aturan Git sebelum push — 5 Desember 2026

`.gitignore` diperketat untuk private key/cert, environment, sesi/lisensi/cookie,
database/seed, backup, IDE/cache, build/publish, installer dan arsip generated.
Graphify tetap dilacak seluruhnya (termasuk archive/cache/memory), demikian juga
skill/hooks, source/aset, manifest update aktif, UnRAR tertanam dan fixture arsip.
73 pemeriksaan aturan lulus; tidak ada tracked-ignored atau kandidat >90 MiB.
PFX, lscache, MainWindow.xaml.bak, docs/ai/history/docs\ai\history\recovered_edits.md dan aturan personal RTK
dilepas dari index (staged deletion), tetap ada di disk; perubahan source lain
tidak distage/reset. Backup index/ignore sebelum perubahan berada di .private.

Audit ini bukan jaminan source bebas rahasia: SteamGuardService.cs,
TelegramAccountReportService.cs, dan SteamSharingWebsiteSettings.cs masih
memuat literal kredensial. Nilainya tidak dicetak/disalin ke dokumentasi.
Pencarian nilai persis yang teridentifikasi tidak menemukan salinannya pada
graphify yang diperiksa. PFX sudah ada pada riwayat commit; untrack tidak
menghapus history. Tidak ada commit/push atau rewrite history pada sesi ini.
Sebelum publikasi source, pisahkan literal kredensial dan tangani nilai/private
key yang pernah terekspos. Detail audit: .private/gitignore-audit-20261205/.

## Seed installer dan dokumentasi Builder v13 — 5 Desember 2026

Pengguna telah menerbitkan patch 12 lalu 13. Verifikasi terbaru: manifest R2 dan
lokal identik pada riwayat; master/state juga v13. Patch 11-v1 tetap dipertahankan,
patch 13 schema 2 lulus ukuran/hash. Seed installer sudah diperbarui via snapshot
SQLite dari E:\Program NexaPlay\NexaPlay Catalog Builder\output\catalog.sqlite,
163.267 game, flag lengkap, quick_check OK, dan semua baris games/catalog_meta
cocok. Build Debug x64 lulus; 55 tes Builder lulus. Feed GitHub resmi sudah memuat
category denuvo, sehingga catatan lama "belum push/preview saja" kini historis.
Path lama pada release/README.md diperbaiki; contoh rilis diseragamkan ke target
1.1.0 dari 1.0.6 dan folder kerja diperjelas. Jika Builder naik lagi, ulangi copy
seed sebelum publish/sign. Versi app/installer belum dinaikkan. Runtime pengguna,
VPS dan R2 tidak diubah pada penyalinan ini. Backup/bukti: .private/seed-refresh-20261205/.

## Tautan Discord dan draf pengumuman — 5 Desember 2026

Tautan aplikasi diperbarui menjadi https://discord.gg/85EXaPK2Yd melalui
MainWindow.DiscordInviteUrl, berlaku untuk buka/salin/fallback. API Discord
read-only mengembalikan NexaPlay ID dan expires_at=null; build Debug x64 lulus.
Dua draf ringkas (GitHub dan Discord) ada pada release/README.md. Sebut perubahan
kategori Bypass dan tab Denuvo tanpa jumlah AppID preview. Pengguna menyatakan
feed kategori sudah diperbarui lokal, belum push; jangan mengubah/mengunggahnya
tanpa instruksi. Versi app/manifest publik masih 1.0.6; 1.1.0 masih usulan dan
penyelarasan katalog pada audit tetap belum selesai. Tidak ada publikasi/kiriman.

## Audit rilis setelah 1.0.6 — 5 Desember 2026

Kode Debug/Release dan regresi penuh lulus. Jangan menyatakan seluruh publish
siap: manifest Cloudflare v11 menunjuk patches/11-v1.json (schema 1), sedangkan
Builder lokal v11 menunjuk patches/11.json (schema 2, isi/hash berbeda). Validator
Builder menolak path publik; perlu rekonsiliasi riwayat tanpa overwrite. Seed
app/installer masih katalog v7 tanpa flag klasifikasi. Migrasi fixture seed v7 →
publik v11 → kandidat v12 schema 2 berhasil, 0 perbedaan semantik dengan master.
Kandidat tetap privat; master/state/R2 tidak diubah. Feed Bypass publik belum
memakai category denuvo; 47 AppID masih preview opt-in. Race marker pembatalan
diperbaiki dan native operation menjadi 62 checks; seluruh tes Debug/Release,
44 Builder, 262 web (satu Linux-only skip), dan embed JS lulus.
Rincian: [RELEASE_READINESS_2026-12-05.md](checkpoints/RELEASE_READINESS_2026-12-05.md).

## Checkpoint terbaru — UAC di awal Mulai Bypass (5 Desember 2026)

Mulai Bypass meminta izin setelah akses lisensi lolos, sebelum konfirmasi antivirus
dan pencarian/pemilihan folder, termasuk game yang belum terdeteksi. Satu worker
menunggu callback parent dan menerima folder setelah disetujui; tidak meminta
UAC kedua. Penolakan UAC tidak membuka pemilihan folder. Pembatalan folder menutup
worker sebelum unduhan/perubahan. Cek Kesehatan tetap UAC bersyarat dan cek rilis
paksa. Build Debug x64 lulus; 61 native operation, 66 Bypass, 47 target AppID, dan
118 plugin assertion lulus memakai fixture. Uji desktop/prompt asli oleh pengguna.
Rincian: [BYPASS_EARLY_UAC_2026-12-05.md](checkpoints/BYPASS_EARLY_UAC_2026-12-05.md).

## Preferensi pesan UI — 4 Desember 2026

Sukses restart: `Berhasil Restart Steam.` di semua halaman. Semua pesan status/hasil
harus ringkas dan tidak menyebut mekanisme internal. Aturan tetap ada di AGENTS.md
root; rincian: [CONCISE_OPERATION_FEEDBACK_2026-12-03.md](checkpoints/CONCISE_OPERATION_FEEDBACK_2026-12-03.md).

## Checkpoint terbaru — Restart Steam manual pada plugin (4 Desember 2026)

Settings menaruh Restart Steam di kanan Cek Kesehatan. Toggle menyimpan perubahan
terlebih dahulu dan menampilkan pengingat restart inline; permintaan bertahan saat
aplikasi dibuka ulang. Restart memakai alur detail game dengan clear cache, spinner
di tombol, penguncian kontrol saat proses, serta hasil/error tanpa ContentDialog.
Penerapan plugin dan startup Steam memakai satu alur; UAC tetap bersyarat. Build
Debug x64, 118 assertion plugin, regresi Add Game (72 safety), dan 42 pemeriksaan
native operation lulus. Rincian:
[PLUGIN_MANUAL_RESTART_2026-12-04.md](checkpoints/PLUGIN_MANUAL_RESTART_2026-12-04.md).

## Checkpoint terbaru — kontrol plugin hitam-putih (4 Desember 2026)

NexaPlay Plugin memakai tombol power bulat. Status master, Steam Games, dan
Steam Cloud Fix memakai ON/OFF di bawah kontrol; kontrol sejajar di sisi kanan.
Ikon judul memakai SVG Lucide Plug Zap lokal dengan lisensi ISC. Resource warna
panel menggantikan aksen biru dengan putih/hitam tanpa mengganti template switch.
Guard busy/pending dan service plugin tetap digunakan. Build Debug x64 dan 104
assertion regresi plugin lulus. Rincian:
[PLUGIN_CONTROLS_UI_2026-12-04.md](checkpoints/PLUGIN_CONTROLS_UI_2026-12-04.md).

## Checkpoint terbaru — artwork Steam Sharing satu App ID (4 Desember 2026)

## Checkpoint terbaru — akun manual dan kesamaan UI (4 Desember 2026)

BAT `scripts/launchers/tambah_akun_steam_sharing.bat` meminta AppID, username, password tersembunyi,
dan kategori Denuvo/3rd-Party/Reguler. Master privat terpisah dari steam_games.json;
sumber kode otomatis website, dipetakan ke akses/order akun yang cocok, termasuk
AppID sama dan launcher tertaut. Kategori dapat berbeda per kartu. VPS sharing
sudah mendukung upsert dengan backup dan tanpa menghapus entri manual saat impor.

Renderer/ikon akun JSON dan website disamakan; Kendala dipulihkan dan dua teks
pengantar yang diminta dihapus. Desktop langsung sudah diuji dengan agent-desktop.
252 tes Linux, 36 pemeriksaan browser, self-check Debug/Release dan build Debug x64
lulus. Data/config serta service proyek VPS lain terjaga. Validasi akun nyata
masih terhalang sesi provider kedaluwarsa: perbarui Cookie sebelum memakai BAT.
Transport wizard teruji sampai CLI; tidak ada akun percobaan/OTP/laporan nyata
dibuat. Detail field, hasil tes, backup dan batas verifikasi:
[MANUAL_ACCOUNT_WIZARD_UI_2026-12-04.md](checkpoints/MANUAL_ACCOUNT_WIZARD_UI_2026-12-04.md).

Kartu website dengan AppID yang sama kini memakai poster steam_games.json yang
valid, dipilih stabil dari daftar native. Tanpa kecocokan/poster valid, alur metadata
halaman aktif tetap. Hanya PosterUrl yang disalin; kredensial, tier, proteksi, jenis
halaman dan objek akses akun website tetap. Tidak menulis feed atau SQLite dan
pencocokan tidak memicu fetch detail/gambar tambahan. Tes artwork 13 assertion,
regresi Debug dan suite Steam Sharing Release lulus; smoke Hogwarts Legacy (3
kartu identik) dan Mad Max (fallback tanpa native) lulus. Denuvo preview lokal tetap.
Rincian: [STEAM_SHARING.md](<reference/STEAM_SHARING.md>).
Tidak ada commit/push GitHub.

## Checkpoint terbaru — tab Denuvo Bypass lokal (4 Desember 2026)

Urutan Semua/Ubisoft/EA/Rockstar/PlayStation/Denuvo/Other. Parser dan listing
mengenali category=denuvo; Steam Sharing tetap terpisah. Preview kategori untuk
47 game Denuvo tanpa syarat pihak ketiga hanya ditanam dengan properti MSBuild
NexaPlayDenuvoPreview=true (Debug/Release lokal saat ini memakai opsi tersebut).
Build normal tidak menerapkan override. Feed cache dan repo data GitHub tidak
berubah; hash keduanya diverifikasi. Tes normal/preview masing-masing 17 assertion,
regresi Debug dan smoke WinUI positif/negatif lulus. Tidak ada push.
[BYPASS_DENUVO_TAB_LOCAL_2026-12-04.md](<checkpoints/BYPASS_DENUVO_TAB_LOCAL_2026-12-04.md>).

## Checkpoint terbaru — otomatisasi Steam dan UAC bersyarat (4 Desember 2026)

Koreksi terbaru menggantikan kebijakan UAC/startup plugin sebelumnya: penyiapan,
sakelar, Cek Kesehatan, Add/Remove dan Restart mencoba izin biasa dahulu; akses
benar-benar ditolak baru membuka pekerja UAC tanpa relaunch NexaPlay. Mulai Bypass
selalu UAC, menutup/menunggu Steam sebelum ekstraksi, dan restart untuk seluruh
kombinasi use_shortcut/exe_hint. Startup memperbaiki file/config/update otomatis
setelah Home siap; plugin sehat dan fitur off tidak disentuh. Sharing violation
terpisah dari permission; pembatalan UAC tidak diprompt ulang oleh startup.
Library/Settings/Detail memakai alur Restart + cache yang sama. Add Game tetap
Lua/manifest saja. Online-Fix memakai lease dan stop/restore Steam saat mutasi.
Rincian implementasi dan batas validasi:
[AUTOMATIC_STEAM_UAC_2026-12-04.md](<checkpoints/AUTOMATIC_STEAM_UAC_2026-12-04.md>).
Lokal saja, tanpa commit/push. Tes tidak mengubah Defender/Steam asli.

## Checkpoint terbaru — NexaPlay Plugin lokal (4 Desember 2026)

Settings di atas Actions: master, Steam Games, Steam Cloud Fix, Cek Kesehatan.
Startup pasif tanpa UAC; hanya penyiapan pertama dan Cek Kesehatan membuka child
elevated. Sakelar terhalang izin/Steam menjadi pending, tidak meminta UAC sendiri.
Paket dinamis memakai rilis terbaru adii83/steam-component (1.0.0 kompatibel),
cache terverifikasi, backup/rollback disk, ownership Lua, dan pelestarian CloudRedirect
hasil auto-update. Add Game saat off mengarahkan Lua ke suspended storage; manifest,
save, userdata dan depotcache tetap. Pilihan anak dipulihkan setelah master-on.
Rincian implementasi, sumber, batas trust/bootstrap, dan validasi:
[NEXAPLAY_PLUGIN.md](<reference/NEXAPLAY_PLUGIN.md>).
Tidak ada push GitHub. UAC/Defender asli tidak dijalankan otomatis dalam tes.

## Checkpoint terbaru — gate Denuvo dan detail langsung (3 Desember 2026)

Add Game non-Denuvo melewati lookup/peringatan baru. Untuk Denuvo: Bypass lebih
diprioritaskan; Steam Sharing-only (ketiga kategori) memunculkan Cek dahulu /
Lanjutkan Add Game / Batal; tanpa sumber tetap diblokir. Cek Bypass memakai hasil
yang sama dan menawarkan Buka Bypass/Add Game. Cek dahulu/Buka Bypass membuka satu
detail dengan FixEntry lengkap; duplikat akun dipilih dari urutan data yang stabil.
Target AppID berlaku hanya untuk Bypass, Steam Sharing cocok AppID langsung.
Premium/rules yang sudah ada tetap berlaku. Lookup di worker dan navigasi/dialog
di DispatcherQueue, pembatalan pada navigasi, tanpa polling/startup tambahan.
Build/regresi Debug-Release, 95 assertion kondisi, uji aturan satu CPU/heap 128 MiB
dan smoke UI Phantom Blade Zero serta F1 25 lulus. Tidak ada push/deployment.
[DENUVO_AVAILABILITY_GATE_2026-12-03.md](checkpoints/DENUVO_AVAILABILITY_GATE_2026-12-03.md).

## Checkpoint terbaru — clear cache hanya pada Restart Steam (3 Desember 2026)

Add Game tidak lagi menutup/clear cache/restart Steam; hanya menyiapkan payload
dan memasang Lua ganda/manifest. Sukses: `Game ditambahkan. Silahkan Restart Steam`.
Tombol Restart Steam menjalankan stop → clear cache/start → tunggu siap dengan
kunci operasi bersama dan dialog ringkas. Progres UI melalui DispatcherQueue;
aksi lain ditahan selama restart. Seluruh self-check Debug/Release lulus, termasuk
69 assertion Add Game safety. Smoke UI build Debug lokal berhasil. Detail:
[MANUAL_STEAM_RESTART_2026-12-03.md](checkpoints/MANUAL_STEAM_RESTART_2026-12-03.md).

## Checkpoint terbaru — pesan proses ringkas (3 Desember 2026)

Add Game, Mulai Bypass, Online-Fix, Remove dan Restart Steam kini menampilkan
status singkat: sedang memproses, berhasil, atau nama aksi gagal dengan solusi
singkat sesuai diagnostik. Progres/pembatalan tetap berfungsi. Pesan mentah
service tidak diteruskan ke UI. Mekanisme worker/API/target AppID tetap sama.
Seluruh self-check dan 23 kasus pemilihan pesan lulus; smoke navigasi build lokal
berhasil tanpa memasang game. Detail:
[CONCISE_OPERATION_FEEDBACK_2026-12-03.md](checkpoints/CONCISE_OPERATION_FEEDBACK_2026-12-03.md).

## Checkpoint terbaru — target AppID Bypass lokal (3 Desember 2026)

`fix_games.json` mendukung `target_appid` opsional. `appid` tetap identitas
katalog/paket dan API Add Game; target hanya untuk deteksi folder instalasi dan
Launch Options Mulai Bypass. Gerbang Denuvo mengenali kedua ID. Target tidak
valid ditolak, target kosong memakai AppID lama, pencarian langsung didahulukan.
Target dipertahankan pada salinan kartu/Home. Seluruh self-check dan build
Debug/Release lulus; 47 assertion target serta 58 assertion worker juga lulus
dengan satu CPU dan batas heap managed 128 MiB. Pengguna akan memperbarui JSON
GitHub sendiri; tidak ada push atau perubahan cache/feed aktif.
Rincian dan batas verifikasi:
[BYPASS_TARGET_APPID_2026-12-03.md](checkpoints/BYPASS_TARGET_APPID_2026-12-03.md).

## Checkpoint terbaru — Mulai Bypass mengikuti Tools (3 Desember 2026)

Mulai Bypass kini memakai service worker, UnRAR tertanam, ekstraksi langsung,
flag use_shortcut untuk sinkronisasi tanpa shortcut desktop, pemilihan akun aktif,
penantian Steam dan penulisan VDF atomik dengan retry. Add/Remove/Bypass memakai
kunci bersama lintas proses. Progres memakai DispatcherQueue; keluar halaman
membatalkan operasi. Build Debug/Release dan seluruh self-check lulus, termasuk
58 assertion Bypass dan uji CPU affinity 1/heap managed 128 MiB.
Rincian alur, bukti, provenance dan batas pengujian:
[BYPASS_WORKER_TOOLS_2026-12-03.md](checkpoints/BYPASS_WORKER_TOOLS_2026-12-03.md).

## Checkpoint terbaru — pesan email dan laporan akun (3 Desember 2026)

Pesan email tanpa kode disamakan. Form laporan memakai Mengirim → Selesai, dapat
ditutup tanpa kiriman ulang. Batas per akun Steam: jeda 5 menit, maksimal 3 per hari,
reset 00.00 WIB. Website menyimpan quota di server; akun JSON memakai penyimpanan
native lokal yang terpisah. Web/API sudah dideploy, data akun dan lima laporan lama
terjaga. Indeks VPS valid kini menjadi daftar resmi agar kartu yang ditarik tidak
muncul dari feed lama. Detail implementasi, cakupan quota, tes, backup dan rollback:
[STEAM_REPORT_EMAIL_FIX_2026-12-03.md](checkpoints/STEAM_REPORT_EMAIL_FIX_2026-12-03.md).

## Checkpoint terbaru — VPS dan indeks NexaPlay diperbarui (3 Desember 2026)

Pengguna telah memperbarui klaim/data. Seluruh 1.197 baris ekspor cocok dengan VPS;
database tidak diimpor ulang. Web/API VPS terbaru sudah dipasang hanya pada service
Steam Sharing. NexaPlay kini menggabungkan feed 1.078 AppID dengan indeks VPS 1.254
AppID, mencakup 176 game yang sebelumnya tidak masuk feed lokal. Build Debug x64,
self-check Debug/Release, 229 tes Linux dan pemeriksaan HTTPS lulus. Penundaan lama
sudah dicabut untuk pekerjaan ini; uji desktop tetap dilakukan pengguna.
Rincian, backup, batas verifikasi, dan rollback:
[STEAM_SHARING_VPS_REFRESH_2026-12-03.md](checkpoints/STEAM_SHARING_VPS_REFRESH_2026-12-03.md).

## Checkpoint terbaru — Add Game dua Lua dan cache Steam (3 Desember 2026)

Add Game kini memakai dua folder Lua (`config/stplug-in`, `config/lua`), manifest
`config/depotcache`, API bawaan seperti Tools dicoba dari atas, serta permintaan
Clear Download Cache dan restart setelah pemasangan berhasil. Remove/Library ikut
mengenali kedua folder. Worker, rollback file, pembatalan dan hasil dialog diuji.
Rincian implementasi, 53 assertion keselamatan, uji API nyata ke fixture, batas heap
128 MiB/1 CPU, smoke desktop dan batas klaim:
[ADD_GAME_STEAM_FLOW_2026-12-03.md](checkpoints/ADD_GAME_STEAM_FLOW_2026-12-03.md).
Masalah Steam Sharing sebelumnya tetap ditunda. Tidak ada deployment VPS/rilis publik.

## Checkpoint terbaru — masalah akses/kode ditunda (3 Desember 2026)

Pengguna sudah mengetahui penyebab dan meminta masalah ini ditunda. Penyebab versi
pengguna belum dirinci dalam chat; temuan teknis sebelumnya belum menjadi diagnosis
final. Perubahan lokal dipertahankan, tanpa investigasi/deploy lanjutan. Catatan
pesan, 75 pemetaan tanpa akun aktif, batas diagnosis, dan status tes:
[STEAM_SHARING_DEFERRED_2026-12-03.md](checkpoints/STEAM_SHARING_DEFERRED_2026-12-03.md).

## Checkpoint terbaru — diagnosis hang dan penolakan kode website

Pemeriksaan provider read-only menemukan `is_revoked=true` pada akses sampel game
712100, 2379780, 334210, meskipun snapshot katalog masih tersedia. Game yang dicoba
pengguna belum diketahui, sehingga temuan sampel tidak boleh digeneralisasi ke semua
akun. API lokal kini membedakan penolakan akses permanen dari gangguan layanan.
Belum deploy VPS atau sinkronisasi database produksi; pesan VPS masih versi lama.

Native memproses pesan WebView melalui DispatcherQueue setelah callback kembali,
dengan clone JSON dan guard generasi/browser; log ukuran pertama v1 ditambahkan.
Ini mitigasi reentrancy, belum konfirmasi hang selesai. Proses UI memang teramati
Not Responding dengan CPU tinggi; stack managed belum menunjukkan penyebab native
tepat. Uji desktop tetap dilakukan pengguna. Build normal sempat terkunci proses
15284; build Debug x64 lulus pada output privat terpisah (0 error), lalu BAT biasa membangun
output normal setelah pengguna menutup proses lama.

Rincian bukti, tes, batas diagnosis, dan tindak lanjut:
[STEAM_ACCOUNT_HANG_ANALYSIS_2026-12-02.md](<E:/MyProjectt/steam-sharing/STEAM_ACCOUNT_HANG_ANALYSIS_2026-12-02.md>).


## Checkpoint terbaru — BAT Standard dan menu utama Steam Sharing

- `run_nexaplay_standard.bat` memakai profil lisensi Debug terpisah. Kunci pengguna
  tersimpan pada file pribadi `.private/standard-license-key.txt` yang diabaikan Git.
  Aktivasi/validasi server asli dilakukan saat pengguna menjalankan BAT; agent belum
  mengaktifkan kunci asli. Jangan menyalin nilai kunci ke dokumen/output.
- File lisensi profil Standard terpisah dari profil biasa; fallback/hapus lisensi
  GameHub dimatikan untuk profil ini. BAT biasa tetap memakai profil semula. Release
  mengabaikan pilihan profil pengembangan. Status/tier tidak dipalsukan.
- Steam Sharing menjadi menu utama sejajar Bypass, dengan submenu Denuvo, 3rd-Party,
  Reguler. Tab atas tetap ada dan penanda aktif disinkronkan tanpa navigasi ganda.
- Pindah antar-submenu/tab/Back detail tetap satu kunjungan; keluar ke menu lain
  lalu masuk lagi memeriksa pop-up, mengikuti pilihan 48 jam. Standard boleh daftar,
  detail tetap Premium. Semua aturan kartu/sumber/panduan sebelumnya tetap berlaku.
- Build Debug x64 dan self-check Debug/Release lulus, termasuk 11 tes launcher,
  27 tes pengingat, serta 8 pemeriksaan struktur. Validasi BAT tanpa aktivasi lulus.
  Pengujian desktop dilakukan pengguna; perubahan lokal tanpa deploy VPS.

Rincian: [STANDARD_LAUNCHER_STEAM_MENU_2026-12-02.md](<E:/MyProjectt/steam-sharing/STANDARD_LAUNCHER_STEAM_MENU_2026-12-02.md>).

## Checkpoint — akun JSON tanpa Steam Guard

Akun `steam_games.json` dengan `dapatkan_kode=false` tetap menampilkan ikon dan tombol
Steam Guard seperti biasa. Klik menghasilkan **Tidak Diperlukan Kode Steam Guard
Untuk Mengakses Akun Ini.** sebagai informasi netral, tanpa email/IMAP/VPS, kode
palsu, tombol salin, countdown atau polling. Flag true tetap memakai email native.
Snapshot lokal memakai `code.required=false`; respons memakai `status=not_required`.
Renderer sumber web dan bundle native sudah disinkronkan; fallback native legacy
juga mengikuti pesan yang sama. Provider web unavailable tetap berbeda dari akun
tanpa Guard. Extension kompatibel dengan web existing; batch ini tidak deploy VPS.
Akses Premium, pop-up aturan 48 jam dan kartu tanpa badge tetap berlaku.
Build Debug x64, self-check Debug/Release, 34 tes browser headless dan JS legacy
lulus. Pengujian desktop langsung tetap dilakukan pengguna.

Rincian: [JSON_NO_STEAM_GUARD_2026-12-02.md](<E:/MyProjectt/steam-sharing/JSON_NO_STEAM_GUARD_2026-12-02.md>).

## Checkpoint — pop-up aturan Steam Sharing

- Panel peringatan di detail dihapus. Saat masuk ke area Steam Sharing, ContentDialog
  aturan muncul dengan pemisah judul/isi serta persetujuan wajib sudah baca.
- Lanjutkan awalnya nonaktif. Opsi opsional **Jangan tampilkan pengingat selama 2 hari**
  menyimpan waktu UTC selama 48 jam lintas restart. Tanpanya, muncul pada kunjungan
  berikutnya dari menu lain. Pindah subtab dan Back detail tidak mengulang satu kunjungan.
- Kembali/Escape tidak menyimpan pilihan. Tautan **Aturan Penggunaan** membuka baca ulang
  tanpa mereset atau memperpanjang tenggat. Pop-up Denuvo existing tetap terpisah.
- Persetujuan bukan izin akses: Standard boleh melihat daftar, tetapi semua detail
  Steam Sharing tetap Premium. Badge kartu dan filter tier tetap disembunyikan.
- Pengingat memakai ISteamSharingNoticeService, state/aturan Core, TimeProvider dan
  penyimpanan atomik lokal. Jika isi aturan berubah, naikkan CurrentVersion.
- Build final Debug x64 dan self-check Debug/Release lulus; 27 pemeriksaan pengingat
  serta 11 pemeriksaan struktur lulus. Graphify native diperbarui tanpa API/LLM.
- Pengujian desktop dilakukan pengguna; agent hanya pemeriksaan otomatis. Native saja,
  tanpa perubahan website/API/database/VPS atau installer/feed publik.

Rincian: [STEAM_SHARING_RULES_POPUP_2026-12-02.md](<E:/MyProjectt/steam-sharing/STEAM_SHARING_RULES_POPUP_2026-12-02.md>).

## Riwayat — Reguler dan panduan web, 2 Desember 2026

- Tab **Steam Sharing Akun** kini bernama **Steam Sharing Reguler**. Ini perubahan
  label tampilan; kategori internal Akun, pagination, acakan harian dan prioritas
  klasifikasi tetap. Setiap akun tetap mendapat kartu sendiri, tanpa badge Akun 1/2/3.
- Judul video **Cara Main Di Akun Sendiri Dengan Akun Sharing** memakai garis
  pemisah di bawah header. Tombol buku **Panduan Teks** di kanan membuka dialog
  native tengah dengan garis antar langkah. Judul panduan langsung memakai ikon
  buku dan garis pemisah di awal isi; Expander tetap tertutup saat awal.
- Isi **Cara Main Di Akun Sharing Langsung** dikembalikan ke tampilan web asli,
  termasuk judul **Cara Main**, kartu, jarak, serta format nomor aslinya. Tidak ada
  lagi fungsi pemangkasan judul atau override CSS khusus yang meratakan panduan.
- Web dan bundle JSON disinkronkan. Backend kode/laporan, identitas akun, dan
  gulir native tetap mengikuti mekanisme existing.
- Pengguna mengambil alih seluruh pengujian desktop langsung selanjutnya. Jangan
  mengoperasikan GUI, agent-desktop maupun Computer Use untuk smoke UI tanpa
  permintaan baru. Izin fisik terdahulu tidak menjadi alasan melanjutkan QA desktop.
  Build dan pemeriksaan otomatis tetap boleh; smoke interaksi EXE batch ini oleh pengguna.

Rincian: [REGULER_GUIDE_UI_2026-12-02.md](<E:/MyProjectt/steam-sharing/REGULER_GUIDE_UI_2026-12-02.md>).

## Riwayat 2026-12-02 — Kartu per Steam dan UI akun bersama

- Pakai `run_nexaplay.bat` biasa: Debug x64/VPS v1 dan sinkronisasi aset lokal otomatis.
- Setiap Steam/access menjadi kartu; EA/Ubisoft tertaut tetap bersama Steam. Web/JSON
  berdampingan, label Akun 1/2, tanpa dropdown. Bulk API indeks hanya membawa referensi;
  access/account dipatok per kartu dan dipertahankan saat hydration/Back/refresh.
- `account-ui.js`, CSS website yang dibekukan dan SVG dipakai VPS serta bundle native.
  JSON dilayani `INativeSharingPageService` di origin virtual, tanpa HTTP server/folder
  mapping; email dan laporan tetap native. Web tetap provider/API VPS. VM tidak I/O.
- Steam Guard native memakai DI/deadline 30 detik/off-dispatcher/cancellation; late result
  diabaikan. Uji email nyata selesai sekitar 4 detik tanpa email kode baru; tidak claim
  atau kirim laporan. Jangan menyatakan OTP baru sudah berhasil login Steam.
- Build Debug x64 dan smoke EXE; self-check Debug/Release, JS legacy, backend 226 tes,
  browser 31+10, smoke HTTPS 27+5, audit isolasi VPS 12 pemeriksaan. Lihat
  [STEAM_SHARING.md](reference/STEAM_SHARING.md) dan
  [catatan perubahan/deployment](<E:/MyProjectt/steam-sharing/SHARED_ACCOUNT_UI_2026-12-02.md>).
- Backup/artifact di proyek web `.private/backups/shared-account-ui-20261202` dan
  `.private/backups/steamguard-hang-20261201`. VPS hanya Steam Sharing; proyek lain
  tidak disentuh. Installer/version/feed/lisensi tidak diubah; Release DI masih legacy.
- Untuk edit tema kedua sumber: ubah desktop-v1 web, sync aset native, build/smoke,
  deploy desktop-v1 VPS. Mengubah website legacy saja tidak mengubah Debug v1.

## Riwayat 2026-12-01 — Debug NexaPlay terhubung ke VPS v1

- Backend v1 sudah dideploy atas permintaan pengguna. Setelah pengguna meminta
  integrasi aplikasi, website cards Debug kini memakai origin HTTPS VPS dan route
  `/app/v1/steam-sharing/{appid}` tanpa adaptor DOM legacy. Release DI tetap legacy.
- Launcher baru `scripts/launchers/run_nexaplay_vps.bat` / `tools/Run-SteamSharingVps.ps1` membuild Debug,
  menghapus manifest lokal hanya dari environment proses anak, dan memakai VPS v1.
  `-LegacyWebsite` menguji route lama; fixture `scripts/launchers/run_nexaplay_local.bat` tetap tersedia.
- `SteamSharingAppAccess.AccessId` boleh null hanya untuk pemilihan default awal VPS.
  Backend `ready` menyimpan UUID; dictionary per App ID di website source mempertahankan
  referensi saat listing dimuat ulang. Tidak ada fetch snapshot massal saat listing,
  duplikasi password ke feed, atau fallback dari UUID eksplisit yang tidak valid.
- Rules menerima origin VPS HTTPS yang tepat dan loopback fixture; Basic Auth hanya
  menjawab origin HTTPS yang sudah dipercaya, termasuk v1. Pesan dari URL awal tanpa
  access tetap diterima setelah UUID tersimpan, tanpa melonggarkan game/panel/query.
- Build Debug x64 sukses; self-check Debug/Release Steam Sharing serta JS legacy lulus.
  Native: Counter-Strike v1 akun/panduan, bantuan/Escape, scroll, Back/pencarian dan
  reopen; Persona 3 Reload panel accounts/guide dan popup bantuan bridge v1 siap.
  Tidak meminta OTP/claim atau mengirim laporan. Lihat [STEAM_SHARING.md](reference/STEAM_SHARING.md).
- Backup source/build log: proyek web `.private/backups/native-vps-v1-20261201`.
  Tidak ada perubahan VPS atau proyek server lain pada sesi integrasi native ini.
  Installer, versi aplikasi, feed GitHub dan lisensi tetap tidak diterbitkan/diubah.
  Lanjutkan penyempurnaan UI desktop-v1/native dengan menjaga kontrak v1.

## Checkpoint 2026-12-01 — Pemeriksaan seluruh alur lokal selesai

- Permintaan pengguna: periksa pencarian, tiga kategori, pagination Akun, detail,
  bantuan, video, scroll, Back, dan jalur lama; tetap lokal. Hasil:
  [LOCAL_ACCEPTANCE.md](<E:/MyProjectt/steam-sharing/LOCAL_ACCEPTANCE.md>).
- Fixture mendukung `--account-cards 70`; launcher `-AccountCards 70 -Port 8028` membuat
  70 kartu Akun tiruan di salinan sementara. Default tetap dua kartu. Database asal dan
  salinan pengembangan tidak ditambahi akun QA; hash serta integritas tetap cocok.
- Dua perbaikan hasil uji native: fallback judul/App ID dari kartu dan harga `—` bila
  metadata Game kosong; overlay video ditampilkan sebelum await inisialisasi WebView.
  Playback version membatalkan kelanjutan async lama saat ditutup/keluar halaman.
- Build Debug x64 0 error; self-check Steam Sharing dan JS legacy lulus; web: 223 tes
  (222 lulus, 1 skip khusus Linux); browser: 30 lulus, termasuk renderer legacy localhost.
  Uji EXE: pager 60/10, Back tetap halaman 2, pencarian kosong/judul/App ID, tiga tab,
  bantuan/Escape, lightbox, video benar-benar diputar dan ditutup, detail 3rd-Party,
  serta akun native Gotham Knights tanpa dokumen website. Tidak ada OTP/laporan nyata.
- Backup di proyek web `.private/backups/local-acceptance-20261201-034541` berisi data
  sebelum perubahan, snapshot kode, `data-check.json`, dan `native-qa.json`.
  Artifact browser di `.private/local-acceptance-qa/`. Server fixture ditutup setelah EXE.
- Lokal siap untuk penyempurnaan UI; rilis publik/VPS, installer/version, seed, feed GitHub,
  dan lisensi tetap ditunda. Checkpoint di bawah adalah riwayat.

## Checkpoint 2026-12-01 — Tahap 4 kartu aplikasi v1 selesai lokal

- Pengguna melanjutkan tahap 4, tetap lokal dan database salinan. Hasil lengkap:
  [LOCAL_STAGE4.md](<E:/MyProjectt/steam-sharing/LOCAL_STAGE4.md>). Tahap 5 publik ditunda.
- `scripts/launchers/run_nexaplay_local.bat` menjalankan `tools/Run-SteamSharingLocal.ps1`: build Debug,
  fixture loopback, manifest privat, EXE; tutup EXE membersihkan server/database sementara.
  Default memakai dua akun tiruan untuk App 101, Persona 3 Reload 2161700, dan Dragon Age
  Inquisition 1222690. Cari "Lokal". Mode `-UseDevelopmentData -AppId @(...)` memakai
  `.private/dev/steam-sharing.stage1.sqlite3` secara eksplisit; tombol kode/laporan mode
  tersebut dapat menghubungi layanan nyata. Sesi implementasi hanya menguji fixture.
- `FixEntry.SharingAppAccess` mempertahankan origin/access awal/pilihan terakhir melalui
  hidrasi dan navigasi; daftar lokal additive, bukan perubahan parser/feed GitHub. Akun
  ID/revisi tetap dikelola halaman/API untuk kode dan laporan. Environment manifest hanya
  dibaca Debug. Release, kartu JSON dan website existing tetap jalur sebelumnya.
- `SteamSharingWebPanel` membuka v1 lokal untuk kartu percobaan tanpa injeksi adaptor DOM.
  URL/protokol/version/App ID serta generasi browser divalidasi; Basic produksi tidak
  dikirim ke localhost. Bridge mengatur size/scroll/help/dispose. Denuvo memakai akun dan
  panduan terpisah; hero/video/Panduan Teks native tetap. Helper lama jangan dihapus.
- Build Debug x64 0 error; self-check Steam Sharing dan checks JS legacy lulus. Web: 223 tes
  (222 lulus/1 skip), browser: 26 lulus. Smoke native dua kartu Persona: test_user/TESTA dan
  second_user/TESTB, Back/search, laporan pending yang tepat, bantuan/Escape serta panduan
  diperiksa. Backup `.private/backups/stage4-20261201-030957` di proyek web.
- Tidak mengubah VPS, database asal, data rilis/seed/version, atau lisensi. Berikutnya
  tinjau UI lokal bersama pengguna; dokumentasi checkpoint lama di bawah adalah riwayat.

# AI Handoff Prompt - NexaPlay

Dokumen ini adalah checkpoint terbaru untuk AI/engineer yang melanjutkan NexaPlay.
Tujuannya: AI baru bisa langsung paham posisi terakhir tanpa user menjelaskan ulang dari awal.

Jika ada perubahan konteks besar, keputusan desain, fitur selesai, atau build result penting, update dokumen ini sebelum mengakhiri sesi.

## Checkpoint 2026-12-01 — Tahap 3 halaman aplikasi web terpisah selesai lokal

- Acuan hasil: [LOCAL_STAGE3.md](<E:/MyProjectt/steam-sharing/LOCAL_STAGE3.md>). Route `/app/v1/steam-sharing/{appid}` tersedia di kode web lokal dengan query access/panel tervalidasi. HTML/CSS/JS dan salinan logo/font di `sharing-site/desktop-v1/`, tidak mengimpor renderer/CSS website biasa. Halaman lama dan asetnya tidak diubah.
- Halaman menyediakan pemilih akses, akun/launcher, kode, laporan akun terpilih, bantuan, dan Cara Main; hero/video/Panduan Teks native tidak ditambahkan lagi. API v1 mendapat route bantuan/panduan dan laporan akun/revisi; kolom nullable access_id/account_id ditambahkan ke reports pada salinan. Kode email native tetap jalur lama, tanpa fallback otomatis.
- Bridge baru memakai protocol=nexaplay-sharing, version=1, appid, kind; ready/size/dialog-state/scroll-boundary/error/disposed serta host-state/help-request/dispose didokumentasikan. Scroll normal tidak mengirim boundary, mode host eksplisit, modal/zoom tidak dicegat, dan lifecycle membersihkan request/timer/listener.
- Tetap database salinan `.private/dev/steam-sharing.stage1.sqlite3`; snapshot tahap 3 `.private/backups/stage3-20261201-024123` di proyek web. Legacy data, hash database asal, serta HTML/CSS/JS browser lama terjaga. Integritas/foreign key baik; GET halaman/aset/API salinan HTTP 200 tanpa provider.
- Validasi: 223 tes Python (222 lulus, satu dilewati), Node syntax check, 23 pemeriksaan Chromium headless tanpa error JS, termasuk dua akses, hasil request terlambat, laporan, modal, gambar, responsive, dan bridge. Fixture memakai salinan privat sementara/provider tiruan; tidak ada OTP nyata atau pengiriman Telegram live. Packager diuji offline dengan dependency tiruan, tanpa upload.
- **EXE NexaPlay belum berubah/berpindah ke route baru.** Tahap berikutnya 4: model/referensi kartu, route/whitelist/handler bridge v1, dan kepemilikan panel native yang konsisten. Jangan memasang adaptor DOM website biasa pada halaman desktop-v1. Klien lama masih bergantung pada DOM lama. VPS, feed GitHub, installer, dan rilis publik tetap ditunda.

## Checkpoint 2026-12-01 — Tahap 2 API akun/kode web selesai lokal

- Pengguna mengizinkan API/pemetaan tahap 2 pada database salinan yang sama, tanpa VPS. Acuan aktual: [LOCAL_STAGE2.md](<E:/MyProjectt/steam-sharing/LOCAL_STAGE2.md>).
- GET `/api/app/v1/steam-sharing/{appid}` mengembalikan akses/akun/revisi/kemampuan kode dari snapshot lokal tanpa memanggil provider. POST `/api/app/v1/steam-sharing/{appid}/accesses/{access_id}/accounts/{account_id}/code` menerima hanya revision dan method; order/linked ID diselesaikan server.
- Validasi hubungan game–akses–akun dan revisi dilakukan sebelum/sesudah refresh serta sebelum hasil dikembalikan. Client provider mendapat expected_account untuk pemeriksaan terakhir sebelum POST kode. Pemilihan namespace eksplisit; sumber lain tidak jatuh ke sesi default. Email native tetap `legacy_client_required`, belum dipindahkan ke IMAP server.
- Error v1 bertipe, pending email tanpa kode palsu, pembatasan request per akun, dan no-store tersedia. Halaman/API legacy tetap tersedia. UI NexaPlay belum memakai kontrak baru; route HTML `/app/v1/...` juga belum dibuat.
- Salinan: `E:\MyProjectt\steam-sharing\.private\dev\steam-sharing.stage1.sqlite3`. Snapshot tahap 2 di `.private/backups/stage2-20261201-021753` proyek web. Database asal hash-nya tetap sama; integritas/foreign key salinan baik; jumlah baris tetap. Suite: 215 tes, 214 lulus, satu dilewati. GET salinan HTTP 200 tanpa provider; tidak ada OTP nyata, klaim, laporan, atau deploy.
- Titik lanjut: tahap 3 (halaman aplikasi dengan template/asset terpisah), lalu tahap 4 integrasi UI NexaPlay lokal. Kode native, katalog lokal NexaPlay, GitHub feed, dan VPS tidak berubah pada tahap 2.

## Checkpoint 2026-12-01 — Tahap 1 backend web selesai pada database salinan lokal

- Pengguna mengizinkan tahap 1 di `E:\MyProjectt\steam-sharing`, khusus backup, database salinan, penyimpanan multiakses, tes, dan dokumentasi. Tidak ada deploy VPS, perubahan feed, atau perubahan kode UI NexaPlay.
- Acuan hasil: [LOCAL_STAGE1.md](<E:/MyProjectt/steam-sharing/LOCAL_STAGE1.md>). Database asal web `.private/steam-sharing.sqlite3` tetap sama (hash diperiksa); salinan termigrasi `.private/dev/steam-sharing.stage1.sqlite3`; backup dan uji restore berada di `.private/backups/stage1-20261201-020750` pada proyek web.
- `sharing_db.py` menambahkan `accesses`, `game_accesses`, dan `access_accounts` dengan ID stabil/revisi akun. Impor/order refresh hanya menyinkronkan sumber default; akses sumber lain terpisah. Halaman/API legacy masih memakai `games`/`accounts` dan akses default eksplisit; UI belum menampilkan akses tambahan.
- Salinan mempertahankan 1078 game, 1088 baris akun legacy, dan 2 laporan. Struktur baru berisi 189 akses, 1078 relasi/default, dan 192 akun akses karena order bersama dapat memberi beberapa game. Integritas, foreign key, idempotence, serta restore backup lulus. Full suite: 192 tes; 191 lulus, satu dilewati; tanpa OTP nyata.
- Selanjutnya tahap 2 (API/pemetaan akun dan kode), bukan langsung route aplikasi atau deploy. `code_provider` baru metadata penyimpanan, belum adapter baru yang aktif. Gunakan `--db` salinan untuk eksperimen; launcher web lama masih menunjuk database asal dan constructor akan memigrasikannya jika dibuka dengan kode baru.
- Catatan dokumentasi dahulu di bawah merupakan riwayat keputusan yang sudah dilanjutkan oleh pengguna. Database katalog lokal NexaPlay tetap master Builder dari checkpoint terpisah; migrasi akun web tidak mengubahnya.

## Checkpoint 2026-12-01 — Rencana integrasi akun dan halaman web, dokumentasi saja

- Pengguna memilih **dokumentasi dan urutan kerja dahulu**, bukan implementasi pada sesi ini. Fokus berikutnya tetap lokal; deploy VPS dan rilis publik ditunda.
- Acuan utama berada di proyek web: [NEXAPLAY_INTEGRATION_PLAN.md](<E:/MyProjectt/steam-sharing/NEXAPLAY_INTEGRATION_PLAN.md>). README dan WEBSITE.md proyek web menautkan dokumen tersebut.
- Panduan perawatan: [NEXAPLAY_COMPATIBILITY_GUIDE.md](<E:/MyProjectt/steam-sharing/NEXAPLAY_COMPATIBILITY_GUIDE.md>) memetakan file web yang dipakai bersama, usulan template/asset aplikasi terpisah, kontrak route/API/pesan/origin, dan kapan update EXE diperlukan. Perpindahan awal memerlukan update NexaPlay; route baru di server tidak otomatis memindahkan app. Klien lama tetap bergantung pada halaman/DOM lama sampai dimigrasikan.
- Temuan aktual: backend web menyimpan satu game/satu order per App ID, dengan akun utama/launcher pada `(appid, slot)`. Kode web bergantung pada order dan akun terkait; kode native lama membaca email berdasarkan username. Username/password sama tidak cukup untuk menyamakan sumber kode.
- Urutan yang direncanakan: (1) backend lokal dengan identitas akses/akun stabil dan migrasi additive, (2) API berversi serta pemetaan sumber kode, (3) halaman aplikasi dengan template/CSS terpisah, (4) integrasi NexaPlay lokal dan regresi, (5) rilis publik nanti. Tahap implementasi belum dimulai.
- Contoh route `/app/v1/steam-sharing/{appid}` dan penanda sumber kode baru masih rancangan, belum tersedia/didukung parser. Jangan mengubah feed GitHub terlebih dahulu. Halaman aplikasi dan website dapat berbagi backend, tetapi isolasi tampilan memerlukan template/asset serta tes regresi; perubahan backend bersama tetap harus kompatibel.
- Titik lanjut: tahap 1 pada salinan database privat lokal proyek web. Tidak ada perubahan kode, database, konfigurasi aktif, atau VPS dalam batch dokumentasi ini. Database katalog runtime NexaPlay tetap memakai master Builder yang disiapkan pada checkpoint di bawah.

## Checkpoint 2026-12-01 — Local Steam Sharing catalog ready for UI work

- User scope: local development only; public release, R2 manifests/patches, app version, and bundled seed are unchanged.
- Closed NexaPlay before replacing runtime `C:\Users\ADMIN\AppData\Local\NexaPlay\Data\catalog.sqlite` with an SHA-256-verified copy of `E:\Program NexaPlay\NexaPlay Catalog Builder\output\catalog.sqlite` (catalog version 11, 163267 rows). Both sharing flags are populated: 207 Denuvo rows and 1932 third-party rows in the full master.
- Original database and any existing SQLite sidecars were backed up under `C:\Users\ADMIN\AppData\Local\NexaPlay\Data\backups\before-builder-master-20261201-000331`. `catalog.consistent.sqlite` is a standalone SQLite backup; `backup-info.json` records file hashes and source. Backup and replacement passed SQLite quick_check.
- Debug x64 build succeeded. Launched the executable under the repository's `bin\x64\Debug\...\win-x64` directory and verified Home, Steam Sharing Denuvo, and Steam Sharing 3rd-Party in the UI. The third-party tab displays Black Flag Resynced, A Way Out, Anno, Assassin's Creed, and Avatar. App left open on the third-party tab for UI development.
- Important: runtime and Builder now both report catalog version 11, but the runtime contains the full Builder data; the earlier two-game schema-1 runtime was the backup. The public 1.0.6/1.0.7 migration and schema-2 patch distribution remain deferred.

## Checkpoint 2026-11-15 — Steam Sharing 3rd-Party

- Catalog Builder membaca metadata lokal dan menyimpan `has_denuvo` serta `requires_third_party` secara terpisah. Patch schema 2 membawa hasil backfill melalui manifest yang sama.
- Steam Sharing memakai satu tab per kartu dengan prioritas 3rd-Party, Denuvo, lalu Akun. Detail tetap menunjukkan badge dan peringatan sesuai status Denuvo, termasuk untuk kartu 3rd-Party. Daftar membaca SQLite secara batch. Field `catalog` di `nexaplay_override.json` dapat mengoreksi kedua status.
- Build aplikasi yang mendukung schema 2 diperlukan sebelum patch diunggah. Cara koreksi, fallback katalog lama, dan rute tab didokumentasikan di [STEAM_SHARING.md](reference/STEAM_SHARING.md).
- Detail native di tab Denuvo menempatkan Kendala Game, Informasi Akun, Steam Guard, video, dan Panduan Teks terbuka di kiri. WebView kanan menampilkan Cara Main dengan gambar dan mengirim daftar topik bantuan ke kartu native. Klik topik membuka popup asli website dalam dialog NexaPlay. WebView untuk popup dibuat saat dibuka. Gulir memakai halaman native dan perubahan tinggi isi dibatasi per frame. App ID asal dipakai jika endpoint `/instructions` menyediakan panduan. Jika panduan kosong atau tidak dapat dimuat, pakai panduan umum Denuvo dari App ID `2161700`. Tampilan akun native memakai sumber dan command NexaPlay yang sama.

## 1. Prompt Siap Pakai Untuk AI Baru

Copy prompt ini ke AI baru:

```text
Kamu adalah AI engineer utama untuk project NexaPlay.
Gunakan bahasa Indonesia.

Sebelum mengubah kode, WAJIB baca dokumen ini berurutan:
1. NexaPlay/README.md
2. NexaPlay/AGENTS.md
3. docs/ai/reference/ONBOARDING_ZERO_TO_PARITY.md
4. docs/ai/reference/MIGRATION_PARITY_MATRIX.md
5. docs/ai/AI_HANDOFF_PROMPT.md
6. docs/ai/history/AI_HANDOFF_HOME_HISTORY.md (riwayat detail perbaikan page Home)


Lokasi project utama:
- D:\My Project\NEXAPLAY\Apps\NexaPlay\NexaPlay

Lokasi referensi GameHub:
- D:\My Project\NEXAPLAY\Apps\NexaPlay\gamehub

Tugas awal sebelum edit:
1. Ringkas pemahaman posisi terakhir NexaPlay.
2. Sebutkan halaman/fokus aktif terbaru.
3. Jalankan baseline build.

Jangan redesign semua halaman sekaligus.
Jangan mengurangi feature parity GameHub.
Jangan mengubah behavior inti tanpa alasan kuat dan tanpa cek referensi GameHub.

Jangan lupa 
Tambahkan catatan baru di atas bagian ## 10. Update Log Ringkas setiap selesai batch penting.
Format:

```text
Tanggal:
- Fokus:
- Perubahan:
- Build:
- Next:
```

```

## 2. Status Project Saat Ini

NexaPlay adalah remake native WinUI 3 dari GameHub.
Target utamanya bukan membuat aplikasi baru dari nol, tetapi menjaga feature parity GameHub dengan UI native yang lebih ringan, cepat, dan profesional.

Stack aktif:

- WinUI 3
- C#
- .NET 8
- MVVM dengan service boundary

Boundary folder:

- `Contracts/`: interface service.
- `Core/`: model, enum, constant domain.
- `Infrastructure/`: implementasi teknis service.
- `Presentation/`: XAML page, ViewModel, converter.
- `App.xaml.cs`: dependency injection composition root.

Jangan kembalikan pola lama:

- WebView sebagai UI utama.
- HTML/CSS/JS sebagai rendering utama.
- JS bridge sebagai pusat behavior aplikasi.

## 3. Fokus Aktif Terbaru

Fokus aktif sekarang:

- Game Detail UI.
- Metadata untuk detail game.
- Label `STANDARD`, `PREMIUM`, dan `DENUVO`.
- Action penting di Game Detail: `Add Game`, `Online-Fix`, `Restart Steam`.
- Dark theme hitam-putih yang clean.

Game Detail sedang dipoles bertahap, bukan redesign semua halaman.

Yang sudah diarahkan:

- Hero memakai `library_hero_2x` dengan rasio native Steam library hero 3840 x 1240.
- Hero harus crop center bila gambar melebihi frame.
- Header/title sudah diperkecil agar lebih mirip referensi GameHub/teman user.
- Top overlay memakai gradient tipis ke bawah, bukan blok hitam transparan keras.
- Section title seperti `MEDIA`, `ABOUT THE GAME`, dll diperbesar, bold, dan diberi garis vertikal kiri.
- Metadata kanan sudah memuat `APP ID`, `RELEASE DATE`, `DEVELOPER`, `PUBLISHER`, `PRICE`.
- `View on Steam` di Game Detail sudah dihapus sesuai request terakhir.
- Price di Game Detail harus dari runtime catalog/source metadata repo, terutama `price_normalized`, bukan dari API detail Steam.
- Sticky action/status bar bawah sudah mulai diterapkan agar action penting tetap terlihat saat scroll.
- Terminologi UI terbaru untuk area bypass:
  - Area `Steam Sharing` memiliki tab `Steam Sharing Denuvo` (sebelumnya Bypass) dan `Steam Sharing Akun` (update 2026-11-03).
  - Badge `AKUN STEAM` di card dan detail dihapus. Pengelompokan terbaru memakai status proteksi, bukan badge/category lama.
  - Prioritas klasifikasi terbaru: `steam_games.json.protection` boolean eksplisit > status akhir SQLite yang sama dengan Games (`COALESCE(runtime_override.protection, games.protection)`) > game tidak ditemukan masuk Akun. Pembacaan batch lokal; tanpa download detail semua game. Menggantikan implementasi awal yang membaca nilai dasar saja.
  - Kategori backend `SteamAccount`/`SteamSharing` tetap utuh untuk jenis halaman dan tutorial. Kategori tersebut tidak lagi menentukan kelompok Denuvo/Akun.
  - Route sidebar `steam-sharing` membuka Bypass; `steam-sharing-akun` membuka Akun. Filter pencarian/tier dan pemeriksaan Premium tetap berlaku pada kedua tab.
  - Warning `Perhatian: Proteksi Denuvo` hanya muncul di detail entri Steam yang teridentifikasi Denuvo, satu kali per kunjungan detail; daftar/tab tidak menampilkan warning. Tombol `Saya Mengerti`.
  - Detail sumber, format JSON, dan pemisahan jenis halaman ada di `docs/ai/reference/STEAM_SHARING.md`.
  - Update 2026-11-04 final: sumber GitHub `steam_games/appid_steam_sharing.json` masuk DynamicFeedRefreshService sebagai feed tersendiri (ETag, startup background, Settings force refresh, cache last-known-good). File prototype `steam_web_appids.json` tidak lagi menjadi sumber runtime aktif; seed hanya fallback cache kosong. Feed website tidak memicu auto-protection lama.
  - Hanya Steam Sharing Akun dipaginasi (10 baris × 3–6 kolom) dan diacak per hari lokal dengan seed stabil seperti Games. Denuvo tetap alfabetis, Denuvo/3rd Party tanpa pager. Entri hanya App ID di belakang game bernama. Pager tanpa teks halaman.
  - Indeks website hanya App ID/judul/tier/proteksi akhir; poster Akun dihidrasi per halaman. SQLite/sort awal di worker, search App ID/judul global dengan debounce/cancellation, Grid virtualized dengan bounded image decode dan recycle cleanup.
  - `UsesSteamSharingWebsite` mengalihkan bagian di bawah divider ke `SteamSharingWebPanel`; hero/metadata tetap native. Browser kini viewport-sized dengan scroll Chromium asli, komunikasi hanya saat batas header; DOM-height resize loop dihapus. Basic authentication otomatis exact origin. Detail dan batas adaptor DOM: `docs/ai/reference/STEAM_SHARING.md`.

Checkpoint 2026-11-04 — sinkronisasi dan kinerja Steam Sharing:

- GitHub availability feed live berisi 1078 ID; startup mengunduh cache 9120 bytes dan
  menyimpan ETag. Settings `Load Games` diuji langsung dan selesai tanpa kegagalan feed.
- Scope final pengguna: pagination + daily shuffle hanya Akun; Denuvo/3rd Party
  tanpa pagination, Denuvo alfabetis. App-ID-only selalu terakhir. UI pager sama
  dengan Games, tanpa teks halaman. Indeks SQLite sempit tanpa poster/genre/details.
- Native smoke: 1080 entri Steam setelah merge legacy, 211 Denuvo + 869 Akun;
  Akun 60 kartu/halaman pada 6 kolom, 15 halaman. Next, search 2651280 dari halaman 2,
  detail non-Denuvo tanpa warning, dan Back mempertahankan tab/search sudah diuji.
- Fixed viewport WebView menampilkan help/login/guide tanpa hero website. Scroll
  Chromium turun/naik, perpindahan header, modal panduan dan salin berhasil. Runtime
  sample ready 953ms pada viewport 828 logical px; ini bukan benchmark semua device.
  Semua proses browser milik NexaPlay berhenti setelah Back. Tidak ada OTP/report POST.
- CSP website menolak injected style tag tanpa nonce: gunakan CSSOM element.style,
  jangan mengembalikan style tag biasa. Browser tidak lagi setinggi dokumen/panduan.
- Debug x64, full SelfCheck dan Node embed checks lulus. Node checks memastikan
  scroll normal tidak mengirim pesan host, boundary dibatch per frame, dialog/zoom
  tidak dicegat, dan pesan dibatasi origin/App ID. Pengujian FPS pada perangkat fisik
  low-end belum dilakukan; jangan menjanjikan bebas frame drop pada semua perangkat.

Update UI Game Detail 2026-05-19:

- Label `PREMIUM`/`STANDARD`, `DENUVO`, dan aksi `Cek Bypass` dipindahkan sejajar ke strip metadata, di sisi kiri grup `APP ID`, `RELEASE DATE`, `DEVELOPER`, `PUBLISHER`, `PRICE`.
- `Cek Bypass` hanya UI placeholder untuk game berlabel Denuvo. Tampil sebagai tombol kecil berteks `CEK BYPASS` dengan ikon pencarian agar user paham ini action. Behavior/navigasi detail bypass belum dipasang.
- `Restart Steam` di sticky action bar memakai ikon refresh native, bukan emoji.
- Tab `Minimum` dan `Recommended` di `System Requirement` harus punya ukuran teks yang sama.
- Teks system requirement tidak boleh dipotong manual per karakter karena bisa memecah GPU seperti `Radeon RX 580`. Formatter cukup membersihkan HTML dan bullet, lalu biarkan WinUI wrap natural.
- Koreksi lanjutan: untuk `System Requirement`, tag `<br>` diperlakukan sebagai spasi agar hardware tidak terpecah aneh. Formatter tetap menambahkan hanging indent manual pada baris panjang supaya lanjutan bullet masuk ke dalam seperti list Word.
- Koreksi final untuk requirement: rendering sudah diganti dari satu `TextBlock` panjang menjadi `ItemsRepeater` item list. Bullet punya kolom sendiri dan teks punya kolom sendiri, sehingga wrapping lanjutan otomatis rata setelah bullet dan line height minimum/recommended memakai template yang sama.
- Section lama `SCREENSHOTS` sudah diganti menjadi `MEDIA`.
- Media section sekarang berupa carousel horizontal full-width di bawah strip label/metadata. Preview screenshot besar lama dihapus.
- Carousel media punya tombol panah kiri/kanan, hover scale ringan, dan klik gambar membuka overlay/lightbox.
- Section `TRAILERS` di Game Detail dihapus sementara dari UI sesuai arahan user. Trailer akan dibahas lagi sebagai ide terpisah nanti.
- Build sesudah batch ini berhasil dengan command MSBuild Debug x64 preview output. Sisa warning non-blocking saat build terakhir: 2 warning NU1902 `SharpCompress`.

Update engineering rule 2026-05-19:

- `AGENTS.md` sekarang memuat aturan SOLID. Untuk perubahan berikutnya, Presentation harus tetap bergantung ke `Contracts`, logic teknis masuk service, dan ViewModel tidak boleh menjadi tempat semua logic fetch/format/action.

## 4. Status Metadata Terbaru

Keputusan arsitektur metadata terbaru:

- Tidak memakai raw GitHub chunks besar sebagai source utama app runtime, karena repo bisa membesar.
- Detail game diambil on-demand dari API/service saat diperlukan.
- Catalog ringan tetap dipakai untuk field cepat dan label:
  - `appid`
  - `price_display`
  - `price_normalized`
  - `protection`

Source merge catalog ringan:

1. `steam_data.json.gz`
2. `steam_data.json`
3. `override_data.json`

Urutan override:

- `steam_data.json.gz` sebagai baseline.
- `steam_data.json` menimpa baseline jika AppID sama.
- `override_data.json` menimpa hasil akhir jika AppID sama.

Catatan protection:

- `true` berarti tampilkan Denuvo/protection.
- `false` dan `null` dari raw lama dianggap tidak perlu label Denuvo di UI.
- Selain field `protection`, AppID juga dianggap Denuvo jika muncul di salah satu sumber ini:
  - `fix_games.json`
  - `new_fix_games.json`
  - `steam_games/steam_games.json`

Contoh hasil cek sebelumnya untuk AppID `3321460`:

- `fix_games.json`: tidak ada.
- `new_fix_games.json`: ada.
- `steam_games.json`: ada.
- Maka Game Detail harus menampilkan label `DENUVO`.

Detail API/on-demand diharapkan bisa menyediakan struktur besar:

- `success`
- `source_priority`
- `fetch_status`
- `name`
- `steam_appid`
- `steamgriddb_game_id`
- `store_asset_mtime`
- `assets_count`
- `assets`
- `store_data`

Field penting yang diharapkan ada jika tersedia dari API:

- `assets.header`
- `assets.library_hero_2x`
- `assets.icon`
- `assets.background_raw`
- `assets.screenshots`
- `assets.movies`
- `assets.embedded_media`
- `store_data.about_the_game`
- `store_data.detailed_description`
- `store_data.short_description`
- `store_data.developers`
- `store_data.publishers`
- `store_data.release_date`
- `store_data.genres`
- `store_data.price_overview`

## 5. Aturan UI Wajib

Aturan utama:

1. Fitur NexaPlay harus tetap sama dengan GameHub secara behavior penting.
2. Ubah hanya tampilan atau struktur UI native, jangan ubah behavior inti tanpa alasan kuat.
3. Gaya visual harus profesional, clean, netral, dan konsisten.
4. UI tidak boleh terasa AI-generated.

Larangan UI:

- Jangan pakai emoji di UI, kecuali benar-benar lebih tepat dari ikon dan tetap satu warna.
- Jangan pakai warna campur/random.
- Jangan pakai gradient berlebihan.
- Jangan pakai style ramai, gimmick, atau dekorasi yang tidak perlu.
- Jangan pakai copywriting hiperbolik atau terlalu marketing.
- Jangan redesign semua halaman sekaligus.
- Jangan membuat komponen baru yang tidak punya fungsi jelas.

Design system sederhana:

- Dark theme fokus hitam dan putih.
- Netral dark surface yang konsisten.
- Satu warna aksen utama jika benar-benar perlu.
- Tombol utama cenderung putih.
- Tipografi rapi, hierarchy jelas, spacing stabil.
- Border dan surface depth boleh dipakai secukupnya.
- Hindari efek visual ramai.

Target desain:

- Modern tetapi enterprise-clean.
- Sidebar, topbar, dan content area rapi.
- Teks ringkas, formal, tidak alay, tidak dekoratif berlebihan.
- Visual depth secukupnya melalui border/surface level, bukan efek ramai.

## 6. Aturan Performa Wajib

Jaga performa sebagai prioritas:

- Startup harus ringan.
- Gunakan lazy loading untuk data/detail berat.
- Games list harus virtualized.
- Hindari operasi berat di UI thread.
- Detail metadata/media dipanggil saat dibutuhkan, bukan dimuat semua saat startup.
- Cache boleh dipakai, tetapi jangan membuat app menunggu download besar tanpa perlu.

Performance guardrail tambahan (wajib dipertahankan untuk fitur action seperti Add Game / Online-Fix):

- UI progress harus di-throttle (minimal perubahan persen atau interval waktu), hindari spam update per chunk kecil.
- Operasi file/network wajib jalan async + `CancellationToken` agar aksi user `Batal` responsif.
- Jangan lakukan logging verbose di loop panas; log cukup event penting: start, success, failed, cancelled.
- Jangan menaruh parse/download besar di constructor ViewModel atau startup window.
- Dialog proses harus state-driven dari ViewModel (bukan logic bisnis di code-behind) agar tidak memblok UI thread.
- Gunakan guard re-entrancy (`IsApplyingFix`, `IsAddingGame`) untuk mencegah proses ganda di AppID yang sama.

## 7. Workflow Wajib Per Batch

Kerjakan per halaman dan per batch kecil.

Urutan aman:

1. Pahami behavior dari GameHub jika fitur berkaitan parity.
2. Pilih satu area kecil.
3. Edit terbatas.
4. Build.
5. Jika error, perbaiki sampai hijau.
6. Baru lanjut batch berikutnya.
7. Update dokumen ini jika status/konteks berubah.

Build wajib:

```powershell
& 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\amd64\MSBuild.exe' `
  'D:\My Project\NEXAPLAY\Apps\NexaPlay\NexaPlay\NexaPlay.csproj' /restore /p:Configuration=Debug /p:Platform=x64
```

Jika output normal terkunci karena app sedang berjalan, gunakan output preview:

```powershell
& 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\amd64\MSBuild.exe' `
  'D:\My Project\NEXAPLAY\Apps\NexaPlay\NexaPlay\NexaPlay.csproj' /restore /p:Configuration=Debug /p:Platform=x64 /p:OutDir='D:\My Project\NEXAPLAY\Apps\NexaPlay\NexaPlay\bin\x64\Debug-preview\'
```

Jangan lanjut jika build merah.

## 8. Catatan Build Terakhir

Build terakhir yang sudah dicek:

- Command: MSBuild `Debug x64` dengan `OutDir=Debug-preview`.
- Result: `Build succeeded`.
- Error: `0`.
- Warning terakhir yang diketahui: `2`, keduanya NU1902 `SharpCompress` advisory.

Jika AI baru masuk, tetap jalankan build ulang karena state lokal bisa berubah.

## 9. File Penting yang Perlu Dicek Untuk Fokus Aktif

Metadata/catalog:

- `NexaPlay/Core/Constants/AppConstants.cs`
- `NexaPlay/Core/Models/GameEntry.cs`
- `NexaPlay/Contracts/Services/IMetadataService.cs`
- `NexaPlay/Infrastructure/Services/MetadataService.cs`
- `NexaPlay/Contracts/Services/ISteamStoreService.cs`
- `NexaPlay/Infrastructure/Services/SteamStoreService.cs`

Game Detail:

- `NexaPlay/Presentation/ViewModels/GameDetailViewModel.cs`
- `NexaPlay/Presentation/Views/Pages/GameDetailPage.xaml`
- `NexaPlay/Presentation/Views/Pages/GameDetailPage.xaml.cs`

Games/Home navigation impact:

- `NexaPlay/Presentation/ViewModels/GamesViewModel.cs`
- `NexaPlay/Presentation/Views/Pages/GamesPage.xaml`
- `NexaPlay/Presentation/Views/Pages/GamesPage.xaml.cs`
- `NexaPlay/Presentation/Views/Pages/HomePage.xaml`
- `NexaPlay/Presentation/Views/Pages/HomePage.xaml.cs`
- `NexaPlay/MainWindow.xaml`
- `NexaPlay/MainWindow.xaml.cs`

Docs:

- `NexaPlay/README.md`
- `NexaPlay/AGENTS.md`
- `docs/ai/reference/ONBOARDING_ZERO_TO_PARITY.md`
- `docs/ai/reference/MIGRATION_PARITY_MATRIX.md`
- `docs/ai/AI_HANDOFF_PROMPT.md`

  - `price_display`
  - `price_normalized`
  - `protection`

Source merge catalog ringan:

1. `steam_data.json.gz`
2. `steam_data.json`
3. `override_data.json`

Urutan override:

- `steam_data.json.gz` sebagai baseline.
- `steam_data.json` menimpa baseline jika AppID sama.
- `override_data.json` menimpa hasil akhir jika AppID sama.

Catatan protection:

- `true` berarti tampilkan Denuvo/protection.
- `false` dan `null` dari raw lama dianggap tidak perlu label Denuvo di UI.
- Selain field `protection`, AppID juga dianggap Denuvo jika muncul di salah satu sumber ini:
  - `fix_games.json`
  - `new_fix_games.json`
  - `steam_games/steam_games.json`

Contoh hasil cek sebelumnya untuk AppID `3321460`:

- `fix_games.json`: tidak ada.
- `new_fix_games.json`: ada.
- `steam_games.json`: ada.
- Maka Game Detail harus menampilkan label `DENUVO`.

Detail API/on-demand diharapkan bisa menyediakan struktur besar:

- `success`
- `source_priority`
- `fetch_status`
- `name`
- `steam_appid`
- `steamgriddb_game_id`
- `store_asset_mtime`
- `assets_count`
- `assets`
- `store_data`

Field penting yang diharapkan ada jika tersedia dari API:

- `assets.header`
- `assets.library_hero_2x`
- `assets.icon`
- `assets.background_raw`
- `assets.screenshots`
- `assets.movies`
- `assets.embedded_media`
- `store_data.about_the_game`
- `store_data.detailed_description`
- `store_data.short_description`
- `store_data.developers`
- `store_data.publishers`
- `store_data.release_date`
- `store_data.genres`
- `store_data.price_overview`

## 5. Aturan UI Wajib

Aturan utama:

1. Fitur NexaPlay harus tetap sama dengan GameHub secara behavior penting.
2. Ubah hanya tampilan atau struktur UI native, jangan ubah behavior inti tanpa alasan kuat.
3. Gaya visual harus profesional, clean, netral, dan konsisten.
4. UI tidak boleh terasa AI-generated.

Larangan UI:

- Jangan pakai emoji di UI, kecuali benar-benar lebih tepat dari ikon dan tetap satu warna.
- Jangan pakai warna campur/random.
- Jangan pakai gradient berlebihan.
- Jangan pakai style ramai, gimmick, atau dekorasi yang tidak perlu.
- Jangan pakai copywriting hiperbolik atau terlalu marketing.
- Jangan redesign semua halaman sekaligus.
- Jangan membuat komponen baru yang tidak punya fungsi jelas.

Design system sederhana:

- Dark theme fokus hitam dan putih.
- Netral dark surface yang konsisten.
- Satu warna aksen utama jika benar-benar perlu.
- Tombol utama cenderung putih.
- Tipografi rapi, hierarchy jelas, spacing stabil.
- Border dan surface depth boleh dipakai secukupnya.
- Hindari efek visual ramai.

Target desain:

- Modern tetapi enterprise-clean.
- Sidebar, topbar, dan content area rapi.
- Teks ringkas, formal, tidak alay, tidak dekoratif berlebihan.
- Visual depth secukupnya melalui border/surface level, bukan efek ramai.

## 6. Aturan Performa Wajib

Jaga performa sebagai prioritas:

- Startup harus ringan.
- Gunakan lazy loading untuk data/detail berat.
- Games list harus virtualized.
- Hindari operasi berat di UI thread.
- Detail metadata/media dipanggil saat dibutuhkan, bukan dimuat semua saat startup.
- Cache boleh dipakai, tetapi jangan membuat app menunggu download besar tanpa perlu.

Performance guardrail tambahan (wajib dipertahankan untuk fitur action seperti Add Game / Online-Fix):

- UI progress harus di-throttle (minimal perubahan persen atau interval waktu), hindari spam update per chunk kecil.
- Operasi file/network wajib jalan async + `CancellationToken` agar aksi user `Batal` responsif.
- Jangan lakukan logging verbose di loop panas; log cukup event penting: start, success, failed, cancelled.
- Jangan menaruh parse/download besar di constructor ViewModel atau startup window.
- Dialog proses harus state-driven dari ViewModel (bukan logic bisnis di code-behind) agar tidak memblok UI thread.
- Gunakan guard re-entrancy (`IsApplyingFix`, `IsAddingGame`) untuk mencegah proses ganda di AppID yang sama.

## 7. Workflow Wajib Per Batch

Kerjakan per halaman dan per batch kecil.

Urutan aman:

1. Pahami behavior dari GameHub jika fitur berkaitan parity.
2. Pilih satu area kecil.
3. Edit terbatas.
4. Build.
5. Jika error, perbaiki sampai hijau.
6. Baru lanjut batch berikutnya.
7. Update dokumen ini jika status/konteks berubah.

Build wajib:

```powershell
& 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\amd64\MSBuild.exe' `
  'D:\My Project\NEXAPLAY\Apps\NexaPlay\NexaPlay\NexaPlay.csproj' /restore /p:Configuration=Debug /p:Platform=x64
```

Jika output normal terkunci karena app sedang berjalan, gunakan output preview:

```powershell
& 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\amd64\MSBuild.exe' `
  'D:\My Project\NEXAPLAY\Apps\NexaPlay\NexaPlay\NexaPlay.csproj' /restore /p:Configuration=Debug /p:Platform=x64 /p:OutDir='D:\My Project\NEXAPLAY\Apps\NexaPlay\NexaPlay\bin\x64\Debug-preview\'
```

Jangan lanjut jika build merah.

## 8. Catatan Build Terakhir

Build terakhir yang sudah dicek:

- Command: MSBuild `Debug x64` dengan `OutDir=Debug-preview`.
- Result: `Build succeeded`.
- Error: `0`.
- Warning terakhir yang diketahui: `2`, keduanya NU1902 `SharpCompress` advisory.

Jika AI baru masuk, tetap jalankan build ulang karena state lokal bisa berubah.

## 9. File Penting yang Perlu Dicek Untuk Fokus Aktif

Metadata/catalog:

- `NexaPlay/Core/Constants/AppConstants.cs`
- `NexaPlay/Core/Models/GameEntry.cs`
- `NexaPlay/Contracts/Services/IMetadataService.cs`
- `NexaPlay/Infrastructure/Services/MetadataService.cs`
- `NexaPlay/Contracts/Services/ISteamStoreService.cs`
- `NexaPlay/Infrastructure/Services/SteamStoreService.cs`

Game Detail:

- `NexaPlay/Presentation/ViewModels/GameDetailViewModel.cs`
- `NexaPlay/Presentation/Views/Pages/GameDetailPage.xaml`
- `NexaPlay/Presentation/Views/Pages/GameDetailPage.xaml.cs`

Games/Home navigation impact:

- `NexaPlay/Presentation/ViewModels/GamesViewModel.cs`
- `NexaPlay/Presentation/Views/Pages/GamesPage.xaml`
- `NexaPlay/Presentation/Views/Pages/GamesPage.xaml.cs`
- `NexaPlay/Presentation/Views/Pages/HomePage.xaml`
- `NexaPlay/Presentation/Views/Pages/HomePage.xaml.cs`
- `NexaPlay/MainWindow.xaml`
- `NexaPlay/MainWindow.xaml.cs`

Docs:

- `NexaPlay/README.md`
- `NexaPlay/AGENTS.md`
- `docs/ai/reference/ONBOARDING_ZERO_TO_PARITY.md`
- `docs/ai/reference/MIGRATION_PARITY_MATRIX.md`
- `docs/ai/AI_HANDOFF_PROMPT.md`


Tanggal: 2026-06-07
- Fokus: Hardening startup license activation setelah repro crash first-run pasca banned.
- Perubahan: Jalur startup lisensi di `MainWindow` kini dibungkus fallback agar exception tidak langsung membunuh window; `LicenseService.LoadAsync()` dipindah ke background thread dan diberi catch+fallback result; `LicenseStore.Load()` tidak lagi memakai `JsonSerializer.Deserialize<StoredLicense>` untuk path baca startup, tetapi parse manual via `JsonDocument` sambil tetap menjaga AES parity dan trace log.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` pending setelah patch ini.
- Next: Rebuild lalu repro skenario aktivasi -> banned -> tutup app -> run pertama untuk memastikan crash berubah menjadi fallback/activation overlay dan log menulis exception lengkap bila masih ada.

Tanggal: 2026-06-07
- Fokus: Koreksi guard card premium pada tab Steam Sharing.
- Perubahan: `BypassGamesPage` guard klik card premium sekarang mengacu ke tab aktif `steam-sharing`, bukan enum item `Category` saja, karena data `_steamGames` di katalog Akun Steam bisa tetap lolos walau card sedang dibuka dari tab Steam Sharing.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Re-test klik card premium di tab Steam Sharing dengan license Standard untuk memastikan langsung muncul dialog dan tidak membuka `BypassGameDetailPage`.

Tanggal: 2026-06-07
- Fokus: Premium gating parity untuk action detail dan card Akun Steam premium.
- Perubahan: `GameDetail` kini memblok `Add Game` premium untuk license Standard; `BypassGameDetail` memblok `Mulai Proses Bypass` premium; `BypassGamesPage` memblok klik card `steam-sharing` premium langsung dari card. Semua blokir memakai copy parity GameHub (`Fitur Premium` / `Upgrade Ke Premium Dulu, Ya, Untuk Buka Fitur Ini 😁`) lewat dialog dark rounded reusable.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Smoke test 3 skenario: Standard klik `Add Game` game premium, Standard klik `Mulai Proses Bypass` premium, Standard klik card `steam-sharing` premium.

Tanggal: 2026-06-08
- Fokus: Sinkronisasi sumber label premium antara Home, Bypass card, dan Bypass detail.
- Perubahan: `BypassGameDetailViewModel` tidak lagi memprioritaskan `Game.IsPremium` untuk badge/action bypass jika `BypassEntry` tersedia; detail bypass sekarang mengikuti flag premium yang sama dengan card bypass/GameHub. `HomeViewModel` section `New Bypass Games` juga sekarang mencoba mewarisi `premium`, `category`, dan field bypass lain dari katalog bypass lebih dulu sebelum fallback ke metadata umum. Jalur `Home > Popular Games` disamakan lagi ke snapshot katalog yang sama dengan `Games` page, lalu setiap item di-clone dari snapshot itu agar label premium/standard mengikuti sumber yang sama dan tidak melenceng karena object metadata referensi yang berubah.
- Build: `MSBuild Debug x64 /p:OutDir=Debug-preview` sukses (`0 Error(s)`, `0 Warning(s)`). Build normal sempat tertahan lock `NexaPlay.exe` aktif.
- Next: build ulang lalu validasi dua skenario utama: card 3rd-party/steam-sharing standard tidak berubah premium saat masuk detail bypass, dan section `New Bypass Games` di Home tidak lagi berbeda label dengan sumber bypass yang sama.

Tanggal: 2026-06-08
- Fokus: Memperjelas CTA Home untuk navigasi cepat ke Bypass 3rd Party dan Games.
- Perubahan: CTA header `New Bypass Games` di `HomePage` diubah menjadi `Lihat Bypass` dengan panah dan underline, lalu diarahkan ke `BypassGamesPage` dengan parameter `all` agar masuk ke katalog 3rd Party. CTA header `Popular Games` dipoles dengan pola visual yang sama dan diarahkan ke `GamesPage`.
- Build: `MSBuild Debug x64 /p:OutDir=Debug-preview` sukses (`0 Error(s)`, `8 Warning(s)` nullability lama di `BypassGameDetailViewModel`).
- Next: Smoke test klik CTA `Lihat Bypass` dan `Jelajahi Games` langsung dari Home untuk verifikasi arah navigasi dan rasa visual tombol.

Tanggal: 2026-06-08
- Fokus: Wiring hero `View Bypass` di Home ke detail bypass yang sesuai + cleanup warning nullability.
- Perubahan: Tombol hero `View Bypass` pada `New Bypass Games` sekarang menerima `FixEntry` aktif dari carousel, hover text berubah putih tanpa warna cyan default, dan klik langsung menavigasi ke `BypassGameDetailPage` dengan payload `(AppId, FixEntry)` agar game bypass yang sesuai tetap terbuka baik kategori Steam maupun 3rd Party. `BypassGameDetailViewModel.StartBypassGameAsync()` juga dirapikan memakai local snapshot `bypassEntry/game` untuk menghapus warning nullability tanpa mengubah guard premium/standard yang sudah ada.
- Build: `MSBuild Debug x64 /p:OutDir=Debug-preview` sukses (`0 Error(s)`, `0 Warning(s)`).
- Next: Smoke test dari Home hero untuk dua skenario: item Steam Account membuka detail Akun Steam yang tepat, dan item 3rd Party membuka detail bypass 3rd Party yang tepat sambil mempertahankan gate action premium yang lama.

Tanggal: 2026-06-08
- Fokus: Final fix hover warna CTA hero `View Bypass` di Home.
- Perubahan: CTA hero `View Bypass` diganti dari `HyperlinkButton` ke `Border + TextBlock` custom karena visual state bawaan `HyperlinkButton` masih memaksa warna biru saat hover. Hover sekarang benar-benar mengubah teks menjadi putih dan tetap mempertahankan navigasi ke `BypassGameDetailPage` lewat payload `FixEntry` aktif.
- Build: `MSBuild Debug x64 /p:OutDir=Debug-preview` sukses (`0 Error(s)`, `0 Warning(s)`).
- Next: Validasi runtime hover CTA hero bahwa teks tidak lagi biru dan klik tetap membuka detail bypass item carousel aktif.

Tanggal: 2026-06-08
- Fokus: Menutup celah premium `steam-type` dari tombol hero `View Bypass` di Home.
- Perubahan: `HomePage` sekarang memakai guard lisensi yang sama seperti card `steam-sharing` di `BypassGamesPage` sebelum membuka `BypassGameDetailPage` dari hero `View Bypass`. Item `IsSteamType && IsPremium` kini diblok untuk license Standard/invalid dengan dialog parity yang sama, sementara item non-steam tetap boleh masuk ke detail bypass.
- Build: `MSBuild Debug x64 /p:OutDir=Debug-preview` sukses (`0 Error(s)`, `0 Warning(s)`).
- Next: Re-test dua skenario dari hero Home: game premium steam-type harus diblok untuk Standard, sedangkan game premium/non-premium 3rd Party tetap boleh membuka `BypassGameDetailPage`.

Tanggal: 2026-06-10
- Fokus: Menjadikan `Clear Data` di Settings sebagai reset pabrik sungguhan sampai akar cache.
- Perubahan: `SettingsViewModel.ClearAllDataAndRestartAsync()` tidak lagi hanya menghapus sebagian file (`runtime_catalog_sources`, `license.dat`, `applied_state.json`, `github_raw_full.json`). Sekarang app membuat skrip cleanup sementara yang menunggu proses NexaPlay benar-benar keluar, lalu menghapus seluruh folder `%LOCALAPPDATA%\\NexaPlay` termasuk cache metadata/detail, log, state update, device cache, override cache, tutorial cache, dan folder download update, kemudian menjalankan NexaPlay kembali dari executable yang sama.
- Build: `MSBuild Debug x64` perlu diverifikasi setelah patch ini.
- Next: Uji runtime tombol `Clear Data` dari Settings untuk memastikan setelah restart semua state lokal benar-benar kosong dan aplikasi kembali seperti first run.

Tanggal: 2026-06-11
- Fokus: Mengalihkan endpoint metadata detail dari URL public `r2.dev` ke custom domain sendiri agar stabil untuk user.
- Perubahan: `SteamStoreService.cs` sekarang memakai base URL `https://meta.nexaplaymetadata.online/Metadata` untuk semua request detail `/{appId}.json`, menggantikan endpoint public bucket lama `pub-...r2.dev` yang sebelumnya terindikasi terkena redirect/filter jaringan.
- Build: `MSBuild Debug x64` perlu diverifikasi setelah patch ini.
- Next: Validasi runtime `GameDetail` / enrichment cover dengan beberapa appid sample dan pastikan request detail baru tidak lagi jatuh ke redirect `internet-positif.info`.

Tanggal: 2026-06-11
- Fokus: Mengembalikan prefetch cover card per halaman di `Home` dan `Games`, plus reset scroll ke atas saat ganti pagination `Games`.
- Perubahan: `HomeViewModel` sekarang menyiapkan cover card batch yang sedang tampil sebelum dirender, lalu memprefetch hanya batch `Load More` berikutnya ke cache card populer; tidak lagi sekadar memanaskan `GetDetailAsync()` tanpa menyiapkan card hasilnya. `GamesViewModel` sekarang membangun card page aktif dengan cover yang sudah dipersiapkan, lalu memprefetch hanya page berikutnya ke `_cardCache` agar transisi `page 1 -> 2 -> 3` lebih siap. `GamesPage.xaml.cs` juga sekarang memaksa `ScrollViewer` kembali ke atas setiap `CurrentPageLabel` berubah, supaya setelah klik pagination user kembali ke top list dan tidak mudah spam tombol `Next` dari posisi bawah.
- Build: `MSBuild Debug x64` perlu diverifikasi setelah patch ini.
- Next: Uji runtime `Home` (`Load More`) dan `Games` (`1 -> 2 -> 3`) untuk memastikan cover page berikutnya sudah siap lebih cepat dan pagination `Games` selalu balik ke atas.

Tanggal: 2026-06-11
- Fokus: Startup overlay kini menunggu preload card awal Home dan Games, plus prefetch Games diperpanjang agar halaman berikutnya lebih siap.
- Perubahan: `HomeViewModel` dan `GamesViewModel` dijadikan singleton + load-guard agar preload startup memakai instance yang sama dengan page. `MainWindow` sekarang memanggil preload Home dan Games saat `StartupOverlay` masih aktif. Prefetch Games dinaikkan menjadi 2 halaman ke depan tetap khusus cover card.
- Build: Debug x64 lulus setelah perubahan startup/preload.
- Next: Uji runtime apakah Home pertama, Games page 1, dan transisi ke page 2-3 sudah terasa siap tanpa fetch telat.

Tanggal: 2026-06-11
- Fokus: Penyempurnaan copywriting pada startup overlay agar tampil lebih profesional.
- Perubahan: Teks judul dan status pada proses inisialisasi startup diperhalus, termasuk tahap koneksi data, pemuatan basis data, persiapan beranda, dan katalog game.
- Build: Debug x64 lulus setelah penyesuaian teks.
- Next: Review kembali seluruh teks status lain di aplikasi bila ingin diseragamkan ke tone profesional yang sama.

Tanggal: 2026-06-11
- Fokus: Respons search dan filter pada Games page dibuat lebih cepat terasa, dengan validasi minimal karakter dan loading state yang lebih jelas.
- Perubahan: Search Games kini baru aktif mulai 3 karakter dan menampilkan hint kecil di bawah kolom input saat belum memenuhi batas. Proses search/filter sekarang langsung memunculkan loading overlay, perhitungan filter dipindahkan ke background task, dan rendering hasil listing dipercepat dengan cover card saja tanpa fetch detail store tambahan.
- Build: Menunggu verifikasi ulang jika executable tidak sedang terkunci oleh app yang masih berjalan.
- Next: Uji runtime pada search pendek, pencarian normal, kombinasi filter, dan perpindahan halaman setelah hasil filter terpasang.

Tanggal: 2026-06-11
- Fokus: Integrasi cover enrichment ringan untuk surface `Home` dan `Games` memakai index `library_capsule.json.gz`.
- Perubahan: Menambahkan `IGameCoverIndexService` + `GameCoverIndexService` untuk download/cache/parse index cover ringan dari repo override; prioritas cover list sekarang `nexaplay_override.json` -> `library_capsule.json.gz` -> fallback metadata/header lama; `HomeViewModel` dan `GamesViewModel` diperbarui agar listing card tidak lagi bergantung ke fetch detail besar per AppID hanya untuk cover.
- Build: Pending setelah patch batch ini.
- Next: Build verifikasi lalu uji runtime `Home` dan `Games` untuk memastikan cover dari index baru tampil konsisten tanpa regresi fallback.

Tanggal: 2026-06-11
- Fokus: Memasukkan `library_capsule.json.gz` ke warmup startup resmi dan sinkronisasi pembersihan cache dari Settings.
- Perubahan: `MainWindow` sekarang memanaskan cover index `library_capsule.json.gz` saat `StartupOverlay` masih aktif, sehingga cover list `Home` dan `Games` sudah siap lebih awal tanpa fetch per-AppID; `SettingsViewModel.ClearMetadataCacheAsync()` juga ikut menghapus cache `GameCoverIndexService` agar reset data dari Settings membersihkan sumber cover ringan ini.
- Build: Pending setelah patch batch ini.
- Next: Build verifikasi lalu uji runtime first-run dan warm-run untuk memastikan startup tetap halus, cover list tampil lebih konsisten, dan tombol clear cache benar-benar membersihkan index cover.

Tanggal: 2026-06-11
- Fokus: Menjadikan preload cover benar-benar siap tampil dengan cache file gambar lokal, bukan hanya cache URL.
- Perubahan: Menambahkan `ICoverImageCacheService` + `CoverImageCacheService` untuk mengunduh file cover nyata ke cache disk lokal; `HomeViewModel` dan `GamesViewModel` kini menyimpan hasil cover card ke path file lokal saat preload/warmup berjalan; helper image di `HomePage` dan `GamesPage` diperluas agar menerima URI `file://` / path lokal sehingga card bisa tampil dari cache lokal ketika startup selesai.
- Build: Pending setelah patch batch ini.
- Next: Build verifikasi lalu uji runtime first-run agar memastikan page awal benar-benar muncul dengan cover yang sudah siap tampil, serta prefetch batch berikutnya tetap jalan tanpa membuat startup terlalu berat.

Tanggal: 2026-08-16
- Fokus: Inisialisasi panduan operasional Claude Code untuk root repository.
- Perubahan: Menambahkan `CLAUDE.md` di root dengan urutan onboarding wajib, command build/run/release yang terverifikasi, status aktual test/lint, serta ringkasan arsitektur DI, startup, navigation contract, metadata/cache, dan flow game/bypass. Tidak ada kode aplikasi atau behavior parity yang diubah.
- Build: Baseline MSBuild `Debug x64` sukses (`exit 0`; restore up-to-date).
- Next: Gunakan `CLAUDE.md` sebagai entry point sesi berikutnya; tetap lakukan smoke test runtime saat batch menyentuh UI atau behavior.

Tanggal: 2026-08-16
- Fokus: Port flow `Laporkan Akun` Steam dari WhatsApp ke Telegram mengikuti behavior GameHub.
- Perubahan: Menambahkan service native Telegram untuk kategori Steam Account dan Steam Sharing, format pesan legacy, limit dua laporan sukses per AppID per tanggal UTC yang dipersistenkan di `%LOCALAPPDATA%\NexaPlay`, dialog hasil native, serta loading/disable state pada tombol. Counter hanya bertambah setelah Telegram mengembalikan `ok=true`; log dan dialog kegagalan tidak memuat kredensial akun maupun detail request.
- Build: MSBuild `Debug x64` ke output terpisah `Debug-telegram` sukses; source-contract 12/12 lulus; startup smoke test bertahan hidup selama 8 detik tanpa memicu request Telegram.
- Next: Uji manual tombol laporan pada akun staging/izin admin bila ingin memvalidasi pengiriman end-to-end, lalu rotasi token bot legacy yang pernah tersimpan di source GameHub.

Tanggal: 2026-08-16
- Fokus: Menambahkan akses Discord dan menyinkronkan informasi versi/lisensi pada footer sidebar.
- Perubahan: Sidebar kini memiliki tombol `Join Discord` dengan ikon Discord; dialog menyediakan redirect melalui default URI handler dan link read-only yang dapat disalin, termasuk fallback copy saat redirect gagal. Footer mengambil versi dari `AppConstants.AppVersion`, menghapus label Windows, dan menampilkan badge `STANDARD`/`PREMIUM` dari paket lisensi yang dimuat, divalidasi, atau baru diaktivasi.
- Build: Source-contract 8/8 dan fallback check lulus; MSBuild `Debug x64` ke `Debug-shell` sukses; startup smoke test bertahan hidup selama 8 detik tanpa memanggil redirect Discord.
- Next: Uji manual `Buka Discord` dan `Salin Link`, lalu konfirmasi badge pada masing-masing license Standard dan Premium.

Tanggal: 2026-08-16
- Fokus: Memperbaiki regresi WebView2 dan taskbar icon yang hanya muncul pada installed Release serta mengamankan target signing.
- Perubahan: Kedua detail page kini memakai shared WebView2 environment di `%LOCALAPPDATA%\NexaPlay\WebView2` dan mencatat tipe kegagalan tanpa data sensitif; `sign-build.ps1` hanya menandatangani `NexaPlay.exe`/`NexaPlay.dll`; panduan release mewajibkan clean `bin`/`obj` dan pemeriksaan embedded icon sebelum signing.
- Build: Source-contract 10/10 lulus, MSBuild `Debug x64` lulus, clean self-contained Release publish lulus, dan hash render embedded icon `NexaPlay.exe` identik dengan `Assets\Icons\app.ico`. Signing dan Inno Setup tidak dijalankan.
- Next: Smoke test installed build baru pada Game Detail dan tutorial Bypass, lalu lanjut signing/installer hanya setelah hasil runtime tervalidasi.

Tanggal: 2026-08-16
- Fokus: Mengunci update Steam setelah seluruh flow bypass 3rd-party selesai.
- Perubahan: Finalizer Steam kini selalu dipanggil untuk kategori non-Steam termasuk Aktivasi Offline; program menemukan exact `appmanifest_<AppID>.acf` melalui semua path di `libraryfolders.vdf`, menutup Steam sekali, memasang launch option bila tersedia, mempertahankan atribut file lain saat menambahkan `ReadOnly`, memverifikasi hasil, lalu mencoba menjalankan Steam kembali dari `finally`. Kegagalan manifest/launch option tidak membatalkan file bypass yang sudah terpasang dan ditampilkan sebagai peringatan.
- Build: Source-contract 9/9, fault-isolation check, dan warning-flow check lulus; MSBuild `Debug x64` ke `Debug-manifest-lock` sukses. Steam asli dan manifest pengguna tidak disentuh saat verifikasi.
- Next: Uji manual satu game tanpa launch option dan satu game dengan `UseShortcut+ExeHint`, lalu cek Properties `appmanifest_<AppID>.acf` dan pastikan Steam kembali berjalan.

Tanggal: 2026-08-16
- Fokus: Melokalkan peringatan saat flow bypass dijalankan tanpa hak Administrator.
- Perubahan: Sebelum menambah folder game ke pengecualian Windows Defender, ViewModel memeriksa elevasi proses dan menghentikan flow dengan judul `Perlu Izin Administrator` serta instruksi Indonesia yang ringkas. Raw output PowerShell/Windows tidak lagi diteruskan ke dialog; kegagalan teknis memakai pesan Indonesia generik dan log hanya menyimpan tipe/exit code.
- Build: Source-contract 5/5 lulus; MSBuild `Debug x64` ke `Debug-admin-warning` sukses.
- Next: Jalankan NexaPlay tanpa Administrator dan tekan Mulai Bypass untuk memverifikasi dialog, lalu ulangi sebagai Administrator untuk memastikan flow exclusion tetap berjalan.

Tanggal: 2026-08-16
- Fokus: Mempertahankan ReadOnly app manifest setelah Steam atau Windows dijalankan ulang.
- Perubahan: Root cause runtime menunjukkan Steam melepas ReadOnly saat startup. Finalizer kini merekam AppID terkelola di `%LOCALAPPDATA%\NexaPlay\managed_appmanifests.json`, menjalankan Steam, menunggu startup secara terbatas, lalu memasang/verifikasi ReadOnly. Saat NexaPlay dibuka, seluruh AppID terkelola diperiksa dan ReadOnly yang hilang dipulihkan tanpa restart Steam; missing/access failure non-fatal dan hanya dicatat aman di log.
- Build: Source-contract 9/9 dan recovery-registration check lulus; MSBuild `Debug x64` ke `Debug-manifest-recovery` sukses. Tidak ada Steam/manifest tambahan yang diubah oleh verifikasi build.
- Next: Jalankan bypass ulang satu kali untuk mendaftarkan AppID, lalu uji restart Steam/Windows dan buka NexaPlay kembali untuk memastikan ReadOnly dipulihkan otomatis.

Tanggal: 2026-08-16
- Fokus: Menstabilkan pemulihan ReadOnly yang masih hilang setelah NexaPlay dibuka ulang.
- Perubahan: Bukti runtime menunjukkan AppID `1225560` sudah tersimpan tetapi pemulihan startup satu kali tidak menjamin keadaan akhir karena Steam masih dapat mengganti manifest. Recovery kini berjalan non-blocking, memeriksa dan memulihkan ulang secara terbatas sebanyak 4 kali selama 90 detik, serta mencatat loaded/found/already-restored/final verification secara aman. Pesan sukses bypass kini hanya menyatakan proses berhasil dan game siap dijalankan tanpa klaim penguncian update.
- Build: Source-contract 6/6 lulus; MSBuild `Debug x64` ke `Debug-manifest-stability` sukses. Build tidak menjalankan Steam atau mengubah manifest pengguna.
- Next: Jalankan build terbaru sebagai Administrator, biarkan NexaPlay terbuka minimal 90 detik, lalu pastikan `appmanifest_1225560.acf` beratribut ReadOnly dan cek log `Restore manifest verified appid=1225560 readonly=True`.

Tanggal: 17 Agustus 2026
- Fokus: Fast Catalog Refresh — lazy R2 library_capsule fallback, catalog hot-reload, fast Clear Cache, deterministic GZIP generator
- Perubahan:
  - Shared `IListingCoverResolver` untuk Games dan Home Popular: prioritas override → cover index → runtime capsule → lazy R2 (bounded 4 concurrency, 512-entry session cache) → header → NO CONTENT. Bypass Games, Bypass Detail, dan Library **tidak disentuh**.
  - `CoverImageCacheService`: per-destination single-flight via `ConcurrentDictionary<string, Lazy<Task>>`, 60s internal timeout, atomic `File.Move` dengan GUID temp files.
  - `ICatalogRefreshState` singleton lock-free generation counter. Home/Games `ReloadCatalogAsync()` via serialized `CatalogLoadCoordinator` (SemaphoreSlim(1,1), generation capture under gate).
  - Games filter cache: schema-1 `CatalogCacheEnvelope<T>` dengan source revision (file name+length+UTC ticks), atomic write.
  - `GameCoverIndexService.RefreshAsync()`: validated atomic publication via `GameCoverIndexFile.PublishValidatedAsync` — corrupt candidate rejected before replacing valid source.
  - Settings Load Games: override refresh → cover index refresh → dynamic source rebuild → popular/new-fix refresh → bypass refresh → generation advance → resolver clear → Home/Games explicit reload.
  - Clear Cache: MetadataService retains source catalogs (only derived files deleted); CoverImageCacheService dan SteamStoreService menggunakan rename-to-tombstone + background delete untuk kecepatan instan; generation advance + resolver + ViewModel invalidation.
  - Generator `collect_library_capsule.py`: deterministic GZIP output dengan `mtime=0`, readback verification.
- Build: Debug x64 `Build succeeded. 0 Warning(s) 0 Error(s)`. Self-check 6 cover priority scenarios + zero hot-path allocations + generation monotonic + cache revision + safe cover publication + serialized reload.
- Next: Smoke test runtime — Home, Games, Settings Load Games/Clear Cache, navigasi sidebar. Merge branch ke main setelah review.

Tanggal: 17 Agustus 2026
- Fokus: Additive New Games Catalog dari AppID tipis ke metadata R2.
- Perubahan:
  - `new_games.json` di repo Nexaplay-Metadata-Override menjadi daftar AppID tambahan yang otoritatif; AppID yang sudah ada pada katalog Steam utama tidak di-fetch dan tidak ditimpa.
  - Metadata AppID yang belum ada dimaterialisasi dari R2 hanya ketika pengguna menekan Load Games, dengan maksimum 4 request bersamaan dan timeout internal 30 detik. Startup, Home, dan Games tetap local-first tanpa loop R2.
  - Hasil ringan dipublikasikan atomik ke `new_games_catalog.json`; file daftar, ETag, dan snapshot lokal bertahan saat Clear Cache. Valid daftar kosong menghapus seluruh tambahan, sedangkan daftar remote gagal/rusak mempertahankan last-known-good.
  - Hierarki indeks: primary Steam → additive snapshot → `override_data.json` → protection/status → `nexaplay_override.json`; R2 `price_overview.final` tidak dipakai sebagai `PriceNormalized` rupiah.
  - Load Games melanjutkan generation advance, resolver clear, dan serialized Home/Games reload tanpa restart. Bypass Games, Bypass Detail, dan Library tidak disentuh.
- Verifikasi: Self-check parser/precedence/removal/price/atomic publication lulus; Debug x64 MSBuild dan scope guard dijalankan pada gate final.
- Next: Smoke test runtime endpoint nyata untuk AppID 3751950 dan 3768760, pastikan muncul setelah Load Games tanpa Clear Cache/Clear Data/restart, lalu verifikasi persistensi lokal dan penghapusan otoritatif.

Tanggal: 17 Agustus 2026
- Fokus: Runtime smoke final Fast Catalog Refresh dan Additive New Games Catalog.
- Verifikasi:
  - Startup/Home, Games grid+search, Settings Load Games, hot reload, Clear Cache, Bypass listing, dan Library listing berhasil; tidak ada aksi destruktif pada Bypass/Library dan Clear Data tidak dijalankan.
  - GitHub raw mengembalikan HTTP 429. Tanpa last-known-good, Load Games selesai aman dengan 0 tambahan; setelah daftar valid yang sama disediakan lokal, Load Games mematerialisasi 1 AppID baru dari R2 karena AppID kedua sudah ada di katalog primer.
  - AppID `3751950` langsung dapat dicari tanpa restart sebagai `Assassin's Creed Black Flag Resynced`, membuktikan hot reload dan precedence `override_data.json`; AppID primer `3768760` tetap `007 First Light` tanpa duplikasi/replace.
  - Clear Cache mempertahankan `new_games.json` dan `new_games_catalog.json`. Setelah restart tanpa menekan Load Games lagi, AppID `3751950` tetap dapat dicari.
  - Smoke awal menemukan cover index dianggap wajib: setelah Clear Cache dan remote 429, startup overlay tertahan oleh `IOException`. `GameCoverIndexService` kini memperlakukan index sebagai lapisan opsional; regression self-check HTTP 429 membuktikan warmup selesai dan lookup mengembalikan null agar resolver lanjut ke runtime/R2/header/No Content. Restart ulang mencapai Home, log mencatat fallback tanpa startup exception, dan proses tutup normal dengan exit code 0.
- Build: Self-check lengkap lulus; Debug x64 `Build succeeded` dengan `0 Warning(s), 0 Error(s)`; `git diff --check` dan scope guard Bypass/Library bersih.
- Next: Integrasikan commit terverifikasi ke `main`, ulang self-check + Debug x64 dari checkout utama, lalu lakukan testing visual langsung dari project utama.

Tanggal: 2 September 2026
- Fokus: Membuat empat script release bebas lokasi checkout setelah project pindah.
- Perubahan:
  - `Generate-AppIcon.ps1` menerima path rooted atau path relatif terhadap folder script; `Generate-UpdateManifest.ps1` menyelesaikan installer relatif terhadap folder `release` dan memvalidasi file sebelum resolve/hash.
  - `sign-build.ps1` menurunkan project/publish/PFX dari `$PSScriptRoot`; `sign-installer.ps1` menurunkan PFX/installer dari `$PSScriptRoot`. Kedua script mencari Windows Kits lewat `${env:ProgramFiles(x86)}`.
  - `release/README.md` diselaraskan dengan kontrak path baru. `NexaPlaySetup.iss` tidak perlu diubah karena path sudah relatif terhadap lokasi script.
- Build: Empat script lulus PowerShell parser; resolusi path menunjuk checkout aktif; generator ICO dari CWD lain menghasilkan 9 ukuran; generator manifest dari CWD lain menghasilkan SHA-256 yang cocok; `git diff --check` lulus.
- Next: Jalankan `sign-build.ps1` pada publish Release final, compile Inno Setup, lalu jalankan `sign-installer.ps1` untuk verifikasi signature end-to-end.

Tanggal: 2 September 2026
- Fokus: Memperbarui seluruh permukaan branding NexaPlay dari `D:\_NEXAPLAY\LOGO\2.png`.
- Perubahan:
  - `Assets\Icons\logo.png` menjadi master RGBA 1024×1024 dengan safe-area sekitar 10%, rounded corner sedang, dan sudut transparan.
  - `Assets\Icons\app.ico` diregenerasi pada ukuran 16, 20, 24, 32, 40, 48, 64, 128, dan 256 px untuk executable, window/taskbar, installer, Start menu, dan desktop shortcut.
  - `Assets\logo.svg` tetap memakai wrapper `SvgImageSource` yang aman, dengan embedded PNG 1024×1024; seluruh PNG MSIX square, wide, Store, lock-screen, dan splash ikut diregenerasi tanpa stretch.
- Build: Debug x64 MSBuild lulus (`MSBUILD_EXIT=0`); validasi PNG/SVG/ICO lulus. Smoke test visual runtime masih diperlukan.
- Next: Smoke test visual logo runtime, window/taskbar icon, Start menu/desktop shortcut, serta pastikan tidak ada crash parser SVG `0xC000027B`.

Tanggal: 11 September 2026
- Fokus: Migrasi penuh source metadata dan sinkronisasi katalog cepat berbasis ETag/manifest.
- Perubahan:
  - Seluruh URL `steam_data`, `override_data`, `fix_games`, `new_fix_games`, `steam_games`, `appid_populer`, dan ZIP manifest pindah ke `adii83/Nexaplay-Metadata-Override`.
  - `MetadataService` mendukung `catalog_manifest.json` schema 1 dengan revision/size/SHA-256, changed-files-only concurrency 3, validasi JSON/GZIP, publikasi batch dengan rollback, serta fallback HEAD ETag + conditional GET per-file ketika manifest masih 404.
  - `new_games.json` kini masuk first startup, startup background update, restart setelah Clear Data, dan Settings Load Games. Metadata R2 direvalidasi memakai ETag per AppID dengan concurrency 4 dan last-known-good snapshot.
  - Cache bypass disatukan ke `runtime_catalog_sources`; HEAD ETag dipakai untuk source utama, cover, override, dan metadata R2 karena CDN live mengembalikan 200 pada conditional GET yang cocok. Background update memicu satu generation advance dan serialized reload Home/Games.
- Build: Self-check manifest/SHA/ETag/new-games lulus; Debug x64 `Build succeeded` (`0 Warning(s), 0 Error(s)`); smoke launch 12 detik tetap hidup dan proses uji ditutup normal.
- Next: Publikasikan `catalog_manifest.json` di repo metadata agar startup cukup satu conditional request; fallback per-file ETag tetap aktif sampai file tersedia.

### 2026-10-26 (Add Game: enam API baru dan persiapan payload Lightning)
- Fokus: prioritas sumber dan pemasangan Lua tanpa pengeditan installer.
- Perubahan: `data/api.json` menambah NexaPlay R2, ProjectLightningManifests,
  SPIN0ZAi, sojogamesdatabase1, sojogames2, ManifestHub sebelum GameHub.
  Lima GitHub memakai `lua_processing=auto`, status `2xx`, dan persiapan C#
  dari skrip Python pengguna menjadi `<appid>.zip` berisi Lua/manifest di root.
  Standard mempertahankan baris Lua; SPIN0ZAi memakai whitelist skrip asli;
  kedua mode menambahkan footer `-- Made with love by NexaPlay ID 🖤🤍`
  sesuai revisi branding pengguna. Installer menyalin byte final
  apa adanya, termasuk `setManifestid` aktif. Validasi gagal mencoba sumber
  berikutnya; cancellation menghentikan rantai dan staging dibersihkan.
- Validasi: self-check Add Game dan seluruh self-check lulus; 16 payload C#
  cocok byte-per-byte dengan referensi Python sebelum revisi footer NexaPlay ID.
  Setelah revisi, perbedaan footer disengaja. MSBuild Debug x64 berhasil;
  smoke aplikasi build: Home, Games, dan Library terbuka tanpa crash.
- Revisi footer: self-check Add Game lulus dengan footer NexaPlay ID;
  build ulang Debug x64 dan Release x64 berhasil. Paket publish/installer
  dan versi rilis belum diubah oleh revisi footer ini.
- Detail: `docs/ai/reference/ADD_GAME_PAYLOAD.md`. Tidak ada game yang dipasang ke Steam pengguna.

### 2026-11-03 — Steam Sharing Bypass dan Akun

- Steam Sharing kini memiliki tepat dua tab: Bypass (route sidebar lama `steam-sharing`) dan Akun (`steam-sharing-akun`). `SteamSharingCategories` memetakan kategori asli tanpa mengubah feed atau alur detail.
- Snapshot lokal: 17 entri Bypass dan satu Akun, Resident Evil Requiem. Entri yang dulunya berbadge `AKUN STEAM` masuk Akun; badge tersebut di kartu/detail dihapus.
- Filter pencarian/tier tetap diterapkan sesudah pembagian kategori. Premium gate mencakup kedua tab. Klik kartu membawa entri yang dipilih agar akun dengan App ID sama tidak tertukar.
- Validasi: MSBuild Debug x64 sukses; self-check `--steam-sharing-only` lulus untuk format array/wrapper, pembagian, duplikasi App ID, tier, aktivasi offline, dan data detail. Smoke pada executable lokal berhasil: tab Bypass menampilkan 17 kartu, tab Akun satu kartu tanpa badge lama. Graph diperbarui dengan `graphify update .` (AST-only).

### 2026-11-03 — Nama Denuvo dan popup aktivasi

- Revisi nama tab Bypass menjadi `Steam Sharing Denuvo`; route dan pemetaan data tetap sama.
- Popup muncul pertama kali membuka tab Denuvo pada setiap sesi aplikasi, dengan penjelasan proteksi, kuota bersama 5 aktivasi per akun per hari, serta saran mencoba akun lain atau besok. Acknowledgement melalui `Saya Mengerti`; dibuka ulang setelah aplikasi direstart.
- Popup menunggu page Loaded/XamlRoot, dibatasi untuk page aktif, dan memiliki guard sebelum await agar event navigasi/Loaded/klik tidak menampilkan dialog ganda.
- Validasi: Debug x64 build dan self-check Steam Sharing lulus; smoke popup pada build lokal dan dismissal melalui Enter berhasil.

### 2026-11-03 — Klasifikasi berdasarkan proteksi dan warning di detail

- Menggantikan pembagian berdasarkan badge lama: Denuvo ditentukan oleh boolean `protection` eksplisit di feed, lalu cached NexaPlay override, lalu proteksi asli SQLite. Unknown/non-Denuvo masuk Akun. Field lama `category` tetap mengontrol halaman/panduan/tutorial.
- Repository menyediakan batch App ID -> base protection yang melewati overlay inferred feed-membership agar semua anggota Steam feed tidak otomatis dianggap Denuvo. Klasifikasi berada di data service, tanpa akses detail/network dari ViewModel.
- Warning dipindah seluruhnya dari daftar ke detail, satu kali per kunjungan detail Denuvo. Loaded/navigation guard mencegah dialog ganda; tidak menunggu fetch metadata detail.
- Cache update membedakan username/category/title agar akun dengan App ID sama tidak tertimpa ketika cover dihidrasi. Home dan listing mempertahankan nilai proteksi saat menyalin entri.
- Debug x64 build dan seluruh self-check lulus, termasuk fixture prioritas JSON/override/SQLite, unknown, runtime overlay, bentuk halaman asli, duplikasi akun, refresh, dan cancellation. Rincian: `docs/ai/reference/STEAM_SHARING.md`.

### 2026-11-03 — Koreksi validasi agar sama dengan Games

- Atas permintaan pengguna, klasifikasi tanpa field JSON eksplisit kini memakai status akhir Games, termasuk `catalog_runtime_overrides.protection`, melalui `GetEffectiveProtectionByAppIdsAsync`. Tidak lagi membaca nilai dasar `games.protection` secara terpisah.
- Crimson Desert: base 0 + runtime override 1 menghasilkan status akhir Denuvo. Field `category`/jenis halaman akun dan warning khusus detail tetap dipertahankan.
- Data service tidak lagi menerapkan cached NexaPlay override secara terpisah karena nilai final SQLite sudah memuatnya. Field JSON `protection` eksplisit tetap didukung sebagai prioritas pertama.
- Regression check membandingkan klasifikasi setiap entri tanpa field eksplisit dengan `GetByAppIdAsync` yang dipakai Games, termasuk base-false/runtime-true, unknown, explicit false, akun duplikat, refresh, dan cancellation. Build Debug x64 dan seluruh self-check lulus.
- Smoke build lokal: halaman daftar menampilkan 18 entri Denuvo termasuk Crimson Desert dan tidak menampilkan warning. Dengan snapshot/status Games saat ini, tab Akun kosong karena seluruh 18 entri memiliki status akhir Denuvo.

### 2026-11-04 — Sumber website Steam Sharing

- Sumber App ID website terpisah, seed `data/steam_web_appids.json` berisi 3751950 dan 2651280. Seed disalin sekali ke file runtime bernama sama di LocalAppData/runtime_catalog_sources; add/remove dibaca ulang saat masuk menu Steam Sharing. `[]` menonaktifkan website source. Remote feed permanen menyusul.
- `ISteamSharingWebsiteSource` + `SteamSharingWebsiteSource` menghidrasi listing dari SQLite lokal tanpa full-detail/network; ID website tidak ikut overlay auto-Denuvo lama. Entry website menggantikan legacy card dengan App ID sama, dan flag source dipertahankan saat clone/enrichment.
- `SteamSharingWebPanel` membuka halaman website langsung sesudah divider native. Header/footer website disembunyikan, JavaScript/API bisnis website tetap asli. HTTP Basic default otomatis hanya untuk exact HTTPS origin; kredensial tidak ada di URL, JS, entri akun, atau log.
- WebView lazy/shared environment; async init, batas waktu+retry, verifikasi source pesan, batas tinggi, resize observer, native wheel/PageUp/PageDown scroll, posisi modal/toast mengikuti viewport. Navigasi keluar membatalkan load detail dan menutup WebView serta timer/event.
- Native hero/metadata diperkaya paralel dengan panel; tutorial/akun native lama tetap khusus legacy. Kedua contoh lulus: Black Flag di Denuvo dengan warning detail; Spider-Man 2 di Akun tanpa warning. Panel Spider-Man terukur ready 1235 ms pada uji lokal, tanpa login prompt.
- Smoke: header website hilang, panel mulai dari bantuan/Cara Main, scroll dan modal bantuan bekerja, salin username berhasil, seluruh proses WebView panel berhenti saat kembali ke daftar. Build Debug x64 dan seluruh self-check lulus; sumber add/remove, dedup, unknown, isolasi protection, route dan exact-origin diuji. Skrip JS lolos `node --check`.
- Kontrak file aktif, cara edit, fallback legacy, dan ketergantungan selector website: `docs/ai/reference/STEAM_SHARING.md`. Klaim bebas freeze di semua perangkat belum dibuat; pengujian dilakukan pada mesin ini.

### 2026-11-04 — Sumber overlay proteksi SQLite

- Overlay proteksi katalog memakai keanggotaan App ID di `fix_games.json` dan `new_fix_games.json`, dengan prioritas tertinggi pada boolean `catalog.protection` dari `nexaplay_override.json`.
- `steam_games.json` dipakai untuk daftar Steam Sharing dan boolean `protection` eksplisit per entri. Refresh overlay pertama mengganti data lama di SQLite, termasuk jika hasilnya kosong.

## 10. Update Log Ringkas

```text
Tanggal: 7 Juni 2026
- Fokus: Mempersempit titik crash startup banned ke jalur load license
- Perubahan:
  - Dari repro baru, `nexaplay.log` menunjukkan app mencapai `OnFirstActivated` dan `ContentFrame.Loaded`, lalu berhenti sebelum log lanjutan `ValidateLicenseAsync`, sehingga crash menyempit ke awal masuk validasi lisensi startup.
  - `MainWindow.xaml.cs` ditambah log paling awal `ValidateLicenseAsync entered`.
  - `LicenseService.LoadAsync()` ditambah breadcrumb sebelum baca cache, sebelum panggil store, dan sesudah hasil store kembali.
  - `LicenseStore.Load()` ditambah trace langsung ke `nexaplay.log`: file mana yang dipakai, panjang payload terenkripsi/terdekripsi, hasil parse, device match, migrasi GameHub -> NexaPlay, dan exception jika ada.
- Build: Pass (`Debug x64`, `0 Error(s)`, `0 Warning(s)`).
- Next: Repro ulang skenario banned dan baca urutan log `LicenseFlow` + `LicenseStore` di `%LOCALAPPDATA%\NexaPlay\nexaplay.log` untuk tahu apakah crash terjadi sebelum `LoadAsync`, saat decrypt/parse license file, atau sesudah hasil load kembali.
```

```text
Tanggal: 7 Juni 2026
- Fokus: Hardening diagnosis crash first-run setelah license dibanned
- Perubahan:
  - Ditemukan mismatch path logging: `App.xaml.cs` menulis crash ke `D:\My Project\NEXAPLAY\Apps\NexaPlay\crash.txt`, tetapi `run_nexaplay.bat` sebelumnya membaca file lain di folder `bin`, sehingga output crash bisa stale/tidak relevan.
  - `run_nexaplay.bat` diperbaiki agar membaca `D:\My Project\NEXAPLAY\Apps\NexaPlay\crash.txt` dan ikut menyalin tail `%LOCALAPPDATA%\NexaPlay\nexaplay.log` ke `nexaplay_crash_context.log`.
  - `MainWindow.xaml.cs` ditambah breadcrumb log `LicenseFlow` untuk alur startup: first activation, status offline license, hasil `ValidateExistingAsync`, buka/tutup overlay validasi, dan transisi ke activation overlay.
- Build: Pass (`Debug x64`, `0 Error(s)`, `0 Warning(s)`).
- Next: Repro ulang skenario aktivasi -> banned -> tutup app -> run pertama, lalu baca `nexaplay_crash_context.log` baru karena sekarang harus sudah memuat trace `LicenseFlow` yang relevan.
```

```text
Tanggal: 7 Juni 2026
- Fokus: Crash startup pertama setelah license dibanned
- Perubahan:
  - Root cause diidentifikasi pada `ValidatingLicenseOverlay` yang masih memakai `Image Source="/Assets/logo.svg"` langsung di `MainWindow.xaml`.
  - Saat license offline masih valid lalu hasil validasi online mengembalikan `Banned`, app menampilkan overlay validasi ini tepat sebelum cache license dibersihkan, sehingga WinUI 3 memicu crash fatal `0xc000027b` pada first-run.
  - Logo overlay validasi diubah ke `<SvgImageSource UriSource="ms-appx:///Assets/logo.svg"/>` agar konsisten dengan perbaikan crash SVG sebelumnya di `LicenseOverlay`.
- Build: Pass (`Debug x64`, `0 Error(s)`, `0 Warning(s)`).
- Next: Uji ulang skenario aktivasi -> banned -> tutup app -> run pertama untuk memastikan overlay validasi tidak crash lagi dan startup berikutnya tetap aman.
```

```text
Tanggal: 7 Juni 2026
- Fokus: Bug Fix Crash saat Lisensi Banned (0xc000027b)
- Perubahan: 
  - Membungkus operasi UI paska `_licenseService.ValidateExistingAsync()` dengan `DispatcherQueue.TryEnqueue` di `MainWindow.xaml.cs`.
  - Crash `NexaPlay exited with code: -1073741189` terjadi karena `HttpClient` callback kembali ke background thread dan XAML throw `RPC_E_WRONG_THREAD`.
  - Log crash `GamesPage` yang dilihat sebelumnya ternyata log lama dari cache `crash.txt` karena fast-fail WinUI 3 mem-bypass `UnhandledException`.
- Build: Pass.
- Next: Uji coba flow lisensi (ban, input baru) dan melanjutkan migration parity.
```

```text
Tanggal: 7 Juni 2026
- Fokus: Infrastruktur Lisensi Offline (WMI + AES) & UI MainWindow
- Perubahan: 
  - Membuat `DeviceIdHelper.cs` (WMI Win32_BaseBoard & Win32_BIOS, di-hash SHA-256).
  - Membuat `LicenseStore.cs` (AES-256 GCM) untuk menyimpan lisensi secara lokal yang terikat dengan device ID.
  - Memperbarui `LicenseService.cs` untuk mengintegrasikan validasi Supabase dengan penyimpanan offline.
  - Menambahkan `ValidatingLicenseOverlay` di `MainWindow.xaml` dan routing navigasi saat *banned*.
  - Menyambungkan *copy to clipboard* di `SettingsPage`.
- Build: Success (dengan beberapa warning WinRT yang diabaikan).
- Next: Menstabilkan flow startup dan error handling saat offline.
```

### 2026-06-07 (Batch : License Parity dengan GameHub)
- Fokus: Parity penuh alur aktivasi license NexaPlay dengan GameHub (WMI DeviceID, AES Encryption, Online Validation response parsing, dan ValidatingLicenseOverlay di startup).
- Perubahan:
  - `LicensePlan.cs`: Menambah status `NotFound` dan `Reset`.
  - `DeviceIdHelper.cs`: Re-write algoritma agar match dengan WMI WQL GameHub (ProcessorId, MotherboardSerial, UUID + SHA256 lowercase hex). Menambahkan dependensi `System.Management`.
  - `LicenseStore.cs`: Menambah AES encryption/decryption menggunakan secret dari GameHub. Menambah fallback path load dari directory GameHub lama untuk kemudahan migrasi.
  - `LicenseService.cs`: Memperbaiki parsing response dari Supabase RPC (`status: "success"`) dan parse `message` (banned, not_found, wrong_device, reset). Offline cleanup saat auto-validation gagal. Menambah `ValidateExistingAsync()`.
  - `MainWindow.xaml`: Menambahkan `ValidatingLicenseOverlay` dengan progress ring dan penanganan error timeout/koneksi saat load aplikasi awal.
  - `MainWindow.xaml.cs`: Mengubah `ValidateLicenseAsync` untuk selalu mencoba `ValidateExistingAsync` sesudah load offline, lalu redirect ke form aktivasi jika banned/tidak valid.
  - `SettingsPage.xaml`: Menyambungkan _License Information_ (Plan, Key, Device ID) dengan DataBinding ke `SettingsViewModel.CurrentLicense`.
  - `SettingsPage.xaml.cs`: Menambahkan fungsi copy ke Windows Clipboard untuk License Key dan Device ID.
- Build: Pass (0 Error, 0 Warning) menggunakan MSBuild.
- Next: Lanjut merapikan UI / menyambungkan fitur selanjutnya di Settings Page.

### 2026-06-07 (Batch : Load Games JSONs on Settings Page)
- Fokus: Menambahkan logika dan trigger pada halaman Settings untuk mengunduh semua data JSON terbaru, disertai UI Progress Overlay dan opsi Clear Cache/Data.
- Perubahan:
  - Menyambungkan tombol "Load Games" pada `SettingsPage.xaml` dengan event click `OnLoadGamesClicked`.
  - Menambahkan metode `RefreshDynamicSourcesAsync` pada `IMetadataService` agar HANYA mengambil file json yang spesifik tanpa file katalog raksasa (`steam_data.json`).
  - Menambahkan dukungan laporan progres `IProgress<double>` ke `RefreshDynamicSourcesAsync` yang membagi persentase unduhan untuk tiap file.
  - Menambahkan `LoadGamesAsync` pada `SettingsViewModel` untuk mengambil file json terbaru dari repository GitHub, HANYA meliputi `appid_populer.json`, `fix_games.json`, `new_fix_games.json`, `override_data.json`, `steam_games.json`, dan `nexaplay_override.json` sesuai permintaan pengguna.
  - Mengimplementasikan `LoadingOverlay` bergaya dialog monokrom di `SettingsPage.xaml` yang ter-binding ke `DownloadProgress` (berupa persentase 0-100%).
  - Memperbarui `LoadGamesAsync` dan `ClearMetadataCacheAsync` pada ViewModel agar mengembalikan Tuple `(bool Success, string Message)` untuk mengakomodasi penanganan *status* (success, network error, exception) secara komprehensif.
  - Memunculkan *Result Dialog* setelah proses Load Games selesai untuk memberitahu pengguna akan semua *case* yang terjadi (berhasil/gagal beserta alasannya).
  - Menghapus penggunaan `ClearCacheAsync` pada proses unduhan spesifik agar katalog dasar (`steam_data.json.gz`) tidak terhapus.
  - Memfungsikan tombol "Clear Cache" yang memanggil fungsi pembersihan cache aman, kemudian menampilkan *Result Dialog* konfirmasi bahwa penghapusan berhasil.
  - Mengimplementasikan fitur "Clear Data" (`ClearAllDataAndRestartAsync`) yang menampilkan dialog konfirmasi lalu menghapus `runtime_catalog_sources` serta file esensial secara menyeluruh (reset pabrik), dilanjutkan *restart* aplikasi.
  - Merombak *styling* tombol *Primary* (Aksi Utama) pada dialog konfirmasi Clear Data agar selaras dengan tema (menjadi putih terang, dengan *hover state* yang semi-transparan).
  - Merombak total arsitektur Aktivasi Lisensi. Menghapus `LicenseActivationDialog.xaml` (karena sifat bawaan *ContentDialog* yang selalu menutupi `TitleBar`) dan memindahkannya langsung ke dalam `MainWindow.xaml` sebagai `LicenseOverlay` (Grid).
  - Melakukan integrasi `LicenseOverlay` dengan menyembunyikan *sidebar* sementara saat overlay aktif, sehingga memberikan pengalaman visual *Full Page* yang memenuhi *ContentFrame* secara elegan namun tetap membiarkan `AppTitleBar` (Logo NexaPlay dan tombol Window) tetap terang dan tidak tertutup.
- Build: Build succeeded (0 Error(s), 0 Warning(s)) dengan MSBuild.
- Next: Menambahkan data binding untuk *fields dummy* di halaman Settings, atau merealisasikan instruksi UI page lainnya.

### 2026-06-02 (Batch : AOT Pre-Fetching Metadata R2)
- Fokus: Mengimplementasikan Background Cache Pre-warming (AOT) untuk metadata Game.
- Perubahan:
  - Membuat `PreFetchNextPopularGamesBackgroundAsync` di `HomeViewModel.cs` untuk mengunduh 2 batch ke depan secara senyap.
  - Membuat `PreFetchNextPagesBackgroundAsync` di `GamesViewModel.cs` untuk mengunduh halaman ke-2 dan ke-3 saat pengguna berada di halaman ke-1.
  - Memanfaatkan *SemaphoreSlim(4, 4)* agar unduhan background tidak mencekik *bandwidth* pengguna.
- Build: Build succeeded (0 Error(s), 0 Warning(s)) dengan MSBuild.
- Next: Menunggu arahan pengguna untuk fitur atau optimalisasi selanjutnya.

### 2026-06-02 (Batch : Migrasi Cloudflare R2 untuk Detail Metadata)
- Fokus: Mengganti fallback API Steam/SteamGridDB yang lambat menjadi Cloudflare R2.
- Perubahan:
  - Mengubah fungsi inti di `SteamStoreService.cs` menjadi tarikan HTTP GET langsung ke URL R2 (`/Metadata/{appId}.json`).
  - Menghapus lebih dari 500 baris logika kompilasi raw JSON karena data R2 sudah ter-merge sesuai skema sebelumnya.
  - Memastikan halaman Home dan GamesPage menerima cover `library_capsule` dan hero dengan efisiensi O(1) fetch.
- Build: Build succeeded (`0 Error(s)`, `0 Warning(s)`) menggunakan MSBuild.
- Next: Menunggu perintah fitur selanjutnya.

### 2026-06-01 (Batch : Fix Error 153 YouTube via Local Wrapper + Virtual Host)
- Fokus: Menuntaskan error `153` pada tutorial video Bypass tanpa mengubah tampilan UI overlay yang sudah diset.
- Perubahan:
  - Menambahkan wrapper HTML lokal `Assets/Web/youtube-player.html` yang memuat YouTube IFrame API.
  - `WebView2` di `BypassGameDetailPage` sekarang memuat wrapper lewat virtual host mapping:
    - host: `appassets.example`
    - URL player: `https://appassets.example/youtube-player.html?videoId=...`
  - Menghapus pola load langsung embed/NavigateToString untuk player utama agar origin/referrer valid.
  - Tetap mempertahankan overlay video, ukuran, tombol close, dan stop playback saat close/back/unload (UI sama seperti sebelumnya).
  - Menambahkan wrapper HTML sebagai content yang di-copy ke output build (`PreserveNewest`).
- Build: `Build succeeded` (`0 Error(s)`, `0 Warning(s)`) pada `Debug x64` dengan `OutDir=Debug-preview`.
- Next: Validasi runtime 2 skenario:
  1) video embeddable harus play normal in-app tanpa `153`,
  2) video non-embeddable tetap fallback aman.

### 2026-06-01 (Batch : Tutorial Video Bypass via youtube.json + ETag)
- Fokus: BypassGameDetail tutorial video memakai metadata `youtube.json` (remote update + ETag) dan player overlay besar (parity feel seperti modal media GameDetail).
- Perubahan:
  - Tambah service baru `IBypassTutorialVideoService` + `BypassTutorialVideoService` untuk load `youtube.json` dari repo override dengan cache lokal + validasi `If-None-Match` / `ETag`.
  - Tambah model `BypassTutorialVideo` serta konstanta baru:
    - `YoutubeTutorialUrl`
    - `YoutubeTutorialCacheFileName`
    - `YoutubeTutorialEtagFileName`
  - `BypassGameDetailViewModel` sekarang menarik metadata tutorial video per game/kategori (`byAppId` -> `byCategory` -> `default`) dan expose:
    - `TutorialVideoTitle`
    - `TutorialVideoEmbedUrl`
    - `TutorialVideoWatchUrl`
    - `TutorialVideoThumbnailUrl`
  - `BypassGameDetailPage`:
    - hapus embed hardcoded di kotak kecil,
    - thumbnail tetap ringan di halaman,
    - klik thumbnail membuka `WebView2` overlay besar (modal) agar nyaman ditonton,
    - saat ditutup/back/unload otomatis `Navigate("about:blank")` agar video berhenti (tidak lanjut muter di background),
    - konfigurasi WebView2 diperkecil overhead UI (status bar/context menu/devtools dimatikan).
- Build: `Build succeeded` (`0 Error(s)`, `0 Warning(s)`) pada `Debug x64` dengan `OutDir=Debug-preview`.
- Next: Uji runtime langsung beberapa video dari `youtube.json` untuk verifikasi:
  1) update remote terdeteksi tanpa rebuild,
  2) close overlay menghentikan audio/video,
  3) tidak ada lagi Error 153 pada video valid embeddable.

### 2026-06-01 (Batch : Penutupan Gap Parity Alur Fix 3rd-Party)
- Fokus: Menutup gap parity lanjutan alur fix 3rd-party di Bypass Detail agar semakin setara dengan pola GameHub.
- Perubahan:
  - Menambahkan konfirmasi antivirus pihak ketiga sebelum lanjut proses (user bisa lanjutkan atau batalkan).
  - Menambahkan fallback manual path selection menggunakan `FolderPicker` saat path instalasi game tidak terdeteksi otomatis.
  - Menambahkan dukungan extract non-zip melalui fallback `7z` CLI (ZIP tetap lewat extractor native).
  - Menambahkan auto-create shortcut desktop setelah sukses fix saat `use_shortcut=true`, dengan prioritas `exe_hint`.
  - Menambahkan akses window aktif di `App.xaml.cs` (`MainWindowInstance`) untuk inisialisasi picker.
- Build: `Build succeeded` (`0 Error(s)`, `0 Warning(s)`) pada `Debug x64`.
- Next: QA runtime end-to-end untuk skenario:
  1) third-party AV terdeteksi (batal vs lanjut),
  2) auto path gagal lalu pilih manual folder,
  3) archive non-zip dengan/ tanpa `7z`,
  4) shortcut creation saat `use_shortcut=true`.

### 2026-06-01 (Batch : Implementasi Alur Fix 3rd-Party di Bypass Detail)
- Fokus: Menerapkan alur proses fix untuk kategori `3rd-party` pada `BypassGameDetail` dan memastikan `Aktivasi Offline` baru memulai proses setelah user menekan dialog **Lanjut Bypass**.
- Perubahan:
  - `BypassGameDetailViewModel`:
    - Mengubah `StartBypassGameCommand` dari placeholder menjadi proses async ber-step:
      1) check antivirus aktif,
      2) detect install path Steam,
      3) tambah exclusion Defender,
      4) download file fix,
      5) extract,
      6) replace file game,
      7) cleanup.
    - Menambahkan state UI proses: `IsBypassProcessing`, `BypassProgressPercent`, `BypassProgressMessage`, `BypassErrorMessage`.
    - Menambahkan guard kategori: `Steam Account/Steam Sharing` tidak menjalankan alur fix 3rd-party.
  - `BypassGameDetailPage.xaml`:
    - Tombol `Mulai Bypass Game` sekarang disable saat proses berjalan.
    - Menambahkan progress bar + pesan progress + pesan error di bawah tombol aksi.
  - `BypassGameDetailPage.xaml.cs`:
    - Untuk badge `Aktivasi Offline`, proses fix benar-benar dimulai saat user klik **Lanjut Bypass** di dialog.
    - Untuk non-offline langsung jalankan command async.
- Build: `Build succeeded` (`0 Error(s)`, `0 Warning(s)`) pada `Debug x64`.
- Next: parity lanjutan agar 100% setara GameHub: manual path picker saat game tidak terdeteksi, confirm antivirus pihak ketiga (lanjut/batal), dukungan extract non-zip (jika source bukan zip), serta auto-create shortcut berbasis `exe_hint`.

### 2026-06-01 (Batch : UX Dialog Add Game + Case Denuvo + Polish Dialog Remove)
- Fokus: Menambahkan feedback proses `Add Game` yang jelas untuk user (seperti GameHub) dengan tema monokrom NexaPlay.
- Perubahan:
  - Menambahkan dialog proses native di `GameDetailPage` dengan judul **Mengunduh & Memasang**.
  - Dialog proses menampilkan progres 0-100% dan status fase ramah user:
    - mengunduh,
    - memverifikasi,
    - memasang,
    - selesai/gagal.
  - Menambahkan guard case Denuvo sebelum `Add Game`:
    - jika game Denuvo dan tidak ada di `Bypass Games` (gabungan cek `fix_games` + `steam_games`),
    - tampil dialog informasi user-friendly bahwa game belum tersedia di Bypass Games.
  - Mengganti dialog remove-blocked dari `ContentDialog` menjadi overlay custom agar styling konsisten:
    - efek lighting/glow lebih tebal,
    - visual hitam-putih,
    - tombol `Mengerti` dengan hover transparan monokrom (tanpa biru sistem).
  - Menambahkan `RemoveGameResult` untuk komunikasi hasil remove yang lebih eksplisit dari service ke ViewModel/UI.
- Build: Pending (jalankan build gate setelah patch ini).
- Next: Verifikasi runtime skenario Add sukses/gagal/cancel dan skenario Denuvo-unavailable agar pesan UI sesuai ekspektasi.

### 2026-06-01 (Batch : Parity UX Add/Remove GameDetail + Dialog Installed)
- Fokus: Menyamakan UX `Add Game` di GameDetail dengan pola GameHub (toggle tombol + peringatan saat remove diblokir).
- Perubahan:
  - Tombol aksi utama GameDetail sekarang toggle otomatis:
    - belum terpasang script: `Add Game`,
    - sudah terpasang script: `Remove Game` (bukan `Installed` pasif).
  - `GameDetailViewModel` tetap berperan orchestration:
    - command `AddGameCommand` tetap satu pintu,
    - jika `IsGameInstalled=true`, command tersebut otomatis jalankan flow remove,
    - jika remove diblokir karena game masih terinstall di Steam, ViewModel hanya expose state dialog request.
  - `IAddGameService` diubah agar remove mengembalikan hasil terstruktur (`RemoveGameResult`) dengan flag `BlockedByInstalledGame`.
  - `AddGameService` menerapkan parity check `appmanifest_*`:
    - jika appmanifest ada, remove diblokir dan hasil error dikembalikan ke ViewModel.
  - `GameDetailPage.xaml.cs` menambahkan dialog dark-theme monokrom saat remove diblokir:
    - title: `Game Masih Terinstall`,
    - pesan: minta uninstall dari Steam dulu sebelum remove script.
- Build: Pending (jalankan MSBuild gate setelah patch ini).
- Next: Uji runtime alur 2 skenario:
  1) Add sukses -> tombol berubah jadi Remove Game.
  2) Remove saat appmanifest masih ada -> dialog blokir tampil sesuai tema NexaPlay.

### 2026-06-01 (Batch : Parity Add Game GameDetail dengan GameHub)
- Fokus: Menerapkan logika `Add Game` di `GameDetailPage` agar sedekat mungkin dengan flow GameHub (source API berantai + install script).
- Perubahan:
  - Port ulang `Infrastructure/Services/AddGameService.cs` berbasis flow GameHub:
    - baca `api.json` dan iterasi `api_list` berurutan (`enabled`, `success_code`, `unavailable_code`),
    - fallback antar sumber API sampai ada hasil,
    - progress fase `start/download/validate/install/done`,
    - validasi file ZIP (`PK` magic bytes),
    - install `.lua` + extract `.manifest` ke `depotcache`,
    - comment out `setManifestid(...)` seperti behavior GameHub,
    - dukungan cancel internal per `appid` melalui token map.
  - Kontrak service `IAddGameService` ditambah `CancelAdd(string appId)` agar lifecycle proses tetap ditangani di layer service (SOLID).
  - Menambahkan file `data/api.json` ke NexaPlay (disalin dari GameHub) dan set `CopyToOutputDirectory=PreserveNewest`.
  - `GameDetailViewModel` tetap hanya orchestration UI; timeout paksa 60 detik dihapus agar flow runtime `Add Game` tidak memutus fallback chain lebih cepat dari GameHub.
- Build: Pending (jalankan MSBuild gate setelah batch ini).
- Next: Validasi runtime klik `Add Game` pada beberapa appid (sukses, gagal, dan cancel), lalu sinkronkan detail status/parity matrix jika diperlukan.

### 2026-05-27 (Batch : UI Settings Page)
- Fokus: UI Settings Page
- Perubahan: 
  - Mengganti layout `SettingsPage.xaml` menjadi desain monokrom (*clean enterprise theme*) sesuai aturan UI NexaPlay tanpa menggunakan emoji.
  - Menerapkan data *dummy* secara *hardcode* dalam XAML untuk bagian *License Information*, *Actions*, dan *Application Update* tanpa menyentuh struktur backend.
  - Menggunakan ikon-ikon native Segoe Fluent (`FontIcon`) yang mewakili masing-masing aksi dan kategori data dengan elegan.
- Build: Pass (0 Error, 0 Warning)
- Next: Menyambungkan *fields dummy* pada *Settings Page* ke data backend atau menunggu instruksi page selanjutnya.

### 2026-05-27 (Batch : Perbaikan Detail UI Steam Sharing & Error Video)
- Fokus: Memperbaiki UI pada section Steam Sharing yang tidak sesuai instruksi dan memperbaiki masalah pemutaran YouTube (Error 153).
- Perubahan: 
  - Mengubah warna catatan dan ikon peringatan kembali ke monokrom putih/hitam (menghapus emoji berwarna).
  - Menambahkan divider putih halus pada atas dan bawah teks Catatan.
  - Memisahkan seksi Video YouTube menjadi blok "Tutorial Video" tersendiri.
  - Mengubah teks pelaporan akun dan merubah behavior tombol *Copy* untuk berubah menjadi teks "Copied!" dengan *background* transparan saat ditekan (serta menghapus efek *hover* biru bawaan sistem).
  - Mengubah UI "Alt + F4" menjadi bentuk *code block* menyatu dengan teks menggunakan `InlineUIContainer`.
  - Mengatasi Error 153 (Playback Restricted) YouTube WebView2 dengan menyuntikkan origin standar.
- Build: Success
- Next: Menambahkan logika untuk menekan tombol "Mulai Proses Bypass" (Aktivasi Offline) dan "Mainkan Game" (Steam Sharing) menuju ke eksekusi game.

### 2026-05-27 (Batch : Implementasi UI Dialog Khusus Aktivasi Offline & Konsistensi Cover Art)
- Fokus: UI Dialog Khusus Aktivasi Offline & Konsistensi Cover Art (BypassGameDetailPage)
- Perubahan:
  - Mengubah logika section 3rd-party (Mulai Bypass & info card) agar tetap muncul walau game berlabel "Aktivasi Offline" (`ShowThirdPartySection`).
  - Menambahkan *ContentDialog* khusus "Aktivasi Offline" murni bertema hitam-putih. Tidak ada warna aksen biru/merah/kuning.
  - Memperbaiki layout teks petunjuk menggunakan `Grid` 2 kolom untuk mencapai *hanging indent* rata kiri yang rapi dengan simbol hubung tebal (`-`).
  - Menimpa style bawaan WinUI: Checkbox `Checked` dan tombol `Primary` di-*override* berlatar putih dengan font/tick hitam, termasuk pada state `:Hover` (`#E5E5E5`) dan `:Pressed` (`#CCCCCC`).
  - Menyelaraskan logika `CoverArtUrl` di halaman Detail dengan logika *enrichment* 4-level fallback dari BypassGamesPage (memilih `BypassEntry.PosterUrl` sebagai prioritas pertama).
- Build: Pass
- Next: Menuggu Instruksi lebih lanjut dari user.


### 2026-05-26 (Batch : Replikasi UX GameHub Fix Games)
- Fokus: UI BypassGamesPage (Replikasi UX GameHub Fix Games)
- Perubahan: 
  - Update `GameCategory` enum dan `FixEntry` model (tambah AktivasiOffline & SteamSharing).
  - Rewrite `BypassGamesDataService` untuk memparsing `steam_games.json` dan properti baru.
  - Rewrite `BypassGamesViewModel` dengan logika filter (Kategori, Standard/Premium, Search) dan cover enrichment 4 level fallback.
  - Rewrite `BypassGamesPage.xaml` dan code-behind dengan layout responsif (ItemsWrapGrid), custom badge biru untuk AKTIVASI OFFLINE dan STEAM SHARING, badge Premium/Standard.
- Build: Pass
- Next: Menambahkan navigasi dari item ke detail, dan menguji layout di runtime saat membuka halaman BypassGames.

### 2026-05-26 (Batch: BypassGameDetailPage)
- Fokus: Membuat halaman detail khusus untuk Bypass Games (BypassGameDetailPage) — terpisah dari GameDetailPage.
- Perubahan:
  - **[NEW] `BypassGameDetailViewModel.cs`**: ViewModel baru dengan pipeline fetch metadata identik GameDetailViewModel (IMetadataService → ISteamStoreService → INexaPlayOverrideService). Prioritas fallback hero/icon sama persis.
  - **[NEW] `BypassGameDetailPage.xaml`**: Layout XAML menduplikasi bagian atas GameDetailPage (Hero banner, gradient overlay, deskripsi, genre tags, metadata row: APP ID / RELEASE DATE / DEVELOPER / PUBLISHER / PRICE, badge PREMIUM/STANDARD/DENUVO, tombol CEK BYPASS). Bagian MEDIA ke bawah dikosongkan sesuai instruksi.
  - **[NEW] `BypassGameDetailPage.xaml.cs`**: Code-behind dengan SafeUri, BoolToVis, Denuvo pulse animation, responsive hero sizing.
  - **[MODIFY] `App.xaml.cs`**: Register `BypassGameDetailViewModel` di DI container.
  - **[MODIFY] `BypassGamesPage.xaml.cs`**: Navigasi `OnGameCardClicked` diubah dari `GameDetailPage` → `BypassGameDetailPage`.
- Build: ✅ Sukses (0 Error, 0 Warning)
- Next: Mengisi konten bagian bawah BypassGameDetailPage (aksi bypass, status, dsb).

Tanggal: 26 Mei 2026
- Fokus: Hero Skeleton/Shimmer BypassGameDetailPage agar tidak muncul layar hitam saat metadata/image hero masih memuat.
- Perubahan:
  - Menambahkan overlay skeleton khusus area hero di BypassGameDetailPage.xaml (base placeholder + shimmer sweep), terpisah dari shimmer global page.
  - Menambahkan event ImageOpened/ImageFailed pada HeroImage untuk menyembunyikan skeleton hanya saat image sudah siap/selesai fallback.
  - Menambahkan kontrol lifecycle shimmer hero di BypassGameDetailPage.xaml.cs (show saat HeroBackgroundUrl berubah atau IsDetailLoading aktif, hide saat image selesai load, update range saat resize).
- Build: Pass (0 Error, 0 Warning).
- Next: Validasi runtime dengan koneksi lambat/revisit cepat untuk memastikan transisi hero halus tanpa flash hitam.

Tanggal: 26 Mei 2026
- Fokus: Perkuat efek putih Shimmer/Skeleton dan terapkan ke GameDetailPage untuk hero + media gambar metadata.
- Perubahan:
  - `BypassGameDetailPage`: intensitas skeleton putih diperjelas (base putih + sweep lebih terang) agar loading hero tidak terlihat hitam.
  - `GameDetailPage.xaml`: tambahkan skeleton overlay + shimmer sweep untuk image hero utama, card MEDIA carousel, blok GAME OVERVIEW screenshots, dan POST-ABOUT screenshots.
  - `GameDetailPage.xaml`: semua image metadata terkait diberi event `Loaded/ImageOpened/ImageFailed` + `Opacity` awal 0 agar reveal terjadi setelah image siap.
  - `GameDetailPage.xaml.cs`: tambah lifecycle shimmer per-overlay (start/stop), auto-hide skeleton saat image loaded/failed, dan cleanup storyboard saat page keluar.
- Build: Pass (0 Error, 0 Warning).
- Next: Uji runtime skenario jaringan lambat dan navigasi cepat untuk memastikan tidak ada flash hitam dan shimmer hilang tepat saat image siap.

Tanggal: 26 Mei 2026
- Fokus: Hilangkan placeholder broken image (ikon silang) pada GameDetail/BypassGameDetail saat gambar metadata gagal lalu terlambat berhasil.
- Perubahan:
  - Analisis: terjadi race `ImageFailed` lalu `ImageOpened`/URL update, sehingga glyph broken-image sempat terlihat sebelum cover final muncul.
  - `GameDetailPage.xaml.cs`: saat `ImageFailed` kini image di-`Collapsed`, skeleton tetap tampil, shimmer dihentikan; saat `ImageOpened` image direveal kembali.
  - `GameDetailPage.xaml`: top icon sekarang memakai pipeline skeleton/shimmer + event load/opened/failed yang sama agar ikon silang tidak muncul.
  - `BypassGameDetailPage.xaml/.cs`: top icon juga ditambahkan skeleton/shimmer + fail handling collapse image; hero fail handling disamakan.
- Build: Pass (0 Error, 0 Warning).
- Next: Retest runtime pada game yang metadata art-nya sering fallback/terlambat (hero + top icon) untuk memastikan tidak ada frame ikon silang sama sekali.

Tanggal: 26 Mei 2026
- Fokus: Khusus BypassGameDetailPage â€” hapus badge Denuvo, tampilkan badge Aktivasi Offline/Steam Sharing dari source bypass yang benar.
- Perubahan:
  - `BypassGameDetailViewModel` tidak lagi membaca badge dari `GameEntry` (karena field tidak ada).
  - Menambahkan properti `BypassEntry` (`FixEntry`) dan resolver lintas source bypass (`fix_games`, `steam_games`, `new_fix_games`) berdasarkan `AppId`.
  - Binding badge di `BypassGameDetailPage` sekarang valid: `AKTIVASI OFFLINE` dan `STEAM SHARING` membaca dari `BypassEntry`.
  - Denuvo badge tetap dihapus khusus halaman detail bypass sesuai arahan.
- Build: Pass (setelah perbaikan compile error CS1061).
- Next: Validasi runtime beberapa game campuran (steam sharing + non-sharing) untuk memastikan badge tampil konsisten tanpa memengaruhi page detail utama.

Tanggal: 26 Mei 2026
- Fokus: BypassGameDetailPage - hapus tombol CEK BYPASS dari metadata strip.
- Perubahan:
  - Menghapus elemen Button CEK BYPASS di BypassGameDetailPage.xaml (termasuk ikon dan tooltip) agar area metadata lebih bersih sesuai arahan.
  - Tidak mengubah behavior inti data/detail game dan tidak menyentuh halaman lain.
- Build: Build checkpoint akan mengikuti setelah batch edit ini.
- Next: Lanjut evaluasi elemen UI lain di BypassGameDetailPage sesuai prioritas user.
Tanggal: 26 Mei 2026
- Fokus: Sinkronisasi badge BypassGameDetailPage agar selalu sama dengan card yang diklik.
- Perubahan:
  - Root cause dianalisis: detail page resolve ulang status berdasarkan ppid dengan prioritas source berbeda dari card (ix_games bisa menimpa steam_games), sehingga label bisa salah.
  - BypassGamesPage.xaml.cs: navigasi detail sekarang mengirim payload (appId, FixEntry terpilih) dari card aktif.
  - BypassGameDetailPage.xaml.cs: OnNavigatedTo menerima payload tuple dan meneruskan FixEntry itu ke ViewModel.
  - BypassGameDetailViewModel.cs: LoadAsync overload baru menerima preferredBypassEntry; jika ada, dipakai sebagai source utama badge. Fallback resolver tetap ada, dengan prioritas steam_games -> fix_games -> new_fix_games.
- Build: MSBuild Debug x64 OutDir=Debug-preview sukses (0 Error, 0 Warning).
- Next: Validasi runtime silang-tab (Semua vs Steam Sharing) pada appid yang sama untuk pastikan badge konsisten dengan card asal klik.
Tanggal: 26 Mei 2026
- Fokus: Standardisasi badge Bypass (tanpa ikon, label Akun Steam, dan warna tosca Aktivasi Offline).
- Perubahan:
  - BypassGamesPage.xaml: label kategori UI Steam Sharing diubah menjadi Akun Steam (tag tetap steam-sharing).
  - BypassGamesPage.xaml: badge card STEAM SHARING diubah jadi AKUN STEAM.
  - BypassGamesPage.xaml: badge AKTIVASI OFFLINE di card diubah ke tema tosca (#0F766E + border #5EEAD4).
  - BypassGameDetailPage.xaml: menghapus FontIcon pada badge status (tanpa ikon), mengubah label STEAM SHARING jadi AKUN STEAM, dan menyamakan warna tosca untuk AKTIVASI OFFLINE.
- Build: MSBuild Debug x64 OutDir=Debug-preview sukses (0 Error, 0 Warning).
- Next: Validasi runtime visual untuk memastikan badge card dan detail konsisten pada game dengan status steam-sharing maupun ktivasi_offline.
Tanggal: 26 Mei 2026
- Fokus: Dokumentasi naming parity untuk status Steam Sharing di area Bypass.
- Perubahan:
  - Menambahkan catatan eksplisit bahwa istilah UI Steam Sharing diganti menjadi Akun Steam (display only).
  - Menegaskan label UI card/detail memakai AKUN STEAM, sementara tag/source backend tetap steam-sharing.
  - Menambahkan catatan yang sama di docs/ai/reference/MIGRATION_PARITY_MATRIX.md bagian Bypass agar konsisten lintas dokumen.
- Build: Tidak diperlukan (perubahan dokumentasi saja).
- Next: AI berikutnya mengikuti naming ini agar tidak terjadi mismatch istilah UI vs source data.
Tanggal: 26 Mei 2026
- Fokus: BypassGameDetailPage skenario 1 (tanpa status tambahan) - isi konten bawah metadata.
- Perubahan:
  - Menambahkan section Informasi Penting khusus kondisi default/no-status di bawah row metadata (BypassGameDetailPage.xaml).
  - Menambahkan 3 kartu informasi monokrom elegan (Antivirus, Windows Update, Laporkan Masalah) dengan ikon putih (tanpa emoji, tanpa warna-warni ala GameHub).
  - Menambahkan tombol putih Mulai Bypass Game dengan hover/pressed state yang jelas dan tetap clean.
  - BypassGameDetailViewModel: tambah properti ShowDefaultNoStatusSection (aktif jika bukan AKTIVASI OFFLINE dan bukan AKUN STEAM) serta command placeholder StartBypassGameCommand untuk checkpoint tahap ini.
- Build: MSBuild Debug x64 OutDir=Debug-preview sukses (0 Error, 0 Warning).
- Next: Lanjut skenario status berikutnya (Aktivasi Offline / Akun Steam / kombinasi) dengan pola layout yang konsisten.
Tanggal: 26 Mei 2026
- Fokus: Bedah sidebar Bypass menjadi 3rd Party vs Akun Steam + scope konten detail default.
- Perubahan:
  - BypassGamesPage: kategori dipisah menjadi dua dropdown default terbuka (`3rd Party` dan `Steam Sharing`), dengan isi:
    - `3rd Party`: Semua, Ubisoft, EA, Rockstar, PlayStation, Other.
    - `Steam Sharing`: satu entry `Akun Steam` (tanpa subkategori tambahan).
  - BypassGamesViewModel: filter source dipisah tegas:
    - `steam-sharing` hanya membaca `_steamGames`.
    - area `3rd Party` membaca `_allFixes` dan mengecualikan item steam (`!IsSteamType`).
  - BypassGameDetailViewModel: section informasi default/no-status sekarang hanya tampil untuk non-steam tanpa Aktivasi Offline, sehingga akun steam tidak menampilkan konten info default yang khusus 3rd party.
- Build: MSBuild Debug x64 OutDir=Debug-preview sukses (0 Error, 0 Warning).
- Next: Validasi runtime lintas dropdown untuk memastikan list dan konten detail selalu sesuai status sumber.
Tanggal: 26 Mei 2026
- Fokus: Koreksi arsitektur dropdown Bypass ke sidebar utama (bukan di body halaman).
- Perubahan:
  - `BypassGamesPage` dikembalikan ke desain kategori seperti sebelumnya (bar kategori horizontal di area halaman, bukan sidebar kiri internal page).
  - `MainWindow` sidebar item `Bypass` sekarang punya submenu default drop-down saat aktif: `3rd Party` dan `Steam Sharing`.
  - Klik submenu sidebar mengirim parameter kategori ke `BypassGamesPage` (`all` atau `steam-sharing`) agar filter langsung sesuai.
  - Submenu Bypass hanya tampil saat pane sidebar terbuka dan menu `Bypass` sedang aktif agar tetap rapi.
- Build: MSBuild Debug x64 OutDir=Debug-preview sukses (0 Error, 0 Warning).
- Next: QA runtime pada interaksi hover sidebar + navigasi submenu untuk memastikan state aktif dan filter tetap sinkron.
Tanggal: 26 Mei 2026
- Fokus: Finalisasi pemisahan sidebar Bypass (3rd Party vs Steam Sharing) + auto dropdown elegan.
- Perubahan:
  - `BypassGamesPage`: kategori `Akun Steam` dihapus dari bar kategori 3rd Party agar tidak bercampur.
  - `MainWindow` sidebar: submenu Bypass sekarang auto-drop saat sidebar terbuka (tanpa perlu klik Bypass dulu), dengan ikon panah bawah pada item Bypass.
  - Desain submenu diperbarui jadi panel tersambung (single container) berisi dua item: `3rd Party` dan `Steam Sharing`, lebih rapi dan konsisten.
  - Klik submenu `3rd Party`/`Steam Sharing` tetap mengarahkan filter ke kategori yang benar (`all` / `steam-sharing`) dan state aktif visual ikut berpindah.
- Build: MSBuild Debug x64 OutDir=Debug-preview sukses (0 Error, 0 Warning).
- Next: Validasi runtime spacing/hover/sidebar collapse-expand untuk polish akhir visual.
Tanggal: 26 Mei 2026
- Fokus: Polish UX dropdown Bypass + final scope kategori Steam Sharing.
- Perubahan:
  - Posisi chevron dropdown Bypass digeser ke kiri agar tidak terlalu menempel pojok kanan.
  - Submenu `3rd Party` dan `Akun Steam` diberi ikon masing-masing (putih, non-emoji) untuk keterbacaan.
  - Halaman Bypass sekarang mode-aware:
    - Jika di `3rd Party`, tampil kategori 3rd-party (`Semua` s.d. `Other`).
    - Jika di `Steam Sharing`, bar kategori hanya menampilkan satu tombol `Steam Sharing` (tanpa kategori lain).
- Build: MSBuild Debug x64 OutDir=Debug-preview sukses (0 Error, 0 Warning).
- Next: QA runtime visual untuk memastikan state aktif submenu + mode kategori konsisten di semua alur navigasi.
Tanggal: 26 Mei 2026
- Fokus: Konsistensi naming submenu + perbaikan efek search saat switch grup Bypass.
- Perubahan:
  - Sidebar submenu: label item kedua diubah dari `Akun Steam` menjadi `Steam Sharing` (istilah Akun Steam tetap khusus badge).
  - `BypassGamesPage.OnNavigatedTo`: saat navigasi dari submenu sidebar, `SearchQuery` dibersihkan dulu sebelum `SetCategory(...)` agar state pencarian lama tidak ikut memfilter hasil saat berpindah 3rd Party <-> Steam Sharing.
- Build: MSBuild Debug x64 OutDir=Debug-preview sukses (0 Error, 0 Warning).
- Next: Validasi runtime bahwa switch submenu selalu menampilkan list default grup tanpa residu pencarian sebelumnya.
Tanggal: 26 Mei 2026
- Fokus: Sinkronisasi final search-switch kategori + badge Steam Sharing di detail.
- Perubahan:
  - `BypassGamesViewModel.SetCategory(...)` sekarang jadi sumber tunggal untuk switch kategori: saat kategori berubah, search otomatis di-reset (tanpa trigger filter ganda) sehingga pindah 3rd Party <-> Steam Sharing tidak mewarisi query lama.
  - `BypassGamesPage` tidak lagi reset search manual di code-behind, agar alur tidak duplikat.
  - `BypassGameDetailViewModel.ShowSteamSharingBadge` diperketat: badge hanya tampil jika `BypassEntry.Category == SteamSharing` (khusus entry yang memang punya field `category: steam-sharing`), bukan untuk semua steam type.
- Build: MSBuild Debug x64 OutDir=Debug-preview sukses (0 Error, 0 Warning).
- Next: QA runtime pada sampel steam_games campuran (dengan/ tanpa field category) untuk verifikasi badge detail konsisten dengan card.
Tanggal: 26 Mei 2026
- Fokus: Rapikan UI kategori tanpa pembungkus + immersive detail bypass + hilangkan trigger efek search dari submenu.
- Perubahan:
  - `BypassGamesPage`: wrapper card/border besar pada area kategori dihapus; kini langsung tombol kategori saja sesuai desain ringkas.
  - `MainWindow`: mode immersive (fullscreen tanpa sidebar/top shell) kini berlaku juga untuk `BypassGameDetailPage`, setara `GameDetailPage`.
  - `BypassGamesViewModel.SetCategory(...)`: reset search otomatis saat switch kategori dihapus agar klik submenu `3rd Party/Steam Sharing` tidak lagi memicu perubahan perilaku search.
- Build: MSBuild Debug x64 OutDir=Debug-preview sukses (0 Error, 0 Warning).
- Next: QA runtime khusus perpindahan submenu sidebar untuk verifikasi search textbox dan hasil list tetap stabil.
Tanggal: 27 Mei 2026
- Fokus: UI Sidebar Bypass + Layout BypassGameDetailPage (3rd Party no-status section).
- Perubahan:
  - `MainWindow.xaml`: Hapus box/border terluar dropdown Bypass. Submenu sekarang tampil langsung indented di bawah item Bypass (tanpa container terpisah yang terlihat seperti kotak ke-2).
  - `MainWindow.xaml.cs`: Warna aktif/pasif submenu diupdate — aktif memakai `#1AFFFFFF` (transparan putih), ikon dan teks berubah warna mengikuti status aktif (putih = aktif, abu-abu = pasif).
  - `BypassGameDetailPage.xaml`: Section default/no-status (3rd Party tanpa Aktivasi Offline) diubah ke layout 2 kolom — kiri: info cards + tombol, kanan: cover art game (library capsule portrait 258×387).
  - `BypassGameDetailViewModel.cs`: Tambah properti `CoverArtUrl` dengan fallback pipeline: `library_capsule_2x` → `library_600x900_2x` → `LibraryCapsuleUrl` → `PopularCoverImageUrl` → `HeaderImageUrl`.
  - `BypassGameDetailPage.xaml.cs`: Tambah handler `CoverArtImage_ImageOpened/Failed` untuk reveal/hide skeleton cover art.
- Build: MSBuild Debug x64 OutDir=Debug-preview sukses (0 Error, 0 Warning).
- Next: Validasi runtime — cek cover art portrait muncul di kanan untuk game 3rd party tanpa Aktivasi Offline; pastikan tidak mengganggu layout skenario lain (Aktivasi Offline / Steam Sharing).

Tanggal: 1 Juni 2026
- Fokus: Polishing UX dialog `GameDetail` untuk flow Add Game (tipografi + aksi batal saat proses).
- Perubahan:
  - `GameDetailPage.xaml`: skala tipografi dialog diperkecil agar konsisten dengan tema (`AddGame`, `UiInfo`, `RemoveBlocked`) dan tidak terlalu dominan di layar.
  - `GameDetailPage.xaml`: tombol dialog proses Add Game kini bind dinamis `Batal` saat proses berjalan dan `Mengerti` saat proses selesai/gagal/dibatalkan.
  - `GameDetailViewModel.cs`: tambah orkestrasi cancel Add Game (`_addGameCts`, `IsAddGameCancelRequested`, `HandleAddGameDialogAction`) tanpa memindahkan logika IO dari service.
  - `GameDetailPage.xaml.cs`: handler klik dialog Add Game diarahkan ke `HandleAddGameDialogAction`.
- Build: `dotnet build` Debug x64 dengan OutDir `Debug-preview` sukses (0 Error, 0 Warning).
- Next: QA runtime khusus flow Add Game: tekan `Batal` saat download/install, verifikasi status menjadi batal dan file skrip tidak terpasang.
Tanggal: 1 Juni 2026
- Fokus: Parity `Online-Fix` di `GameDetail` + checklist performa untuk action dialog.
- Perubahan:
  - `GameDetailViewModel.cs`: alur `Online-Fix` diubah jadi state dialog end-to-end:
    - cek ketersediaan,
    - konfirmasi apply,
    - proses download/extract dengan progress,
    - case unavailable / game belum terpasang / gagal / dibatalkan / sukses.
  - `GameDetailViewModel.cs`: menambahkan action dialog `Primary/Secondary` agar tombol `Batal` benar-benar membatalkan proses via `CancellationToken`.
  - `GameDetailPage.xaml`: menambahkan overlay dialog khusus `Online-Fix` bertema monokrom (tidak memakai biru default sistem).
  - `GameDetailPage.xaml.cs`: menambah handler klik dialog `OnlineFixDialogPrimary_Click` dan `OnlineFixDialogSecondary_Click`.
  - `docs/ai/reference/MIGRATION_PARITY_MATRIX.md`: status `Apply fix flow` dan `Online-Fix action` diperbarui menjadi `Done`.
  - `docs/ai/AI_HANDOFF_PROMPT.md`: menambahkan blok `Performance guardrail tambahan` untuk menjaga kelancaran action flow.
- Build: pending verifikasi build gate setelah batch ini.
- Next: QA runtime 5 skenario Online-Fix (available, unavailable, game-not-installed, cancel saat apply, sukses apply lalu unfix).
Tanggal: 1 Juni 2026
- Fokus: Menambahkan fallback source `Online-Fix` dan menjaga parity patch `unsteam.ini`.
- Perubahan:
  - `AppConstants.cs`: menambahkan `OnlineFixFallbackUrl` ke `https://github.com/madoiscool/lt_api_links/releases/download/unsteam/Win64.zip`.
  - `OnlineFixService.CheckAvailabilityAsync(...)`:
    - cek source utama `OnlineFix1/{appid}.zip` tetap prioritas,
    - jika gagal, otomatis probe source fallback.
  - `OnlineFixService.ApplyAsync(...)`:
    - download mencoba source utama lebih dulu,
    - jika tidak sukses, otomatis fallback ke source GitHub `Win64.zip`,
    - hasil tetap diekstrak ke folder game sesuai flow Online-Fix.
  - `OnlineFixService`: menambahkan patch otomatis `unsteam.ini` (`<appid>` -> appid aktual) jika file tersebut ada di hasil ekstraksi.
- Build: pending verifikasi build gate setelah patch fallback ini.
- Next: QA runtime dua jalur source (primary down -> fallback up) dan verifikasi `unsteam.ini` benar terpatch.
Tanggal: 1 Juni 2026
- Fokus: Perbaikan parity `UnOnline-Fix` + error message game belum terinstall + hapus lighting dialog remove-blocked.
- Perubahan:
  - `GameDetailViewModel.cs`:
    - `RemoveFixAsync` tidak lagi tergantung `FixEntry` (yang bisa null), sekarang memakai `Game.AppId` agar `UnOnline-Fix` benar-benar dieksekusi.
    - Menambahkan dialog state khusus unfix: `Menghapus Online-Fix` -> `UnOnline-Fix Berhasil/Gagal`.
    - Progress callback Online-Fix kini menangkap status `Failed` secara eksplisit dan langsung memakai `state.Error`, sehingga case game belum terinstall tidak jatuh ke pesan generik.
  - `OnlineFixService.cs`:
    - Parser unfix log diperketat agar mengabaikan baris metadata (`Date:`, `AppId:`, `Files:`); hanya daftar file fix yang dihapus.
  - `GameDetailPage.xaml`:
    - Menghapus elemen radial glow/lighting pada dialog `Game Masih Terinstall` sesuai request.
- Build: pending verifikasi build gate setelah batch ini.
- Next: QA runtime `UnOnline-Fix` untuk game applied-state lama (FixEntry null) + verifikasi pesan game belum terinstall tampil konsisten.
Tanggal: 1 Juni 2026
- Fokus: UX remove game di Library + sinkronisasi data Library setelah remove dari GameDetail.
- Perubahan:
  - `LibraryPage.xaml.cs`:
    - Konfirmasi remove di Library sekarang setelah sukses menjalankan animasi card menghilang (fade + slide) sebelum refresh data.
    - `OnNavigatedTo` kini selalu cek sinkronisasi source library saat page dibuka kembali; jika ada perubahan dari halaman lain (contoh remove dari GameDetail), data Library otomatis reload terbaru.
  - `LibraryViewModel.cs`:
    - `RemoveGameWithResultAsync` ditambah opsi `reloadOnSuccess` agar Library bisa menampilkan animasi dulu sebelum reload.
    - Menambahkan `RefreshIfLibraryChangedAsync()` untuk membandingkan source library aktual vs snapshot ViewModel dan reload bila berbeda.
- Build: pending verifikasi build gate setelah batch ini.
- Next: QA runtime dua skenario:
  1) remove langsung dari Library -> card hilang animasi lalu list konsisten,
  2) remove dari GameDetail -> kembali ke Library data sudah tidak nyangkut.

Tanggal: 1 Juni 2026
- Fokus: Perbaikan gap kosong card Library setelah Remove Game.
- Perubahan:
  - LibraryPage.xaml.cs: animasi remove dipindah dari ListViewItem container ke root card (ContentTemplateRoot) agar container recycle tidak mewarisi state visual lama.
  - LibraryPage.xaml.cs: reset state visual setelah animasi (Opacity dan TranslateTransform pada card + container) sebelum reload data.
- Build: dotnet build NexaPlay.slnx -c Debug sukses (0 error).
- Next: Validasi runtime berulang remove beberapa item berurutan untuk memastikan tidak ada slot kosong tersisa.
Tanggal: 1 Juni 2026
- Fokus: UX dialog Add Game untuk case game belum tersedia.
- Perubahan:
  - GameDetailViewModel.cs: menambah state ShowAddGameDialogProgress agar progress bar + persen bisa disembunyikan kondisional.
  - GameDetailViewModel.cs: saat status case "belum tersedia", progress/persen otomatis disembunyikan.
  - GameDetailPage.xaml: blok progress Add Game kini bind ke visibilitas ShowAddGameDialogProgress.
- Build: dotnet build NexaPlay.slnx -c Debug sukses (0 error).
- Next: QA runtime case add game unavailable untuk memastikan dialog tampil informatif tanpa 0%.
Tanggal: 2026-06-01
- Fokus: Kejelasan pesan user pada alur Bypass Game 3rd-party.
- Perubahan: Menambahkan dialog info/sukses/gagal di BypassGameDetail agar case penting tampil sebagai popup (kategori tidak didukung, file fix kosong, error proses, butuh Administrator, dan sukses akhir); teks konfirmasi antivirus disamakan substansinya dengan GameHub tetapi tetap memakai UI NexaPlay.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Samakan wording dialog error edge-case lain bila diperlukan, tanpa mengubah alur teknis fix.

Tanggal: 2026-06-01
- Fokus: Konsistensi wording dialog Bypass Game agar pesan user lebih jelas.
- Perubahan: Menyelaraskan copy dialog/error untuk case utama (kategori tidak didukung, file fix belum ada, antivirus dibatalkan, manual folder invalid, dan kebutuhan Administrator); mempertegas title/CTA dialog antivirus serta picker folder agar action user tidak ambigu.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Jika diperlukan, samakan wording ini ke halaman bypass lain agar tone pesan global konsisten.

Tanggal: 2026-06-01
- Fokus: Konsistensi style tombol dialog bypass.
- Perubahan: Menambahkan helper tema tombol dialog pada `BypassGameDetailPage` untuk seluruh dialog baru (konfirmasi antivirus, pilih folder, info hasil) dengan kombinasi tombol putih dan hover transparan/soft sesuai style NexaPlay.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Jika diinginkan, samakan helper ini ke dialog bypass lama agar seluruh halaman bypass satu gaya.

Tanggal: 2026-06-01
- Fokus: Konsistensi terminologi UI Bypass.
- Perubahan: Mengganti seluruh teks UI user-facing pada alur Bypass Detail yang masih memakai kata `fix` menjadi `bypass` (progress message, judul dialog, dan instruksi offline) agar selaras dengan rename GameHub.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Audit ringan halaman bypass lain untuk memastikan tidak ada istilah `Fix Games` tersisa di UI user-facing.

Tanggal: 2026-06-01
- Fokus: Stabilitas ekstraksi archive bypass saat WinRAR gagal.
- Perubahan: Memperbaiki fallback ekstraksi agar jika WinRAR gagal otomatis mencoba 7-Zip; memperbaiki argumen password WinRAR (quoted) dan mode tanpa password (`-p-`) untuk menghindari prompt interaktif/error saat proses background.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Jika user masih menemui error code spesifik, capture pesan lengkap error gabungan WinRAR/7-Zip untuk pemetaan penyebab per game archive.

Tanggal: 2026-06-01
- Fokus: Parity teknis download Google Drive agar ekstraksi bypass konsisten dengan GameHub.
- Perubahan: Port logika download GameHub ke BypassGameDetailViewModel: ekstraksi fileId dari URL, multi-metode URL (`drive.usercontent` -> extracted confirm link -> `drive.google.com/uc`), deteksi respons HTML konfirmasi, retry/backoff, validasi signature file archive (RAR/ZIP) sebelum ekstrak, dan pesan error spesifik jika file hasil download bukan archive.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Uji runtime pada link GDrive yang sebelumnya gagal (termasuk multipart RAR) dan verifikasi file hasil download tidak lagi berukuran HTML kecil.

Tanggal: 2026-06-01
- Fokus: Hard parity cabang antivirus dan Windows Defender exclusion pada alur Bypass.
- Perubahan: Menambahkan `EnsurePathExcludedAsync` dengan hasil detail (`success`, `needsAdmin`, `defenderMissing`, `error`) agar flow keputusan setara GameHub; antivirus check error teknis kini non-fatal (tetap lanjut), sementara penolakan user tetap fatal; saat Defender tidak tersedia langkah exclusion dilewati dengan dialog info, dan saat butuh admin ditampilkan pesan instruktif yang tegas.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Validasi runtime 3 skenario cabang (Defender available, Defender missing, butuh admin) untuk memastikan perilaku identik dengan GameHub.

Tanggal: 2026-06-01
- Fokus: Perbaikan crash format pada langkah exclusion saat rerun bypass.
- Perubahan: Memperbaiki konstruksi command PowerShell di `EnsurePathExcludedAsync` (hapus `string.Format` yang berbenturan dengan kurung kurawal script) sehingga error `Input string was not in a correct format...` tidak muncul lagi saat proses bypass ulang.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Uji ulang bypass pada game yang sama untuk memastikan exclusion step lanjut normal ke download/extract.

Tanggal: 2026-06-01
- Fokus: Peningkatan UX progress bypass agar lebih informatif seperti GameHub.
- Perubahan: Menambah tampilan persen global progress di UI Bypass Detail (`BypassProgressPercentText`), menambah detail status kecil (`BypassProgressDetail`), serta membuat progress download lebih halus berbasis bytes (bukan loncat per-file) dengan pemetaan tetap pada rentang 40%-70%.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Validasi runtime pada file besar agar animasi progress download terlihat halus dan akurat.

Tanggal: 2026-06-01
- Fokus: Kejelasan flow manual folder saat game path tidak terdeteksi.
- Perubahan: Menyamakan behavior dengan GameHub untuk case manual path: jika user batal/tidak memilih folder kini muncul pesan jelas `Anda belum memilih folder game.` (bukan dialog kosong); menambahkan fallback friendly error jika exception tanpa message agar popup `Bypass Gagal` selalu berisi informasi.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Uji ulang skenario `detect path gagal -> pilih manual -> cancel` dan `detect path gagal -> pilih manual -> pilih folder` untuk memastikan UX sesuai.

Tanggal: 2026-06-01
- Fokus: Perbaikan pesan error kosong pada kegagalan membuka folder picker manual.
- Perubahan: Menambahkan fallback detail error di `SelectManualFolderAsync` agar popup tidak lagi berhenti pada teks `Gagal membuka pemilih folder:` kosong; sekarang selalu tampil alasan default yang jelas jika message exception kosong.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Validasi ulang pada mesin/user yang sebelumnya memunculkan pesan kosong untuk memastikan informasi kini konsisten tampil.

Tanggal: 2026-06-01
- Fokus: Parity mekanisme pilih folder manual dengan GameHub.
- Perubahan: Mengganti jalur utama pemilih folder manual menjadi dialog `FolderBrowserDialog` via proses PowerShell STA (mirip pendekatan GameHub) untuk menghindari kegagalan `FolderPicker` WinRT di environment tertentu; `FolderPicker` WinRT tetap dipakai sebagai fallback.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Uji runtime `detect path gagal -> pilih folder manual` pada mesin yang sebelumnya gagal untuk memastikan dialog folder kini terbuka normal.

Tanggal: 2026-06-01
- Fokus: Menyamakan tampilan dialog pilih folder agar modern seperti GameHub.
- Perubahan: Mengubah prioritas pemilih folder manual ke WinRT `FolderPicker` (UI explorer modern) sebagai jalur utama; dialog legacy `FolderBrowserDialog` dipertahankan hanya sebagai fallback saat WinRT gagal di environment tertentu.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Verifikasi visual bahwa dialog folder kini tampil modern pada flow `path tidak terdeteksi`.

Tanggal: 2026-06-01
- Fokus: Konsistensi tampilan pemilih folder agar tetap modern.
- Perubahan: Menghapus percobaan API `Microsoft.Windows.Storage.Pickers` (belum tersedia di Windows App SDK project saat ini) yang menyebabkan fallback ke dialog lama; memperbarui jalur fallback ke `OpenFileDialog` mode folder (`CheckFileExists=false`, `ValidateNames=false`) via PowerShell STA sehingga tampilan picker tetap explorer-style modern, bukan tree-view klasik.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Verifikasi visual di flow manual path bahwa dialog yang tampil konsisten modern pada mesin user.

Tanggal: 2026-06-01
- Fokus: Parity proses akhir bypass untuk sinkronisasi Steam Launch Options.
- Perubahan: Menambahkan dukungan `launch_option` pada `FixEntry` parser; menambahkan API `ISteamService.SetLaunchOptionsAndRestartAsync` dan implementasi di `SteamPlatformService` (kill Steam -> backup `localconfig.vdf` -> upsert `LaunchOptions` berdasarkan AppID -> restart Steam); menghubungkan flow ini di akhir `StartBypassGameAsync` setelah replace file; mendukung token `{exe_name}` dan `{exe_path}` berbasis `exe_hint` + folder game terpilih.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Validasi runtime pada entri JSON yang memiliki `launch_option` dan cek hasil di Steam Properties > General > Launch Options.

Tanggal: 2026-06-01
- Fokus: Penyesuaian aturan launch option custom agar sesuai skema JSON user.
- Perubahan: Gating launch option di akhir bypass kini hanya aktif jika `use_shortcut=true` dan `exe_hint` tersedia; sumber command diambil dari field entry (`launch_option`/alias) atau mapping eksternal `launch_options.json` berbasis AppID (mendukung format seperti `"204100": "\"...exe\" %command%"`); parser `appid` pada `new_fix_games.json` juga dibuat toleran untuk tipe string/number.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Uji runtime pada satu game dengan `use_shortcut+exe_hint` dan satu game tanpa field tersebut untuk memastikan hanya game target yang mendapat LaunchOptions.

Tanggal: 2026-06-01
- Fokus: Otomatisasi penuh launch option tanpa mapping JSON manual.
- Perubahan: Menghapus ketergantungan runtime ke `launch_options.json`; launch option kini dibentuk otomatis sebagai `"full_exe_path" %command%` dari hasil deteksi `gamePath` + `exe_hint` (langsung cek path direct lalu fallback pencarian rekursif di folder instalasi game); gating tetap hanya untuk entry `use_shortcut=true` dan `exe_hint` tersedia.
- Build: `dotnet build NexaPlay/NexaPlay.csproj -c Debug -p:Platform=x64` sukses (0 error, 0 warning).
- Next: Uji runtime beberapa game dengan struktur subfolder exe berbeda untuk memastikan resolve `exe_hint` selalu tepat.

## 10. Update Log Ringkas

Tambahkan catatan baru di atas bagian ini setiap selesai batch penting.
Format:

```text
Tanggal:
- Fokus:
- Perubahan:
- Build:
- Next:
```

Tanggal: 9 Juni 2026
- Fokus: Memulihkan `SettingsPage` yang blank setelah integrasi UI update.
- Perubahan: `SettingsPage.xaml` memakai `Converter={StaticResource BoolToVis}` untuk blok progres update, tetapi resource itu tidak tersedia saat runtime dan membuat halaman Settings gagal render. Solusinya diubah mengikuti pola page lain di repo: `Visibility` kini memakai `x:Bind local:SettingsPage.BoolToVis(ViewModel.IsInstallingUpdate)` dengan helper statis lokal di code-behind, sehingga `SettingsPage` bisa terbuka normal kembali tanpa bergantung pada resource converter global.
- Build: `MSBuild Debug x64 /p:OutDir=Debug-settingsfix` sukses (`0 Error(s)`, `0 Warning(s)`).
- Next: Uji runtime buka `Settings` lalu pastikan section `Application Update` tampil dan tombol manual check/update tetap berfungsi.

Tanggal: 9 Juni 2026
- Fokus: Menyiapkan aset release awal untuk flow auto update berbasis `setup.exe`.
- Perubahan: Menambahkan folder `release` berisi `NexaPlaySetup.iss` untuk compile installer Inno Setup, `update-stable.json` sebagai template manifest GitHub, `Generate-UpdateManifest.ps1` untuk hitung SHA-256 + generate manifest final, dan `README.md` berisi urutan publish -> build installer -> generate manifest -> upload GitHub Release.
- Build: Tidak mengubah kode runtime app; belum perlu build tambahan selain verifikasi batch sebelumnya.
- Next: Publish `Release`, compile `NexaPlay-Setup.exe` dengan Inno Setup, generate `update-stable.generated.json`, lalu upload installer + manifest ke GitHub.

Tanggal: 9 Juni 2026
- Fokus: Menyatukan endpoint update agar seluruh flow release memakai repo `adii83/NexaPlay`.
- Perubahan: `AppConstants.AppUpdateManifestUrl` diubah agar runtime scan update membaca `https://raw.githubusercontent.com/adii83/NexaPlay/main/NexaPlay/release/update-stable.json`. Template `release/update-stable.json` dan panduan `release/README.md` juga diubah agar `installerUrl` mengarah ke asset GitHub Release repo `adii83/NexaPlay`, sementara manifest disimpan langsung di path `NexaPlay/release/update-stable.json` pada branch `main`.
- Build: Perlu verifikasi ulang setelah perubahan endpoint manifest.
- Next: Build ulang, lalu lakukan rilis pertama `v1.0.0` ke repo `adii83/NexaPlay` memakai `setup.exe`; sesudah itu siapkan `v1.0.1` untuk test auto update end-to-end.

Tanggal: 9 Juni 2026
- Fokus: Meluruskan panduan release agar baseline `v1.0.0` dan test update `v1.0.1` tidak tercampur.
- Perubahan: `release/README.md` sekarang memisahkan dua skenario secara eksplisit: rilis pertama `1.0.0` untuk base install, dan rilis berikutnya `1.0.1` untuk uji auto update. Contoh perintah `Generate-UpdateManifest.ps1` juga dibuat dua versi agar tidak lagi terkesan harus langsung menaikkan versi ke `1.0.1`.
- Build: Tidak mengubah kode runtime app.
- Next: Ikuti jalur `v1.0.0` dulu untuk installer pertama; setelah terpasang, baru naikkan versi dan generate manifest `v1.0.1` untuk pengujian update otomatis.

Tanggal: 10 Juni 2026
- Fokus: Merapikan `.gitignore` agar aset update/release penting tetap bisa masuk repo tanpa ikut membawa artefak lokal.
- Perubahan: `.gitignore` tidak lagi memblokir seluruh file `*.txt` dan `*.exe`, lalu ditambah pengecualian eksplisit untuk `NexaPlay/release/**` supaya `NexaPlaySetup.iss`, `update-stable.json`, `Generate-UpdateManifest.ps1`, dan `release/README.md` bisa di-commit. Sebaliknya, output installer (`NexaPlay/release/output/`), manifest generated (`update-stable.generated.json`), log lokal, `readgz.exe`, `docs/ai/history/docs\ai\history\recovered_edits.md`, dan `scratch_steam_html.txt` sekarang tetap ter-ignore.
- Build: Tidak mengubah kode runtime app.
- Next: Commit folder `NexaPlay/release` bersama perubahan update system, lalu lanjut ke proses publish `Release` dan build installer Inno Setup.

Tanggal: 10 Juni 2026
- Fokus: Mengatasi build installer yang setelah install tampil sebagai `Kesalahan jaringan` dan terkesan kehilangan asset.
- Perubahan: Audit `dotnet publish Release` menunjukkan folder publish sebenarnya sudah membawa `Assets/` dan `data/api.json`, jadi masalah utama bukan asset statis hilang. Akar yang lebih kuat justru `PublishTrimmed=true` pada `Release`, yang menghasilkan trim warnings tepat di jalur `LicenseService`, `LicenseStore`, dan `AppUpdateService` berbasis `System.Text.Json`. `NexaPlay.csproj` sekarang diubah agar `PublishTrimmed=False` untuk release installer, dengan catatan bahwa jalur JSON runtime app belum trim-safe.
- Build: `dotnet publish -c Release -p:Platform=x64 -r win-x64 --self-contained true` sukses lagi setelah trimming dimatikan, dan warning trim di jalur lisensi/update hilang.
- Next: Build ulang `setup.exe` dari output publish release yang baru, reinstall, lalu retest aktivasi license. Jika masih gagal, baca `%LOCALAPPDATA%\NexaPlay\nexaplay.log` untuk pesan exception sebenarnya, bukan hanya banner UI `Kesalahan jaringan`.

Tanggal: 10 Juni 2026
- Fokus: Memastikan asset SVG logo ikut ke output publish/install.
- Perubahan: `NexaPlay.csproj` sekarang memberi `CopyToOutputDirectory=PreserveNewest` pada `Assets/logo.svg` dan `Assets/logo_text.svg`. Verifikasi publish release menunjukkan kedua file sudah muncul di `bin/Release/net8.0-windows10.0.19041.0/win-x64/publish/Assets/`, sehingga header/overlay yang memakai `ms-appx:///Assets/logo.svg` dan `ms-appx:///Assets/logo_text.svg` tidak lagi kehilangan logo setelah build installer baru.
- Build: `dotnet publish -c Release -p:Platform=x64 -r win-x64 --self-contained true` sukses, dan SVG terkonfirmasi ada di folder publish.
- Next: Compile ulang `NexaPlaySetup.iss` dari publish terbaru, reinstall, lalu verifikasi logo NexaPlay tampil di header dan overlay lisensi/startup.

Tanggal: 10 Juni 2026
- Fokus: Melengkapi dokumentasi release/update agar urutan rilis ke depan tidak membingungkan.
- Perubahan: `release/README.md` dirombak menjadi panduan operasional penuh untuk rilis awal dan rilis update berikutnya. Dokumen sekarang menjelaskan sinkronisasi versi (`AppConstants`, `.iss`, GitHub tag, manifest), urutan aman `publish -> build installer -> upload release asset -> generate manifest -> commit manifest`, kapan manifest boleh diupdate, cara menahan dialog update sementara, dan troubleshooting umum seperti cache update, error jaringan pasca-install, serta asset SVG yang hilang.
- Build: Tidak mengubah kode runtime app.
- Next: Ikuti checklist di `release/README.md` setiap kali merilis versi baru agar manifest tidak mendahului asset release dan user tidak melihat update yang belum siap.

Tanggal: 10 Juni 2026
- Fokus: Menyesuaikan mekanisme update agar user menjalankan installer sendiri setelah download selesai.
- Perubahan: Flow updater tidak lagi memakai argumen silent install. `AppUpdateInstallerArguments` dikosongkan, helper PowerShell sekarang hanya menunggu app utama tertutup lalu membuka `NexaPlay-Setup.exe` biasa tanpa auto-install dan tanpa auto-reopen app. Teks dialog startup/settings serta dokumentasi `release/README.md` juga diperbarui agar menjelaskan bahwa setelah download selesai, NexaPlay akan menutup diri lalu membuka installer untuk dilanjutkan manual oleh user.
- Build: Perlu verifikasi ulang setelah perubahan alur updater.
- Next: Build ulang, test update dari dialog startup/settings, lalu pastikan setelah download selesai installer Inno Setup terbuka normal dan user bisa melanjutkan wizard install secara manual.

Tanggal: 10 Juni 2026
- Fokus: Memasang icon `.ico` NexaPlay ke exe, shortcut desktop, Start Menu, taskbar, dan wizard installer.
- Perubahan: Dibuat `Assets/Icons/app.ico` multi-resolution dari `Assets/Icons/logo.png` melalui `release/Generate-AppIcon.ps1`. `NexaPlay.csproj` sekarang memakai `ApplicationIcon=Assets/Icons/app.ico` dan meng-copy file itu ke output publish. `release/NexaPlaySetup.iss` juga memakai `SetupIconFile` yang sama, serta shortcut installer dipaksa memakai `{app}\app.ico`. `release/README.md` ditambah panduan refresh icon setelah source PNG diubah.
- Build: Perlu verifikasi ulang setelah pemasangan icon ke exe dan installer.
- Next: Publish ulang + compile installer ulang, lalu cek bahwa icon tampil konsisten di exe, shortcut desktop, taskbar, Start Menu, dan wizard Inno Setup.

Tanggal: 10 Juni 2026
- Fokus: Menghilangkan false-positive dialog update setelah app sudah berhasil update, serta memastikan icon runtime taskbar/window mengikuti `app.ico`.
- Perubahan: `AppUpdateService` sekarang hanya memakai cache update jika `state.CurrentVersion` cocok dengan `AppConstants.AppVersion`. Cache hasil versi lama tidak lagi dipakai setelah app berpindah versi, sehingga kasus "baru selesai update tapi startup masih bilang versi 1.0.0 -> 1.0.1" tidak terulang. `MainWindow.xaml.cs` juga ditambah `ApplyWindowIcon(appWindow)` yang memanggil `appWindow.SetIcon()` ke `Assets/Icons/app.ico`, supaya icon window aktif, thumbnail taskbar, dan taskbar button tidak lagi jatuh ke icon generik/putih walau installer/shortcut sudah benar.
- Build: Perlu verifikasi ulang setelah patch cache update dan runtime window icon.
- Next: Build ulang publish + reinstall, lalu uji dua hal: startup tidak lagi memunculkan dialog update stale setelah pindah versi, dan icon runtime di taskbar/window thumbnail menampilkan NexaPlay icon yang benar.

Tanggal: 10 Juni 2026
- Fokus: Mengembalikan generator `app.ico` ke mode full-canvas tanpa crop otomatis.
- Perubahan: `release/Generate-AppIcon.ps1` sekarang default memakai seluruh kanvas `logo.png` apa adanya. Crop hanya aktif jika switch `-EnableCrop` diberikan. `app.ico` juga sudah digenerate ulang dari `Assets/Icons/logo.png` terbaru dalam mode no-crop.
- Build: Tidak mengubah kode runtime app.
- Next: Publish ulang + compile installer ulang untuk memastikan exe/shortcut/taskbar membaca `app.ico` hasil terbaru tanpa crop.


Tanggal: 9 Juni 2026
- Fokus: Implementasi fondasi update system NexaPlay berbasis `setup.exe` dengan UI hitam-putih yang konsisten.
- Perubahan: Menambahkan `IAppUpdateService` + `AppUpdateService` untuk cek manifest update GitHub, cache status update, compare versi, download installer, verifikasi SHA-256, lalu menjalankan helper updater PowerShell untuk silent install dan reopen app. `SettingsViewModel` + `SettingsPage` sekarang memakai data update dinamis dan dialog `Update Tersedia` bergaya dark monokrom. `MainWindow` juga melakukan startup update check setelah warmup; jika ada versi baru, user bisa langsung setuju dan app akan memakai `StartupOverlay` untuk progres download sebelum menyerahkan proses ke helper updater.
- Build: `MSBuild Debug x64` dengan `OutDir=bin\\x64\\Debug-preview\\` sukses (`0 Error(s)`, `0 Warning(s)`).
- Next: Siapkan manifest update GitHub yang nyata + artifact `setup.exe` release test/pre-release untuk validasi end-to-end download, silent install, dan reopen app. Jika perlu, ganti helper PowerShell menjadi updater `.exe` dedicated di batch berikutnya.

Tanggal: 9 Juni 2026
- Fokus: Rapikan timing dialog update startup agar muncul setelah Home selesai tampil.
- Perubahan: `MainWindow.xaml.cs` sekarang menunggu `StartupOverlay` benar-benar collapse dan `HomePage` sudah visible dulu lewat `WaitForHomeReadyAsync()`, baru setelah itu memunculkan dialog `Update Tersedia`. Hasilnya user melihat halaman Home utuh terlebih dahulu, lalu baru mendapat prompt update otomatis bila manifest mendeteksi versi baru.
- Build: `MSBuild Debug x64` dengan `OutDir=bin\\x64\\Debug-preview\\` sukses (`0 Error(s)`, `0 Warning(s)`).
- Next: Validasi runtime dengan manifest update nyata untuk memastikan prompt tidak muncul saat loading masih aktif dan tetap muncul konsisten beberapa ratus milidetik setelah Home selesai terbuka.

Tanggal: 9 Juni 2026
- Fokus: Rapikan shell startup dan aktivasi lisensi agar tampil full-area tanpa sidebar kiri.
- Perubahan: `MainWindow.xaml.cs` ditambah `UpdateShellChrome()` yang otomatis memaksa `SplitView` ke mode overlay tanpa pane saat `StartupOverlay`, `LicenseOverlay`, atau `ValidatingLicenseOverlay` aktif; state shell dipulihkan lagi setelah overlay selesai. Jalur immersive detail lama untuk `GameDetailPage` dan `BypassGameDetailPage` tetap dipertahankan.
- Build: Build normal `Debug x64` gagal copy output karena `NexaPlay.exe` sedang lock oleh proses aktif; build verifikasi dengan `OutDir=bin\\x64\\Debug-preview\\` sukses (`0 Error(s)`, `0 Warning(s)`).
- Next: Uji runtime visual saat cold startup, validasi lisensi online, dan flow activation key baru untuk memastikan sidebar benar-benar tidak terlihat dan kembali normal setelah overlay ditutup.

### 2026-05-26
- Fokus: Fix jumlah kolom card Home Popular & Games — parity GameHub Fix Games (6 kolom di fullscreen).
- Perubahan:
  - **Root cause ditemukan**: `minCardWidth=200` + threshold `>=1380` untuk 6 kolom terlalu ketat. Di layar 1366px fullscreen, usable width hanya ~1258px sehingga tidak pernah masuk breakpoint 6-kolom (sebelumnya hanya 5 kolom).
  - `GamesPage.xaml.cs` `ApplyGamesGridLayout`: breakpoint diubah `>=1380->6, >=1080->5, >=800->4` menjadi **`>=1100->6, >=880->5, >=680->4`**. `minCardWidth` 200→150, `maxCardWidth` 320→280. SlotWidth hanya di-clamp dari atas (fluid seperti CSS grid GameHub).
  - `HomePage.xaml.cs` `ApplyPopularGridLayout`: breakpoint dan konstanta disamakan persis dengan `GamesPage`. Referensi: GameHub menggunakan `xl:grid-cols-6` mulai 1280px, sedangkan content area NexaPlay sudah >= 1100px (sidebar 68px + padding 56px dikurangi).
  - Analisis matematis: layar 1366px fullscreen → usable GamesPage 1258px ≥ 1100 → **6 kolom** ✓; layar 1920px → usable 1812px → **6 kolom** ✓.
- Build: `Build succeeded`, `0 Error(s)`, `0 Warning(s)`.
- Next: Validasi runtime visual — cek 6 kolom muncul di fullscreen 1366px dan 1920px, badge PREMIUM/DENUVO masih terbaca di card yang lebih kecil.

### 2026-05-26
- Fokus: Finalisasi Layout List & Deteksi Library GameHub
- Perubahan:
  - Mengubah layout `LibraryPage` menjadi format List modern dengan penempatan AppID sejajar Genre, serta memodifikasi ikon Remove menjadi putih berlatar putih.
  - Mengintegrasikan fungsi pendeteksi game (ListLibraryGames) membaca `.lua` di folder `stplug-in` agar cara deteksinya sama persis 100% dengan internal GameHub.
  - Mengadaptasi desain label Denuvo dan Premium/Standard agar identik dengan `GamesPage`.
  - Membersihkan kode sisa (_build error/warning_) peninggalan formasi Grid, serta membatasi Pagination ke 10 item.
- Build: MSBuild bersih tanpa error ViewModel/CS0649 warning.
- Next: Menunggu arahan selanjutnya.

### 2026-05-25
- Fokus: Implementasi paritas UI `LibraryPage` berdasarkan desain `GamesPage` (modern, dark theme).
- Perubahan:
  - Menyusun ulang XAML `LibraryPage` agar serasi dengan identitas NexaPlay (membuang emoji, memperbaiki penempatan action bar, tombol _Restart Steam_ dll).
  - Mengimplementasikan `LibraryGameCard` UI model pada `LibraryViewModel` yang mem-parsing `InstalledGame`.
  - Mengadaptasi sistem pagination dan _responsive grid view_ dengan _resize debounce_ sama persis dengan `GamesPage`.
  - Membuat _Empty State_ UI jika tidak ada game yang terdeteksi, dengan _Call to Action_ menuju `GamesPage`.
  - Menangani _Unknown Game_ secara elegan dengan visual placeholder tanpa cover art.
- Build: Build sukses untuk verifikasi _C# code behind_ (meski _Architecture Warning_ untuk self-contained MSBuild muncul, tidak mempengaruhi code behavior).
- Next: Menunggu instruksi selanjutnya untuk fitur tambahan Library atau area lain.

### 2026-05-25
- Fokus: Checkpoint awal sesi (sinkronisasi konteks + baseline verification sebelum edit kode).
- Perubahan:
  - Membaca dokumen wajib berurutan: `README.md` -> `AGENTS.md` -> `docs/ai/reference/ONBOARDING_ZERO_TO_PARITY.md` -> `docs/ai/reference/MIGRATION_PARITY_MATRIX.md` -> `docs/ai/AI_HANDOFF_PROMPT.md` -> `docs/ai/history/AI_HANDOFF_HOME_HISTORY.md`.
  - Menetapkan guardrail sesi: tidak redesign lintas halaman, tidak menurunkan parity GameHub, dan tetap page-by-page.
- Build: baseline build gate `Debug x64` sukses (`0 Error(s)`, `0 Warning(s)`).
- Next: Menunggu instruksi pengguna untuk mulai modifikasi.

### 2026-05-23
- Fokus: Perbaikan bug caching transient error (429 Too Many Requests) di `SteamStoreService` & Navigation Cache GamesPage.
- Perubahan:
  - Mengubah `GetDetailAsync` dan `BuildMergedMetadataJsonAsync` agar tidak menyimpan ke cache jika terjadi error jaringan/transient dari Steam API.
  - Menambahkan pengecekan pada cache lama: jika file cache menyimpan status error (misal: `"stage":"steam_appdetails"`), cache akan diabaikan dan dihapus sehingga metadata bisa di-fetch ulang (menyelesaikan masalah "nyangkut" tanpa screenshots & about).
  - Menambahkan `NavigationCacheMode="Required"` pada `GamesPage.xaml` agar tidak kembali ke page 1 dan scroll awal saat user melakukan back navigation dari halaman Game Detail.
  - Memodifikasi urutan prioritas gambar cover di `HomeViewModel.cs` dan `GamesViewModel.cs` dengan menukar prioritas sehingga `assets.library_capsule` dari metadata mentah sekarang diprioritaskan di atas `detail.LibraryCapsule2xUrl`.
- Build: `Build succeeded` (`0 Error(s)`, `0 Warning(s)`).
- Next: Menunggu instruksi selanjutnya.

### 2026-05-26
- Fokus: Redesign Library Page parity dengan GameHub + Polish UI.
- Perubahan:
  - Mengubah logika deteksi library di `LibraryViewModel` untuk memakai `_addGame.ListLibraryGames()` yang memindai script `.lua` config stplug-in GameHub, bukan ACF Steam.
  - Menyelaraskan tampilan kartu di `LibraryPage` (cover vertikal, badge label Denuvo, dan tipe Premium/Standard) persis dengan UI halaman Home dan Games.
  - Memperbaiki tombol hapus (tong sampah) dengan background putih yang rapi dan penempatan AppID agar selaras dengan tata letak genre.
  - Mematikan animasi internal per-item `ListView` saat paginasi di `LibraryPage` untuk menghilangkan efek 'card berguguran' dan menggantinya dengan animasi kustom mulus se-halaman.
  - Mengatur padding agar scrollbar `LibraryPage` tepat menempel pada tepi ujung layar (seperti di halaman Home).
  - Menambahkan animasi sci-fi "Laser Scanner/Sweep" berulang memutari keseluruhan *border* dan *background* pada bar pencarian Library.
  - Mengubah tombol `Clear Filter` dan penutup (X) di `GamesPage` menjadi putih dengan teks/ikon hitam agar kontrasnya lebih terlihat jelas oleh pengguna.
- Build: `Build succeeded`.
- Next: Menunggu instruksi selanjutnya.

### 2026-05-23
- Fokus: checkpoint awal sesi (sinkronisasi konteks + baseline verification sebelum edit kode).
- Perubahan:
  - Membaca dokumen wajib berurutan: `README.md` -> `AGENTS.md` -> `docs/ai/reference/ONBOARDING_ZERO_TO_PARITY.md` -> `docs/ai/reference/MIGRATION_PARITY_MATRIX.md` -> `docs/ai/AI_HANDOFF_PROMPT.md` -> `docs/ai/history/AI_HANDOFF_HOME_HISTORY.md`.
  - Menetapkan guardrail sesi: tidak redesign lintas halaman, tidak menurunkan parity GameHub, dan tetap page-by-page.
- Build: baseline build gate `Debug x64` sukses (`0 Error(s)`, `0 Warning(s)`).
- Next: menunggu instruksi pengguna untuk mulai modifikasi.

### 2026-05-23
- Fokus: hardening performa `Games` skala 160k + clean warning build.
- Perubahan:
  - Terapkan **genre alias-map** di `GamesViewModel` agar variasi label genre tetap ter-filter akurat tanpa ubah UI.
  - Tambah **precomputed filter-index cache** ke disk (`%LocalAppData%\\NexaPlay\\runtime_catalog_sources\\games_filter_index_cache.json`) untuk percepat cold start halaman `Games`.
  - Strategi load `Games` menjadi cache-first: baca index cache dulu, fallback build dari snapshot metadata jika cache belum ada/invalid.
  - Filter/search tetap lightweight lewat index (`appid`, `nameLower`, `isPremium`, `hasDenuvo`, `genreTokens`) dan hydrate card hanya untuk page aktif.
  - Rapikan warning `WMC1506` aman di `HomePage.xaml` dengan mengubah beberapa `x:Bind` statik ke `Mode=OneTime`.
- Build: `Build succeeded` (`0 Warning(s)`, `0 Error(s)`).
- Next: validasi runtime cold-start vs warm-start `Games` serta akurasi filter genre untuk label alias (`RPG/Role-Playing`, `MMO/Massively Multiplayer`, dll).

### 2026-05-23
- Fokus: optimasi performa `Games` untuk dataset besar (160k) pada search/filter/genre-status.
- Perubahan:
  - `IMetadataService` ditambah `GetCatalogSnapshotAsync()`; `MetadataService` expose snapshot index in-memory supaya `Games` tidak hydrate metadata per-item saat filtering.
  - `GamesViewModel` memakai **lightweight filter index** (`appid`, `nameLower`, `isPremium`, `hasDenuvo`, `genreTokens`) yang dibangun sekali saat load.
  - Filter `Status Game` (`STANDARD/PREMIUM`) dan `Protection` (`DENUVO/NON-DENUVO`) sekarang dieksekusi langsung di index ringan (tanpa fetch metadata berulang).
  - Filter `Genres` diubah ke token overlap berbasis `GameEntry.Genre` (normalisasi split `,` + lowercase), agar konsisten dengan sumber metadata yang juga dipakai GameDetail.
  - Search diberi debounce `220ms` agar tidak men-trigger re-filter berat pada setiap ketikan.
  - Hydrate `FixEntry` untuk UI card tetap lazy hanya pada item halaman aktif (`kolom x 10`), sehingga layout/pager existing tidak berubah.
- Build: `Build succeeded` (`0 Error(s)`, `3 Warning(s)` WMC1506 lama di `HomePage.xaml`).
- Next: validasi runtime khusus beban nyata (search cepat, kombinasi filter genre+status, resize fullscreen/windowed, dan klik ke GameDetail) untuk cek latency UI dan akurasi hasil.

### 2026-05-23
- Fokus: remap sumber data `Games` ke baseline katalog metadata (`steam_data.json.gz`) tanpa mengubah layout/pola pagination.
- Perubahan:
  - `GamesViewModel` tidak lagi mengambil list dari `IBypassGamesDataService`; source awal diganti ke `IMetadataService` agar list berasal dari katalog penuh (160k baseline).
  - Ditambahkan kontrak baru `IMetadataService.GetAllCatalogAppIdsAsync()` dan implementasinya di `MetadataService` untuk expose daftar appid dari index runtime katalog.
  - `GamesViewModel` kini mengelola page secara lazy per appid: hydrate card hanya untuk item halaman aktif (`kolom x 10 baris`), mempertahankan layout card dan mekanik pager saat ini.
  - Mapping card tetap menggunakan metadata yang sama (title/publisher/poster/premium) dan tetap klik ke `GameDetailPage` dengan appid yang sama, sehingga alur detail/parity tidak berubah.
- Build: `Build succeeded` (`0 Error(s)`, `3 Warning(s)` WMC1506 lama di `HomePage.xaml`).
- Next: validasi runtime `Games` untuk search/filter di dataset besar (160k) dan cek respons pagination/resize tetap mulus.

### 2026-05-23
- Fokus: checkpoint awal sesi (sinkronisasi konteks + baseline verification sebelum edit kode).
- Perubahan:
  - Membaca dokumen wajib berurutan: `README.md` -> `AGENTS.md` -> `docs/ai/reference/ONBOARDING_ZERO_TO_PARITY.md` -> `docs/ai/reference/MIGRATION_PARITY_MATRIX.md` -> `docs/ai/AI_HANDOFF_PROMPT.md` -> `docs/ai/history/AI_HANDOFF_HOME_HISTORY.md`.
  - Menetapkan guardrail sesi: tidak redesign lintas halaman, tidak menurunkan parity GameHub, dan tetap page-by-page.
- Build: baseline build gate `Debug x64` sukses (`0 Error(s)`, `0 Warning(s)`).
- Next: lanjut eksekusi batch berikutnya dengan fokus aktif di `Games`/parity runtime sesuai prioritas terakhir handoff.

### 2026-05-23
- Fokus: stabilisasi besar `Games Page` agar parity perilaku `Home > Popular Games` tercapai (responsive grid, pagination, anti-glitch resize, dan state pager aktif).
- Perubahan:
  - **Grid + Pagination Core**
    - `GamesViewModel`: page size diubah dari statis menjadi dinamis mengikuti kolom (`kolom x 10 baris`) agar target “kebawah 10 card” tercapai.
    - `GamesPage.xaml.cs`: layout kolom tetap memakai breakpoint parity Home (`6/5/4/3`) + rasio card `1:1.5` + `ItemsWrapGrid` runtime.
  - **Anti Glitch Resize (Fullscreen/Windowed)**
    - Resize pakai debounce untuk menghindari update beruntun saat drag/transisi mode window.
    - Posisi scroll dipertahankan saat resize-update dengan capture/restore `VerticalOffset`, sehingga viewport tidak lompat ke atas.
    - Animasi transisi page disuppress saat update karena resize agar tidak terasa seperti “ganti page”.
    - Bug page aktif yang sempat balik ke page 1 saat toggle fullscreen/windowed sudah ditangani (menjaga page aktif saat kolom berubah).
  - **Autofill Bottom Row**
    - Setelah tuning anti-glitch, update kolom di jalur debounce diaktifkan kembali secara aman agar autofill card bawah tetap jalan pada fullscreen.
  - **Pager UX**
    - Tombol angka pager dibuat state-aware: hanya page aktif yang `background putih + teks hitam`; page nonaktif tetap dark.
    - Visibilitas angka page menyesuaikan total page (`ShowPage1/2/3`).
  - **Smooth Transition**
    - Next/Prev/GoTo page diberi animasi fade+slide yang lebih halus untuk perpindahan page normal (bukan resize).
  - **Parity Pattern Home Popular**
    - `Games` collection diubah ke `ObservableCollection` + sinkronisasi incremental (`add/remove/update` per item) agar tidak replace list kasar, sehingga flicker berkurang signifikan sambil mempertahankan autofill.
- Build:
  - Beberapa build normal sempat terkena file lock `NexaPlay.exe` saat app berjalan.
  - Build verifikasi menggunakan `OutDir=Debug-preview` konsisten sukses di checkpoint akhir (`0 Error(s)`, warning lama Home `WMC1506` non-blocking).
- Next:
  - Runtime QA final khusus `Games`:
    1) stress test toggle fullscreen/windowed berulang di page 1/2/3,
    2) verifikasi tidak ada kedipan yang mengganggu,
    3) verifikasi autofill baris bawah tetap penuh lintas mode window + DPI.
  - Jika masih ada micro-flicker device-spesifik, lanjut batch kecil “batched UI update during resize” tanpa ubah behavior inti/parity.

### 2026-05-23
- Fokus: stabilisasi glitch `Games` saat pagination dan transisi fullscreen <-> windowed.
- Perubahan:
  - `GamesViewModel.cs`: `UpdateGridColumns` tidak lagi reset kasar ke halaman 1; sekarang menjaga posisi list relatif dengan hitung ulang index awal item agar resize terasa stabil.
  - `GamesPage.xaml.cs`: update kolom saat resize dibuat debounce `140ms` (pola yang dipakai di histori Home) untuk mengurangi refresh beruntun/jitter saat drag resize.
  - `GamesPage.xaml.cs`: tambah animasi transisi saat ganti page (fade + slide halus) dipicu saat `CurrentPageLabel` berubah.
  - `GamesPage.xaml`: tombol angka pager `1/2/3` diubah jadi background putih dengan teks hitam sesuai request.
- Build: build normal sempat merah karena file lock `NexaPlay.exe`; build verifikasi dengan `OutDir=Debug-preview` sukses (`0 Error(s)`, `0 Warning(s)`).
- Next: validasi runtime fokus di `Games`: spam klik `Prev/Next/1/2/3` dan uji resize windowed/fullscreen berulang untuk cek apakah glitch sudah hilang total.

### 2026-05-23
- Fokus: ubah logika page `Games` menjadi 10 baris kebawah per halaman (kolom tetap adaptif seperti `Home > Popular`).
- Perubahan:
  - `GamesViewModel.cs`: ganti page size statis `10` menjadi dinamis `kolom x 10` (`RowsPerPage=10`, `PageSize => _gridColumns * RowsPerPage`).
  - `GamesViewModel.cs`: tambah `UpdateGridColumns(int columns)` untuk sinkron jumlah item per halaman saat lebar grid berubah (fullscreen/windowed).
  - `GamesPage.xaml.cs`: setelah `ApplyGamesGridLayout`, kirim jumlah kolom aktif ke ViewModel agar pagination ikut pola layout runtime.
- Build: `Build succeeded`, `0 Error(s)`; warning non-blocking termasuk lock file `NexaPlay.exe` karena app sedang berjalan.
- Next: validasi visual di runtime bahwa tiap halaman terisi penuh 10 baris kebawah untuk semua mode window, lalu fine-tune jika ada gap sisa di row terakhir.

### 2026-05-23
- Fokus: rapikan spacing card `Games` agar parity `Home Popular` + set page size kecil untuk performa UX list.
- Perubahan:
  - `GamesPage.xaml`: `GridViewItem` margin diubah `0 -> 8` agar gap horizontal/vertikal antar card sama ritmenya dengan `Home`.
  - `GamesPage.xaml`: corner radius card disamakan ke `12` (root + image + gradient layer) agar kontur card tidak terlihat “pecah” antar item.
  - `GamesViewModel.cs`: `PageSize` diubah `30 -> 10` sesuai request “kebawahnya 10 card”.
- Build: setelah patch batch ini dijalankan build ulang (Debug x64) untuk validasi.
- Next: validasi visual langsung di window app; jika masih ada deviasi, copy nilai spacing persis dari template `Home` (badge/title offset) ke `Games`.

### 2026-05-23

- Fokus: parity UI `Games` terhadap mekanik layout `Home Popular` + stabilisasi UX filter/search/pager.
- Perubahan:
  - `GamesPage` top bar dipoles bertahap: alignment field search, logo kiri, tombol search icon putih, dan tips SteamDB.
  - Overlay filter `Games` distabilkan: jarak checkbox `Status Game` disamakan ritmenya dengan `Genre`, panel tetap hitam solid dan melayang di atas card.
  - Animasi buka/tutup filter ditambah (fade + slide halus) di `GamesPage.xaml.cs`.
  - Pager diubah dari posisi melayang ke **footer konten** (dipindah ke `GridView.Footer`) dengan model `Prev | 1 | 2 | 3 | Next`.
  - Crash `RelayCommand<int>` akibat `CommandParameter` string diperbaiki dengan parsing aman di `GoToPage(string pageText)`.
  - Engine layout card `Games` diparitas-kan dengan `Home Popular`: `GamesGrid_SizeChanged` + `ApplyGamesGridLayout` memakai breakpoint kolom `6/5/4/3`, perhitungan slot width, rasio card `1:1.5`, dan set `ItemsWrapGrid.ItemWidth/ItemHeight/MaximumRowsOrColumns` secara runtime.
  - Warning `CS0219` di `MainWindow.xaml.cs` dibersihkan (variabel `title` tidak dipakai).
- Build: checkpoint terakhir `Build succeeded`, `0 Error(s)`, warning tersisa `WMC1506` lama di `HomePage.xaml`.
- Next: lanjutkan parity logika `Games` load-more/fill-row bawah mengikuti pola `Home` (target rows penuh per kolom) sebelum masuk integrasi metadata besar 160k.

### 2026-05-23

- Fokus: Stabilitas awal transisi fokus dari `Home` ke `Games`.
- Perubahan:
  - Fix crash `NullReferenceException` di `GamesViewModel` saat constructor (urutan inisialisasi `SelectedGenres` vs `SearchQuery` + guard null di `ApplyFiltersAndPagination`).
  - Fix crash `XamlParseException` di `GamesPage` karena resource key `NexaPrimaryButtonStyle` tidak ditemukan (style reference dihapus).
  - Crash logger dipindah ke path tetap `D:\My Project\NEXAPLAY\Apps\NexaPlay\crash.txt` dan diubah overwrite per crash terbaru (tidak append historis panjang).
  - Hotfix defensif UI `Games`: binding genre via handler + converter URL image aman untuk mencegah crash parsing image.
- Build: `Build succeeded` (`0 Error(s)`).
- Next: lanjut wiring data `Games` ke metadata source besar (160k) dengan query ringan + cache, tanpa menurunkan performa.







### 2026-05-27 (Batch : Implementasi UI Steam Sharing)
- Fokus: Menambahkan tampilan khusus untuk "Steam Sharing" (Akun Steam) di dalam BypassGameDetailPage untuk mengakomodasi instruksi panjang.
- Perubahan:
  - FixEntry.cs: Menambahkan properti Username.
  - BypassGamesDataService.cs: Memperbarui ParseFixGamesJson dan ParseSteamGamesJson untuk mengekstrak field username.
  - BypassGameDetailViewModel.cs: Menambahkan logika ShowSteamSection, mapping SteamUsername / SteamPassword, serta implementasi command untuk *Copy* data dan ReportAccountCommand.
  - BypassGameDetailPage.xaml: Membungkus section bypass 3rd party sebelumnya dan menambahkan <StackPanel> baru khusus untuk ShowSteamSection.
  - BypassGameDetailPage.xaml: Mendesain grid informasi akun dan integrasi YouTube dengan WebView2 di kolom kiri, serta layout grid numbering instruksi (1-12) panjang yang tertata rapi di kolom kanan.
  - Memperbaiki parsing tag </Grid> yang tertinggal dan menghapus properti invalid ClipToBounds pada tag XAML.
- Build: Build Succeeded, 0 Error(s).
- Next: Implementasi tombol "Mulai Bypass" untuk akun yang bukan steam sharing (action command) dan penyelesaian integrasi metadata library capsule cover.

### 2026-05-27 (Batch : Fix UI Steam Account & YouTube Embed Performance)
- Fokus: Memperbaiki binding UI dan performa video YouTube khusus untuk game tipe "Akun Steam" (tanpa badge Steam Sharing) dan Cover Art 3rd Party.
- Perubahan:
  - BypassGameDetailViewModel.cs: Menambahkan pemanggilan OnPropertyChanged(nameof(CoverArtUrl)) yang tertinggal sehingga *Cover Art* (library capsule) pada section "Mohon Dibaca Sebentar" (3rd Party) dan section lainnya sekarang muncul dengan benar seperti pada page Bypass.
  - BypassGameDetailPage.xaml: Mengganti WebView2 YouTube yang me-load langsung menjadi strategi *Click-to-Play* (Thumbnail overlay dengan ikon *Play*) demi menjaga performa aplikasi agar tidak lemot saat halaman dibuka.
  - BypassGameDetailPage.xaml.cs: Menambahkan event handler TutorialThumbnail_Tapped yang secara dinamis melakukan inisialisasi EnsureCoreWebView2Async() dan memuat URL YouTube hanya saat pengguna menekan tombol Play pada thumbnail.
- Build: Build Succeeded, 0 Error(s).
- Next: Menunggu validasi user, lalu lanjut ke pembuatan fungsi aksi tombol "Mulai Bypass".

### 2026-05-27 (Batch : Implementasi Dapatkan Kode Verifikasi Steam Guard)
- Fokus: Menambahkan fitur pengambilan kode Steam Guard langsung dari email master secara otomatis via IMAP untuk game tipe Akun Steam.
- Perubahan:
  - Menginstal package MailKit dan MimeKit.
  - FixEntry.cs & BypassGamesDataService.cs: Menambahkan dan mem-parsing properti DapatkanKode.
  - SteamGuardService.cs: Membuat service IMAP baru (berjalan secara asinkron) untuk menyaring kode 5 karakter terbaru dari noreply@steampowered.com.
  - BypassGameDetailViewModel.cs: Menambahkan command GetSteamGuardCodeAsync dan state pendukung (ShowDapatkanKode, SteamGuardCode, IsLoadingKode).
  - BypassGameDetailPage.xaml: Menambahkan seksi UI "Dapatkan Kode Verifikasi" di bawah section Password dengan tombol trigger dan animasi loading ProgressRing.
- Build: Build Succeeded (x64), 0 Error(s).
- Next: Implementasi tombol "Mulai Bypass" untuk akun yang bukan steam sharing (action command) dan penyelesaian integrasi akhir.

### 2026-05-27 (Batch : Redesign UI & UX Dapatkan Kode Steam Guard)
- Fokus: Memperbaiki tata letak (layout) dan pengalaman pengguna pada bagian "Dapatkan Kode Verifikasi" berdasarkan feedback, agar tidak berdesakan dan tampil lebih rapi.
- Perubahan:
  - BypassGameDetailViewModel.cs: Menambahkan properti `HasSteamGuardCodeResult` untuk trigger visibilitas papan hasil, `IsSteamGuardCodeSuccess` untuk memvalidasi format kode, dan `CopySteamGuardCode()` untuk fitur penyalinan teks hasil kode.
  - BypassGameDetailPage.xaml: Memisahkan teks judul dan teks instruksi menggunakan `StackPanel` (Spacing=4) agar jarak vertikal lebih proporsional dan tidak mepet.
  - BypassGameDetailPage.xaml: Mengubah tata letak "Dapatkan Kode" menjadi form horizontal di samping teks (menggunakan Grid) agar selaras dengan desain *modern-app*.
  - BypassGameDetailPage.xaml: Menambahkan elemen Papan Hasil (Border gelap) yang akan muncul otomatis usai loading selesai (`ProgressRing` berhenti).
  - BypassGameDetailPage.xaml: Papan Hasil mendukung teks panjang (Wrap) agar pesan error yang panjang tidak terpotong (contoh: "Tidak ada kode Steam yang Masuk!!...").
  - BypassGameDetailPage.xaml: Jika pengambilan kode berhasil (5 karakter valid), papan hasil akan menampilkan tombol "Copy Code" di sebelah kanannya yang tersambung dengan fitur copy clipboard.
- Build: Build Succeeded (x64), 0 Error(s).
- Next: Finalisasi dan melanjutkan ke fungsionalitas "Mulai Bypass Game".

### 2026-05-27 (Batch : Pemisahan Instruksi & Styling Khusus Steam Sharing)
- Fokus: Memisahkan dan merapikan panduan "Instruksi Penggunaan" berdasarkan kategori akun (Family Sharing vs Offline Mode) serta memastikan konsistensi desain warna monokrom NexaPlay.
- Perubahan:
  - BypassGameDetailPage.xaml: Memecah blok "Instruksi Penggunaan" menjadi dua versi. Versi 1-12 untuk akun biasa (Family Sharing) dan versi 1-6 khusus untuk akun kategori `steam-sharing` (Offline Mode).
  - BypassGameDetailPage.xaml: Menukar (*swap*) binding logika visibilitas (`InverseBoolToVis` dan `BoolToVis` terhadap `ShowSteamSharingBadge`) agar instruksi Family Sharing muncul pada game *SteamAccount* biasa, dan instruksi Offline Mode muncul pada game dengan *badge* `steam-sharing`.
  - BypassGameDetailPage.xaml: Mendesain ulang gaya kotak peringatan (Step 5 - PENTING Aktifkan Offline Mode) dengan layout spesifik (border kiri lebih tebal) namun mengembalikan palet warnanya menjadi murni monokrom (hitam, putih, abu-abu gelap) tanpa warna-warni bawaan referensi gambar.
- Build: Build Succeeded (x64), 0 Error(s).
- Next: Menambahkan logika untuk mengeksekusi game (Mulai Bypass / Aktivasi Offline).




# Checkpoint 2026-09-14 - Local SQLite Catalog Migration

- General listing memakai bundled `data/catalog/catalog_seed.sqlite` dan runtime `%LocalAppData%\NexaPlay\Data\catalog.sqlite`.
- Games search/filter/count/paging berjalan sebagai query SQLite parameterized; full RAM filter index dan `games_filter_index_cache_v3.json` retired.
- Home popular memakai `appid_populer.json` lalu batch lookup SQLite dengan urutan feed tetap; Library memakai `.lua` sebagai membership dan SQLite untuk card tanpa detail N+1.
- Full detail R2, Bypass JSON, cover pipeline, license, app update, dan flow lain di luar catalog tetap.
- Catalog update memakai R2 `catalog_manifest.json` format final dan patch JSON sequential dengan validasi size/SHA/version serta transaction per patch. Tidak ada remote full SQLite.
- Build Debug x64 dan Release publish sukses; self-check SQLite lulus; launch Release menampilkan `MainWindow`, bootstrap runtime v2 163.262 row, dan Home merender popular games.
- Audit aktual: `../docs/ai/analysis/docs\ai\analysis\DATA_FLOW_AUDIT.md` bagian `Migration Status - Local SQLite Catalog`.

# Checkpoint 2026-09-14 - Final Data-Flow Optimization

- `library_capsule.json(.gz)`, `GameCoverIndexService`, dan `ListingCoverResolver` retired dari runtime; nama legacy tersisa cleanup-only.
- Home Popular memakai ordered-distinct feed + SQLite batch dan render local cards sebelum cover download. Home Recent maksimal 12 memakai local rows dulu lalu bounded `Metadata/{appid}.json` enrichment.
- Bypass listing local-only + satu SQLite batch, zero full-detail request. Bypass Detail tetap lazy full metadata setelah click.
- Games memakai Rp100K floor, price bands A-E, local-date deterministic 3-page candidate blocks, visible-page hydration, exact/normalized search, dan one-page-ahead prefetch.
- Empat shared dynamic feed punya satu downloader (`DynamicFeedRefreshService`), validated ETag atomic writes, local-first background refresh, dan targeted invalidation.
- Cover cache cap 250 MB trim ~200 MB. Detail TTL 7 hari, cap 100 MB trim ~90 MB, atomic write, in-flight dedup, corrupt repair, stale fallback, dan clear epoch.
- SelfCheck lulus. Final bundled-seed median: default 17.870 ms; Premium 98.426 ms; Standard 90.102 ms; Denuvo 87.701 ms; Genre Action 172.891 ms; combined 164.238 ms.
- Clean Debug x64 build dan self-contained Release publish lulus. Debug/Release process smoke responsif tetapi license gate menampilkan network error; page-level GUI dan live request-count tetap unverified.
- Audit authority aktual: `../docs/ai/analysis/docs\ai\analysis\DATA_FLOW_AUDIT.md` bagian `Final Data-Flow Optimization - Actual Result`.

## Online-Fix checkpoint — 2026-10-27

Current Online-Fix authority is only adii83/Nexaplay-Metadata-Override/main/online_fix.json.
LuaTools and generic Win64 fallback sources are removed from runtime code.
OnlineFixCatalogService uses GitHub Contents API raw media, ETag, no-cache and a unique query key;
startup/detail/action share one gate, 10-minute success cooldown, 1-minute ordinary failure cooldown,
and GitHub rate-limit backoff. Failed refreshes preserve validated cache but reject availability/apply
until revalidation succeeds. Startup is background and failure-safe.
OnlineFixService now downloads mapped Drive packages, stages ZIP/RAR/7z, validates paths/checksums,
backs up original bytes and commits through a durable recovery journal in the game directory.
Remove restores originals, protects modified files and preserves failed recovery state.
UI consumes typed results, stays busy through cancellation, and rejects stale progress/navigation updates.
Debug x64 builds and full NexaPlay.SelfCheck passed; 111 Online-Fix assertions and official RAR/RAR5/
solid RAR/7z/six-volume RAR fixtures passed. Live startup validated 597 mappings.
UI smoke covered Home/detail/unavailable dialog/return; physical Escape stopped further UI automation.
No actual placeholder-mapped package was installed; real public Drive links still require live package QA.
See docs/ai/reference/ONLINE_FIX.md for the full contract, constraints, and verification.

## Signing checkpoint — 2026-10-27

Investigated SignerSign 0x80093102 on published System.Management.dll. The same published bytes
and existing PFX signed and verified successfully on a temporary copy, both without timestamp and
with the configured DigiCert timestamp. The published original then signed and verified successfully.
The original transient failure is not reproducible; do not assert that the password/certificate is wrong
or that DLL corruption is confirmed. The former script's password error was a generic message.
sign-build.ps1 now skips already-valid timestamped signatures, retries sign/verify up to three times,
checks each signed file, supports -OnlyFiles, -MaxAttempts (1..5), and -ForceResign.
SigningChecks.ps1 passed five policy scenarios on Windows PowerShell 5.1 and PowerShell 7.
Debug x64 build passed. Existing signing scope/exclusions and certificate configuration are preserved.
Full publish signing subsequently completed successfully across 253 eligible files: valid timestamped
signatures were retained, remaining files signed/verified, and NexaPlay.exe final verification passed.

## Online-Fix password checkpoint - 2026-10-28

OnlineFixEntry now carries an optional top-level mapping password. Missing/null/empty selects
online-fix.me; a nonempty mapping value is passed unchanged to ReaderOptions before archive open.
Plain archives ignore the supplied password. A wrong explicit password never retries the default.
Removed the blanket encrypted-entry rejection. Crypto failures become explicit failed results;
staging/transaction protections remain and passwords are omitted from diagnostics/logs.
CRC comparisons are format-aware because encrypted RAR5 can carry keyed checksums and AES ZIP
AE-2 can store zero CRC; password/decode checks remain in SharpCompress.
Six tiny inert archive fixtures are committed under NexaPlay.SelfCheck/Fixtures/OnlineFix.
WinRAR/7-Zip are needed only to regenerate fixtures, never for app/runtime or regression execution.
213 Online-Fix assertions and the full existing regression suite pass; Debug x64 build and startup
smoke pass. Seed v7 exposed an old hardcoded seed-row count in SelfCheck; it now compares actual
rows to catalog_meta.game_count and validates SQLite quick_check.
Source changes require a fresh Release publish and signing before including this feature in an installer.
