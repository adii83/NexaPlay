# Steam Sharing — Masalah Ditunda (3 Desember 2026)

## Status terbaru: pekerjaan telah dilanjutkan

Pengguna menjelaskan game belum diklaim dan telah memperbarui data. Pemeriksaan
serta deployment yang diminta sudah dilakukan. Catatan penundaan di bawah adalah
historis; lihat [hasil pembaruan VPS](STEAM_SHARING_VPS_REFRESH_2026-12-03.md).

## Status dan batas pekerjaan

Pengguna meminta masalah pesan akses/kode Steam Sharing ditunda karena sudah
mengetahui penyebabnya. Penjelasan penyebab dari pengguna belum dicatat dalam chat.
Jangan menganggap dugaan teknis sebelumnya sebagai konfirmasi penyebab final.
Investigasi/perbaikan lanjutan, sinkronisasi data, dan deployment untuk masalah ini
ditunda sampai pengguna meminta melanjutkan. Perubahan lokal yang sudah dibuat
tetap dipertahankan. Status ditunda tidak berarti bug telah selesai.

## Pesan dan temuan terakhir

- Pengguna telah mengonfirmasi teks kegagalan kode: **“Layanan kode belum tersedia.
  Muat ulang atau coba lagi nanti.”** Ini pesan generik handler `PlayfastError` API
  aplikasi pada versi server yang diperiksa; teks saja tidak menentukan penyebab.
- **“Akses game ini belum tersedia. Silakan coba lagi nanti.”** dirender ketika
  `NexaSharingUi.accounts()` menerima daftar akun kosong. `cardAccounts()` dapat
  kosong jika akses terpilih/akun utamanya tidak ditemukan. Pesan ini tidak dengan
  sendirinya membuktikan website sedang down atau akses telah dicabut.
- Pemeriksaan database VPS hanya baca menemukan **1.078 pemetaan game–akses**;
  **75 pemetaan tanpa akun aktif**, terdiri atas **69 dengan order** dan **6 tanpa
  order**. Ini jumlah pemetaan, bukan jumlah pengguna atau game unik. Alasan
  hilangnya akun pada setiap pemetaan belum diverifikasi. `app_cards()` memakai
  LEFT JOIN sehingga pemetaan tanpa akun aktif masih bisa menghasilkan kartu.
- Pemeriksaan provider sebelumnya menemukan `is_revoked=true` untuk akses sampel
  game 712100, 2379780, 334210. Temuan sampel ini tidak boleh digeneralisasi ke
  seluruh 75 pemetaan kosong atau kartu yang dilaporkan pengguna.
- Hang desktop sebelumnya teramati dengan CPU thread UI tinggi. Stack managed
  belum menunjukkan lokasi native yang tepat. Mitigasi DispatcherQueue bukan
  bukti bahwa hang sudah selesai. Pengujian desktop tetap dilakukan pengguna.

## Perubahan yang sudah ada dan verifikasi terakhir

- Lokal backend: reason validasi order dipetakan ke error 409 yang lebih jelas;
  detail provider/kredensial tetap privat. Versi ini belum dideploy ke VPS.
- Lokal native: pesan WebView diproses setelah callback melalui DispatcherQueue,
  memakai clone JSON dan guard generasi/browser; ukuran pertama panel v1 dicatat.
- Hasil tes batch kode sebelumnya: 229 tes backend dijalankan, 228 lulus dan satu
  dilewati; self-check Steam Sharing Debug lulus; build Debug x64 terpisah lulus.
  Output build normal waktu itu terkunci proses lama. Tidak ada klaim tes desktop.
- Batch pencatatan ini hanya mengubah dokumentasi dan graphify; tidak mengubah
  runtime, mengakses VPS lagi, melakukan commit/push, atau meminta kode OTP.
- Aturan Premium, menu Steam Sharing, pengingat 48 jam, dan pemisahan backend akun
  website/JSON tetap mengikuti checkpoint sebelumnya.

## Saat diminta melanjutkan

Mulai dari penyebab yang diketahui pengguna, kemudian tentukan pemetaan akun yang
terdampak. Pertahankan bukti kasus kosong dan revoked sebagai temuan terpisah.
Lakukan backup sebelum mutasi data dan uji otomatis untuk perubahan yang dipilih.
Jangan melewati validasi akses provider atau mengalihkan backend ke akun lain
secara diam-diam.
