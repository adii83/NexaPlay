# Distribusi desktop Rust dan pemulihan

Panduan P12 untuk kandidat Windows x64. Paket migrasi tidak boleh
dipublikasikan sebagai versi stabil WinUI. Publikasi dan cutover masing-masing
memerlukan instruksi pengguna serta bukti penerimaan.

## Menyiapkan kandidat

1. Verifikasi worktree migrasi dan catat commit, diff, Rust toolchain, lockfile
   Cargo dan npm. Jalankan `./tools/migration.ps1 Parity`, `Check` dan
   `PackageMigration`. Gunakan mesin build terisolasi untuk kandidat final.
   Gunakan versi aplikasi yang sama di workspace Cargo, Tauri dan package.json.
   Catat versi katalog dari catalog_meta, checksum seed, versi plugin dan hash
   paket plugin secara terpisah. Perubahan versi aplikasi tidak mengubah versi
   katalog atau plugin.
2. Pastikan bundle NSIS per pengguna memuat desktop, helper, seed SQLite dan
   lisensi unrar-rs. Tolak build dengan lifecycle-probe, boundary-probe, file
   rahasia, akun, endpoint uji atau executable dari arsip game. Pemasang memakai
   WebView2 Evergreen yang tersedia di mesin. Simpan pemasang offline resmi
   Microsoft dengan tanda tangan valid sebagai prasyarat terpisah.
3. Tetapkan publisher dengan pemilik rilis. Gunakan sertifikat code signing
   yang dipercaya Windows, kunci non-ekspor di penyimpanan lokal atau HSM dan
   timestamp RFC 3161. Jangan taruh PFX, kata sandi atau token dalam repo,
   environment log, manifest atau checkpoint. Tanda tangani helper sebelum
   staging dan desktop setelah penanda bundle ditetapkan, melalui proses
   signing Tauri. Periksa tanda tangan payload terpasang. Tanda tangani NSIS
   terakhir. Jangan mengubah satu byte pun sesudah signing.
4. Jalankan `tools/p12/verify-package.ps1 -ExpectedSigner <thumbprint> -Manifest <file>`
   untuk memeriksa Authenticode, timestamp, versi dan hash final. Opsi
   `-InspectUnsigned` hanya untuk diagnosis lokal. Simpan laporan, hash artefak,
   hasil uji dan identitas signer publik bersama kandidat. Hentikan rilis jika
   salah satu tidak cocok. Manifest JSON lama memiliki installerUrl dan
   installerSha256. Signature plugin updater Tauri memerlukan format dan kunci
   tersendiri. Adapter ini memakai kontrak JSON lama dan Authenticode.
5. Kanal Rust harus terpisah dari stable WinUI sampai cutover. Pastikan versi
   lebih baru secara numerik, URI HTTPS mengarah ke aset yang benar, hash
   SHA-256 tepat 64 digit heksadesimal, publishedAt RFC 3339, mandatory
   boolean dan releaseNotes berupa daftar. Pengguna dapat memilih Nanti.
   Uji download, cancel, hash gagal dan handoff biasa setelah parent keluar.
   Verifikasi aplikasi setelah dibuka pengguna. Jangan mengandalkan pemasangan
   diam-diam atau pembukaan ulang otomatis.

## Pengujian sebelum promosi

- Gunakan snapshot bersih Windows 10 1809 x64 17763 tanpa WebView2. Putuskan
  jaringan. Catat build, arsitektur, daftar aplikasi, folder dan entri uninstall
  sebelum uji. Tanpa runtime harus keluar 73 tanpa payload maupun registrasi.
  Pulihkan snapshot bila ada sisa. Pasang runtime offline resmi yang kompatibel,
  catat versi dan hash, lalu uji tanpa jaringan. Jangan menghapus runtime bersama
  pada mesin kerja.
- Pada mesin bersih uji pemasangan pertama, helper, resource, startup, Close,
  buka ulang, upgrade dari versi sebelumnya, repair, restart mesin, pembaruan
  dari aplikasi, uninstall dan instalasi ulang. Bandingkan hash serta status
  profil sebelum dan sesudah. Ulangi pada Windows 11. Catat exit code, bukti
  tampilan, data tersisa dan pemulihan. Uji macro sintetis tidak mencukupi.
- Tutup kedua klien dan semua worker, pastikan tidak ada writer atau jurnal
  tertunda, buat snapshot terverifikasi sebelum impor. Uji rollback dari
  salinan sebelum mengaktifkan satu klien saja. Jangan menyatukan profil
  produksi dan profil uji. Selesaikan P07, integrasi dan penerimaan P13.

## Urutan publikasi setelah persetujuan

1. Simpan manifest sebelumnya, URL immutable, hash, installer bertanda tangan
   dan cadangan state yang bisa dipulihkan. Unggah installer bernama unik
   ke rilis kandidat. Jangan menimpa aset lama.
2. Unduh ulang aset dari URL publik final pada mesin uji. Cocokkan ukuran,
   SHA-256 dan Authenticode terhadap laporan lokal. Periksa hasil unduhan
   lewat proxy/CDN jika dipakai. Jika berbeda, tahan manifest.
3. Tulis manifest kanal uji dari byte terverifikasi. Baca kembali dan uji
   check biasa serta force-check. Jalankan pilot internal, lanjutkan ke grup
   sukarela terbatas, lalu kanal stabil hanya setelah persetujuan tiap tahap.
   Gunakan endpoint terpisah untuk grup. Satu JSON global tidak membagi trafik.
4. Tahan setiap tahap setidaknya satu siklus pemeriksaan enam jam dan satu
   sesi buka ulang. Pantau kegagalan instalasi, startup, lisensi, katalog,
   helper, perubahan profil, crash dan keluhan. Hentikan promosi pada satu
   insiden data hilang, hash salah, gagal startup atau rollback gagal.

## Rollback

Bekukan promosi dan pulihkan manifest terakhir yang valid. Verifikasi dari
luar mesin build. Pengguna yang sudah memasang versi baru membutuhkan tindakan
terpisah karena perbandingan versi tidak menawarkan downgrade. Tutup klien
dan helper, amankan profil gagal untuk diagnosis lokal, lalu pasang kembali
installer lama yang hash dan tanda tangannya sudah diperiksa. Pulihkan salinan
state yang sesuai versinya ke lokasi kosong. Verifikasi katalog, lisensi,
kuota dan journal sebelum membuka hanya klien lama. Jangan menurunkan versi
schema di tempat atau menghapus profil lama. Untuk perbaikan otomatis terbitkan
versi lebih tinggi melalui urutan verifikasi yang sama. Catat waktu, versi,
dampak, tindakan dan hasil sebelum melanjutkan rollout.
