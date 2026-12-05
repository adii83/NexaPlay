# Pesan proses ringkas — 3 Desember 2026

Pembaruan 4 Desember 2026: sukses Restart Steam menjadi `Berhasil Restart Steam.`
di Settings, detail game, dan helper dialog bersama. Teks dipusatkan pada
`GameOperationFeedback.RestartSteamSuccess`. Aturan pesan singkat tanpa mekanisme
internal disimpan pada `AGENTS.md` root proyek untuk sesi berikutnya; diagnostik
tetap tersedia dalam log. Perubahan ini hanya menyamakan teks.

Revisi selanjutnya: isi sukses Add Game kini `Game ditambahkan. Silahkan Restart Steam`;
clear cache/restart hanya lewat tombol Restart Steam. Lihat
[MANUAL_STEAM_RESTART_2026-12-03.md](MANUAL_STEAM_RESTART_2026-12-03.md).

Permintaan pengguna: progres cukup sedang memproses, lalu berhasil atau gagal;
pesan gagal berisi langkah pemulihan singkat sesuai penyebabnya.

Perubahan lokal pada Presentation:

- Add Game: judul `Sedang Memproses`, isi `Mohon tunggu...`, lalu `Berhasil` /
  `Game ditambahkan.` atau `Add Game Gagal` / satu petunjuk singkat.
- Mulai Bypass: progres tidak menampilkan tahap unduh/ekstraksi/sinkronisasi.
  Hasil memakai `Berhasil` atau `Bypass Gagal`. Pembatalan tetap dibedakan;
  pembatalan setelah file berubah meminta pengguna mengulang Bypass.
- Online-Fix dan penghapusannya mengikuti pola yang sama. Pesan hasil service
  tidak lagi menimpa pesan ringkas. Konfirmasi penerapan tetap tersedia.
- Remove Game dan Restart Steam memakai status singkat. Denuvo yang belum
  memiliki Bypass menjelaskan ketersediaannya dalam satu pesan pendek.
- Progress bar, persentase, pembatalan dan syarat menunggu hasil final tetap ada.

`GameOperationFeedback` menerjemahkan diagnostik menjadi langkah singkat. Contoh:

| Penyebab | Pesan |
| --- | --- |
| Steam tidak berhenti | Steam masih berjalan. Silakan exit Steam lalu coba lagi. |
| Steam belum siap/cache belum selesai | Steam belum siap. Silakan exit Steam lalu coba lagi. |
| Steam gagal dibuka | Silakan buka Steam secara manual, lalu coba lagi. |
| Akun Steam belum terdeteksi | Buka Steam dan login, lalu coba lagi. |
| Proses lain masih berjalan | Tunggu proses lain selesai, lalu coba lagi. |
| Koneksi bermasalah | Periksa koneksi internet, lalu coba lagi. |
| Penyebab belum dikenali | Silakan coba lagi. |

Pesan UI tidak meneruskan path, exception, nama API, detail VDF atau isi pesan
service mentah. Diagnostik service/log tetap dipertahankan. Mekanisme API,
pemetaan target AppID, worker, ekstraksi dan sinkronisasi Steam tidak diubah.

Verifikasi: seluruh self-check lulus, termasuk regresi Add Game, Bypass,
target AppID, Online-Fix dan Steam Sharing. Pemeriksaan khusus pemilihan pesan
lulus untuk 23 kasus diagnostik, termasuk prioritas penyebab Steam serta fallback
yang tidak mengarang penyebab kegagalan. Smoke UI memakai executable Debug lokal:
Home → Bypass → pencarian → detail A Plague Tale → kembali → tutup.
Tes tidak menjalankan pemasangan Bypass/Add Game pada game atau Steam pengguna.

Log: `.private/concise-feedback-*.log`. Perubahan belum dipush/deploy.
