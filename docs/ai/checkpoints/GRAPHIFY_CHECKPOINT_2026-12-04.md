# Checkpoint Graphify — 4 Desember 2026

## Status yang dipakai untuk melanjutkan proyek

- Pesan sukses restart adalah **Berhasil Restart Steam.** Aturan pesan status/hasil
  yang ringkas tanpa mekanisme internal tersimpan di AGENTS.md root. Teks bersama
  memakai GameOperationFeedback.RestartSteamSuccess.
- Settings memakai tombol power dan toggle hitam-putih, status ON/OFF di bawah
  kontrol. Restart Steam berada di kanan Cek Kesehatan. Toggle menyimpan pilihan
  dahulu dan menampilkan pengingat inline. Restart menerapkan pilihan serta clear
  cache dalam satu alur, memakai spinner dan hasil/error inline tanpa ContentDialog.
  Pending/RestartRequired bertahan setelah aplikasi dibuka ulang; startup tidak
  diam-diam menerapkan permintaan restart manual tersebut.
- Regresi terakhir pada alur restart: build Debug x64, 118 assertion plugin,
  72 assertion safety Add Game, dan 42 pemeriksaan native operation lulus. Smoke
  desktop memakai profil plugin preview terisolasi; posisi tombol dan pengingat
  setelah power OFF diverifikasi. Tidak menguji restart Steam pengguna secara nyata.

## Koreksi penting untuk kategori Denuvo Bypass

- Tab Bypass Denuvo terpisah dari Steam Sharing Denuvo.
- Berkas data/testing/bypass-categories.local.json berisi tepat 47 AppID unik.
  Data ini adalah pemetaan kategori pengujian lokal, bukan verifikasi proteksi
  terbaru di Steam. Nama game dibaca dari feed lokal saat daftar diberikan di chat.
- Pemetaan 47 AppID hanya ditanam dengan NexaPlayDenuvoPreview=true saat build.
  Saat diperiksa pada sesi ini, run_nexaplay.bat, launcher VPS, dan launcher Standard
  membangun tanpa opsi itu. Tidak ada BAT khusus preview yang dibuat atau diubah
  dalam sesi ini. Klaim checkpoint lama bahwa build lokal selalu preview tidak
  boleh dipakai untuk menyimpulkan perilaku BAT saat ini.
- Kategori sumber 46 game adalah Other; Dead Space (1693980) berasal dari EA.
  Feed resmi/cache sumber tidak ditulis ulang untuk pemetaan preview.

## Steam Sharing dan batas bukti

- Wizard akun manual memakai master privat terpisah dari steam_games.json.
  Kategori dipilih per kartu; AppID sama dapat memiliki beberapa akun. Kode website
  mengikuti order/access/account akun terpilih, termasuk launcher tertaut.
- Uji transport wizard yang mendapatkan Token has expired adalah hasil pada waktu
  pengujian terdahulu. Jangan menganggapnya sebagai diagnosis sesi VPS saat ini
  tanpa pemeriksaan baru. Dokumentasi/tanggal pengujian harus ikut disebut ketika
  memakai angka tes, status deploy, hasil sesi, atau rujukan backup lama.
- Preferensi, dokumen, kode, dan graf diperbarui lokal. Permintaan pembaruan Graphify
  ini tidak mengotorisasi deploy baru, commit/push, atau perubahan data akun.

Rujukan: docs/ai/checkpoints/PLUGIN_MANUAL_RESTART_2026-12-04.md,
docs/ai/checkpoints/CONCISE_OPERATION_FEEDBACK_2026-12-03.md, docs/ai/checkpoints/BYPASS_DENUVO_TAB_LOCAL_2026-12-04.md,
docs/ai/checkpoints/MANUAL_ACCOUNT_WIZARD_UI_2026-12-04.md, dan AGENTS.md root.
