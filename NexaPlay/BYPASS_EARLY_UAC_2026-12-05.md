# Mulai Bypass: izin sebelum pencarian folder — 5 Desember 2026

Permintaan pengguna: izin Administrator diminta segera setelah Mulai Bypass,
sebelum pencarian/pemilihan folder, bukan baru setelah folder dikonfirmasi.

## Alur aktif

1. Guard data/busy dan pemeriksaan akses lisensi tetap dijalankan dahulu.
2. Mulai satu worker melalui `runas`; Windows menentukan tampilan prompt UAC
   berdasarkan izin sesi dan kebijakan UAC. NexaPlay utama tidak dielevasi.
3. Worker memverifikasi izin, lalu menunggu data folder. Belum ada unduhan,
   exclusion Defender, penutupan Steam, kunci operasi, atau perubahan file game.
4. Setelah worker siap, parent biasa memeriksa antivirus dan mencari folder game
   memakai `EffectiveTargetAppId`. Game terpasang langsung memakai hasil deteksi;
   jika belum ditemukan, parent membuka pemilihan folder seperti sebelumnya.
5. Folder yang dikonfirmasi diteruskan ke worker yang sama, divalidasi kembali,
   lalu alur exclusion/unduhan/validasi arsip/penerapan/finalisasi Steam dilanjutkan.
   Tidak menjalankan worker `runas` kedua untuk percobaan yang sama.
6. UAC ditolak: pemilihan folder tidak dibuka. Pemilihan folder atau konfirmasi
   antivirus dibatalkan: worker yang menunggu dibatalkan sebelum unduhan/perubahan.

`Cek Kesehatan` plugin tetap meminta UAC hanya bila akses biasa tidak cukup,
dan tetap melakukan pemeriksaan rilis paksa tanpa menunggu interval startup.

## Implementasi

- `IBypassExecutionService.RunPreparedAsync` menerima callback penyiapan folder.
  ViewModel memanggilnya setelah akses lisensi lolos, sebelum mengeksekusi callback.
- `NativeOperationProcess` menandai request Bypass `AwaitPayload`. Setelah izin
  worker diperiksa, `.ready` mengizinkan callback parent berjalan. Parent menulis
  `.payload` secara atomik; helper baru melakukan dispatch setelah data tersedia.
- Callback/dialog tetap di parent dan melalui DispatcherQueue. Parent memeriksa
  pembatalan lagi sebelum mengirim folder; child memvalidasi lokasi game/Steam.
- Pembatalan/error penyiapan mengirim `.cancel`, menunggu child keluar secara
  berbatas, lalu membersihkan berkas nonce termasuk `.ready` dan `.payload`.
  Monitor parent PID/waktu mulai serta tenggat worker lama tetap berlaku.
- Pemanggilan `RunAsync` dengan path yang sudah tersedia tetap didukung melalui
  callback path tetap. Helper internal/fixture tanpa elevasi memakai core lama.

## Validasi

- Build aplikasi Debug x64 lulus; build self-check Debug: 0 warning, 0 error.
- Native operation: **61 pemeriksaan lulus**. IPC benar-benar memakai child
  terpisah; peluncuran `runas` diganti launcher fixture. Mencakup readiness sebelum
  callback, satu child/UAC, transfer payload, penolakan UAC tanpa pemilihan folder,
  cancel/error penyiapan, pembatalan saat menunggu folder, dan pembersihan child/IPC.
- Bypass: **66 assertion lulus**; pemetaan target AppID: **47 assertion lulus**.
- Plugin: **118 assertion lulus**, termasuk batas UAC startup/manual dan staging.
- Seluruh tes memakai fixture. Tidak memodifikasi Steam/game/Defender asli dan
  tidak memunculkan UAC asli. Pengujian desktop/prompt Windows dilakukan pengguna.

Backup dan log lokal: `.private/bypass-early-uac-20261205/` di root repository.
Tidak ada perubahan VPS, paket plugin publik, atau rilis aplikasi.

Audit regresi penuh berikutnya menemukan benturan dua penulisan marker cancel.
Marker sekarang dibuat idempoten dengan file sharing; 64 pemicu paralel dan
regresi Debug/Release lulus (native operation kini 62 pemeriksaan).
Lihat [RELEASE_READINESS_2026-12-05.md](RELEASE_READINESS_2026-12-05.md).
