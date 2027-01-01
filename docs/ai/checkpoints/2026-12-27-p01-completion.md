# Penutupan P01 — 27 Desember 2026

Roadmap v1.2.0. P00 8/8, **P01 9/9**, fondasi dan port 9/89, keseluruhan
17/97. Satu task tambahan mencatat uji fisik yang dipisahkan dari P01-07.
[Hasil terstruktur dan hash](assets/2026-12-27-p01-completion/verification.json).

## P01-07 dan penjadwalan ulang Windows minimum

Sesuai arahan pengguna 27 Desember, lanjutkan pekerjaan sampai P10 tanpa
menunggu VM atau menanyakan ketersediaannya lagi. **Windows 10 1809 x64 build
17763 tetap kandidat dan belum terverifikasi.** Hasil Windows 11 build 26300,
simulasi platform, resource, helper, pemasangan berdampingan, pemulihan WebView2
dan uninstall tercatat di [checkpoint paket](2026-12-27-p01-package.md).
Itu ruang lingkup P01-07 setelah pemisahan. Tidak ada perubahan batas performa,
fixture, hasil yang diharapkan, ataupun dukungan OS yang diklaim.

P10-08 mengambil alih uji Windows minimum pada PC atau VM bersih. Periksa
ketersediaan lingkungan saat P10. Putuskan jaringan di mesin uji, verifikasi
installer tanpa runtime keluar 73 tanpa payload atau registrasi aplikasi.
Pasang runtime offline resmi yang kompatibel pada mesin uji, catat versi,
ulang pemasangan, periksa helper/resource, startup, Close, reopen, uninstall
dan data. Simpan bukti hasil aktual. Jika lingkungan masih belum tersedia,
lanjutkan pekerjaan independen dan pertahankan kewajiban ini pada P12-03
sebelum menyatakan dukungan. Uji kandidat rilis tetap P12-06.

## P01-08 — Panel Sharing

`./tools/migration.ps1 SharingProbe` membangun Debug Tauri dengan fitur
`boundary-probe` dan konfigurasi khusus. Salinan EXE uji dijalankan dari
folder privat di worktree. Profil temp per proses, direktori WebView terpisah
dan data akun sintetis. Tidak ada panggilan provider, OTP, laporan, akun
pengguna, Steam atau operasi file game.

Pilihan untuk P07 adalah asset lokal Tauri dengan IPC terbatas dan halaman
website di webview tersendiri tanpa izin command. [Backend uji](../../../desktop/src-tauri/src/boundary_probe.rs)
memilih rute memakai AppID, referensi akun dan revisi. AppID 42 dapat merujuk
ke local-a revisi 1 atau site-b revisi 2. Frontend tidak menentukan URL tujuan.
Halaman lokal menerima DTO. Halaman website memuat dokumen loopback yang
dipilih dengan host dan port acak yang tepat. Navigasi di luar URL dokumen
dan pembukaan window baru ditolak. Penghancuran window menghentikan listener
dan menonaktifkan kunjungan. Nomor generasi mencegah callback lama dipakai
pada kunjungan baru.

Dua siklus native dengan agent-desktop 1.3.1 menggunakan urutan **Jalankan
pemeriksaan** pada halaman lokal, tombol yang sama pada halaman remote, lalu
**Periksa penutupan** pada halaman lokal. Tunggu kedua navigasi ditolak
sebelum menutup. Ulangi pada proses yang sama. Akhiri melalui tombol Close.

| Bukti | Hasil |
| --- | --- |
| [Lokal 1](assets/2026-12-27-p01-completion/dispose1.json) dan [lokal 2](assets/2026-12-27-p01-completion/dispose2.json) | 17/17 tiap kunjungan. Dua penolakan navigasi berbeda, path akun lain dan perpindahan ke origin lokal, terverifikasi lewat dua bit di Rust. Sesudah dispose, pembacaan ditolak. |
| [Remote 1](assets/2026-12-27-p01-completion/site1.json) dan [remote 2](assets/2026-12-27-p01-completion/site2.json) | 6/6 tiap kunjungan. Rute website sesuai. Status, command Sharing, dua canary file/Steam serta origin palsu ditolak oleh ACL. |
| [Log lifecycle](assets/2026-12-27-p01-completion/sharing.events.json) | Window remote hilang tiap siklus, proses utama keluar 0. |

Batas uji mencakup satu dokumen remote loopback dan satu halaman lokal.
Autentikasi, origin HTTPS produksi, izin Premium, konten lengkap renderer,
timeout provider dan identitas akun nyata tetap P07. Tidak ada grant remote.

## P01-09 — Kelayakan dependensi

`./tools/migration.ps1 DependencyProbe` menjalankan fmt, 8 tes dan Clippy
dengan peringatan sebagai error. [Workspace uji dan lockfile](../../../tools/p01/dependencies/Cargo.toml)
terpisah dari client. Prasyarat Windows x64, Rust MSVC, PowerShell 7
(`pwsh.exe`), UnRAR di repo dan 7-Zip di Program Files. PowerShell dan .NET
hanya membuat vektor pembanding sintetis di memori.

| Ledger | Hasil minimum | Kewajiban berikut |
| --- | --- | --- |
| D01 | rusqlite 0.37 bundled, FTS5 di memori, parameter, transaksi dan rollback lulus. | P03/P04 membandingkan query, urutan, substring dan performa dengan katalog acuan. |
| D06 | imap-proto 0.17 memproses respons sintetis login, SEARCH, FETCH dan menolak literal terpotong. mail-parser 1.1.2 membaca sender, tanggal, subjek UTF-8, multipart dan base64. native-tls 0.2.18 menerima sertifikat lokal yang dipercaya per proses, menolak nama salah dan sertifikat tak dipercaya. | P07 memerlukan client IMAP dengan deadline, cancel, pemilihan pesan dan pengujian provider tersendiri. Parser ini belum merupakan client lengkap. |
| D07, D14 | [Uji arsip](../../../tools/p01/dependencies/tests/archives.rs) menggunakan UnRAR 7.13 dengan SHA-256 terverifikasi dan 7-Zip 26.01 lokal. Enam fixture teks mencakup RAR5, header terenkripsi, ZIP AES dan 7z. Lima sandi salah ditolak. RAR multipart menghasilkan 106.000 byte yang sama dengan fixture asli. Volume hilang dan rusak ditolak. | P10/P11 memerlukan solid, batas ukuran, validasi path, staging, lock, CRC dan rollback. Pembacaan stdout hanya untuk corpus kecil. Jangan membawa argumen sandi fixture ke workflow rahasia nyata. |
| D08, D11 | wmi 0.18.4 dan windows 0.62.2 melalui COM di thread terpisah membaca BuildNumber serta menolak kelas tak ada. IPC melalui pipe turunan memeriksa PID anak, versi dan panjang. | P08 perlu membuktikan autentikasi peer lintas elevasi, ACL, UAC, timeout dan proses mati. Pipe ini hanya untuk anak tanpa elevasi. |
| D08, D09 | SHA-256 atas input perangkat sintetis dengan trim dan fallback cocok dengan .NET. Vektor .NET berisi JSON UTF-8 ber-IV acak, AES-256-CBC/PKCS7 dan Base64 dibaca Rust lalu dienkripsi ulang dengan byte identik. Input terpotong ditolak. Penggantian file via tempfile lulus. | P06/P12 membuktikan seluruh fallback, cache, schema lama, pemulihan dan validasi entitlement. Tidak membaca ID hardware, store atau secret asli. Tidak ada validasi aktivasi produksi. |

[Uji Windows](../../../tools/p01/dependencies/tests/windows.rs) dan
[generator .NET](../../../tools/p01/dependencies/tests/fixture.ps1) hanya
membuktikan dukungan library. Belum ada port unit domain atau bridge .NET
permanen. Diff/gate rust-anything atas unit domain tetap P02.

### Distribusi arsip

- [UnRAR existing](../../../NexaPlay/Assets/Tools/README.md) tercatat freeware.
  [Lisensi RAR](https://www.rarlab.com/license.htm) mengecualikan komponen
  UnRAR dari larangan distribusi bagian terpisah dan membatasi pemakaian untuk
  menciptakan ulang algoritme kompresi RAR. Verifikasi syarat versi persis,
  atribusi dan distribusi binary tanpa modifikasi sebelum P12.
- [Lisensi 7-Zip](https://www.7-zip.org/license.txt) dan License.txt lokal
  mencantumkan LGPL, BSD dan pembatasan unRAR untuk sebagian kode. Bila
  dibundel, sertakan pemberitahuan lisensi dan penuhi kewajiban source serta
  penggantian komponen yang berlaku. Pilihan sementara memakai instalasi lokal
  hanya di pengujian. Bila syarat paket belum terpenuhi, evaluasi library
  ZIP/7z terpisah dengan corpus yang sama sebelum distribusi.
- Tidak ada binary baru yang didistribusikan. Keputusan engine final tetap
  mengikuti hasil P10 dan pemeriksaan distribusi P12.

## Verifikasi penutupan

`./tools/migration.ps1 Check` lulus dengan 0 error dan 0 peringatan frontend,
fmt, 10 tes Rust dan Clippy all-features. BuildDebug dan BuildRelease normal
sesudah probe lulus. Kedua EXE bebas marker command uji. ACL aplikasi hanya
allow/deny shell-status. Release normal menampilkan [Home](assets/2026-12-27-p01-completion/normal.json),
[Steam Sharing](assets/2026-12-27-p01-completion/normal-sharing.json), lalu
[Home setelah Back](assets/2026-12-27-p01-completion/normal-back.json) dan
[keluar 0](assets/2026-12-27-p01-completion/normal.events.json). Halaman
normal masih kerangka. Hash 587 file harian sama. Ketiga implementasi privat
tetap diabaikan dan tidak dilacak Git. Batas DPI fisik dan close-app dari
[P01-06](2026-12-09-p01-lifecycle.md) tetap berlaku.
