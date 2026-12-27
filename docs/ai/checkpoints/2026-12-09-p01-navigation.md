# P01-04 — Token desain dan navigasi dasar selesai

Tanggal: **9 Desember 2026**, Asia/Bangkok. Workspace `NexaPlay-Rust`, branch
`codex/nexaplay-rust-migration`. Roadmap **v1.1.3**: P00 8/8, P01 **4/9**,
port/fondasi P01–P13 **4/88** task. Batch ini hanya menutup **P01-04**.
Gate keseluruhan P01 masih terbuka; tidak memulai P01-05 atau P02.

## Implementasi

- [Token CSS](../../../desktop/src/tokens.css) membawa warna netral dari
  `NexaPlay/App.xaml`, Segoe UI, unit spacing, radius dan ukuran sidebar/nav
  dari `MainWindow.xaml`. Brand SVG byte-identik dengan asset existing.
- [App.svelte](../../../desktop/src/App.svelte) menyediakan satu sidebar dengan
  Home, Games, Library, Bypass Games, Steam Sharing dan Settings, compact 68px /
  lebar 200px, active marker serta topbar **Kembali**.
- [Inventaris route](../../../desktop/src/navigation.ts) memisahkan keenam
  tujuan; native History API mendukung Back/Forward, reload dan percabangan.
  Klik halaman aktif tidak menambah entry. Judul dokumen mengikuti route.
- Fokus menuju heading setelah perpindahan halaman, skip link, urutan Tab
  native dan outline fokus tersedia. Link tidak diberi role menu/menubar.
  Label compact tetap memiliki nama aksesibel.

[Kontrak teknis dan batasnya](../reference/P01_NAVIGATION_SHELL.md) menjelaskan
detail untuk tahap selanjutnya. Semua halaman selain Home persiapan berisi
kerangka **Halaman sedang disiapkan**. Belum ada katalog/query, akun, lisensi,
operasi Steam atau port use case C#. Rust profile/command tidak diubah.

## Build dan pemeriksaan otomatis

Lingkungan tetap pada [checkpoint fondasi](2026-12-09-p01-shell-foundation.md):
Windows 11 x64, Rust/cargo 1.100.1 MSVC, WebView2 158.0.4370.61,
Node 24.15.0, Tauri 2.13, Svelte 5.60.2 dan DPI 125%.
Tidak ada dependency atau perubahan lockfile baru.

| Pemeriksaan | Hasil |
| --- | --- |
| `tools/migration.ps1 BuildDebug` | Exit 0; svelte-check 0 error/0 warning, Vite dan build native berhasil. |
| `tools/migration.ps1 BuildRelease` | Exit 0; EXE optimized berisi asset navigasi yang sama. |
| `tools/migration.ps1 Check` | Exit 0; frontend, fmt, 3 tes isolasi profil, clippy warnings-as-errors lulus. |
| Asset brand / source WinUI | SVG identik; `git diff --numstat -- NexaPlay` kosong. |

JS build 47,64 kB (gzip 18,94 kB), CSS 5,84 kB (gzip 1,65 kB).
Angka ini ukuran asset, bukan benchmark startup/RAM atau parity aplikasi penuh.
Log mentah lokal: `.private/p01-04-20261209/{build-debug,build-release,check}.log`.

## Pengujian desktop — agent-desktop

Seluruh otomasi UI batch ini memakai **skill agent-desktop**. State tool memakai
`AGENT_DESKTOP_HOME` terpisah yang sudah digunakan di batch fondasi; ACL existing
tidak diubah. Snapshot depth 22 membaca konten WebView setelah render.

| Skenario | Bukti dan hasil |
| --- | --- |
| Home awal | Status Rust **Aplikasi siap.**, route/title Home, Kembali disabled. [Capture Debug](assets/2026-12-09-p01-navigation/debug-home.png). |
| Enam tujuan | Link Games→Library→Bypass Games→Steam Sharing→Settings membuka heading, URL dan title yang benar; setiap perpindahan memfokuskan h1. Snapshot per tujuan tersimpan pada folder artifact. |
| Back dan klik berulang | Klik Settings aktif tidak menambah entry; lima Kembali kembali persis Sharing→Bypass→Library→Games→Home lalu disabled. [Hasil](assets/2026-12-09-p01-navigation/navigation-results.json). |
| Cabang/Forward/reload | Games→Library→Back→Sharing→Back→Home; Forward menuju Games lalu Sharing (cabang Library terbuang). Reload Sharing mempertahankan route/depth, Back kembali Games. [Hasil](assets/2026-12-09-p01-navigation/history-results.json). |
| Keyboard | Fokus brand, Tab→Home→Games, Enter membuka Games dan fokus h1; Shift+Tab dari h1 menuju Kembali, Enter kembali Home. [Tab Games](assets/2026-12-09-p01-navigation/debug-tab-games.json), [Shift+Tab](assets/2026-12-09-p01-navigation/debug-shift-tab-back.json), [fokus terlihat](assets/2026-12-09-p01-navigation/debug-keyboard-focus.png). |
| Skip link | Shift+Tab dari brand memfokuskan **Lewati navigasi**, Enter memfokuskan heading Settings; URL tetap #settings. [Capture](assets/2026-12-09-p01-navigation/debug-skip-link.png), [target](assets/2026-12-09-p01-navigation/debug-skip-target.json). |
| Compact | Resize 500×680 physical px /125%: sidebar ringkas, link Settings tetap dapat dipilih, fokus dan konten terlihat. [Capture](assets/2026-12-09-p01-navigation/debug-compact-settings.png). |
| Release | EXE dijalankan dari cwd berbeda; seluruh tujuan dan lima Back diuji ulang, root disabled. [Hasil](assets/2026-12-09-p01-navigation/release-navigation-results.json), [capture](assets/2026-12-09-p01-navigation/release-home.png). |
| Penutupan | Tombol native Close mengakhiri proses Debug maupun Release. Tidak meninggalkan shell uji berjalan. |
| Isolasi | Hash **567 file NexaPlay +56 file NexaPlayPlugin** sebelum/sesudah identik. Hanya profil migration yang dipakai. |

Catatan interpretasi: snapshot sesudah klik halaman yang sudah aktif tidak
diwajibkan memfokuskan h1 karena tidak terjadi navigasi; fokus link aktif boleh
bertahan. Assertion fokus tetap dijalankan pada semua perpindahan halaman.
Reload awal juga tidak memaksa fokus, sedangkan Back setelah reload memfokuskan h1.

CLI press dengan target app/window menolak verifikasi fokus sebelum input dikirim.
Uji keyboard memakai press pada foreground setelah target/fokus shell diverifikasi,
lalu setiap hasil dibuktikan lewat snapshot baru. Tidak menganggap respons
`delivered_unverified` sebagai bukti aksi tanpa readback. Tidak memakai Computer Use.

## Batas dan langkah berikut

Ini penerimaan token/struktur/navigasi shell, bukan screenshot pixel-parity semua
halaman XAML. Screen reader nyata, forced-colors OS, full DPI matrix, startup
failure, lifecycle lengkap dan penutupan lewat semua metode tetap belum dibuktikan.
Tidak ada benchmark perangkat rendah, installer, live provider, cutover atau
perubahan perilaku domain. Corpus P00 dan source/kredensial C# tidak disentuh.

Berikutnya **P01-05**, pembatasan command/config privat dan penolakan payload/origin
yang tidak sah. P01-06–P01-09 tetap terbuka; P02 menunggu seluruh gate P01.
Tidak ada commit, push, deploy atau perubahan worktree harian.

## Verifikasi penutupan

- Validator roadmap lulus: **v1.1.3**, 14 tahap, 96 task (12 done), 31 fitur,
  30 interface dan 123 referensi valid. CSS/JS renderer HTML tidak diubah;
  pembaruan roadmap hanya JSON status/bukti/versi/riwayat dan catatan keputusan.
- **43 snapshot native lengkap** diverifikasi: judul dokumen/heading konsisten
  dan keenam link tersedia. Snapshot mencakup observasi berulang; ini bukan
  klaim 43 fitur aplikasi sudah parity.
- Tautan lokal aktif, fingerprint source/EXE/artifact dan hash 623 file data
  harian tersimpan pada [verification.json](assets/2026-12-09-p01-navigation/verification.json).
  `git diff --check` lulus, source WinUI tidak berubah dan worktree harian tetap main.
- `graphify update .` exit 0, AST-only tanpa LLM: **5368 node, 12475 edge,
  297 community**. Graph HTML memakai community view karena >5000 node;
  39 label menyesuaikan hub. Tidak melakukan semantic refresh dokumen atau
  meminta refresh label berbayar.

Checkpoint, indeks, referensi shell dan handoff sudah diperbarui. P01-05–P01-09
tetap todo; seluruh status P02–P13 dipertahankan.
