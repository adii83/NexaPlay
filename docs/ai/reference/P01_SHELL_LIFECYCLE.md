# Lifecycle shell migration — P01-06

Shell tetap memakai asset lokal, satu window dan profil `org.nexaplay.migration`.
Startup hanya memvalidasi/membuat direktori tetap, membaca konfigurasi privat
opsional yang dibatasi 16 KiB, menulis diagnostik kecil dan membuka WebView2.
Tidak memuat katalog, melakukan enumerasi data, login atau menunggu provider.
Pekerjaan domain/data besar berikutnya harus dilakukan setelah shell siap.

## Startup dan penutupan

`main.rs` memisahkan pembangunan runtime, setup dan event loop. Kesalahan setup
yang diperkirakan ditangani di dalam callback: dialog native `rfd` menampilkan
pesan statis dan satu langkah pemulihan, kemudian `app.exit(1)` mengantrekan
penutupan. Mengembalikan Err dari callback setup Tauri akan menyebabkan panic;
ini bukan jalur recovery aplikasi. `run_return` memberi kode keluar sesudah
cleanup. Tidak ada plugin dialog atau kapabilitas IPC tambahan.

Close window utama mengantrekan exit 0 satu kali; shell belum memiliki pekerjaan
background/tray. Destroyed menjadi pengaman saat window terakhir hilang.
Harness boundary dua window mempertahankan penutupan normal per window.
Reopen membuat runtime baru dan memakai profil migration yang sama.

## Diagnostik backend

`logs/lifecycle.jsonl` berisi JSON Lines schema 1: PID, waktu Unix milidetik,
waktu sejak proses masuk main, event dan field numerik/kode enum. Event meliputi
startup/profile/config/window/page/UI ready, resize/DPI, close dan exit.
UiReady adalah penerimaan request status sah pertama; snapshot native tetap
diperlukan untuk membuktikan frontend sudah menampilkan **Aplikasi siap.**
Tidak mencatat path, URL, isi request, konfigurasi atau raw exception.

Rotasi dibatasi **256 KiB per file**, satu file sebelumnya
`lifecycle.previous.jsonl`; resize disampel paling sering 100 ms. File log yang
berupa direktori/symlink/reparse ditolak. Penulisan pertama harus berhasil untuk
melanjutkan startup; event setelah itu bersifat best effort. Tidak ada retensi
tak terbatas, jaringan log atau telemetry. `shell.log` lama tidak lagi ditulis.

Jika profil/log utama belum tersedia, error awal mencoba profil diagnostik temp
`%TEMP%/NexaPlayMigrationDiagnostics/org.nexaplay.migration/logs/` dengan validasi
ancestor yang sama. Jika lokasi fallback juga gagal, dialog tetap tersedia;
aplikasi tidak menjamin persistensi log pada disk penuh/tidak dapat ditulis.
Kode kegagalan meliputi `runtime`, `profile`, `log`, `config`, `webview` dan `window`.
Sejak [P01-07](../checkpoints/2026-12-27-p01-package.md), Windows memeriksa
`tauri::webview_version()` sesudah log siap dan sebelum membaca konfigurasi.
Jika runtime tidak dapat ditemukan, satu dialog menjelaskan cara memasang
WebView2, log menyimpan `webview` dan proses keluar dengan kode 1.

## Probe uji terpisah

Bangun dari folder desktop dengan Cargo pada PATH proses:

```powershell
npm.cmd run tauri -- build --debug --no-bundle --features lifecycle-probe
```

Salin EXE hasil ke lokasi privat sebelum membangun normal. Feature ini memakai
profil temp berawalan `nexaplay-lifecycle-`, bukan LocalAppData normal. Kontrol
berikut hanya dikompilasi untuk probe, tidak ada dalam build normal:

| Variabel backend | Nilai |
| --- | --- |
| `NEXAPLAY_LIFECYCLE_CASE` | `normal`, `invalid-config`, `profile-blocked`, `log-blocked`, `large-data-offline` |
| `NEXAPLAY_LIFECYCLE_ROOT` | Base absolut di bawah TEMP, basename berawalan `nexaplay-lifecycle-`; opsional untuk recovery pada fixture yang sama. |
| `NEXAPLAY_LIFECYCLE_ZOOM` | `1`, `1.25`, `1.5`, `2`; renderer zoom WebView2, bukan perubahan DPI monitor. |

Invalid config menulis JSON sintetis rusak; profile/log blocked membuat konflik
jenis file/direktori; large-data membuat file inert 64 MiB yang tidak dibaca
startup. Root baru digunakan setiap kasus; untuk recovery perbaiki hanya fixture
rusak lalu jalankan case normal di root yang sama. Jangan gunakan kredensial asli.
All-features tanpa case eksplisit tetap menjalankan harness boundary.

Pengujian desktop memakai skill **agent-desktop**: snapshot sebelum aksi,
ref terbaru untuk click, snapshot/capture sesudah perubahan, serta verifikasi
PID/kode exit di luar GUI. Uji resize wide/compact/minimum, maximize/restore,
minimize/restore, close/reopen Debug/Release, dialog gagal awal dan recovery.
Render zoom 100/125/150/200% adalah uji reflow tambahan. DPI Windows, ukuran
fisik dan zoom dicatat terpisah; lintas monitor/perubahan DPI nyata membutuhkan
lingkungan yang menyediakan skala tersebut.

Bangun kembali **normal Debug dan Release tanpa feature** setelah Check/probe;
periksa ACL dan marker binary agar harness tidak terbawa. Detail hasil dan
batas aktual ada di [checkpoint P01-06](../checkpoints/2026-12-09-p01-lifecycle.md).
Kemasan host diuji pada P01-07. Uji Windows minimum dan instalasi offline
pada mesin bersih tercatat di P10-08.

`agent-desktop close-app` mengalami timeout dan meninggalkan run aktif pada
batch ini; penyebab belum dipastikan. Jangan memakainya sebagai bukti exit.
Gunakan tombol Close native +verifikasi PID. Dua run Release baru pada jalur
tersebut exit 0; kompatibilitas close-app masih perlu investigasi sebelum QA
rilis P13. Detail run gagal/cleanup ada di checkpoint, tidak dihitung lulus.
