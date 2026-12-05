# Steam Sharing: sumber data, kategori, dan halaman detail

## Checkpoint terbaru — Steam Guard acak (5 Desember 2026)

Backend sudah diperbaiki agar perubahan status ketersediaan kode tidak dianggap
sebagai pergantian akun. Perubahan login nyata tetap ditolak. Berlaku langsung
untuk NexaPlay 1.1.0, tanpa installer baru. 273 tes selesai (272 lulus, satu khusus
Linux dilewati di Windows); VPS sehat dan backup tersimpan. Pengguna menguji
desktop sendiri. [Rincian](../checkpoints/STEAM_GUARD_IDENTITY_FIX_2026-12-05.md).

## Checkpoint terbaru — akun manual dan kesamaan UI (4 Desember 2026)

BAT `scripts/launchers/tambah_akun_steam_sharing.bat` meminta AppID, username, password tersembunyi,
dan kategori Denuvo/3rd-Party/Reguler. Master privat terpisah dari steam_games.json;
sumber kode otomatis website, dipetakan ke akses/order akun yang cocok, termasuk
AppID sama dan launcher tertaut. Kategori dapat berbeda per kartu. VPS sharing
sudah mendukung upsert dengan backup dan tanpa menghapus entri manual saat impor.

Renderer/ikon akun JSON dan website disamakan; Kendala dipulihkan dan dua teks
pengantar yang diminta dihapus. Desktop langsung sudah diuji dengan agent-desktop.
252 tes Linux, 36 pemeriksaan browser, self-check Debug/Release dan build Debug x64
lulus. Data/config serta service proyek VPS lain terjaga. Validasi akun nyata
masih terhalang sesi provider kedaluwarsa: perbarui Cookie sebelum memakai BAT.
Transport wizard teruji sampai CLI; tidak ada akun percobaan/OTP/laporan nyata
dibuat. Detail field, hasil tes, backup dan batas verifikasi:
[MANUAL_ACCOUNT_WIZARD_UI_2026-12-04.md](../checkpoints/MANUAL_ACCOUNT_WIZARD_UI_2026-12-04.md).

## Checkpoint terbaru — pesan email dan laporan akun (3 Desember 2026)

Pesan email tanpa kode disamakan. Form laporan memakai Mengirim → Selesai, dapat
ditutup tanpa kiriman ulang. Batas per akun Steam: jeda 5 menit, maksimal 3 per hari,
reset 00.00 WIB. Website menyimpan quota di server; akun JSON memakai penyimpanan
native lokal yang terpisah. Web/API sudah dideploy, data akun dan lima laporan lama
terjaga. Indeks VPS valid kini menjadi daftar resmi agar kartu yang ditarik tidak
muncul dari feed lama. Detail implementasi, cakupan quota, tes, backup dan rollback:
[STEAM_REPORT_EMAIL_FIX_2026-12-03.md](../checkpoints/STEAM_REPORT_EMAIL_FIX_2026-12-03.md).

## Checkpoint terbaru — VPS dan indeks NexaPlay diperbarui (3 Desember 2026)

Pengguna telah memperbarui klaim/data. Seluruh 1.197 baris ekspor cocok dengan VPS;
database tidak diimpor ulang. Web/API VPS terbaru sudah dipasang hanya pada service
Steam Sharing. NexaPlay kini menggabungkan feed 1.078 AppID dengan indeks VPS 1.254
AppID, mencakup 176 game yang sebelumnya tidak masuk feed lokal. Build Debug x64,
self-check Debug/Release, 229 tes Linux dan pemeriksaan HTTPS lulus. Penundaan lama
sudah dicabut untuk pekerjaan ini; uji desktop tetap dilakukan pengguna.
Rincian, backup, batas verifikasi, dan rollback:
[STEAM_SHARING_VPS_REFRESH_2026-12-03.md](../checkpoints/STEAM_SHARING_VPS_REFRESH_2026-12-03.md).

## Checkpoint terbaru — masalah akses/kode ditunda (3 Desember 2026)

Pengguna sudah mengetahui penyebab dan meminta masalah ini ditunda. Penyebab versi
pengguna belum dirinci dalam chat; temuan teknis sebelumnya belum menjadi diagnosis
final. Perubahan lokal dipertahankan, tanpa investigasi/deploy lanjutan. Catatan
pesan, 75 pemetaan tanpa akun aktif, batas diagnosis, dan status tes:
[STEAM_SHARING_DEFERRED_2026-12-03.md](../checkpoints/STEAM_SHARING_DEFERRED_2026-12-03.md).

## Checkpoint terbaru — diagnosis hang dan penolakan kode website

Pemeriksaan provider read-only menemukan `is_revoked=true` pada akses sampel game
712100, 2379780, 334210, meskipun snapshot katalog masih tersedia. Game yang dicoba
pengguna belum diketahui, sehingga temuan sampel tidak boleh digeneralisasi ke semua
akun. API lokal kini membedakan penolakan akses permanen dari gangguan layanan.
Belum deploy VPS atau sinkronisasi database produksi; pesan VPS masih versi lama.

Native memproses pesan WebView melalui DispatcherQueue setelah callback kembali,
dengan clone JSON dan guard generasi/browser; log ukuran pertama v1 ditambahkan.
Ini mitigasi reentrancy, belum konfirmasi hang selesai. Proses UI memang teramati
Not Responding dengan CPU tinggi; stack managed belum menunjukkan penyebab native
tepat. Uji desktop tetap dilakukan pengguna. Build normal sempat terkunci proses
15284; build Debug x64 lulus pada output privat terpisah (0 error), lalu BAT biasa membangun
output normal setelah pengguna menutup proses lama.

Rincian bukti, tes, batas diagnosis, dan tindak lanjut:
[STEAM_ACCOUNT_HANG_ANALYSIS_2026-12-02.md](<E:/MyProjectt/steam-sharing/STEAM_ACCOUNT_HANG_ANALYSIS_2026-12-02.md>).


## Checkpoint terbaru — BAT Standard dan menu utama Steam Sharing

- `run_nexaplay_standard.bat` memakai profil lisensi Debug terpisah. Kunci pengguna
  tersimpan pada file pribadi `.private/standard-license-key.txt` yang diabaikan Git.
  Aktivasi/validasi server asli dilakukan saat pengguna menjalankan BAT; agent belum
  mengaktifkan kunci asli. Jangan menyalin nilai kunci ke dokumen/output.
- File lisensi profil Standard terpisah dari profil biasa; fallback/hapus lisensi
  GameHub dimatikan untuk profil ini. BAT biasa tetap memakai profil semula. Release
  mengabaikan pilihan profil pengembangan. Status/tier tidak dipalsukan.
- Steam Sharing menjadi menu utama sejajar Bypass, dengan submenu Denuvo, 3rd-Party,
  Reguler. Tab atas tetap ada dan penanda aktif disinkronkan tanpa navigasi ganda.
- Pindah antar-submenu/tab/Back detail tetap satu kunjungan; keluar ke menu lain
  lalu masuk lagi memeriksa pop-up, mengikuti pilihan 48 jam. Standard boleh daftar,
  detail tetap Premium. Semua aturan kartu/sumber/panduan sebelumnya tetap berlaku.
- Build Debug x64 dan self-check Debug/Release lulus, termasuk 11 tes launcher,
  27 tes pengingat, serta 8 pemeriksaan struktur. Validasi BAT tanpa aktivasi lulus.
  Pengujian desktop dilakukan pengguna; perubahan lokal tanpa deploy VPS.

Rincian: [STANDARD_LAUNCHER_STEAM_MENU_2026-12-02.md](<E:/MyProjectt/steam-sharing/STANDARD_LAUNCHER_STEAM_MENU_2026-12-02.md>).

## Checkpoint — akun JSON tanpa Steam Guard

Akun `steam_games.json` dengan `dapatkan_kode=false` tetap menampilkan ikon dan tombol
Steam Guard seperti biasa. Klik menghasilkan **Tidak Diperlukan Kode Steam Guard
Untuk Mengakses Akun Ini.** sebagai informasi netral, tanpa email/IMAP/VPS, kode
palsu, tombol salin, countdown atau polling. Flag true tetap memakai email native.
Snapshot lokal memakai `code.required=false`; respons memakai `status=not_required`.
Renderer sumber web dan bundle native sudah disinkronkan; fallback native legacy
juga mengikuti pesan yang sama. Provider web unavailable tetap berbeda dari akun
tanpa Guard. Extension kompatibel dengan web existing; batch ini tidak deploy VPS.
Akses Premium, pop-up aturan 48 jam dan kartu tanpa badge tetap berlaku.
Build Debug x64, self-check Debug/Release, 34 tes browser headless dan JS legacy
lulus. Pengujian desktop langsung tetap dilakukan pengguna.

Rincian: [JSON_NO_STEAM_GUARD_2026-12-02.md](<E:/MyProjectt/steam-sharing/JSON_NO_STEAM_GUARD_2026-12-02.md>).

## Checkpoint — pop-up aturan Steam Sharing

- Panel peringatan di detail dihapus. Saat masuk ke area Steam Sharing, ContentDialog
  aturan muncul dengan pemisah judul/isi serta persetujuan wajib sudah baca.
- Lanjutkan awalnya nonaktif. Opsi opsional **Jangan tampilkan pengingat selama 2 hari**
  menyimpan waktu UTC selama 48 jam lintas restart. Tanpanya, muncul pada kunjungan
  berikutnya dari menu lain. Pindah subtab dan Back detail tidak mengulang satu kunjungan.
- Kembali/Escape tidak menyimpan pilihan. Tautan **Aturan Penggunaan** membuka baca ulang
  tanpa mereset atau memperpanjang tenggat. Pop-up Denuvo existing tetap terpisah.
- Persetujuan bukan izin akses: Standard boleh melihat daftar, tetapi semua detail
  Steam Sharing tetap Premium. Badge kartu dan filter tier tetap disembunyikan.
- Pengingat memakai ISteamSharingNoticeService, state/aturan Core, TimeProvider dan
  penyimpanan atomik lokal. Jika isi aturan berubah, naikkan CurrentVersion.
- Build final Debug x64 dan self-check Debug/Release lulus; 27 pemeriksaan pengingat
  serta 11 pemeriksaan struktur lulus. Graphify native diperbarui tanpa API/LLM.
- Pengujian desktop dilakukan pengguna; agent hanya pemeriksaan otomatis. Native saja,
  tanpa perubahan website/API/database/VPS atau installer/feed publik.

Rincian: [STEAM_SHARING_RULES_POPUP_2026-12-02.md](<E:/MyProjectt/steam-sharing/STEAM_SHARING_RULES_POPUP_2026-12-02.md>).

## Riwayat — Reguler dan panduan web, 2 Desember 2026

- Tab **Steam Sharing Akun** kini bernama **Steam Sharing Reguler**. Ini perubahan
  label tampilan; kategori internal Akun, pagination, acakan harian dan prioritas
  klasifikasi tetap. Setiap akun tetap mendapat kartu sendiri, tanpa badge Akun 1/2/3.
- Judul video **Cara Main Di Akun Sendiri Dengan Akun Sharing** memakai garis
  pemisah di bawah header. Tombol buku **Panduan Teks** di kanan membuka dialog
  native tengah dengan garis antar langkah. Judul panduan langsung memakai ikon
  buku dan garis pemisah di awal isi; Expander tetap tertutup saat awal.
- Isi **Cara Main Di Akun Sharing Langsung** dikembalikan ke tampilan web asli,
  termasuk judul **Cara Main**, kartu, jarak, serta format nomor aslinya. Tidak ada
  lagi fungsi pemangkasan judul atau override CSS khusus yang meratakan panduan.
- Web dan bundle JSON disinkronkan. Backend kode/laporan, identitas akun, dan
  gulir native tetap mengikuti mekanisme existing.
- Pengguna mengambil alih seluruh pengujian desktop langsung selanjutnya. Jangan
  mengoperasikan GUI, agent-desktop maupun Computer Use untuk smoke UI tanpa
  permintaan baru. Izin fisik terdahulu tidak menjadi alasan melanjutkan QA desktop.
  Build dan pemeriksaan otomatis tetap boleh; smoke interaksi EXE batch ini oleh pengguna.

Rincian hasil, peta edit dan backup: [REGULER_GUIDE_UI_2026-12-02.md](<E:/MyProjectt/steam-sharing/REGULER_GUIDE_UI_2026-12-02.md>).

## Riwayat — detail Denuvo dan laporan

Video kini di kanan atas, dilanjutkan dua Expander native tertutup: **Panduan teks
untuk akun sendiri** dan **Cara main langsung di akun sharing**. Judul video menjadi
**Main di akun sendiri dengan akun sharing**. Akun/panduan web mengikuti tinggi
konten dan gulir native; scrollbar web disembunyikan. Laporan dibuka di overlay tengah.

Token bot native lama ternyata 401; layanan native kini memakai bot website yang masih
valid dengan chat existing yang sama. Backend pengambilan kode tetap terpisah menurut
sumber. Peta file, protokol laporan, hasil QA dan deployment terbaru:
[DENUVO_UI_REPORTS_2026-12-02.md](<E:/MyProjectt/steam-sharing/DENUVO_UI_REPORTS_2026-12-02.md>).

## Checkpoint aktif — 2 Desember 2026

Jalankan **[run_nexaplay.bat](../../../run_nexaplay.bat)** seperti biasa. BAT membuild Debug
x64 dengan VPS v1, tanpa manifest fixture, dan menyinkronkan aset desktop dari proyek
web lokal bila tersedia. Tidak perlu memilih BAT VPS atau menyalakan Python.

Setiap akun/akses Steam mendapat kartu tersendiri; launcher tertaut tetap di dalam
detail Steam itu. Akun web dan JSON tetap berdampingan, tanpa badge nomor akun pada kartu.
Tidak ada dropdown akun. Indeks v1 berisi App ID/access/account UUID saja dan memakai
cache; snapshot akun dimuat saat detail dibuka. Referensi dipatok per kartu, bukan
pilihan global per App ID. Kategori, pagination/acakan Akun, hero/video/panduan tetap.

Kedua sumber memakai HTML, CSS tema website lama, SVG dan tombol yang sama.
Web memakai API/provider VPS. JSON memakai bundle `Assets/Web/steam-sharing` dan
`NativeSharingPageService` melalui origin virtual HTTPS; kode tetap layanan email
native dan laporan tetap layanan native. Tidak ada server lokal atau pengiriman
kredensial JSON ke API kode VPS. `tools/Sync-SteamSharingAssets.ps1` menyamakan bundle
dengan `sharing-site/desktop-v1`; perubahan UI harus di-build dan di-deploy ke kedua sisi.

Hang Steam Guard JSON ditangani dengan transport di luar UI thread, deadline 30 detik,
cancellation saat navigasi, dan penolakan hasil terlambat. Permintaan email nyata selesai
sekitar empat detik tanpa kode baru yang cocok; aplikasi tetap merespons. Belum menguji
OTP baru untuk login Steam, dan tidak mengirim laporan nyata.

Build Debug x64, self-check Debug/Release, JS legacy, 226 tes backend (satu skip Windows),
31 regresi browser + 10 pemeriksaan kartu, dan smoke EXE/VPS dicatat lengkap di
[SHARED_ACCOUNT_UI_2026-12-02.md](<E:/MyProjectt/steam-sharing/SHARED_ACCOUNT_UI_2026-12-02.md>).
Dokumentasi itu juga memetakan lokasi edit desain/backend, backup dan rollback VPS.
Release DI/installer/feed publik belum dialihkan. Bagian berikut adalah riwayat checkpoint.

## Mode pengembangan memakai VPS v1 — 1 Desember 2026

Untuk mode VPS khusus, jalankan [run_nexaplay_vps.bat](../../../scripts/launchers/run_nexaplay_vps.bat) dari folder `scripts/launchers/`. Launcher harian tetap `run_nexaplay.bat` di root.
BAT membuild **Debug x64**, lalu membuka NexaPlay tanpa server/manifest fixture lokal.
Kartu website pada tab Denuvo, 3rd-Party, dan Akun memakai
`https://sharing.nexaplayid.store/app/v1/steam-sharing/{appid}`.
Kartu akun dari `steam_games.json` tetap memakai mekanisme akun native masing-masing.
Kategori, pagination/acakan Akun, hero, video, dan panduan native tidak diganti.

Daftar kartu tetap berasal dari cache App ID existing. Listing tidak meminta satu
snapshot API per game. Referensi `SharingAppAccess` pada kartu VPS awalnya tanpa
`AccessId`; backend memilih default saat detail pertama dibuka. Pesan `ready` menyimpan
`SelectedAccessId`, lalu pembukaan ulang/Back/refresh listing mempertahankan pilihan
per App ID selama sesi aplikasi. Referensi eksplisit yang salah tidak menjadi default
secara diam-diam; fixture lokal tetap wajib memiliki UUID akses eksplisit.

Origin v1 hanya loopback HTTP untuk fixture atau authority HTTPS VPS yang tepat,
tanpa path/query/fragment/kredensial pada origin. Basic Auth existing kini juga
menjawab challenge v1 HTTPS, tetap hanya untuk host/port yang dipercaya. Tidak ada
injeksi adaptor DOM lama pada v1. Dokumen awal tanpa parameter akses tetap dipercaya
setelah `ready` menyimpan UUID, selama origin/game/panel/query sesuai kontrak.

Untuk regresi jalur website lama:

```powershell
./tools/Run-SteamSharingVps.ps1 -LegacyWebsite
```

Mode ini hanya mengatur environment proses anak (`NEXAPLAY_SHARING_VPS_V1=0`);
mode VPS normal mengaturnya ke `1` serta membuang environment manifest lokal dari
proses anak. Debug yang dijalankan langsung juga memakai v1 secara default.
Release tetap memakai website lama melalui constructor DI; installer/feed publik
tidak diterbitkan. `scripts/launchers/run_nexaplay_local.bat` tetap menyediakan fixture terpisah.

Validasi: build Debug x64 berhasil, self-check Steam Sharing pada Debug dan Release
serta pemeriksaan JavaScript adaptor legacy lulus. Uji EXE membuktikan akun/panduan
Counter-Strike dari VPS, bantuan buka/Escape, scroll, Back dengan pencarian tetap,
pembukaan ulang, panel akun/panduan terpisah Persona 3 Reload, dan bantuan native
melalui bridge v1. Persona memang belum mempunyai akun cached di VPS; halaman
menampilkan keadaan kosong tanpa melakukan claim/fallback ke sumber lain.
Launcher juga dijalankan melalui `powershell.exe` seperti BAT; opsi `-LegacyWebsite`
berhasil menampilkan route lama dan menghasilkan log `applicationV1=False`/`Panel ready`.
Tombol Steam Guard, claim, dan pengiriman laporan tidak dijalankan.

Backup source sesi ini ada di
`E:\MyProjectt\steam-sharing\.private\backups\native-vps-v1-20261201`.
Deployment backend sebelumnya dan rollback VPS tetap dicatat di
[VPS_APP_V1_RELEASE_2026-12-01.md](<E:/MyProjectt/steam-sharing/VPS_APP_V1_RELEASE_2026-12-01.md>).
Perubahan sesi ini tidak membutuhkan update kode/config/layanan VPS.

Bagian di bawah menyimpan checkpoint sebelum perpindahan Debug ke VPS.

## Pemeriksaan seluruh alur lokal selesai

Hasil pengujian lengkap dan cara mengulang fixture 70 kartu ada di
[LOCAL_ACCEPTANCE.md](<E:/MyProjectt/steam-sharing/LOCAL_ACCEPTANCE.md>).
Build Debug x64, self-check, 222 tes web (satu skip khusus Linux), 30 pemeriksaan browser,
dan uji native pencarian/kategori/pager/detail/bantuan/video/scroll/Back/jalur lama lulus.
Detail tanpa metadata kini memakai judul/App ID kartu; pemutar video membuka overlay
sebelum inisialisasi WebView dan membatalkan kelanjutan pembukaan lama saat ditutup.
Database sumber/salinan, aset browser lama, VPS dan distribusi publik tidak berubah.
Versi lokal siap untuk penyempurnaan UI.

## Status integrasi — tahap 1–4 selesai lokal untuk kartu percobaan

Per 1 Desember 2026, kartu percobaan **Debug** memakai halaman aplikasi v1 di localhost,
dengan manifest referensi privat. Kartu website existing dan kartu akun JSON tetap di
jalur lama. Gunakan [run_nexaplay_local.bat](../../../scripts/launchers/run_nexaplay_local.bat), lalu cari **Lokal**.
Mode default memakai database sementara dari salinan, provider/kode tiruan, tanpa Telegram.
Launcher normal tidak mengaktifkan manifest ini; Release mengabaikan environment lokal.

Cara menjalankan data pengembangan, kontrak referensi/bridge, hasil tes, dan backup:
[LOCAL_STAGE4.md](<E:/MyProjectt/steam-sharing/LOCAL_STAGE4.md>).
[LOCAL_STAGE1.md](<E:/MyProjectt/steam-sharing/LOCAL_STAGE1.md>),
[LOCAL_STAGE2.md](<E:/MyProjectt/steam-sharing/LOCAL_STAGE2.md>), serta
[LOCAL_STAGE3.md](<E:/MyProjectt/steam-sharing/LOCAL_STAGE3.md>) mencatat tahap backend/API/UI.
`FixEntry.SharingAppAccess` dipertahankan saat cover hydration dan Back; akun ID/revisi
serta pemilihan kode/laporan tetap milik API/page. Tidak ada password layanan di manifest.

Hanya kartu percobaan memakai `/app/v1/steam-sharing/{appid}`; kartu itu tidak menerima
skrip adaptor DOM lama. Denuvo tetap memakai hero, video, Panduan Teks, dan bantuan native
yang sama. Judul/bantuan ganda disembunyikan melalui protokol host, bukan pencarian DOM
website biasa. Entri yang belum dimigrasikan tetap memerlukan adaptor legacy di bawah.
Klasifikasi/pagination tidak berubah. Penanda baru pada feed GitHub belum ditambahkan.
VPS, database asal, lisensi, versi/installer, dan rilis publik tetap ditunda.
Bagian berikut mendeskripsikan sumber existing dan jalur legacy yang masih didukung.

## Sumber daftar dan akun

Daftar tetap berasal dari `steam_games/steam_games.json` di repository GitHub
`adii83/Nexaplay-Metadata-Override`. `DynamicFeedRefreshService` menyimpan snapshot
ke `%LocalAppData%\NexaPlay\runtime_catalog_sources\steam_games.json`.
`BypassGamesDataService` membaca snapshot tersebut, tanpa mengambil metadata detail.

## Sumber website (2026-11-04)

Sumber website adalah daftar ketersediaan App ID dari GitHub:
`https://raw.githubusercontent.com/adii83/Nexaplay-Metadata-Override/main/steam_games/appid_steam_sharing.json`.
`DynamicFeedRefreshService` menyimpannya ke:

```text
C:\Users\ADMIN\AppData\Local\NexaPlay\runtime_catalog_sources\appid_steam_sharing.json
```

Penambahan/penghapusan dilakukan pada file GitHub, dengan format array angka:

```json
[3751950, 2651280]
```

Pemeriksaan berjalan di background setelah startup dan dapat dipaksa lewat Settings
**Muat Daftar Game**. HTTP ETag/304 mempertahankan body yang tidak berubah, penulisan
atomik mencegah snapshot parsial, dan JSON gagal/timeout mempertahankan cache terakhir.
`[]` valid untuk menghapus seluruh ketersediaan website. Pemeriksaan otomatis yang
berhasil dideduplikasi per sesi; tombol Settings tetap mengecek ulang ETag.
Seed `NexaPlay/data/steam_web_appids.json` hanya fallback ketika belum ada cache.
File runtime percobaan lama `steam_web_appids.json` tidak lagi menjadi sumber aktif.

App ID website diberi indeks kecil dari SQLite: App ID, judul, tier, dan status akhir
proteksi. Query indeks tidak mengambil cover, genre, deskripsi, atau detail game.
Metadata poster Akun hanya dihidrasi untuk halaman aktif. `3751950` masuk Denuvo;
`2651280` masuk Akun. ID yang tidak dikenal tetap tersedia sebagai `App {id}` di Akun.
Feed ini memiliki flag `SteamSharingWebsite` sendiri, terpisah dari `SteamGames` dan
tidak dimasukkan ke overlay otomatis proteksi dari `steam_games.json` lama.

Jika kedua sumber memuat App ID yang sama, daftar menampilkan satu kartu website
dan satu kartu untuk tiap entri akun dari `steam_games.json`. Klik kartu membuka
tampilan yang sesuai dengan entri tersebut. Penghapusan App ID dari feed website
menghapus kartu website. `UsesSteamSharingWebsite` dipertahankan saat kartu disalin
atau saat gambar sampulnya dimuat.

### Penyamaan artwork kartu berdasarkan App ID (4 Desember 2026)

Kartu website memakai `poster` milik `steam_games.json` bila App ID persis cocok.
Jika beberapa entri native memiliki poster berbeda, poster pertama yang dapat
dipakai dalam urutan daftar native dipilih secara stabil untuk kartu website;
poster masing-masing akun native tetap dipertahankan. Nilai kosong/whitespace dan
`NO CONTENT` tidak menjadi sumber artwork. Tanpa poster native yang dapat dipakai,
poster website dan hidrasi library capsule halaman aktif tetap memakai alur lama.

Penyamaan dilakukan saat daftar digabung di `BypassGamesDataService`, sebelum
hidrasi cover, sehingga poster pilihan tidak ditimpa metadata katalog. Hanya gambar
yang disamakan: judul, tier, kategori/proteksi, kredensial dan referensi akses akun
website tetap milik sumbernya. `SharingAppAccess` dipertahankan sebagai referensi
yang sama agar pilihan akun tidak hilang saat Back atau refresh. Tidak ada penulisan
ke feed/SQLite atau fetch gambar/detail tambahan untuk pencocokan; indeks kecil
App ID → poster dibangun dari feed native yang sudah dimuat.

Regresi mencakup 13 assertion artwork ditambah pemeriksaan sumber website yang
sudah ada: akun ganda, prioritas poster, placeholder, fallback, refresh, routing
akun dan pelestarian file. Smoke desktop memverifikasi tiga kartu Hogwarts Legacy
memakai gambar identik, serta Mad Max tanpa entri native tetap memakai fallback.

## Panel website dan akses otomatis

Hero, judul, genre, dan strip metadata tetap native. `SteamSharingWebPanel` muncul
setelah garis pembatas untuk entri website. URL dibuka langsung sebagai halaman utama
WebView2: `https://sharing.nexaplayid.store/steam-sharing/{appid}`, tanpa iframe dan
tanpa menyalin ulang HTML/JavaScript bisnis website. Header `.hero` dan footer website
disembunyikan melalui adaptor DOM; panel bantuan, akun, kode, panduan, modal, dan
spesifikasi tetap menggunakan halaman aslinya. Tidak ada perubahan pada server website.

Akses HTTP Basic default yang diberikan pengguna ditangani melalui
`BasicAuthenticationRequested`, hanya untuk origin HTTPS website yang persis cocok.
Kredensial akses tidak dimasukkan ke URL, JavaScript, entri akun, atau log. Dialog
login website tidak ditampilkan; jika akses gagal, panel menampilkan pesan retry.
Password autosave/autofill WebView dimatikan untuk panel ini.

Panel dibuat secara lazy ketika detail dibuka, menggunakan environment WebView2
bersama. Metadata hero dapat diperkaya paralel tanpa menahan pemuatan panel website.
Di tab Akun dan 3rd Party, tinggi browser mengikuti viewport dan Chromium menangani
gulir dokumen. Di Denuvo, browser mengukur tinggi kartu saat isinya berubah agar
Cara Main dan gambarnya mengikuti scrollbar NexaPlay. Input gulir dari area website
dibatch per animation frame. Gambar panduan memakai lazy load dan async decode.
Kedua sumber Denuvo memakai layout detail NexaPlay yang sama. Entri website membuka
panel akun, kode, dan laporan melalui website. Video dan Panduan Teks memakai
komponen native dan katalog tutorial NexaPlay. Untuk App ID yang juga ada di
`steam_games.json`, kartu website memakai kategori tutorial dari entri native.
Bantuan berada di atas Informasi Akun dan membuka dialog website di tengah jendela.
Timeout, error, dan retry ditangani native. Saat navigasi keluar, request tampilan
dibatalkan, event/timer dilepas, dan WebView ditutup agar renderer tidak terus hidup.

Adaptasi header memakai struktur website saat ini (`#app`, `.hero`, `.main-grid`).
Perubahan struktur website perlu diuji ulang; mode embed resmi dari server bisa
menggantikan adaptor ini di masa depan tanpa mengubah sumber App ID.

## Pagination dan kinerja kartu

- Hanya **Steam Sharing Akun** memiliki pager `Prev / 1 / 2 / 3 / Next` seperti Games,
  tanpa teks "Halaman 1". Ukuran halaman sama: 10 baris × 3–6 kolom (30–60 kartu).
- Akun diacak deterministik per hari lokal; urutan stabil saat pindah halaman dan
  kembali dari detail, serta tidak bergantung pada ukuran halaman. Entri yang hanya
  punya App ID selalu di belakang entri bernama, termasuk saat pencarian.
- Denuvo dan 3rd-Party dalam Steam Sharing tetap alfabetis tanpa pagination/pengacakan.
- Pencarian judul dan App ID mencakup seluruh indeks; hasil/filter baru kembali ke
  halaman pertama. Halaman diklem setelah filter/resize. Permintaan lama dibatalkan
  dan tidak boleh menimpa hasil terbaru; Back mempertahankan tab/halaman.
- Pembacaan SQLite dan sort awal berjalan di worker karena async SQLite bukan I/O
  asynchronous sejati. Tidak ada fetch detail metadata website untuk menyusun daftar.
- Grid tetap virtualized (`ItemsWrapGrid`, `CacheLength=1`). Gambar hanya dimuat pada
  container terwujud, ditunda ke fase berikutnya, dibatasi decode 280 logical pixels,
  dan referensinya dilepas saat container didaur ulang. Transisi massal dihapus.
- Denuvo/3rd Party tetap memiliki indeks/list lengkap, tetapi poster bitmap hanya
  dibuat untuk container terwujud. Tidak dibuat WebView per kartu/list/startup.

Optimasi ini membatasi pekerjaan tambahan, bukan jaminan FPS pada semua perangkat.
Perlu pengujian perangkat fisik spek rendah dan koneksi lambat untuk angka FPS nyata.

## Penentuan kategori

Catalog Builder membaca `drm_notice` dan syarat akun atau launcher dari metadata lokal.
Hasilnya disimpan sebagai dua field independen, `has_denuvo` dan `requires_third_party`,
di seed SQLite baru dan patch katalog schema 2. Manifest dan rantai patch lama tetap
dipakai. Patch migrasi mengisi status yang terdeteksi dan memperlakukan baris yang
dilewati sebagai `false` tanpa mengirim seluruh isi katalog. Versi aplikasi yang
mendukung schema 2 perlu tersedia sebelum patch tersebut diunggah.

Steam Sharing membaca kedua field dari SQLite secara batch. Setiap kartu masuk satu tab:

1. **Steam Sharing 3rd-Party** jika `requires_third_party` bernilai `true`.
2. **Steam Sharing Denuvo** jika `has_denuvo` bernilai `true`.
3. **Steam Sharing Akun** untuk sisanya, termasuk App ID tanpa metadata.

Contoh koreksi manual di bagian `catalog` pada `nexaplay_override.json`:

```json
{
  "3751950": {
    "catalog": {
      "has_denuvo": true,
      "requires_third_party": true
    }
  }
}
```

Gunakan boolean `true` atau `false`. Menghapus field mengembalikan nilai dari katalog.
Untuk entri akun lama, `steam_games.json.protection` eksplisit tetap menjadi koreksi
Denuvo khusus entri tersebut. Pada SQLite lama, status `protection` akhir masih menjadi
fallback Denuvo sampai patch schema 2 diterapkan.

## Kategori daftar terpisah dari jenis halaman

`FixEntry.HasDenuvo` dan `FixEntry.RequiresThirdParty` menentukan tab. `FixEntry.Category` tetap berasal dari
field `category` lama dan tetap menentukan jenis halaman, panduan login, dan tutorial.
Karena itu, game dengan `category: "steam-sharing"` dapat masuk Denuvo sambil tetap
menggunakan halaman akun Steam yang sama. Username/password, tier, dan aktivasi offline
tidak diubah. Entri akun dengan App ID sama tetap terpisah.

Route sidebar/default `steam-sharing` membuka Denuvo. Tab 3rd-Party menggunakan
`steam-sharing-third-party` dan tab Akun memakai `steam-sharing-akun`.

## Warning pada detail

Badge dan popup **Perhatian: Proteksi Denuvo** berlaku untuk detail entri
Steam Sharing dengan status Denuvo, termasuk kartu di tab 3rd-Party. Tidak ada popup saat
masuk daftar atau berganti tab. Popup muncul satu kali per kunjungan detail,
dengan tombol **Saya Mengerti**; game non-Denuvo/tidak diketahui tidak menampilkannya.
Popup tidak menunggu download metadata detail dan tidak mengubah jenis halaman akun.

## Validasi

- MSBuild Debug x64.
- `dotnet run --project NexaPlay.SelfCheck -- --steam-sharing-only` menguji pembacaan
  kesamaan status akhir SQLite dengan halaman Games, prioritas boolean JSON, fallback unknown,
  format array/wrapper, pelestarian kategori detail, akun duplikat, refresh, dan cancellation.
- Seluruh self-check juga menguji regresi katalog, Home, cache, dynamic feeds,
  Add Game, dan Online-Fix.
- Website source checks mencakup add/remove tanpa restart, `[]`, dedup App ID,
  akun lama berdampingan dengan website, unknown, isolasi status proteksi, pelestarian route,
  serta scope autentikasi exact-origin. Skrip adaptor juga diperiksa dengan `node --check`.
- Dynamic feed checks: ETag/304, add/remove, empty feed, invalid JSON, timeout,
  last-known-good cache, dan isolasi flag website dari proteksi.
- Pagination checks: 1078 entri, cakupan App ID/judul lintas halaman, filter, clamp,
  Denuvo/3rd Party tanpa pager, acakan harian stabil, dan App-ID-only di belakang.
- `node NexaPlay.SelfCheck/SteamSharingEmbedChecks.mjs` memeriksa batas scroll native,
  batching, nol pesan scroll normal, dialog, Ctrl+wheel, serta origin/App ID scope.
