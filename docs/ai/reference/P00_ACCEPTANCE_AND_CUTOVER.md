# Acuan penerimaan dan cutover migrasi

Dibekukan pada P00, 9 Desember 2026. Pengguna menyetujui baseline Release pada
komputer ini dengan data uji terpisah, kesetaraan fungsi, batas startup/query 10%
dan RAM seluruh proses 15%. Persetujuan ini menetapkan ambang awal; bukan izin
cutover atau penghapusan aplikasi C#.

## Penerimaan setiap unit

- Input, output, error, urutan efek, pembatalan, Back dan akses Standard/Premium
  mengikuti [matriks fitur](P00_FEATURE_ACCEPTANCE.md) dan corpus expected C#.
  JSON dibandingkan secara struktural; urutan array dan nilai null tetap berarti.
  Jangan mengabaikan field atau menambah toleransi agar port lulus.
- Perubahan perilaku yang disengaja membutuhkan keputusan pengguna tercatat
  beserta case terdampak. Oracle C# tetap disimpan; revisi expected mempunyai
  alasan, versi dan bukti baru yang terpisah dari port.
- GUI dibandingkan dengan ukuran jendela, DPI, data, plan dan state yang sama.
  Kesetaraan mencakup aksi, feedback, focus, loading/empty/error dan lifecycle;
  screenshot saja tidak membuktikan seluruh fungsi.
- Fixture tidak membuktikan layanan produksi atau UAC/Steam nyata. Pengujian
  integrasi dan risiko khusus mengikuti tahap pemilik di roadmap serta P13.

## Angka dan metode perbandingan

| Ukuran | Batas awal Rust terhadap C# | Metode |
| --- | --- | --- |
| Startup sampai kartu Home pertama siap | median Rust ≤ median C# × 1,10 | Release, minimal 5 run setiap cold-data dan warm-data; bandingkan masing-masing, jangan digabung. |
| Pencarian/filter katalog | p95 Rust ≤ p95 C# × 1,10 pada setiap case | Dataset/hasil/query sama, 3 warmup + 30 sampel per case; p95 nearest rank. |
| RAM seluruh pohon proses | median peak working set Rust ≤ C# × 1,15 | Sampel 100 ms dari proses utama dan anak sampai 3 detik sesudah ready; WebView/helper ikut dihitung. |
| Fungsi dan efek | seluruh case yang berlaku lulus | Output/error/efek harus setara; tidak ada persentase kelulusan parsial. |

Catat working set, private bytes, jumlah proses dan CPU seconds sebagai diagnostik.
Working set per proses dapat menghitung shared page lebih dari sekali; gunakan
definisi yang sama pada kedua aplikasi. CPU belum mempunyai ambang numerik yang
disetujui, tetapi busy-loop/regresi nyata tetap diselidiki.

Cold-data berarti database runtime belum ada; bukan klaim cache OS dingin.
Warm-data berarti database runtime sudah disiapkan dari seed yang sama. Pisahkan
benchmark query dari startup. Jangan menjalankan build atau benchmark berat lain
bersamaan dengan sampel resmi. Catat OS/CPU/RAM, commit dan hash source/binary,
konfigurasi Release, seed/hash/row count, ukuran/DPI, adapter dan transform data.
Ulangi baseline bila fingerprint atau metode berubah. Simpan sampel gagal beserta
alasan; jangan membuang outlier tanpa laporan.

Baseline offline dengan lisensi sintetis, adapter tanpa efek dan gambar lokal
hanya pembanding profil tersebut. Startup entitlement/network produksi memerlukan
profil pengujian tersendiri pada tahapnya. Angka desktop ini tidak membuktikan
perangkat spek rendah: tetapkan perangkat target dan ulangi parity/performa sebelum
cutover P13. Jika baseline belum valid, gate performa belum dapat dinyatakan lulus.

## Urutan cutover P13

1. Selesaikan gate P01–P12 dan seluruh case fitur/kontrak/end state di
   [ledger](P00_UNIT_DEPENDENCY_LEDGER.md). Tidak ada fallback tersembunyi ke C#,
   dependency belum diputuskan, atau gap lifecycle kritis yang ditutup oleh angka tes.
2. Uji paket Release terpasang, first-run, upgrade, restart, offline, Standard dan
   Premium dengan profil uji. Pastikan update, capability Tauri, worker, WebView
   dan data lokal pulih setelah gagal/batal; verifikasi perangkat spek rendah.
3. Latih migrasi data pada salinan: inventaris root/schema/version, backup utuh
   sebelum perubahan, validasi checksum/row count dan state aplikasi. Simpan
   lisensi/rahasia pada penyimpanan privat. Pertahankan seed distribusi, schema
   database runtime dan versi paket/plugin sebagai versi yang berbeda.
4. Buat kandidat cutover dengan laporan parity, ukuran paket, performa, known
   differences dan latihan rollback. Minta penerimaan pengguna terhadap kandidat
   konkret sebelum mengganti aplikasi harian atau memindahkan data produksi.
5. Setelah disetujui, lakukan rollout bertahap; pantau startup, error, operasi dan
   integritas data. Pertahankan binary C# dan backup pra-migrasi sampai penerimaan
   akhir. Jangan membiarkan dua aplikasi menulis profil yang sama bersamaan.

## Pemicu dan prosedur rollback

Kembali ke C# bila startup/akses hilang, data rusak, efek salah, crash berulang,
atau batas performa terlampaui tanpa pengecualian pengguna yang tercatat.

1. Hentikan proses Rust/helper dan pekerjaan updater yang menulis profil tersebut.
   Simpan log serta salinan state gagal untuk diagnosis tanpa nilai privat di repo.
2. Jalankan C# pada profil cadangan pra-migrasi yang kompatibel. Jangan membuka
   schema Rust yang berubah dengan binary C# lama atau menimpa backup dengan state
   gagal. Pertahankan data baru terpisah sampai ada rencana rekonsiliasi teruji.
3. Verifikasi versi/schema, katalog, lisensi, library, status operasi dan plugin
   sebelum membuka pemakaian harian kembali. Pemulihan akun/Steam/Defender/game
   membutuhkan verifikasi efek terpisah; restore AppData bukan rollback universal.
4. Catat alasan, kehilangan/perbedaan data, hasil pemulihan dan tindakan perbaikan
   pada checkpoint/HTML/handoff. Cutover baru memerlukan gate dan penerimaan ulang.

P00 hanya membekukan rencana ini. P00 tidak menjalankan migrasi data produksi,
rollout, operasi Steam atau rollback produksi.
