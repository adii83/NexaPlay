# Migration Parity Matrix - GameHub -> NexaPlay

## Checkpoint terbaru — masalah akses/kode ditunda (3 Desember 2026)

Pengguna sudah mengetahui penyebab dan meminta masalah ini ditunda. Penyebab versi
pengguna belum dirinci dalam chat; temuan teknis sebelumnya belum menjadi diagnosis
final. Perubahan lokal dipertahankan, tanpa investigasi/deploy lanjutan. Catatan
pesan, 75 pemetaan tanpa akun aktif, batas diagnosis, dan status tes:
[STEAM_SHARING_DEFERRED_2026-12-03.md](STEAM_SHARING_DEFERRED_2026-12-03.md).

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
