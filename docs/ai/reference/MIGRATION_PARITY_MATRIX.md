# Migration Parity Matrix - GameHub -> NexaPlay

## Checkpoint terbaru — UAC di awal Mulai Bypass (5 Desember 2026)

Izin diminta setelah validasi akses lisensi dan sebelum pencarian/pemilihan folder.
Worker yang sama menunggu folder dari parent; pembatalan UAC/folder menghentikan
alur sebelum unduhan. Cek Kesehatan tetap UAC bersyarat. Build Debug x64 dan
61 native operation, 66 Bypass, 47 target AppID serta 118 plugin assertion lulus.
Rincian: [BYPASS_EARLY_UAC_2026-12-05.md](../checkpoints/BYPASS_EARLY_UAC_2026-12-05.md).

## Checkpoint terbaru — Restart Steam manual pada plugin (4 Desember 2026)

Settings menaruh Restart Steam di kanan Cek Kesehatan. Toggle menyimpan perubahan
terlebih dahulu dan menampilkan pengingat restart inline; permintaan bertahan saat
aplikasi dibuka ulang. Restart memakai alur detail game dengan clear cache, spinner
di tombol, penguncian kontrol saat proses, serta hasil/error tanpa ContentDialog.
Penerapan plugin dan startup Steam memakai satu alur; UAC tetap bersyarat. Build
Debug x64, 118 assertion plugin, regresi Add Game (72 safety), dan 42 pemeriksaan
native operation lulus. Rincian:
[PLUGIN_MANUAL_RESTART_2026-12-04.md](../checkpoints/PLUGIN_MANUAL_RESTART_2026-12-04.md).

## Checkpoint terbaru — kontrol plugin hitam-putih (4 Desember 2026)

NexaPlay Plugin memakai tombol power bulat. Status master, Steam Games, dan
Steam Cloud Fix memakai ON/OFF di bawah kontrol; kontrol sejajar di sisi kanan.
Ikon judul memakai SVG Lucide Plug Zap lokal dengan lisensi ISC. Resource warna
panel menggantikan aksen biru dengan putih/hitam tanpa mengganti template switch.
Guard busy/pending dan service plugin tetap digunakan. Build Debug x64 dan 104
assertion regresi plugin lulus. Rincian:
[PLUGIN_CONTROLS_UI_2026-12-04.md](../checkpoints/PLUGIN_CONTROLS_UI_2026-12-04.md).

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

## Checkpoint terbaru — artwork Steam Sharing satu App ID (4 Desember 2026)

Kartu website dengan AppID yang sama kini memakai poster steam_games.json yang
valid, dipilih stabil dari daftar native. Tanpa kecocokan/poster valid, alur metadata
halaman aktif tetap. Hanya PosterUrl yang disalin; kredensial, tier, proteksi, jenis
halaman dan objek akses akun website tetap. Tidak menulis feed atau SQLite dan
pencocokan tidak memicu fetch detail/gambar tambahan. Tes artwork 13 assertion,
regresi Debug dan suite Steam Sharing Release lulus; smoke Hogwarts Legacy (3
kartu identik) dan Mad Max (fallback tanpa native) lulus. Denuvo preview lokal tetap.
Rincian: [STEAM_SHARING.md](<STEAM_SHARING.md>).
Tidak ada commit/push GitHub.

## Checkpoint terbaru — tab Denuvo Bypass lokal (4 Desember 2026)

Urutan Semua/Ubisoft/EA/Rockstar/PlayStation/Denuvo/Other. Parser dan listing
mengenali category=denuvo; Steam Sharing tetap terpisah. Preview kategori untuk
47 game Denuvo tanpa syarat pihak ketiga hanya ditanam dengan properti MSBuild
NexaPlayDenuvoPreview=true (Debug/Release lokal saat ini memakai opsi tersebut).
Build normal tidak menerapkan override. Feed cache dan repo data GitHub tidak
berubah; hash keduanya diverifikasi. Tes normal/preview masing-masing 17 assertion,
regresi Debug dan smoke WinUI positif/negatif lulus. Tidak ada push.
[BYPASS_DENUVO_TAB_LOCAL_2026-12-04.md](<../checkpoints/BYPASS_DENUVO_TAB_LOCAL_2026-12-04.md>).

## Checkpoint terbaru — otomatisasi Steam dan UAC bersyarat (4 Desember 2026)

Koreksi terbaru menggantikan kebijakan UAC/startup plugin sebelumnya: penyiapan,
sakelar, Cek Kesehatan, Add/Remove dan Restart mencoba izin biasa dahulu; akses
benar-benar ditolak baru membuka pekerja UAC tanpa relaunch NexaPlay. Mulai Bypass
selalu UAC, menutup/menunggu Steam sebelum ekstraksi, dan restart untuk seluruh
kombinasi use_shortcut/exe_hint. Startup memperbaiki file/config/update otomatis
setelah Home siap; plugin sehat dan fitur off tidak disentuh. Sharing violation
terpisah dari permission; pembatalan UAC tidak diprompt ulang oleh startup.
Library/Settings/Detail memakai alur Restart + cache yang sama. Add Game tetap
Lua/manifest saja. Online-Fix memakai lease dan stop/restore Steam saat mutasi.
Rincian implementasi dan batas validasi:
[AUTOMATIC_STEAM_UAC_2026-12-04.md](<../checkpoints/AUTOMATIC_STEAM_UAC_2026-12-04.md>).
Lokal saja, tanpa commit/push. Tes tidak mengubah Defender/Steam asli.

## Checkpoint terbaru — NexaPlay Plugin lokal (4 Desember 2026)

Settings dan startup plugin diterapkan dengan UAC hanya pada penyiapan pertama /
Cek Kesehatan. Steam Games dan Steam Cloud Fix dapat dinonaktifkan/dipulihkan,
master menghormati pilihan anak, paket GitHub dinamis, Lua baru saat off disimpan
nonaktif, rollback dan file pengguna dijaga. Startup tidak menerapkan file/menutup
Steam/mengaktifkan kembali fitur off. Lihat
[NEXAPLAY_PLUGIN.md](<NEXAPLAY_PLUGIN.md>)
untuk validasi dan batas pengujian. Lokal saja, tanpa push/publikasi.

## Checkpoint terbaru — gate Denuvo dan detail langsung (3 Desember 2026)

Peringatan Steam Sharing-only hanya berlaku untuk game Games berlabel Denuvo;
semua kategori sharing diperiksa. Bypass tetap prioritas. Cek dahulu/Buka Bypass
membuka satu detail dengan identitas akun/entri tetap. Cek Bypass menawarkan
hasil/pilihan sesuai diagram. Build dan regresi Debug/Release, 95 assertion aturan,
uji satu CPU/heap managed 128 MiB serta smoke kedua jenis popup/navigasi lulus.
[DENUVO_AVAILABILITY_GATE_2026-12-03.md](../checkpoints/DENUVO_AVAILABILITY_GATE_2026-12-03.md).

## Checkpoint terbaru — clear cache hanya pada Restart Steam (3 Desember 2026)

Add Game menulis Lua ganda/manifest tanpa menutup atau restart Steam. Pesan sukses
meminta pengguna Restart Steam. Tombol Restart kini memiliki clear cache dan hasil
proses sendiri; kegagalannya tidak mengubah hasil Add Game. Kunci bersama melindungi
Add/Remove/Bypass/Restart. Seluruh self-check Debug/Release dan smoke UI lokal lulus.
[MANUAL_STEAM_RESTART_2026-12-03.md](../checkpoints/MANUAL_STEAM_RESTART_2026-12-03.md).

## Checkpoint terbaru — pesan proses ringkas (3 Desember 2026)

Status proses Add Game/Bypass/Online-Fix/Remove/Restart disederhanakan; kegagalan
menampilkan nama aksi dan petunjuk pendek sesuai penyebab. Error mentah tidak
ditampilkan. Progres, pembatalan dan mekanisme pemasangan tetap dipertahankan.
Seluruh self-check, 23 kasus pemilihan pesan dan smoke navigasi lokal lulus.
[CONCISE_OPERATION_FEEDBACK_2026-12-03.md](../checkpoints/CONCISE_OPERATION_FEEDBACK_2026-12-03.md).

## Checkpoint terbaru — target AppID Bypass lokal (3 Desember 2026)

Pemetaan `appid` → `target_appid` opsional sudah diterapkan. Add Game tetap
memakai AppID yang dipilih; worker Bypass memakai target untuk folder dan Launch
Options. Denuvo mengenali ID katalog maupun target; data lama tetap kompatibel.
Build dan seluruh self-check Debug/Release berhasil. Uji satu CPU/heap managed
128 MiB lulus untuk 47 assertion target dan 58 assertion worker. Feed GitHub akan
diperbarui pengguna; perubahan ini hanya lokal.
[BYPASS_TARGET_APPID_2026-12-03.md](../checkpoints/BYPASS_TARGET_APPID_2026-12-03.md).

## Checkpoint terbaru — Mulai Bypass mengikuti Tools (3 Desember 2026)

Mulai Bypass kini memakai service worker, UnRAR tertanam, ekstraksi langsung,
flag use_shortcut untuk sinkronisasi tanpa shortcut desktop, pemilihan akun aktif,
penantian Steam dan penulisan VDF atomik dengan retry. Add/Remove/Bypass memakai
kunci bersama lintas proses. Progres memakai DispatcherQueue; keluar halaman
membatalkan operasi. Build Debug/Release dan seluruh self-check lulus, termasuk
58 assertion Bypass dan uji CPU affinity 1/heap managed 128 MiB.
Rincian alur, bukti, provenance dan batas pengujian:
[BYPASS_WORKER_TOOLS_2026-12-03.md](../checkpoints/BYPASS_WORKER_TOOLS_2026-12-03.md).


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

## Checkpoint terbaru — Add Game dua Lua dan cache Steam (3 Desember 2026)

Add Game kini memakai dua folder Lua (`config/stplug-in`, `config/lua`), manifest
`config/depotcache`, API bawaan seperti Tools dicoba dari atas, serta permintaan
Clear Download Cache dan restart setelah pemasangan berhasil. Remove/Library ikut
mengenali kedua folder. Worker, rollback file, pembatalan dan hasil dialog diuji.
Rincian implementasi, 53 assertion keselamatan, uji API nyata ke fixture, batas heap
128 MiB/1 CPU, smoke desktop dan batas klaim:
[ADD_GAME_STEAM_FLOW_2026-12-03.md](../checkpoints/ADD_GAME_STEAM_FLOW_2026-12-03.md).
Masalah Steam Sharing sebelumnya tetap ditunda. Tidak ada deployment VPS/rilis publik.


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

## Legend

- `Done` = sudah setara behavior.
- `Partial` = sudah ada, tapi belum penuh.
- `Missing` = belum ada.

## A. Platform & Shell

| Area | GameHub (lama) | NexaPlay (baru) | Status |
|---|---|---|---|
| App shell | WPF host + WebView2 | WinUI 3 native sidebar + Frame | Partial |
| Navigation | JS route via postMessage action | Native page navigation | Partial |
| Theme resources | CSS + web theme | `App.xaml` resource dictionary | Partial |

## B. License & Activation

| Area | GameHub (lama) | NexaPlay (baru) | Status |
|---|---|---|---|
| Load local license | `LicenseService` | `ILicenseService` + `LicenseService` | Done |
| Online validation on startup | Ada | Dipanggil dari `MainWindow` | Partial |
| Activation dialog | Halaman web aktivasi | `LicenseActivationDialog` | Partial |
| Ban/reset/error state handling | Ada di flow lama | Perlu parity detail | Missing |

## C. Home Data

| Area | GameHub (lama) | NexaPlay (baru) | Status |
|---|---|---|---|
| Popular games feed | `HomeDataService` raw json cache | `appid_populer.json` order + SQLite batch hydration | **Done** |
| New fix games feed | `HomeDataService` | Ordered-distinct max 12, SQLite local render, bounded background full-detail enrichment | **Done** |
| Cache TTL logic | Ada | SQLite runtime canonical + generation-based invalidation; side-feed ETag tetap aktif | **Done** |

## D. Games Catalog

> Current 2026-09-14: general listing runtime migrated to local SQLite. Rows below describe current authority and supersede older JSON-catalog checkpoints.

| Area | GameHub (lama) | NexaPlay (baru) | Status |
|---|---|---|---|
| Current metadata authority | steam metadata archive + override | Bundled `catalog_seed.sqlite` -> `%LocalAppData%\NexaPlay\Data\catalog.sqlite` | **Done** |
| Current catalog update | N/A | R2 manifest + sequential JSON patches; size/SHA/version validation and one transaction per patch | **Done** |
| Current search/filter | Web JS | Parameterized SQLite count/page/search/tier/protection/genre queries | **Done** |
| Current Denuvo final value | fix/new-fix/steam membership + override | SQLite base + App IDs from `fix_games.json` and `new_fix_games.json` + final NexaPlay override | **Done** |
| Current premium rule | harga katalog | Stored SQLite `tier`; fallback threshold `135000` | **Done** |
| Legacy full JSON listing | Runtime parser/index | `steam_data*`, `override_data`, `new_games*`, and filter-index generation retired from client general listing | **Done** |
| Metadata source | steam metadata archive + override | SQLite lokal untuk listing; R2 `Metadata/{appid}.json` tetap untuk full detail | **Done** |
| Catalog synchronization | N/A | R2 `catalog_manifest.json` + patch JSON berurutan; validasi size/SHA/schema/from/to dan transaction per patch | **Done** |
| Additive new-games source | N/A | [RETIRED] general listing; penambahan game masuk melalui patch SQLite | **Done** |
| Override data pipeline | `OverrideDataService` global + user | `ApplyOverrideDataAsync` (global + user, semua field) | **Done** |
| Denuvo auto-flag | fix_games + steam_games list | `MetadataService` memakai `fix_games.json` dan `new_fix_games.json`. Override eksplisit bisa mereset flag. | **Done** |
| PREMIUM threshold | `price_normalized >= 130000` | Stored SQLite `tier`; fallback `GameEntry.IsPremium` memakai `>= 135000` | **Done** |
| Search/filter | Web JS | `GamesViewModel` search + `IsEmpty` state | **Done** |
| Virtualized grid/list | Web rendering | `GridView` + `ItemsWrapGrid` virtualized | **Done** |
| Game detail page | Modal popup web | `GameDetailPage` native — hero, screenshot strip, sidebar, aksi | **Done** |
| Rich detail on-demand | Steam API via JS | `ISteamStoreService` + `SteamStoreService` — cache 7 hari per-appid | **Done** |
| Cover priority pipeline | Steam CDN images | SQLite effective capsule/header -> byte cache -> placeholder; `library_capsule.json(.gz)`, cover index, dan full-detail listing fallback retired | **Done** |
| Load Games hot-reload | Page reload | Conditional override/feed/catalog check; overlay/generation/ViewModel hanya berubah saat source relevan berubah | **Done** |
| Clear Cache vs Clear Data | N/A | Clear Cache: epoch + detach/delete cover/detail/transient state, SQLite/source retained dan no generation bump. Clear Data tetap factory reset | **Done** |
| Pagination/infinite strategy | Web-side logic | Load more via `LoadMorePopularGamesCommand` | Partial |

## E. Library

| Area | GameHub (lama) | NexaPlay (baru) | Status |
|---|---|---|---|
| Scan installed Steam games | `SteamService` | `ISteamService` + `SteamPlatformService` | Partial |
| Show applied fixes | Applied state + UI | `.lua` membership + SQLite card hydration tanpa detail R2 | **Done** |
| Add/Remove game flow | `AddGameService` | `IAddGameService` + implementation | Partial |

Update Add Game 2026-10-26: enam sumber baru diprioritaskan sebelum GameHub.
Lima arsip GitHub disiapkan menjadi ZIP datar mengikuti aturan Lightning;
pemasangan Lua mempertahankan byte ZIP final tanpa mengomentari `setManifestid`.
Fallback juga berlaku untuk payload rusak/tanpa Lua. Detail dan validasi ada di
[ADD_GAME_PAYLOAD.md](ADD_GAME_PAYLOAD.md).

## F. Bypass Games Core (Formerly Fix Games)

| Area | GameHub (lama) | NexaPlay (baru) | Status |
|---|---|---|---|
| Fix catalog load | `FixGamesDataService` | `IBypassGamesDataService` + impl | Done |
| Apply fix flow | `OnlineFixService` + progress | Single `online_fix.json` mapping, staged archives, backup/journal/rollback, typed completion | Done |
| Progress state UI | Web progress updates | Native progress bar di `GameDetailPage` | **Done** |
| Unfix flow | Ada | Original-byte restoration, legacy log compatibility, failed deletions retain recovery state | Done (service checks; live package QA pending) |
| Cancel flow | Ada | Cooperative cancellation, rollback, busy guard and stale UI progress invalidation | Done (service checks; live package QA pending) |
| Add-Game action | `AddGameService` | `GameDetailViewModel.AddGameCommand` | **Done** |
| Online-Fix action | `OnlineFixService` | `GameDetailViewModel.ApplyFixCommand` | Done |
| Restart Steam action | `SteamService.RestartSteam` | `GameDetailViewModel.RestartSteamCommand` | **Done** |
| Listing metadata requests | Web listing payload | Local JSON + one SQLite batch; zero `GetDetailAsync`, detail baru saat clicked row | **Done** |
| Website Steam Sharing | N/A | GitHub App ID feed + ETag/startup/Settings refresh and cache fallback; native hero + authenticated viewport-sized WebView2; account-only daily shuffle/pager, page-only poster metadata | Implemented (1078 remote App IDs validated; low-end physical FPS testing pending) |
| Steam Sharing 3rd-Party tab | N/A | SQLite catalog flags for Denuvo and external account/launcher requirements. 3rd-Party takes tab priority. Denuvo badge and warning follow the game flag. | Implemented, rollout requires the schema 2 catalog patch |

Online-Fix update 2026-10-27: only `online_fix.json` determines availability and package mapping.
Startup/detail/action checks share one refresh gate, 10-minute success cooldown, conditional GitHub Contents API requests,
and rate-limit-aware failure backoff. Old package fallback sources are removed. See [ONLINE_FIX.md](ONLINE_FIX.md)
for installation/recovery behavior, 111 self-check assertions, archive fixture results, and remaining live package QA.
Password update 2026-10-28: optional top-level `password` overrides `online-fix.me`; unencrypted archives remain supported.
Encrypted RAR/ZIP/7z regression coverage increases the Online-Fix suite to 213 assertions; see [ONLINE_FIX.md](ONLINE_FIX.md).

Catatan nomenklatur UI Bypass:
- Update 2026-11-03: area Steam Sharing memiliki dua tab: `Steam Sharing Denuvo` (default, sebelumnya Bypass) dan `Steam Sharing Akun`.
- Pengelompokan terbaru berdasarkan status proteksi: boolean `steam_games.json.protection` > status akhir SQLite yang sama dengan halaman Games (runtime override diutamakan atas nilai dasar). Game tidak ditemukan/non-Denuvo masuk Akun. Jenis halaman/panduan tetap memakai `category` asli, sehingga halaman akun tetap utuh walaupun game masuk Denuvo.
- Badge `AKUN STEAM` di kartu dan detail dihapus; badge tier dan aktivasi offline tetap tersedia.
- Data backend, kredensial, tutorial, dan panduan detail tetap memakai kategori asli. Route sidebar `steam-sharing` membuka tab Bypass; tab Akun memakai route UI `steam-sharing-akun`. Akses Premium berlaku pada keduanya.
- Validasi: Debug x64 build dan `dotnet run --project NexaPlay.SelfCheck -- --steam-sharing-only` lulus.
- Warning Denuvo: hanya saat membuka detail entri Steam yang teridentifikasi Denuvo, sekali per kunjungan detail. Halaman daftar/tab tidak menampilkan popup. Tombol `Saya Mengerti`, penjelasan 5 aktivasi per akun per hari yang dipakai bersama, dan saran mencoba akun lain atau besok.
- Koreksi validasi: Crimson Desert (base 0 + runtime override 1) kini masuk Denuvo sesuai Games. Pembacaan tetap batch lokal tanpa unduh metadata detail. Kontrak, contoh field JSON opsional, dan validasi: [STEAM_SHARING.md](STEAM_SHARING.md).

## G. System / Security Helpers

| Area | GameHub (lama) | NexaPlay (baru) | Status |
|---|---|---|---|
| Windows Defender scan/exclusion | Terpisah | `IWindowsDefenderService` + impl | Partial |
| Steam path + library detect | Ada | Ada | Partial |
| Device ID helper | Ada | Ada | Done |

## H. Update System

| Area | GameHub (lama) | NexaPlay (baru) | Status |
|---|---|---|---|
| Check update metadata | `UpdateService` | `IAppUpdateService` + manifest GitHub + startup/settings check | Partial |
| Download installer | `UpdateService` | Download `setup.exe` + verifikasi SHA-256 | Partial |
| Install/launch updater | `UpdateService` | Helper PowerShell updater untuk silent install + relaunch | Partial |

## I. Logging & Diagnostics

| Area | GameHub (lama) | NexaPlay (baru) | Status |
|---|---|---|---|
| App log service | `AppLogService` | `IAppLogService` + impl | Partial |
| JS console forwarding | Ada (WebView) | N/A di native | Done |
| UI log surface | Ada via web debug | Perlu panel native jika dibutuhkan | Missing |

## J. Deprecated/Not Carried

| Area | Keputusan |
|---|---|
| WebView2 host UI | Tidak dibawa ke NexaPlay |
| JS action bridge sebagai pusat aplikasi | Diganti command/event native |
| Web HTML/CSS rendering pipeline | Diganti XAML native |

## K. Prioritas Implementasi Berikutnya

1. Finalkan update system parity (`UpdateService` port ke `NexaPlay`).
2. Finalkan home data parity (`popular` + `new fix` + cache policy).
3. Lengkapi behavior parity `Bypass Games` (cancel/error edge cases).
4. Lengkapi `Library` parity (scan, add/remove, applied state sync).
5. Hardening warning:
   - `MVVMTK0045` (AOT-safe property pattern) — **Done** (semua ViewModel sudah migrasi ke partial property)
   - dependency advisory `SharpCompress`.
