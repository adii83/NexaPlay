# P00-05 — Bekuan matriks penerimaan fitur

Tanggal: 9 Desember 2026. Lingkup: dokumen acceptance source/fixture untuk seluruh
31 capability dan 30 interface; tanpa perubahan implementasi, build atau live UI.

## Hasil

[P00_FEATURE_ACCEPTANCE.md](../reference/P00_FEATURE_ACCEPTANCE.md) menetapkan:

- ID stabil AC-Fxx-H/EMPTY/ERR/OFF/CAN/PLAN/NAV/EFFECT untuk 31 capability;
- jalur sukses/kosong/error/offline/cancel, perbedaan Standard/Premium, Back/reopen,
  scope perubahan state/file/registry/proses/network serta child/updater;
- invariant identitas akun, AppID tampilan/target, proteksi final, quota WIB,
  reminder 48 jam, epoch cache, manual Restart dan semantik recovery berbeda;
- index source/reference dan suite/fixture existing, serta mapping semua interface;
- V01–V08/V11 sebagai capture halaman/ukuran baseline serta V09/V10 sebagai
  fixture gate/dialog dan variasi acceptance visual berikutnya yang aman.

Source yang diperiksa menegaskan Add Game memeriksa Premium bila Game.IsPremium;
Sharing detail selalu memerlukan Premium tanpa melihat badge; handler Online-Fix
existing tidak memanggil gate Premium generik tersebut. Matriks mempertahankan
perbedaan ini. Worker menerima kind bypass/restart/files/plugin, sedangkan updater
merupakan helper PowerShell, bukan switch baru pada App.

Target awal performa yang disetujui pengguna dicatat: median startup/query p95
maksimal +10%, RAM process tree +15%, fungsi setara, mesin Release/profil uji
yang sama; perangkat rendah tetap diuji terpisah sebelum cutover.

## Dasar dan pemeriksaan dokumen

- Query Graphify dilakukan sebelum penelusuran source; scope berdasarkan roadmap,
  audit 9 Desember, referensi Add Game/Online-Fix/Sharing dan source terkait.
- Source kebijakan utama dibaca di GameAvailabilityRules, SteamSharingCategories,
  SteamSharingNoticeRules/Service, GameOperationFeedback, NativeSharingPageService,
  App/NativeOperationWorker, AppUpdateService serta ViewModel detail/Settings.
- Bukti suite 5 Desember diperlakukan sebagai historis, bukan suite baru yang
  dijalankan oleh penyusun matriks. Tautan source/suite dan coverage ID diperiksa
  secara struktural saat dokumen selesai.
- Tidak membaca tiga implementasi `.cs` privat, database akun, OTP atau key asli.
  Tidak menjalankan app, provider, operasi Windows/Steam, build, tes runtime,
  commit atau push. Tidak mengubah HTML maupun handoff milik parent.

## Batas completion

Matriks source/fixture telah dibekukan dan siap dipakai parent. **Dokumen ini
sendiri tidak membuktikan capture GUI.** Parent harus melengkapi manifest capture
baseline V01–V11 yang relevan pada window/DPI yang dicatat, atau mempertahankan
gap secara eksplisit dan status P00-05 doing. Jangan menandai baseline visual
lengkap dari keberadaan tabel rencana saja. Hasil fixture operasi sistem bukan
klaim layanan/akun/Steam produksi sehat.

Capture delapan halaman dan ukuran kedua direncanakan parent pada
`.private/p00-20261209/screenshots/`. Privileged/action dan gate denial tetap
menggunakan suite/fixture pada P00; visual UI penuh untuk skenario itu baru
diperiksa pada tahap pemilik/P13. Dokumen ini tidak mewajibkan klik operasi
Steam/Defender atau provider nyata untuk menutup acceptance P00.

Setelah parent menggabungkan hasil baseline/corpus, tautkan checkpoint induk P00
dan manifest capture di sini atau pada baris Vxx dokumen reference; perubahan
status resmi tetap dilakukan parent pada HTML/handoff.

## Penyelesaian batch induk

V01–V08 dan V11 minimum telah direkam serta diperiksa melalui native window.
Lihat [baseline Release dan manifest capture](2026-12-09-p00-baseline-release.md).
P00-05 selesai sebagai bekuan acceptance dan capture; semua skenario bukan
klaim telah dijalankan, dan tidak ada klaim parity Rust/produksi.
