# Analisis urutan migrasi NexaPlay — 5 Desember 2026

Pembaruan 9 Desember: [audit setelah rust-anything](2026-12-09-audit-roadmap-rust-anything.md)
mempertahankan urutan utama dan memperkuat gate awal pada roadmap v1.1.0.
Angka/status di bawah merupakan snapshot penyusunan 5 Desember.

## Hasil dan dasar pemetaan

Pengguna meminta analisis fitur/arsitektur/fungsi untuk merencanakan migrasi
bertahap, disajikan sebagai HTML rapi dengan diagram, checklist progres dan
instruksi AI yang mewajibkan pembaruannya. Hasil resmi ada di
[roadmap HTML](../reference/rust-migration-roadmap.html); aturan pemeliharaannya
di [panduan roadmap](../reference/RUST_MIGRATION_ROADMAP.md).

Pemetaan memakai Graphify, seluruh permukaan interface `NexaPlay/Contracts`,
composition root, struktur Core/Infrastructure/Presentation/SelfCheck, handoff
terbaru, [peta arsitektur](2026-12-05-peta-arsitektur-menyeluruh.md),
[target Tauri/Rust](2026-12-05-target-tauri-rust.md), dan referensi
Add Game, Online-Fix, Plugin, Sharing serta worktree/kredensial.
Anggota fungsi/properti/event interface publik disimpan sebagai inventaris pada
HTML dan dibandingkan dengan source oleh validator. Implementasi kredensial
privat tidak dibaca; yang dirujuk hanya template sanitasi.

Analisis dilakukan pada tingkat capability dan kontrak, bukan setiap fungsi
privat. Tidak ada audit live backend, schema/RLS Supabase, akun/provider, game
nyata atau installer baru. Hasil pengujian C#/Python yang dikutip adalah sesi
sebelumnya; tidak dipresentasikan sebagai hasil port Rust.

## Urutan dan alasan dependensi

| Tahap | Hasil yang harus dibuktikan | Mengapa di posisi ini |
| --- | --- | --- |
| P00 | Acuan, kontrak fixture, ukuran penerimaan | Perilaku/performa yang dijaga harus diketahui sebelum rewrite. |
| P01 | Shell Tauri dan profil runtime terpisah | Source worktree saja tidak memisahkan AppData/Steam/layanan. |
| P02 | Core, job/cancel, blocking worker, persistence | Menjadi kontrak bersama seluruh fitur berikutnya. |
| P03 | Satu alur Games lokal dari query sampai UI | Membuktikan stack dan performa dengan data nyata sebelum memperluas cakupan. |
| P04 | Bootstrap, patch, lima feed, overlay, cache | Menetapkan satu pemilik data dan invalidasi sebelum semua halaman memakai data dinamis. |
| P05 | Home, Library baca, detail, listing Bypass | Menyelesaikan navigasi/data/UI sebelum mengaktifkan mutasi sistem. |
| P06 | Lisensi, gate, profil Standard, Settings/startup | Entitlement tersedia sebelum akses akun dan operasi nyata. |
| P07 | Sharing website/native, Guard, quota, kunjungan | Memerlukan model identitas, lifecycle UI dan gate lisensi. |
| P08 | Steam/Windows, lease, helper, IPC, UAC | Fondasi tindakan yang menulis file dan memulihkan proses. |
| P09 | Plugin, Add/Remove dan Restart | Lokasi Lua aktif/suspended dan shared orchestration harus konsisten. |
| P10 | Online-Fix dan durable recovery | Membuktikan corpus arsip dan transaksi pemulihan yang kompleks. |
| P11 | Bypass file dan target AppID | Menjaga semantik direct extraction dan hasil perubahan parsial. |
| P12 | Updater, packaging/signing, migrasi state | Aplikasi harus bisa didistribusikan dan dipulihkan sebelum cutover. |
| P13 | Parity menyeluruh dan cutover | Performa, UI, data, recovery dan artifact akhir dinilai bersama. |

Urutan default sengaja satu tahap utama pada satu waktu. Urutan tersebut adalah
rekomendasi perencanaan; perubahan dependensi diperbolehkan dengan alasan/bukti
yang dicatat. Ini bukan instruksi mengeksekusi semua port dalam sesi pembuatan
roadmap. Setiap tahap dipecah menjadi butir kecil berkriteria penerimaan.

## Invariant yang berisiko hilang saat rewrite

- Katalog listing SQLite dan metadata detail R2 adalah jalur berbeda; Home Recent
  hanya enrichment terbatas. Lima feed punya pemilik downloader bersama.
- Nama effective dan proteksi runtime override harus masuk pencarian/klasifikasi.
  FTS5 token/prefix/trigram tidak otomatis sama dengan substring existing.
- AppID, EffectiveTargetAppId, tier, protection, Denuvo dan third-party tetap konsep
  berbeda. Duplicate AppID pada Sharing tidak menghapus identitas kartu/akun.
- Akun website dan JSON memiliki routing kode/laporan serta quota berbeda.
  `access_id/account_id/revision` dipertahankan; perubahan capability OTP tidak
  boleh mengubah identitas login atau memicu auto-rebind kartu lama.
- Add Game memasang Lua/manifest tanpa restart otomatis. Restart adalah aksi
  terpisah. Library mengikuti Lua terkelola termasuk state plugin suspended.
- Online-Fix memakai staging, backup dan journal; bypass file mengekstrak langsung
  dan melaporkan `GameFilesMayHaveChanged`, tanpa klaim rollback penuh.
- Parent tetap izin biasa. Maintenance mencoba izin biasa dahulu; bypass meminta
  UAC di awal. Sharing violation berbeda dari access denied. Cancel/crash/UAC
  decline adalah bagian parity, bukan hanya jalur sukses.
- Cache epoch menolak write-back pekerjaan lama. Clear Cache, Clear Data dan
  state plugin berbeda scope; engine C#/Rust tidak berbagi writer aktif.
- Format arsip/password/CRC perlu seluruh fixture existing sebelum engine dipilih.
  Versi aplikasi, katalog dan plugin bukan satu nomor versi.

## Keadaan progres awal

P00 workspace/target/roadmap tercatat; Release benchmark baru, matriks acceptance,
fixture kontrak lintas bahasa dan ambang penerimaan masih terbuka. Seluruh butir
P01–P13 belum dimulai: tidak ada scaffold Rust, dependency baru atau port runtime
pada pekerjaan ini. Pilihan Svelte masih usulan. Diagram target adalah rancangan.

Status resmi terdapat hanya pada JSON tertanam HTML. Centang browser merupakan
catatan lokal yang bisa diekspor untuk dibahas, agar tidak mengubah klaim selesai
tanpa bukti. Statistik persiapan dipisahkan dari progres port. Progres berdasarkan
jumlah butir, bukan usaha/waktu. Validator memeriksa coverage interface, anggota,
dependensi, bukti selesai, path dan konsistensi versi.

Hasil verifikasi dan batas sesi tercatat pada
[checkpoint HTML](../checkpoints/2026-12-05-roadmap-migrasi-html.md).
