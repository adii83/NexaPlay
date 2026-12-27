# Peta arsitektur NexaPlay — 5 Desember 2026

## Cakupan dan dasar bukti

Permintaan: mempelajari keseluruhan proyek, terutama backend, database, frontend,
dan hubungan antarkomponennya sebelum pekerjaan berikutnya.

Pemetaan dimulai dari AGENTS, indeks AI, handoff, onboarding, referensi fitur,
Graphify, lalu pemeriksaan source pada jalur yang ditemukan. Graph aplikasi saat
awal sesi memiliki 4.778 node dan 11.421 edge; graph Steam Sharing memiliki
1.476 node. Graph dipakai sebagai navigasi, bukan bukti bahwa setiap inferred
edge adalah pemanggilan runtime. Misalnya, path pendek melalui namespace/lisensi
tidak menggantikan pemeriksaan pemanggilan worker bypass di source.

Empat lokasi dipelajari sesuai perannya:

| Lokasi | Peran |
| --- | --- |
| `D:\My Project\NEXAPLAY\Apps\NexaPlay` | Client Windows, UI, service lokal, pengujian, launcher, rilis, dokumentasi. |
| `E:\MyProjectt\steam-sharing` | Backend Python, SQLite akun/akses/laporan, website, renderer desktop, integrasi provider dan operasional VPS. |
| `E:\Program NexaPlay\NexaPlay Catalog Builder` | Builder/publisher katalog, patch incremental, sinkronisasi metadata ke R2 dan tes admin. |
| `D:\My Project\NEXAPLAY\Data\__nexaplay-metadata` | Salinan lokal feed/override JSON yang dirujuk client. |

Ini merupakan pemahaman arsitektur dan jalur inti berbasis source serta baseline
tes lokal, bukan klaim telah memeriksa setiap baris, setiap metadata game, atau
seluruh perilaku produksi. File kredensial lokal, database akun, cookie, kunci
lisensi dan konfigurasi R2 privat tidak disalin ke laporan.

## Gambaran sistem

```mermaid
flowchart TD
    A[Metadata detail dan override] --> B[Catalog Builder Python]
    B --> C[Master SQLite admin]
    C --> D[Seed SQLite dalam installer]
    D --> E[SQLite runtime client]
    B --> F[R2 manifest dan patch katalog]
    F --> E
    A --> G[R2 Metadata per AppID]
    H[Feed JSON GitHub] --> I[Service metadata dan bypass]
    E --> I
    I --> J[UI WinUI 3 dan ViewModel]
    G --> J
    K[Supabase RPC lisensi] --> J
    L[Backend Python Steam Sharing] --> M[SQLite akses dan akun]
    L --> N[Provider akun dan kode]
    L --> O[Panel akun WebView2]
    O --> J
    J --> P[Service operasi lokal dan child Administrator]
    P --> Q[Steam dan folder game]
```

Panah menunjukkan dependensi/alur konseptual; akses teknis client pada umumnya
melalui interface service. Tidak ada satu database yang menguasai semua domain.
Katalog game, identitas akun sharing, lisensi dan state instalasi punya sumber
kebenaran yang berbeda.

## Client native dan batas layer

Client menggunakan C#/.NET 8, WinUI 3, CommunityToolkit.Mvvm dan DI Microsoft.
Target project `net8.0-windows10.0.19041.0`; konfigurasi project menyediakan
x86/x64/ARM64, sedangkan baseline sesi ini hanya Debug x64. WindowsAppSDK yang
tercantum adalah `1.6.241114003`. Client unpackaged, WindowsAppSDK self-contained,
dan Release tidak ditrim karena jalur serialisasi/runtime belum trim-safe.

| Area | Tanggung jawab dan titik masuk |
| --- | --- |
| `Core/` | Model, enum, aturan AppID/kategori/protection, manifest, hasil operasi dan helper domain. |
| `Contracts/` | Interface service dan navigasi yang dipakai Presentation. |
| `Infrastructure/Services/` | Katalog, metadata, download, lisensi, sharing, Add Game, Bypass, Online-Fix, plugin dan pembaruan aplikasi. |
| `Infrastructure/Platform/` | Steam, registry/proses Windows, filesystem, Defender, child elevated dan IPC. |
| `Infrastructure/Persistence/` | Lisensi lokal, quota laporan, state applied dan manifest terkelola. |
| `Presentation/` | ViewModel, XAML, code-behind, kontrol, converter, helper dan navigasi. |
| `App.xaml.cs:58` | Composition root; registrasi service dan lifetime ViewModel. |

Home/Games ViewModel dan service utama singleton; Library, Bypass, Settings serta
kedua detail ViewModel transient. `NavigationService` memakai Frame native dan
mengelola batas kunjungan Steam Sharing.

Startup normal: App membangun DI, membuka MainWindow, memeriksa lisensi, menuju
Home, menyiapkan katalog lokal, menunggu kartu awal, menyiapkan plugin, dan
menawarkan pembaruan aplikasi. Setelah overlay metadata ditutup, pemeriksaan
patch/feed dan katalog Online-Fix berjalan di background. Child maintenance
memakai executable yang sama dengan switch khusus dan keluar tanpa startup
window/lisensi kedua.

Sumber utama: `NexaPlay/App.xaml.cs`, `NexaPlay/MainWindow.xaml.cs:181`,
`NexaPlay/Presentation/Navigation/NavigationService.cs`, `NexaPlay/NexaPlay.csproj`.

## Database katalog dan pipeline admin

Seed: `NexaPlay/data/catalog/catalog_seed.sqlite`. Runtime:
`%LOCALAPPDATA%\NexaPlay\Data\catalog.sqlite`. Builder master:
`E:\Program NexaPlay\NexaPlay Catalog Builder\output\catalog.sqlite`.

Pemeriksaan read-only pada sesi ini mengonfirmasi:

- Seed dan master sama-sama catalog version **13**, berisi **163.267 game**.
- Seluruh baris `games` dan `catalog_meta` dibandingkan melalui hash serialisasi
  terurut dan identik; ini lebih luas daripada hanya mencocokkan jumlah baris.
- Kedua database mengembalikan `PRAGMA quick_check = ok`.
- Kolom `has_denuvo` positif pada 196 baris dan `requires_third_party` pada 1.932
  baris; angka ini adalah snapshot database dasar, bukan hasil overlay runtime.

`games` memiliki `appid` sebagai primary key, nama/normalized_name, capsule,
genre JSON, harga normalisasi/display, protection, tier, PC requirements JSON,
has_denuvo dan requires_third_party. `catalog_meta` menyimpan versi dan metadata
build. Index tersedia untuk normalized_name, harga, protection dan tier.

Runtime menambah `catalog_runtime_overrides`; query effective melakukan LEFT JOIN
dan COALESCE terhadap katalog dasar. Bootstrap memeriksa integritas, kolom, jumlah
game dan versi; runtime rusak dipertahankan dengan nama arsip, lalu seed disalin
melalui file bootstrap sebelum dipublikasikan. Kolom flag sharing juga dimigrasi
secara additive bila runtime lama belum memilikinya.

`SqliteCatalogRepository` menjalankan query parameterized, count, search, filter
dan pagination. Lookup banyak AppID dibagi chunk 800. Browse default memakai
floor Rp100.000 dan capsule tersedia, blok kandidat tiga halaman serta urutan
deterministik berdasarkan tanggal lokal. Tier premium memakai threshold
Rp135.000; tier, protection, Denuvo dan kebutuhan launcher adalah konsep berbeda.

Builder membaca metadata lokal dan override, menormalisasi baris, menyimpan state
incremental, membuat patch upsert/delete dan manifest. Publish R2 menaruh metadata
dan patch sebelum manifest, lalu menangani penghapusan metadata yang dilacak.
Database master/state admin tidak menjadi remote database yang diunduh client.

Client membaca manifest patch R2, memastikan chain versi lengkap, origin/path,
ukuran dan SHA-256, kemudian commit setiap patch dalam transaksi SQLite.
Manifest publish lokal saat diperiksa: schema 1, latest 13, minimum supported 2;
payload patch mendukung schema 1/2. Baseline di bawah minimum memerlukan rilis
client yang lebih baru.

Jangan tertukar dengan `__nexaplay-metadata/catalog_manifest.json`: file itu
berbentuk `schema/revision/files`, berbeda dari manifest patch R2 dengan
`schema_version/latest_version/minimum_supported_version/patches`.

Sumber: `CatalogBootstrapService.cs:98`, `SqliteCatalogRepository.cs:15`,
`CatalogUpdateService.cs`, serta Builder `src/catalog_core.py`,
`src/build_catalog.py`, `src/publish_catalog.py`, `src/sync_r2.py`.

## Metadata, feed dan cache

Listing umum memakai SQLite; detail kaya memakai R2 `Metadata/{appid}.json`
melalui `SteamStoreService`, dengan override katalog/detail sesuai fieldnya.
Home Recent merupakan pengecualian enrichment terbatas: maksimum 12 kandidat
dapat mengambil detail di background. Home Popular tetap mengikuti urutan feed,
kemudian batch lookup lokal. Library menggunakan membership Lua dan batch katalog.

`DynamicFeedRefreshService` kini memiliki **lima** feed: Popular, NewFix, FixGames,
SteamGames, SteamSharingWebsite. Catatan audit lama yang menyebut empat feed
mendahului integrasi feed website. Service ini memusatkan ETag, validasi JSON,
penulisan atomik dan pelestarian body terakhir yang valid. Respons 304 tanpa body
lokal diulang tanpa validator. Refresh yang tidak mengubah data tidak harus
menaikkan generation atau membangun ulang seluruh halaman.

`MetadataService.RefreshCatalogOverlaysAsync` menyatukan protection dari feed
Fix/NewFix dan override eksplisit, lalu mengganti overlay SQLite. Klasifikasi
sharing memakai flag Denuvo/third-party dan referensi kartu sesuai sumber;
jangan menyamakan nilai protection dasar dengan semua kategori final.

| Penyimpanan | Kebijakan |
| --- | --- |
| `runtime_catalog_sources` | Body feed, validator dan referensi kartu; dipisahkan dari cache detail/cover disposable. |
| `metadata_detail` | TTL 7 hari, cap 100 MiB, trim sekitar 90 MiB, deduplikasi per-AppID dan stale fallback ketika jaringan gagal sementara. |
| `cover_files` | Cap 250 MiB, trim sekitar 200 MiB; deduplikasi unduhan dan concurrency maksimal enam. |
| Derived UI cache | Dikaitkan dengan generation, page/kunjungan dan cancellation, bukan database sumber baru. |

Cache epoch mencegah pekerjaan lama menulis balik setelah Clear Cache. Clear Cache
mempertahankan katalog/feed sumber; Clear Data adalah reset yang berbeda. State
plugin berada di luar root Clear Data client.

Sumber: `MetadataService.cs:200`, `DynamicFeedRefreshService.cs:17`,
`SteamStoreService.cs:14`, `CoverImageCacheService.cs:15`,
`SettingsViewModel.cs:319` dan referensi `DATA_FLOW_AUDIT.md` bagian hasil aktual.

## Frontend dan alur halaman

| Halaman | Alur utama |
| --- | --- |
| Home | Recent, hero, Popular berurutan dari feed; kartu lokal tampil sebelum enrichment/cover selesai. |
| Games | Query SQLite, pencarian AppID/nama, filter genre/tier/protection, pagination dan prefetch halaman berikutnya. |
| Library | Lua menentukan membership; metadata batch melengkapi kartu, Steam menentukan path dan Online-Fix menentukan status applied. |
| Bypass Games | Index gabungan fix/sharing, pencarian/filter global, page terbatas dan hydration kartu yang terlihat. |
| Game Detail | Metadata dasar dahulu, fix/applied/install state, lalu detail kaya; Add/Remove, Online-Fix, cek bypass dan Restart Steam. |
| Bypass Detail | Pilihan entry/akun tetap melekat, metadata lazy, panduan/video, aksi bypass file atau panel sharing sesuai jenisnya. |
| Settings | Lisensi, versi/update, Load Games, cache/data, plugin, Steam dan pemeriksaan sistem. |

XAML memakai binding ke ObservableObject/partial ObservableProperty dan command.
GridView dipakai listing Home/Games/Bypass, ListView untuk Library; code-behind
mengatur layout, dialog, navigasi, WebView dan pembatalan sesuai siklus halaman.
Load version, token dan generation dipakai untuk menolak hasil/progres yang
sudah tidak sesuai halaman aktif.

Shell dan halaman utama native; WebView2 tetap ada untuk panel akun sharing,
panduan/video dan konten detail tertentu. Ini bukan kembalinya seluruh shell
GameHub lama. `SteamSharingWebPanel` memiliki watchdog, validasi origin/navigasi,
protocol message, penyesuaian tinggi/scroll dan disposal saat pindah halaman.

## Backend Steam Sharing, database dan renderer bersama

Backend adalah Python WSGI `SharingApp` pada `sharing_server.py`, bukan service
ASP.NET di solution client. Produksi memakai Waitress private listener di
loopback di belakang proxy HTTPS. `serve_vps.py` membungkusnya dengan `ProxyGate`,
dengan lifecycle session bot/pemulihan otomatis yang terpisah dari request UI.

Database default lokal proyek server: `.private/steam-sharing.sqlite3`.
Schema dipelajari dari source, tanpa membaca isi akun nyata:

- `games` dan `accounts`: proyeksi legacy game/akun.
- `accesses`: identitas sumber dan external key, order, code provider.
- `game_accesses`: hubungan banyak game/akses, termasuk akses default legacy.
- `access_accounts`: akun per akses, linked launcher, revision dan active flag.
- `manual_accesses`: record manual dengan kategori Denuvo/third-party/regular.
- `reports`: kendala, scope quota, status pengiriman dan referensi akun.
- `settings`: state/config terstruktur dan versi migrasi.

Foreign key diaktifkan pada koneksi; transaksi commit/rollback dikelola oleh
context manager. Identitas akun menggunakan referensi stabil. Revision berubah
ketika identitas login/routing berubah atau akun dihapus/ditambahkan lagi;
label tampilan dan perubahan capability OTP saja tidak mengubah revision.
AppID yang sama dapat mempunyai beberapa kartu akun/akses. Kartu tidak boleh
diam-diam diikat ulang ke akun lain hanya berdasarkan AppID.

Kontrak utama yang ditelusuri:

| Endpoint | Fungsi |
| --- | --- |
| `GET /healthz` | Kesehatan proses backend. |
| `GET /api/app/v1/steam-sharing` | Index kartu berupa AppID/access_id/account_id dan kategori opsional. |
| `GET /api/app/v1/steam-sharing/{appid}` | Game dan akses/akun untuk panel desktop. |
| `GET .../{appid}/instructions` dan `help` | Panduan dan artikel bantuan. |
| `POST .../{appid}/accesses/{access_id}/accounts/{account_id}/code` | Kode untuk identitas dan revision yang dipilih. |
| `POST .../{appid}/accesses/{access_id}/accounts/{account_id}/report` | Laporan akun dengan validasi identitas dan quota. |
| `/app/v1/steam-sharing/{appid}` | Dokumen desktop dengan pilihan akses/akun/panel. |

Jalur legacy `/steam-sharing/...` dan `/api/steam-sharing/...` juga masih ada.
Client sharing normal memakai halaman VPS v1; fixture/legacy memiliki pilihan
konfigurasi tersendiri. `SteamSharingWebsiteSource` mengelola index referensi dan
fallback cache, `BypassGamesDataService` menggabungkannya dengan feed JSON.

Renderer `sharing-site/desktop-v1` memiliki pasangan asset bundled di client
`Assets/Web/steam-sharing`. Akun dari JSON memakai origin lokal sintetis dan
request interception ke `NativeSharingPageService`: snapshot/kode/laporan lewat
service native. Kredensial JSON tidak dikirim ke VPS untuk mengambil kode.
Akun website tetap memakai backend/provider website; sumbernya tidak dicampur.

Laporan website disimpan/quota di server; akun JSON memakai quota native terpisah.
Aturan aktif: jeda lima menit, maksimal tiga per hari per akun, reset 00.00 WIB.
Persetujuan aturan sharing dan pengingat 48 jam dikelola service native.
Telegram laporan dan bot pengelolaan sesi adalah alur berbeda.

`playfast_client.py` mengurus provider/session, pemetaan order/linked account dan
kode; `automatic_session.py`, `session_control.py`, browser worker serta session
bot mengurus pemulihan sesi. Pemahaman ini dari source/tes, bukan bukti sesi
provider produksi sehat pada saat laporan dibuat.

## Operasi lokal, Steam, Online-Fix dan plugin

| Komponen | Perilaku utama |
| --- | --- |
| Add Game | Mencoba provider aktif berurutan dari api.json, menyiapkan payload bila diperlukan, memasang Lua ganda dan manifest; kegagalan sumber dapat fallback, kegagalan commit dibedakan. |
| Library/Remove | Membership Lua terkelola, termasuk lokasi suspended plugin; bukan seluruh game installed Steam secara otomatis. |
| Restart Steam | Aksi tersendiri setelah Add Game; pengontrol Steam dan clear download cache, sukses UI wajib `Berhasil Restart Steam.`. |
| Bypass file | Entry punya AppID tampilan dan EffectiveTargetAppId; path/launch configuration mengikuti target yang ditetapkan. Child Administrator dimulai sebelum download. |
| Online-Fix | Hanya mapping online_fix.json resmi, refresh tervalidasi sebelum apply; staging arsip, backup byte asli, durable journal dan pemulihan/remove. |
| NexaPlay Plugin | Paket komponen GitHub, verifikasi manifest/hash, grup steam_games/cloud_fix/shared, health check, preferences, backup dan rollback. |

`GameOperationLease` mengoordinasikan Add/Remove/Bypass lintas task/proses melalui
gate lokal dan file lock. `NativeOperationProcess`/`NativeOperationWorker`
memisahkan pekerjaan elevated dan parent UI; IPC membawa progres, cancellation,
hasil dan handshake startup Steam. Steam yang dibuka kembali oleh parent dapat
tetap memakai izin biasa. Pemeliharaan plugin mencoba izin biasa dahulu dan UAC
bersyarat; bypass file memiliki kebijakan Administrator di awal.

Pemasangan Add Game tidak otomatis menutup/restart Steam. Sebaliknya bypass file
menghentikan Steam sebelum ekstraksi dan membukanya kembali. Bypass mengekstrak
langsung ke folder game; hasil gagal/batal membawa flag `GameFilesMayHaveChanged`.
Jangan menyebutnya memiliki rollback penuh seperti Online-Fix.

Online-Fix memakai freshness gate bersama (sukses 10 menit, kegagalan biasa satu
menit, backoff rate-limit), cache valid dipertahankan tetapi tidak dianggap
validasi baru yang sukses. Remove mempertahankan file yang telah berubah agar
tidak menimpa modifikasi pengguna secara diam-diam.

Plugin menyimpan state di `%LOCALAPPDATA%\NexaPlayPlugin`, terpisah dari database
katalog dan reset data client. Steam Games/Cloud Fix bisa diaktifkan terpisah;
fitur yang dimatikan tidak dinyalakan kembali oleh pemeriksaan startup. Paket
plugin dan embedded UnRAR untuk bypass adalah kepemilikan komponen berbeda.

## Lisensi, pembaruan dan rilis

`LicenseService` memanggil Supabase/PostgREST RPC `activate_license` dengan key
dan device ID. Client memetakan status valid, banned, reset, not-found, mismatch,
offline dan network-error. `LicenseStore` memakai penyimpanan AES kompatibel
GameHub, dengan fallback migrasi legacy. Profil Standard Debug memakai store
terpisah dan tetap memvalidasi lisensi Standard asli; bukan pemberian entitlement
Standard tanpa server.

Definisi SQL/schema server lisensi dan implementasi RPC tidak ditemukan dalam
empat lokasi yang dipetakan. Pemeriksaan ini mengetahui kontrak client, bukan
keseluruhan backend Supabase/RLS/deployment-nya. Startup juga tidak boleh dianggap
otomatis melewati gate hanya karena ada file lisensi offline.

`AppConstants.AppVersion` dan manifest update lokal sama-sama **1.1.0** pada sesi
ini. Manifest aplikasi mempunyai version, installerUrl, installerSha256,
publishedAt, mandatory dan releaseNotes. Ini terpisah dari versi katalog 13 dan
versi komponen plugin. Cek update dibatasi enam jam kecuali dipaksa; installer
diunduh ke file sementara dan hash diverifikasi bila disediakan manifest.

`mandatory` saat ini tidak memaksa pemasangan: dialog masih mempunyai pilihan
menunda. Helper updater menunggu parent keluar lalu membuka installer biasa;
jangan mengklaim silent install/relaunch otomatis hanya berdasarkan tabel parity
lama. Rilis memakai publish self-contained, signing output, Inno Setup, signing
installer, upload asset dan manifest final yang sesuai hash installer.

Tiga implementasi kredensial lokal sekarang di-ignore dan mempunyai template
`.cs.example`: pengaturan website, Steam Guard dan laporan Telegram. Clone baru
perlu menyiapkan file lokal sesuai panduan repository sebelum build. Nilai privat
tidak diperlukan untuk memahami arsitektur dan tidak dimasukkan ke catatan ini.

## Catatan kondisi source dan batas pemahaman

1. Handoff/reference terbaru mengoreksi sejumlah status tabel parity lama. Data
   flow audit juga memuat baseline lama dan bagian hasil implementasi; baca tanggal
   dan bagian aktual sebelum memakai rekomendasi historis sebagai kondisi sekarang.
2. Arsitektur mewajibkan ViewModel tanpa IO langsung, tetapi Settings saat ini
   masih membuat skrip reset, menulis file dan menjalankan proses pada Clear Data.
   Ini pengecualian yang ditemukan, bukan bukti seluruh boundary sudah dipatuhi.
3. Banyak state UI/dialog terpusat pada detail ViewModel dan code-behind yang
   besar. Perubahan berikutnya perlu menelusuri cancellation, load version dan
   parameter entry/akun, bukan hanya mengganti binding tampilan.
4. Hasil tes fixture tidak membuktikan akun/OTP/provider, API publik, Cloud Save,
   instalasi game nyata atau installer produksi bekerja pada saat ini.
5. Source dan database dibaca; implementasi aplikasi, dataset akun, runtime katalog
   pengguna, konfigurasi VPS dan rilis publik tidak diubah pada sesi pembelajaran.

## Verifikasi sesi ini dan navigasi lanjutan

Hasil lengkap perintah dan batas pengujian ada pada
[checkpoint pembelajaran](../checkpoints/2026-12-05-pembelajaran-arsitektur-verifikasi.md).
Build Debug x64, full SelfCheck, SelfCheck Steam Sharing tambahan, 55 tes Builder,
273 tes backend (272 lulus, satu dilewati), XML XAML dan pemeriksaan kedua SQLite
lulus. GUI desktop/produksi tidak dijalankan dalam sesi ini.

Untuk pekerjaan berikutnya, mulai dari komponen pada tabel di atas, query graph
sesuai pertanyaan spesifik, lalu baca service/interface/ViewModel yang ditemukan.
Pertahankan identitas sumber data, target AppID dan referensi akun sepanjang
perubahan. Catatan ini melengkapi handoff, bukan mengganti aturan AGENTS atau
referensi fitur yang lebih rinci.
