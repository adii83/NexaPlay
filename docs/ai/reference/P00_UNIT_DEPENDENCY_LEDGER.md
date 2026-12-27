# P00 — Ledger unit, dependensi dan jalur verifikasi

Status pemetaan: **selesai untuk P00-08**, 9 Desember 2026. Ini baseline rencana
dan gap register; bukan bukti port, pemilihan crate final atau kelayakan prototype.
Progres resmi tetap pada [roadmap HTML](rust-migration-roadmap.html). Bukti
pemeriksaan ledger berada di [checkpoint](../checkpoints/2026-12-09-p00-unit-dependency-ledger.md).

[Fondasi P01](P01_SHELL_FOUNDATION.md) memakai Svelte 5/TypeScript/Vite,
kandidat Windows 1809 x64 dan adapter manifest updater existing.
[Penutupan P01](../checkpoints/2026-12-27-p01-completion.md) mencatat hasil
untuk D01, D04–D09, D11, D12, D14 dan D16. Verifikasi minimum nyata
terpisah di P10-08. Tidak perlu menanyakan VM sebelum P10.
Pernyataan “belum dipilih/belum tersedia” di baseline bawah adalah keadaan P00.

## Keputusan yang sudah berlaku

- Target client akhir: logika/integrasi C# diganti Rust, shell/UI direbuild untuk
  Tauri; desain, data dan perilaku tetap menjadi acuan. Source C# boleh tetap
  menjadi reference/harness, tetapi paket client akhir tidak bergantung runtime
  .NET. Python Sharing/Builder, SQLite server Sharing, R2 dan Supabase tetap.
- Untuk semua unit shipping di bawah, end state adalah **replacement Rust atau
  rebuild frontend**. Bila unit cocok memakai bridge sementara, opsi tool
  `--end-state scaffold` baru dipakai setelah scope unit itu dipilih; bindings
  bukan kontrak permanen. P00-08 tidak memberi izin menjalankan bridge/record.
- Svelte/TypeScript/Vite masih usulan. Tidak mengganti pilihan frontend,
  minimum Windows/arsitektur, engine arsip atau kontrak updater lewat ledger ini.
- Target awal P00-07 telah disetujui pengguna: hasil fungsi setara; median startup
  dan p95 query tidak lebih buruk dari 1,10× baseline, RAM process tree tidak
  lebih buruk dari 1,15× baseline pada mesin/setup sebanding. Uji perangkat rendah
  tetap gate terpisah sebelum cutover; angka ini bukan jaminan performa saat ini.
- Kesetaraan mencakup null/error, pesan yang menjadi kontrak, UTF-16/culture/casing,
  integer/rounding, urutan, waktu/quota, state, cancellation dan efek samping.
  Normalisasi/known differences tidak dipakai untuk menyembunyikan regresi.

## Jalur verifikasi

| ID | Digunakan untuk | Bukti yang harus dihasilkan |
| --- | --- | --- |
| V1 | Leaf static murni dengan signature yang benar-benar didukung CLI C#. | Karakterisasi input/return/error, corpus immutable, build/diff N/N, tes Rust, fmt/clippy dan gate tool yang relevan. Tidak menganggap class static berarti semua method bridgeable. |
| V2 | Service async/instance, SQLite/cache/network/persistence. | Harness C#↔Rust dengan input/clock/HTTP/filesystem fixture terkontrol, snapshot output dan efek, failure/cancel/concurrency/restart; cara pembandingan dicatat per capability. |
| V3 | Windows, helper, IPC, proses/registry/UAC, file game. | Adapter simulator/temp Steam/game root, request/progress/result/error dan ownership/timeout/partial changes; uji integrasi Windows terpisah pada profil uji sesuai izin. |
| V4 | XAML/ViewModel diganti frontend/bridge WebView. | Screenshot pada ukuran/DPI tetap, navigasi/fokus/Back/empty/error/busy/cancel, identity/generation/disposal; bukan replay CLI yang mengaku menguji GUI. |
| V5 | Resource, installer/updater dan artifact rilis. | Hash/version/signature, resource discovery, clean install/upgrade/uninstall/rollback dan dependency process tree dari artifact Release yang sama. |

Panduan [C# rust-anything](../../../.codex/skills/rust-anything/languages/csharp.md)
menyatakan tidak ada `shadow`/`--batch` C#; `Task`, generic, callback, `ref/out`
dan beberapa tipe tidak didukung bridge. Profiler bawaan tidak mendukung C#.
Gunakan V2–V5 untuk permukaan itu; benchmark GUI/CPU/RAM memakai harness baseline,
bukan `go/profile` sebagai jalan pintas. Corpus asli dan tes yang ada dipertahankan.

## Rekonsiliasi discovery tool

Snapshot audit sebelumnya terdiri dari 191 file; tiga implementasi kredensial
diganti template sanitasi hanya pada snapshot. `analyze --lang csharp --whole-app
--json` melaporkan 159 source files, 19 kelompok unit, 11 ready, 8 caution,
satu parse error pada `Presentation/ViewModels/`. Angka itu bukan jumlah seluruh
fungsi atau seluruh tes. Snapshot bukan build lengkap dan tidak menyalin aset/seed.

`shape=library`, `ui_files=0` tidak sesuai source WinExe/UseWinUI/XAML.
`test_files=0` tidak membuktikan tanpa tes karena SelfCheck berada di project
saudara. `ready` pada App/interface/model dengan exports=0 tidak berarti dapat
langsung dijembatani. Kelompok folder yang tangled adalah petunjuk dependency,
bukan izin port 9.606 LOC Infrastructure atau 7.715 LOC Presentation sekaligus.
Pertahankan boundary trait/DTO/adapter dan satu alur teruji per batch.

Bukti statis: [audit](../analysis/2026-12-09-audit-roadmap-rust-anything.md),
`.private/roadmap-audit-20261209/analysis.json`, manifest snapshot dan Graphify.
Source composition root: [App.xaml.cs](../../../NexaPlay/App.xaml.cs);
platform existing: [NexaPlay.csproj](../../../NexaPlay/NexaPlay.csproj).
Parse error analyzer tetap dicatat sebagai keterbatasan tool, bukan diagnosis
build C# rusak atau alasan mengeluarkan ViewModel dari scope.

## Register source unit

U01–U19 merekonsiliasi seluruh 19 kelompok analyzer. U20–U22 menambahkan permukaan
resource/harness/backend yang tidak dapat disimpulkan dari 19 kelompok tersebut.
Owner adalah tahap dan tanggung jawab implementasinya, bukan klaim sudah dikerjakan.

| ID | Source/batas | Owner utama | End state dan jalur | Risiko/gap yang harus diuji |
| --- | --- | --- | --- | --- |
| U01 | `NexaPlay/App.xaml.cs` | P01/P02 composition | Rust composition/state; V2/V4 | Startup child berbeda dari UI, lifetime, exception/log. |
| U02 | `NexaPlay/MainWindow.xaml.cs` | P01/P06 shell/startup | Tauri/frontend + Rust startup; V2/V4 | License→Home→refresh/plugin; heavy work, stale callbacks dan startup effects. |
| U03 | `Contracts/Navigation/` | P01/P05 navigation | DTO/router contract; V4 | Parameter exact selected entry, Back dan visit scope. |
| U04 | `Contracts/Services/` | P02 lalu owner fitur | Trait/DTO Rust; V1/V2/V3 | Seluruh 30 interface dipetakan di capability register; interface presence bukan proof. |
| U05 | `Core/Constants/` | P01/P02 config | Rust typed config + private runtime config; V2/V5 | Profile/path, endpoint/version, secret tidak tertanam frontend. |
| U06 | `Core/Enums/` | P02 domain | Rust domain enum/serde contract; V1/V2 | Nilai/label/unknown enum dan backward compatibility. |
| U07 | `Core/Models/` | P02 domain | Rust models/DTO; V1/V2 | Nullable/JSON/default, source identity, target AppID, copy semantics. |
| U08 | `Core/Helpers/` | P02/P03 domain/query | Leaf rules Rust; V1 jika didukung, selain itu V2 | 25 exports/11 bridgeable menurut tool; casing/order/overflow/error dan callbacks diperiksa per method. |
| U09 | `Infrastructure/Logging/` | P02/P13 observability | Rust logging/crash adapter; V2/V3 | Redaction, bounded state, file/profile dan crash fallback. |
| U10 | `Infrastructure/Persistence/` | P04/P06/P07/P10 stores | Rust versioned stores; V2/V3 | AES format/device cache, quota timezone, applied/journal authority, atomic recovery. |
| U11 | `Infrastructure/Platform/` | P05/P06 read-only; P08/P09/P11 mutation | Rust Windows adapters/helper; V3 | WMI/COM/registry/process, UAC/lock/cancel, normal-user Steam restart. |
| U12 | `Infrastructure/Services/` | P03–P12 use cases | Rust services/traits; V2/V3; selected leaf V1 only | HTTP/SQLite/archives/shared state; folder-wide SCC dipecah per boundary tanpa kehilangan behavior. |
| U13 | `Presentation/Navigation/` | P05/P07 navigation | Frontend router + Rust DTO; V4 | Exact source/account/category dan preservation Back. |
| U14 | `Presentation/ViewModels/` | P05–P12 UI use cases | Frontend state + Rust orchestration; V2/V4 | Async/instance/UI not CLI bridge; parse-error tool, busy/cancel/generation/visit. |
| U15 | `Presentation/Views/Pages/` | P05–P12 pages | HTML/CSS/components; V4 | Rebuild seluruh page; static helper exports di folder bukan alasan bridge XAML/code-behind. |
| U16 | `Presentation/Views/Controls/` | P01 probe/P07 Sharing | Frontend/native panel adapter; V3/V4 | Origin/custom protocol/request routing/watchdog/dispose. |
| U17 | `Presentation/Views/Dialogs/` | P05/P07 interaction | Accessible frontend dialogs; V4 | Focus, close/cancel, duplicate report, consent/48h. |
| U18 | `Presentation/Helpers/` | P05/P06/P12 display | UI components or Rust pure formatters; V1/V4 | Pilih hanya pure helper yang tidak bergantung WinUI; feedback text tetap. |
| U19 | `Presentation/Converters/` | P05 display | Frontend presentation logic; V4 | Visibility/URI/null and binding semantics, bukan dependency WinUI permanen. |
| U20 | `Assets/`, `data/`, embedded UnRAR, release scripts | P01 probe/P12 release | Bundled resources/native tool + Rust packaging; V5 | Runtime discovery, archive/tool hash, licenses, seed/manifest/update/version distinctions. |
| U21 | `NexaPlay.SelfCheck/` dan fixture existing | P00/P02/P13 proof | Corpus/harness reference; V1–V5 | Port assertion/expected behavior, bukan membuang tes karena source language berubah; harness C# tidak shipping. |
| U22 | Python Sharing/Builder, R2, Supabase, plugin package pipeline | P00 contract; P04/P06/P07/P09/P12 integration | Kontrak existing tetap; Rust client adapters | Backend/server data bukan bagian rewrite; API/client contract bukan audit Supabase RLS atau provider health. |

## Capability dan kontrak

Tabel ini menyatukan 31 kelompok fitur dengan owner/jalur. Permukaan method,
property dan event setiap interface tetap source resmi pada JSON tertanam HTML;
`tools/check_migration_roadmap.py` membandingkannya dengan C#. Ledger ini tidak
menyalin signature agar tidak membuat sumber kebenaran baru.

| Fitur | Capability/source anchor | Unit | Kontrak publik | Owner / jalur |
| --- | --- | --- | --- | --- |
| F01 | [Startup & shell](../../../NexaPlay/App.xaml.cs) | U01, U02 | Orchestration/page/helper; bukan interface tersendiri | P01, P02, P06; V2/V4 |
| F02 | [Navigasi & state halaman](../../../NexaPlay/Presentation/Navigation/NavigationService.cs) | U13 | `INavigationService` | P01, P05, P07; V4 |
| F03 | [Games & query katalog](../../../NexaPlay/Infrastructure/Services/SqliteCatalogRepository.cs) | U12, U14 | `ICatalogRepository`, `IMetadataService` | P03, P04; V2/V4 |
| F04 | [Bootstrap seed](../../../NexaPlay/Infrastructure/Services/CatalogBootstrapService.cs) | U12 | `ICatalogBootstrapService` | P04; V2 |
| F05 | [Patch katalog](../../../NexaPlay/Infrastructure/Services/CatalogUpdateService.cs) | U12 | `ICatalogUpdateService` | P04; V2 |
| F06 | [Lima feed & invalidasi](../../../NexaPlay/Infrastructure/Services/DynamicFeedRefreshService.cs) | U12 | `IDynamicFeedRefreshService`, `ICatalogRefreshState` | P04; V2 |
| F07 | [Override katalog & detail](../../../NexaPlay/Infrastructure/Services/NexaPlayOverrideService.cs) | U08, U12 | `INexaPlayOverrideService` | P02, P04; V1/V2 |
| F08 | [Cache gambar & detail](../../../NexaPlay/Infrastructure/Services/CoverImageCacheService.cs) | U12 | `ICoverImageCacheService`, `ISteamStoreService` | P03, P04, P05; V2/V4 |
| F09 | [Home](../../../NexaPlay/Presentation/ViewModels/HomeViewModel.cs) | U14 | Orchestration/page/helper; bukan interface tersendiri | P05; V2/V4 |
| F10 | [Library](../../../NexaPlay/Presentation/ViewModels/LibraryViewModel.cs) | U10, U14 | Orchestration/page/helper; bukan interface tersendiri | P05, P09; V2/V3/V4 |
| F11 | [Detail & availability](../../../NexaPlay/Presentation/ViewModels/GameDetailViewModel.cs) | U08, U14 | Orchestration/page/helper; bukan interface tersendiri | P02, P05, P06; V1/V2/V4 |
| F12 | [Bypass listing & kategori](../../../NexaPlay/Infrastructure/Services/BypassGamesDataService.cs) | U12, U14 | `IBypassGamesDataService` | P02, P05, P07; V1/V2/V4 |
| F13 | [Lisensi & device identity](../../../NexaPlay/Infrastructure/Services/LicenseService.cs) | U10, U11, U12 | `ILicenseService` | P06, P12; V2/V3 |
| F14 | [Profil Standard development](../../../NexaPlay/Infrastructure/Services/StandardLicenseLauncher.cs) | U12 | `IStandardLicenseLauncher` | P01, P06; V2/V4 |
| F15 | [Sharing website](../../../NexaPlay/Infrastructure/Services/SteamSharingWebsiteSource.cs) | U07, U12 | `ISteamSharingWebsiteSource` | P07; V2/V4 |
| F16 | [Sharing native & renderer](../../../NexaPlay/Infrastructure/Services/NativeSharingPageService.cs) | U12, U16, U20 | `INativeSharingPageService` | P01, P07; V2/V3/V4 |
| F17 | [Steam Guard](../../../NexaPlay/Infrastructure/Services/SteamGuardService.cs.example) | U12 | `ISteamGuardService` | P07; V2 |
| F18 | [Laporan & quota](../../../NexaPlay/Infrastructure/Services/TelegramAccountReportService.cs.example) | U10, U12 | `IAccountReportService` | P07; V2/V4 |
| F19 | [Aturan kunjungan Sharing](../../../NexaPlay/Infrastructure/Services/SteamSharingNoticeService.cs) | U08, U12 | `ISteamSharingNoticeService` | P07; V1/V2/V4 |
| F20 | [Steam & filesystem Windows](../../../NexaPlay/Infrastructure/Platform/SteamPlatformService.cs) | U11 | `ISteamService`, `IAddGameSteamService`, `IBypassSteamService` | P05, P08; V3 |
| F21 | [Helper & lease operasi](../../../NexaPlay/Infrastructure/Platform/NativeOperationProcess.cs) | U11, U12 | Orchestration/page/helper; bukan interface tersendiri | P02, P08; V3 |
| F22 | [Antivirus & Defender](../../../NexaPlay/Infrastructure/Platform/WindowsDefenderService.cs) | U11 | `IWindowsDefenderService` | P08, P09; V3 |
| F23 | [NexaPlay Plugin](../../../NexaPlay/Infrastructure/Services/NexaPlayPluginService.cs) | U12 | `INexaPlayPluginService` | P09; V2/V3/V4 |
| F24 | [Add/Remove & Restart](../../../NexaPlay/Infrastructure/Services/AddGameService.cs) | U12 | `IAddGameService` | P09; V1/V2/V3/V4 |
| F25 | [Online-Fix catalog](../../../NexaPlay/Infrastructure/Services/OnlineFixCatalogService.cs) | U12 | `IOnlineFixCatalogService` | P10; V2 |
| F26 | [Online-Fix apply/remove](../../../NexaPlay/Infrastructure/Services/OnlineFixService.cs) | U12 | `IOnlineFixService` | P10; V2/V3 |
| F27 | [Bypass file](../../../NexaPlay/Infrastructure/Services/BypassExecutionService.cs) | U12 | `IBypassExecutionService` | P11; V2/V3 |
| F28 | [Tutorial, video & feedback](../../../NexaPlay/Infrastructure/Services/BypassTutorialVideoService.cs) | U12, U18 | `IBypassTutorialVideoService` | P05, P07, P11; V1/V4 |
| F29 | [Settings, cache & reset](../../../NexaPlay/Presentation/ViewModels/SettingsViewModel.cs) | U14 | Orchestration/page/helper; bukan interface tersendiri | P04, P06, P09, P12; V2/V3/V4 |
| F30 | [Log & diagnostics](../../../NexaPlay/Infrastructure/Logging/AppLogService.cs) | U01, U09 | `IAppLogService` | P01, P02, P13; V2/V3 |
| F31 | [Update aplikasi & rilis](../../../NexaPlay/Infrastructure/Services/AppUpdateService.cs) | U12, U18, U20 | `IAppUpdateService` | P01, P12, P13; V2/V5 |

## Register dependency/gap

Status **candidate/probe pending** berarti riset menyediakan opsi dan test plan,
bukan dependency yang sudah dipilih atau terbukti kompatibel. Tidak ada dependency
baru dipasang pada P00-08. D01–D08 adalah delapan PackageReference source aktual;
namespace transitif bukan dependency langsung tambahan.

| ID | Existing / pendekatan calon | Owner / risiko | Probe penerimaan sebelum dipakai |
| --- | --- | --- | --- |
| D01 | Microsoft.Data.Sqlite 8.0.20 → kandidat rusqlite, worker DB terpisah | P01-09/P03/P04; tinggi | Seed/runtime schema, effective override, parameter type/null, count/page/order/transaction, patch failure, FTS flag; corpus query dan hasil sama. |
| D02 | Microsoft.Extensions.DependencyInjection 10.0.8 → explicit constructor/state/traits | P02; sedang | Lifetime singleton/transient existing diterjemahkan secara sengaja, shared ownership dan disposal/job state diuji; container C# tidak dibawa. |
| D03 | CommunityToolkit.Mvvm 8.4.2 → frontend state/components dan DTO | P01/P05–P07; tinggi | Commands, property dependencies, busy/cancel, reload/navigation dan generation exact; framework frontend diputuskan DEC01. |
| D04 | Microsoft.WindowsAppSDK 1.6.241114003 → Tauri/WebView2 + windows-rs adapter | P01-07/P01-08; tinggi | Shell terkemas pada Windows/arsitektur target, DPI/input/media/picker/remote bridge; bukan reuse XAML. |
| D05 | Microsoft.Windows.SDK.BuildTools 10.0.28000.1839 → MSVC linker/SDK untuk build Rust | P01-02/P01-07; tinggi | Versi compiler/SDK/Rust/target dicatat, build shell + native helper dummy dan installer smoke; Cargo/Rustup belum tersedia pada audit. |
| D06 | MailKit 4.16.0/MimeKit → kandidat IMAP client + MIME parser + TLS | P01-09/P07; tinggi | Fixture IMAP/MIME: login/search/fetch/filter sender/date, multi-part/encoding, latest code, timeout/cancel/TLS failure; tidak memakai mailbox asli. Kandidat async-imap/mail-parser diteliti, belum dipilih. |
| D07 | SharpCompress 0.48.1 → kandidat engine Rust/native atau tool terpisah yang sah | P01-09/P10/P11; tinggi | ZIP/RAR/RAR5/solid/7z/multipart/encrypted-header/password/CRC corpus existing, path/size limits dan redistribusi. Native wrapper/executable menambah target/linking/packaging gate. |
| D08 | System.Management 10.0.8 → Rust Windows/WMI/COM adapter | P01-09/P06/P08; tinggi | Identical device-ID input/normalization/hash/cache/fallback dengan hardware response fixture; COM threading/init/error/permissions diuji, bukan mengganti ID diam-diam. |
| D09 | System.Security.Cryptography/encoding/BCL serialization | P01-09/P02/P06; tinggi | Byte format/IV/key derivation/padding/encoding dan legacy license fixture, corrupt/error/atomic save; secrets backend runtime, tidak dimasukkan fixture versioned. |
| D10 | HTTP/TLS/ETag/time/random | P02/P04/P07/P09–P12; tinggi | Candidate reusable Reqwest client dan controlled clock; origin, redirect, validators, retry/deadline/rate-limit, stale/clear-epoch dan cancellation sama. |
| D11 | Win32/registry/COM/process/IPC/UAC | P01-09/P08; tinggi | Typed/versioned bounded IPC, peer validation, child/parent death, denied UAC, locked file vs access denied, normal-user Steam start dan no production effects. |
| D12 | WebView2 interception, remote/local content, media/picker | P01-08/P05/P07; tinggi | Custom protocol/asset scope, API origin, local-vs-website account routing, privileged command rejection, navigation/dispose; plugin capability bukan seluruh backend authorization. |
| D13 | SQLite FTS5/normalization | P03/P04; tinggi | Numeric AppID, substring <3 karakter, Unicode/punctuation/casing/override name, ranking, index update/rebuild/fallback, size/time; pertahankan query lama bila parity belum terbukti. |
| D14 | Filesystem/resource/native UnRAR/archives | P01-07/P01-09/P09–P12; tinggi | Asset embedding/path, hash/tool version, volume ordering, staged/direct extraction distinction, journal/backup/rollback, private temp profile, licensing review. |
| D15 | Feed/R2/Supabase/Sharing/backend contracts | P04/P06/P07; tinggi | Field sparse/default, schema/version chain/hash, license statuses, account/access/revision/capability, quota WIB and no accidental provider routing changes. |
| D16 | Installer, updater, Authenticode and updater signatures | P01 decision/probe/P12; tinggi | Existing manifest adapter atau separate Tauri endpoint; artifact/hash/signature, key ownership/rotation, versioning, WebView2 install, upgrade/rollback dan clean machine. |

### Bukti riset primer dan konsekuensi

- `rusqlite::Connection` memiliki implementasi Send tetapi bukan Sync. Jadi shared
  query executor harus memiliki ownership/serialization yang jelas; worker DB
  adalah kandidat yang harus diprobe, bukan koneksi global tanpa batas.
  [API rusqlite](https://docs.rs/rusqlite/latest/rusqlite/struct.Connection.html).
- FTS5 trigram memiliki batas untuk pencarian full-text kurang dari tiga karakter.
  Compatibility search existing harus diukur, termasuk fallback; memakai FTS5
  tidak otomatis membuktikan hasil substring setara. [SQLite FTS5](https://sqlite.org/fts5.html).
- async-imap mendokumentasikan koneksi/STARTTLS/authentication dan operasi IMAP;
  MIME adalah concern tersendiri. Ini dasar shortlist, bukan bukti kesetaraan
  MailKit/MimeKit atau keamanan seluruh konfigurasi.
  [async-imap](https://docs.rs/async-imap/latest/async_imap/),
  [mail-parser](https://docs.rs/mail-parser/latest/mail_parser/).
- SharpCompress menyajikan beragam format; kesetaraan kandidat Rust harus berasal
  dari corpus lokal, terutama format terenkripsi/multipart. Ketersediaan UnRAR
  tidak menetapkan hak redistribusi; review terms/version tetap gate D07/D14.
  [SharpCompress upstream](https://github.com/adamhathcock/sharpcompress),
  [RARLAB addons](https://www.rarlab.com/rar_add.htm).
- Microsoft menyediakan Rust bindings untuk Windows; itu tidak otomatis mengganti
  System.Management dan semantik WMI/device ID. Probe API dan fixture diperlukan.
  [windows-rs](https://github.com/microsoft/windows-rs),
  [WMI](https://learn.microsoft.com/en-us/windows/win32/wmisdk/wmi-start-page).
- API AES .NET memiliki parameter cipher yang harus direkonsiliasi terhadap
  source/store existing; memilih algoritme bernama AES saja tidak membuktikan
  byte compatibility. [Aes API .NET 8](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.aes?view=net-8.0).
- Tauri membedakan remote API access dan pembatasan command; registered app
  commands tidak otomatis mendapat seluruh pembatasan hanya dengan konfigurasi
  plugin. D12 harus menguji scope dan validasi backend.
  [Capabilities Tauri](https://v2.tauri.app/security/capabilities/).
- Updater Tauri memakai URL/version/signature dan public key; manifest installer
  NexaPlay existing bukan drop-in untuk schema itu. Signature updater dan
  Authenticode tidak saling menggantikan. [Updater Tauri](https://v2.tauri.app/plugin/updater/).

## Keputusan terbuka dan owner

| ID | Keputusan / status | Pemilik sebelum implementasi |
| --- | --- | --- |
| DEC01 | Frontend final dan versi package/toolchain: belum dipilih; Svelte/TS/Vite usulan. | P01-01, lalu P01-02; catat keputusan dan lockfile. |
| DEC02 | Windows minimum, x64/x86/ARM64 yang benar-benar didukung, offline WebView2 dan bentuk installer. | P01-01/P01-07; runtime/packaging probe sebelum gate P01. Source C# multi-target bukan janji Rust mendukung semuanya. |
| DEC03 | Per-unit scope/end state dan jalur V1 atau V2–V5. | P02-06/P02-07 dan owner feature; first unit belum dipilih atau dibangun pada P00. Kandidat awal: leaf murni `SteamSharingCategories.IsSteamCategory`, setelah signature/corpus diverifikasi. |
| DEC04 | Engine arsip/password/multipart dan batas redistribusi tool native. | P01-09; acceptance corpus lengkap P10/P11. Unknown fit tetap tercatat sampai probe. |
| DEC05 | Kandidat IMAP/MIME/TLS, credential source dan routing native-vs-website. | P01-09/P07; fixture, tidak menyentuh mailbox/provider produksi. |
| DEC06 | Algoritme/source device identity dan format license compatibility. | P01-09/P06; preserve existing behavior, perubahan identitas/schema membutuhkan migrasi eksplisit. |
| DEC07 | Existing update adapter atau Tauri updater dengan endpoint/schema terpisah. | P01-01/P01-07; final signing/update/rollback P12. Manifest publik tidak diubah saat riset. |
| DEC08 | Model local/remote Sharing panel dan request interception yang dapat didukung Tauri. | P01-08; integrasi identitas/lifecycle/capability P07. |
| DEC09 | Tokenizer/ranking/fallback search dan index lifecycle. | P03 sebelum mengganti pencarian; konsistensi patch/override P04. |
| DEC10 | Migrasi profil/data final, source of truth, rollout/cutover dan rollback artifact. | Rencana P00-07, detail state P12, penerimaan/cutover P13. Dua writer aktif dan secret embed bukan opsi otomatis. |

P00 menutup **pemetaan** dan kepemilikan gap, bukan seluruh keputusan teknis atau
probe P01. Keputusan pengguna yang telah disetujui di atas tidak perlu diminta
ulang. Scope P00 saja tidak mengizinkan implementasi P01 atau cutover.

## Kriteria ledger selesai

P00-08 terpenuhi ketika 31 capability/30 interface dan 19 kelompok discovery
terpetakan, external/resource/entry-point/effect gaps disebut, end state dan cara
uji jelas, serta semua dependency/keputusan berisiko memiliki owner dan acceptance.
Ledger ini memenuhi batas tersebut. Validator HTML/kontrak dan matriks acceptance
P00-05 tetap melengkapi ledger; keduanya bukan pengganti bukti runtime/unit masa depan.
Tidak ada port, probe P01 atau compiler baru yang dikerjakan untuk menghasilkan
dokumen ini.
