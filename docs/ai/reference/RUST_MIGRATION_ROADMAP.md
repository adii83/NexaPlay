# Pemeliharaan roadmap migrasi Rust

## Sumber resmi dan kapan dibaca

Untuk merencanakan, mengimplementasikan, menguji atau menyerahkan pekerjaan migrasi
C#/WinUI ke Rust/Tauri, baca [roadmap HTML](rust-migration-roadmap.html) dan
[batas worktree/runtime](WORKTREE_AND_CREDENTIALS.md) sebelum memilih batch.
Roadmap ini khusus worktree `NexaPlay-Rust`, branch `codex/nexaplay-rust-migration`.
Arahan WinUI lama tetap acuan aplikasi existing; target migrasi mengikuti
[klarifikasi Tauri/Rust](../analysis/2026-12-05-target-tauri-rust.md).

HTML adalah file mandiri dengan CSS, JavaScript dan data tertanam. Data resmi
berada di elemen `<script id="roadmap-data" type="application/json">`.
Edit data di sana; persentase, urutan, kartu fitur dan checklist dihitung otomatis.
File `.private/roadmap-20261205/` hanyalah alat penyusunan awal yang ignored,
bukan generator atau sumber resmi untuk sesi berikutnya.

## Langkah setiap batch migrasi

1. Periksa Git dan handoff. Pilih task ID pada tahap pertama yang gate-nya belum
   lulus; baca source/reference yang dipetakan pada task/fiturnya dengan Graphify.
   Tetapkan lingkup kecil yang menghasilkan perilaku dapat diuji.
2. Mulai task sebagai `doing` hanya setelah semua task pada tahap `depends` selesai.
   Bila bukti mengharuskan perubahan urutan, ubah dependensi dan alasannya secara
   eksplisit; jaga ID tetap stabil untuk catatan lokal dan tautan checkpoint.
3. Implementasikan, jalankan build/tes yang relevan, dan verifikasi perilaku,
   lifecycle, performa atau recovery sesuai kriteria `accept` dan `gate`.
4. Simpan bukti di checkpoint bertanggal: task ID, perubahan, perintah/hasil,
   lingkungan, batas verifikasi, gap dan tindakan berikutnya. Hasil fixture,
   compile, GUI dan layanan nyata dicatat sesuai cakupannya masing-masing.
5. **Sebelum menutup batch**, perbarui HTML resmi: `status`, `evidence` berupa
   path checkpoint dari root repository, `updated`, `version` dan entri pertama
   `history`. Status yang sah: `todo`, `doing`, `blocked`, `done`. Gunakan `blocked`
   untuk butir yang memiliki kendala konkret, catat kendala/pemulihannya dalam
   checkpoint. Ini status task roadmap, terpisah dari mekanisme goal Codex.
6. Perbarui handoff aktif dengan versi HTML, ID hasil/gap, tautan checkpoint dan
   task berikut. Jalankan `python tools/check_migration_roadmap.py`. Setelah
   mengubah kode, jalankan `graphify update .`. Jika UI/CSS/JS HTML berubah, uji
   browser desktop/mobile, pencarian, centang, reload, ekspor dan fallback storage.

Task `done` membutuhkan bukti dan seluruh kriteria penerimaan terpenuhi. File yang
baru dibuat, dependency terpasang, build saja, atau centang pengguna di browser
bukan bukti bahwa seluruh fitur sudah parity. Task yang belum memenuhi gate tetap
`todo`/`doing`/`blocked`; jelaskan sisanya. P00 menghitung persiapan secara terpisah
dari port kode P01–P13. Persentase adalah jumlah butir, bukan bobot usaha/waktu.

## Versi dan perubahan cakupan

- Naikkan PATCH untuk progres, bukti dan koreksi kecil; MINOR untuk penambahan
  cakupan atau revisi urutan; MAJOR untuk perubahan schema/semantik status.
- Gunakan tanggal pengguna (Asia/Bangkok untuk sesi ini) pada `updated`/`history`.
- Pertahankan ID existing. Tambahkan task baru dengan suffix unik; penghapusan atau
  penggantian makna ID memerlukan catatan migrasi data draft pada riwayat.
- Jika interface/anggota `NexaPlay/Contracts` berubah, sesuaikan `contracts.members`,
  pemetaan `features`, source, fase dan uji parity. Validator memeriksa seluruh
  interface publik agar fungsi tidak hilang dari inventaris secara diam-diam.
- Source C# adalah baseline perilaku, bukan batas desain Rust. Penggabungan atau
  pemecahan trait/use case diperbolehkan bila seluruh capability tetap terwakili.

## Centang lokal dan ekspor

Centang di browser memakai localStorage sebagai **usulan lokal**, dengan badge
yang berbeda dari status resmi. Ringkasan progres resmi selalu dari JSON tertanam.
Jika penyimpanan ditolak, halaman tetap bekerja dan menawarkan ekspor dari memori.
Perilaku persistence `file://` dapat berbeda antarbrowser/path; gunakan ekspor
sebelum memindahkan file, mengganti browser atau membersihkan data browser.

Ekspor berisi versi dasar, waktu, ID dan usulan boolean. Bila pengguna membawa
ekspor, cocokkan versi/ID dan bukti implementasinya sebelum mengubah status resmi.
HTML tidak menulis repository sendiri, dan AI tidak menganggap browser storage
sebagai keadaan proyek. AI tetap wajib memperbarui file resmi pada setiap batch.

## Batas cakupan dan penerimaan akhir

Hasil `rust-anything analyze` wajib direkonsiliasi dengan source. Audit 9 Desember
menemukan WinUI terdeteksi sebagai library, UI/tes tidak dikenali dalam scope
laporan, dan ready dapat berarti nol export. Lihat [audit roadmap](../analysis/2026-12-09-audit-roadmap-rust-anything.md).
Gunakan satu leaf domain dengan corpus/diff pada P02 sebelum Games P03. Untuk
async/instance/Win32/UI yang tidak didukung bridge, tentukan harness khusus dan
catat gap; `app lift` atau detector obligation kosong bukan sertifikat GUI.

Keputusan pengguna 27 Desember 2026, v1.2.0. Teruskan P02–P09 tanpa
menunggu atau menanyakan VM. P01-07 memuat kemasan host dan simulasi.
P10-08 mengambil alih bukti Windows 10 1809 x64 bersih dan WebView2 offline.
Jika lingkungan belum tersedia pada P10, lanjutkan pekerjaan independen
dan catat perpindahan sisa verifikasi ke P12-03 secara eksplisit. Jangan
mengklaim dukungan atau hasil uji yang belum dijalankan.

P00-08 memetakan dependency/end state/cara uji. P01-07–P01-09 membuktikan kemasan,
bridge Sharing dan dependency berisiko lebih awal. Probe tersebut tidak mengizinkan
port seluruh fitur di P01 atau melewati isolasi runtime. Perubahan expected data,
normalisasi, toleransi atau known differences mengikuti keputusan pengguna dan
dicatat; tes yang melemah tidak menjadi bukti parity baru.

Roadmap mencakup capability client, seluruh interface publik, dependensi backend
dan rilis; bukan audit setiap helper privat atau keadaan produksi. Python Sharing,
Builder, SQLite server Sharing, kontrak R2 dan Supabase tetap di domain existing.
Pilihan frontend, engine arsip, perilaku FTS5 dan angka target performa memerlukan
keputusan/pembuktian pada tahapnya. Tes memakai profile/copy/fixture tersendiri;
operasi akun/provider/Steam/Defender/layanan nyata mengikuti lingkup instruksi
pengguna. Cutover mengikuti semua gate dan penerimaan pengguna, bukan jumlah centang.
