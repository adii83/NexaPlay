# Audit kesiapan rilis setelah 1.0.6 — 5 Desember 2026

## Pembaruan setelah pengguna menerbitkan patch 12 dan 13

Status terbaru menggantikan penghalang katalog pada hasil audit awal di bawah.
R2, manifest lokal, master dan state sudah versi **13**, dengan riwayat patch
yang sama. Patch 11-v1 tetap utuh; file patch lokal yang dirujuk cocok dengan
manifest publik, dan patch 13 schema 2 lulus pemeriksaan ukuran/SHA-256.
Builder sudah mendukung alias patch; seluruh 55 tes terbarunya lulus.

Seed installer telah diperbarui dari master v13: **163.267 game**, flag klasifikasi
lengkap, quick_check OK, dan seluruh baris games/catalog_meta sama dengan master.
Penyalinan memakai SQLite backup konsisten; hash file snapshot dapat berbeda
dari file master karena header SQLite. Hash yang harus sama saat build adalah
seed proyek dengan seed yang disertakan ke output aplikasi/publish.

Feed Bypass resmi juga sudah berisi kategori denuvo. Build normal tidak perlu
flag preview. Path sumber seed dan contoh versi rilis di release/README.md sudah
diperbaiki. Build Debug x64 dengan seed baru lulus; source seed tetap dibundel
melalui CopyToOutputDirectory/CopyToPublishDirectory pada proyek.

Penghalang katalog yang teridentifikasi pada audit awal sudah selesai. Berikutnya
tetapkan versi aplikasi/installer yang sama, publish, sign, buat installer dan
verifikasi artefak final sebelum mengubah manifest update aplikasi. Sesi ini
tidak menaikkan versi aplikasi atau memublikasikan installer.

Backup seed sebelumnya dan bukti: `.private/seed-refresh-20261205/`.

## Keputusan audit awal (sebelum patch 12/13)

Kode aplikasi **siap dibuild**: Debug/Release x64 dan seluruh self-check kedua
konfigurasi lulus. **Rilis keseluruhan bersama pembaruan katalog belum siap
dipublikasikan** sampai riwayat Catalog Builder/R2 dan seed diselaraskan.
Ini penghalang yang direproduksi, bukan perkiraan risiko.

Tidak ada versi yang dinaikkan, installer baru yang dipublikasikan, atau perubahan
VPS/Cloudflare/GitHub. Versi app, installer, dan manifest publik masih 1.0.6.

## Temuan katalog produksi

- Manifest aktif: `https://meta.nexaplaymetadata.online/catalog/catalog_manifest.json`.
  `schema_version=1`, `latest_version=11`, `minimum_supported_version=2`.
- Rantai publik versi 3–11 lengkap. Kesembilan patch lulus pemeriksaan ukuran dan
  SHA-256. Semuanya schema 1. Entri terakhir benar-benar **`patches/11-v1.json`**,
  3.391 byte, SHA-256
  `90a524cbdc875139b61211f45df29aec85da98e4e83b140d2349370bd7fd7197`.
- Builder lokal: master dan state versi 11, 163.267 game, SQLite quick_check OK,
  kolom `has_denuvo` dan `requires_third_party` lengkap. Namun manifest lokal
  menunjuk **`patches/11.json`**, schema 2, 3.854.754 byte, 2.546 upsert,
  SHA-256 `826bb28a7bc7f2a54ef9b278976475bbec27e3d30cb26150980dbaac638aeaa1`.
- Pemanggilan validator Builder terhadap manifest publik gagal persis dengan
  **`Invalid patch manifest path`**: validator hanya mengizinkan `patches/N.json`.
  Sesudah persoalan alias path diselesaikan pun, hash/isi versi 11 lokal dan
  publik tetap berbeda. Jangan menimpa sejarah publik atau menjalankan Init State
  untuk menyamakan nomor versi.
- Seed pada source aplikasi dan instalasi 1.0.6 yang diperiksa masih katalog
  **versi 7**, 163.265 game, tanpa kedua kolom klasifikasi tersebut. Runtime lokal
  yang pernah diganti master Builder tidak mewakili instalasi pengguna lama.

Nomor app 1.0.6, versi katalog 11, manifest schema 1, dan patch schema 1/2
merupakan empat hal berbeda. Client baru menerima patch schema 1/2. Source tag
v1.0.6 yang diambil dari GitHub hanya menerima schema 1; pengguna yang belum
memperbarui aplikasi tidak akan membaca patch schema 2.

## Uji migrasi nyata pada salinan

Runner audit memakai `CatalogBootstrapService`, `CatalogUpdateService`, dan
`SqliteCatalogRepository` produksi. HTTP memakai salinan byte manifest/patch yang
diunduh dari endpoint publik; seluruh database hasil berada di `.private`.

1. Seed aplikasi v7 → patch publik 8/9/10/11-v1 berhasil, hasil katalog v11 dengan
   163.267 game dan integrity OK. Seluruh baris masih belum mempunyai nilai flag
   klasifikasi; ada **2.546 baris** berbeda dari master Builder.
2. Kandidat patch schema 2 **11 → 12** dibuat dari isi patch 11 lokal, tanpa
   mengubah riwayat publik. Patch ini diterapkan oleh updater produksi dan berhasil.
   Hasil 163.267 game, integrity OK, **0 perbedaan semantik dengan master Builder**
   (flag NULL diperlakukan sebagai false pada perbandingan).
3. Nilai NULL yang tersisa pada baris non-DRM tidak disamarkan sebagai backfill
   seluruh baris; hasil klasifikasi efektifnya cocok dengan master. Kandidat
   berisi 2.546 upsert dan tidak menghapus game.

Kandidat hanya bukti migrasi, **bukan artefak publish aktif**:
`.private/release-audit-20261205/candidate-patch-12.json` dan
`candidate-manifest.json`. Jangan unggah kandidat langsung tanpa menyelaraskan
state/master/manifest/history Builder. Perubahan nomor state saja bukan migrasi.

## Steam Sharing dan Bypass

- Steam Sharing tetap menu tersendiri; prioritas 3rd-Party → Denuvo → Reguler.
  Akun JSON dan website berdampingan, identitas access/account terpilih dipertahankan.
  Standard dapat melihat daftar; detail tetap Premium. Persetujuan wajib dan
  penundaan 48 jam, pelaporan per akun serta batasnya lulus regresi.
- VPS read-only: health, indeks API v1, dan halaman aplikasi HTTP 200. Indeks saat
  pemeriksaan berisi 1.191 kartu; belum ada duplikat AppID atau kategori manual
  eksplisit pada data live. Duplikat/manual diuji melalui fixture, bukan membuat
  akun produksi. CSS/JS VPS sama persis dengan proyek web lokal; renderer dan
  template native sama dengan sumber web lokal.
- Target AppID Bypass tetap hanya memengaruhi deteksi instalasi/Launch Options;
  Add Game memakai AppID katalog. Feed publik berisi 180 entri dan satu target_appid.
- **Tab Denuvo Bypass berbeda dari Steam Sharing Denuvo.** Feed publik yang
  diperiksa belum mempunyai `category: denuvo`. Pemetaan 47 AppID masih merupakan
  override opt-in `NexaPlayDenuvoPreview=true`; build produksi normal tidak memakainya.
  Jika 47 game harus tampil pada rilis, perbarui kategori feed resmi terlebih dahulu.

## Perbaikan yang dilakukan saat audit

Regresi penuh menemukan race pembatalan Bypass: callback token dan jalur error
dapat menulis `.cancel` bersamaan sehingga sharing violation menutupi pembatalan.
`NativeOperationProcess.RequestCancellation` kini membuat marker idempoten dengan
file sharing; semua pemicu memakai fungsi yang sama. Tes menambahkan 64 sinyal
paralel serta menjalankan kembali pembatalan folder/child. Urutan UAC awal tetap.

## Hasil pengujian

- Build aplikasi Debug x64 dan Release x64: lulus.
- Seluruh self-check Debug dan Release: lulus, termasuk 62 native operation,
  118 plugin, 66 Bypass, 47 target AppID, 17 kategori Bypass, 95 gerbang Denuvo,
  213 Online-Fix, 72 Add Game safety, persetujuan, pelaporan, katalog dan feed.
- Catalog Builder: **44 tes lulus**.
- steam-sharing: **262 tes**, 261 lulus, satu khusus Linux dilewati di Windows.
- Pemeriksaan embed JS Steam Sharing lulus.
- Uji migrasi seed lama/publik/schema 2 lulus pada salinan sebagaimana di atas.
- Tidak menguji pemasangan ke game nyata, OTP/email, laporan Telegram nyata,
  prompt UAC desktop, atau installer final bertanda tangan pada sesi audit ini.

## Urutan sebelum publikasi

1. Backup master/state/manifest/patch Builder, lalu selaraskan riwayat yang sudah
   dipublikasikan (termasuk alias 11-v1) tanpa mengganti isi versi publik lama.
   Terbitkan delta klasifikasi sebagai versi baru, bukan menimpa versi 11.
2. Pastikan hasil Builder, state, manifest, dan patch baru cocok; baru gunakan
   Daily Update → Dry Run, kemudian Publish & Sync R2. Jangan Full Build ke
   master/Init State pada baseline yang sudah berjalan.
3. Perbarui seed installer dari master yang sudah dibekukan. Pengguna lama tetap
   membutuhkan patch klasifikasi karena bootstrap mempertahankan runtime valid.
4. Tetapkan kategori Denuvo pada feed resmi jika dibutuhkan; jangan mengandalkan
   flag preview pada installer publik.
5. Naikkan versi app dan installer (misalnya 1.0.7), publish/sign/build installer,
   verifikasi paket final, unggah installer, baru ubah manifest update aplikasi.
   Rilis aplikasi pendukung patch schema 2 sebelum mengaktifkan patch schema 2.

Bukti dan log: `.private/release-audit-20261205/` di repository NexaPlay.
