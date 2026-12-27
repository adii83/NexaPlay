# P00 — Matriks penerimaan fitur NexaPlay

Bekuan kontrak: **9 Desember 2026**, P00-05. Scope adalah perilaku client C#
existing yang akan dipertahankan saat port Rust/Tauri. ID F01–F31 mengikuti
[roadmap resmi](rust-migration-roadmap.html), bukan nomor urutan port.
Dokumen ini membekukan input, hasil dan efek yang dinilai; dokumen ini bukan
klaim bahwa semua skenario sudah dijalankan atau seluruh fitur Rust sudah selesai.

## Aturan pembandingan

- Perilaku dinilai terhadap source dan fixture baseline yang hash/versinya dicatat
  pada checkpoint P00. Daftar field/method interface berada di JSON roadmap.
- Hasil terstruktur, urutan yang bermakna, AppID/referensi akun, byte file yang
  dipertahankan, outcome gagal/batal dan recovery harus setara. Jangan mengganti
  expected output, menghapus kasus atau menambah normalisasi untuk meluluskan port.
- Normalisasi clock/path sementara, toleransi numerik dan perbedaan yang disengaja
  memerlukan alasan serta keputusan tercatat. Perubahan perilaku diperiksa sebagai
  perubahan tersendiri setelah parity, bukan tersembunyi di dalam rewrite.
- **Target awal yang disetujui pengguna:** Release pada komputer acuan dengan
  data uji terpisah; median startup dan p95 pencarian maksimal +10% dari baseline;
  RAM seluruh process tree maksimal +15%; hasil fungsi setara. Pengujian perangkat
  spek rendah tersendiri tetap diperlukan sebelum cutover. Angka ini tidak
  mengizinkan perubahan urutan, error atau data untuk mengejar performa.
- Standard/Premium adalah entitlement, bukan filter tier atau badge game.
  Matriks tidak menambah gate baru yang tidak ada di source. Gate yang ada wajib
  diuji sebelum efek yang diblokir dapat dimulai.
- Semua operasi file/Steam/Defender/akun/provider memakai fixture atau adapter
  simulasi. Pengujian nyata hanya ketika diminta dalam lingkup eksplisit.

## Kelas skenario dan ID stabil

Setiap baris memiliki ID `AC-Fxx-H`, `-EMPTY`, `-ERR`, `-OFF`, `-CAN`, `-PLAN`,
`-NAV`, `-EFFECT`. Catat hasil per ID pada bukti uji. `N/A` di bawah berarti
fitur murni tanpa efek langsung itu; jalur caller tetap diuji. Kelas bukan
perintah untuk mengambil screenshot setiap kombinasi: data/outcome diuji dalam
fixture, sedangkan tampilan ditangkap lewat matriks visual di bagian tersendiri.

| Kelas | Kriteria lintas fitur |
| --- | --- |
| H | Input valid menghasilkan DTO/urutan/state yang diharapkan; hanya outcome final mengizinkan sukses. |
| EMPTY | Daftar kosong, entri tidak ditemukan dan state belum disiapkan menghasilkan empty/unavailable yang tepat, tanpa entri atau entitlement palsu. |
| ERR | Data korup, input salah, izin kurang, file terkunci dan kegagalan layanan dibedakan sesuai kontrak; jangan mengubah error menjadi unavailable atau sukses. |
| OFF | Tanpa jaringan memakai sumber lokal/stale yang memang diizinkan; aksi yang memerlukan validasi baru tetap gagal. |
| CAN | Cancellation tidak melanjutkan sumber/penulisan; busy bertahan sampai pekerjaan selesai dibatalkan; state parsial/recovery tetap benar. |
| PLAN | Uji fixture invalid license, Standard, Premium, serta game/entry Standard/Premium. Filter tampilan tidak memberikan akses. |
| NAV | Back, reopen, pergantian query/entry/tab dan close menolak hasil lama, menjaga pilihan yang perlu, serta menutup media/visit sesuai lifecycle. |
| EFFECT | Bandingkan file/registry/proses/network yang ditulis/dipanggil, urutannya, lock, identitas pemilik dan scope pemulihan. |

## Matriks 31 capability

### Data, shell dan halaman

| ID / capability | H / EMPTY | ERR / OFF / CAN | PLAN / NAV | EFFECT yang dibekukan |
| --- | --- | --- | --- | --- |
| F01 Startup & shell | DI membentuk window; gate lisensi diikuti Home dan konten awal. Profil cold/warm dibedakan. | Gagal init/validasi/warmup tidak menyatakan siap palsu. Startup lokal tidak menunggu detail seluruh katalog. Tutup saat memuat tidak memperbarui window mati. | Invalid/Standard/Premium memakai jalur lisensi masing-masing. Reopen menjalankan startup baru; tidak memunculkan window/lisensi kedua pada child. | Direktori profil, log dan pekerjaan background dicatat. Startup produksi dapat memeriksa plugin dan memulihkan manifest; baseline fixture harus mengganti efek ini secara eksplisit. |
| F02 Navigasi & state halaman | Sidebar dan route internal memakai frame yang sama; parameter detail membawa AppID atau selectedEntry utuh. Empty selection aman. | Route invalid/null frame tidak crash; hasil load sebelumnya tidak mengganti halaman aktif. Offline tidak mengganti identitas navigasi. | Back/reopen mempertahankan parameter kartu/akun. Tab/submenu Sharing dan Back detail merupakan satu visit; keluar ke menu lain mengakhiri visit. | Hanya state navigasi dan visit; tidak memulai ulang operasi game karena navigasi ganda. |
| F03 Games & query katalog | AppID/nama/normalized_name, genre/tier/protection, count/page, batch order dan browse harian menghasilkan hasil expected. Query kosong dan nol hasil ditetapkan. | SQLite/schema salah berbeda dari nol hasil. Offline tetap query lokal. Query baru/cancel menolak page/prefetch lama. | Daftar/filter tidak memberi entitlement. Back/reopen menguji query, filter, halaman dan scroll yang dipertahankan source. | Query berparameter, satu halaman/batch yang dibutuhkan, effective overlay, floor/band harga serta tanggal lokal deterministik; bukan full-catalog transfer ke frontend. |
| F04 Bootstrap seed | Seed tervalidasi menjadi runtime copy dengan schema/flag/override yang diperlukan. Tidak ada runtime berarti bootstrap. | Corrupt/count/schema/version salah memicu arsip/recovery yang sesuai. Offline boleh bootstrap dari seed. Cancel sebelum publish tidak menerbitkan database parsial. | N/A untuk plan; caller startup/reset tetap diuji. Reopen setelah interupsi membaca runtime valid atau memulihkan lagi. | Seed sumber tetap; arsip runtime rusak, copy sementara dan rename/publish hanya di profil uji. |
| F05 Patch katalog | Chain manifest berurutan, upsert/delete dan versi akhir sama; no-update tidak menulis ulang data tanpa alasan. | Origin/path/size/SHA/schema/chain salah ditolak. Offline tidak mengaku sudah update. Cancel/interupsi menjaga transaksi per patch dan versi yang benar-benar committed. | N/A untuk plan; ulang refresh/reopen tidak mengaplikasikan patch dua kali. | SQLite transaction, catalog_meta dan invalidasi setelah perubahan. Manifest patch R2 tidak ditukar dengan manifest files/revision feed metadata. |
| F06 Lima feed & invalidasi | Popular/NewFix/FixGames/SteamGames/website index berbagi downloader; 200/304 dan perubahan generation sesuai body valid. Empty valid dibedakan dari corrupt. | Invalid JSON/network mempertahankan body terakhir valid; 304 tanpa body diulang tanpa validator. Cancel tidak publish body/ETag tidak sepasang. | N/A untuk plan. Refresh/reopen/page lama tidak memicu invalidasi semua halaman ketika tidak berubah. | Body+validator atomik, single ownership, targeted invalidation; hanya feed yang relevan memengaruhi cache derived. |
| F07 Override katalog & detail | Sparse field menimpa field yang dipunyai; field lain tetap. Protection final memasukkan sumber yang sesuai; empty override memulihkan hasil efektif. | Override korup tidak merusak snapshot valid. Offline memakai cache yang sah. Cancel/generation lama tidak menimpa override baru. | Tier, Denuvo, third-party dan protection dasar tetap berbeda; gate caller memakai hasil akhir. Reopen detail tidak menerapkan override dua kali. | Overlay SQLite/nama effective dan index search mengikuti perubahan; sumber seed/master tidak ditulis ulang. |
| F08 Cache gambar & detail | Cover lokal dan detail lazy dipakai; expiry, cap/trim dan dedup menghasilkan nilai sama. Missing/empty poster memakai fallback yang ditetapkan. | Body rusak diperbaiki; stale fallback hanya pada kondisi jaringan yang diizinkan. Cancel/clear epoch menolak write-back lama. | N/A untuk plan cache; caller detail tetap memakai gate. Back/dispose membatalkan media/hydration tak relevan. | Detail TTL 7 hari, cap 100 MiB/trim sekitar 90; cover cap 250 MiB/trim sekitar 200, concurrency dibatasi; cache tidak menjadi sumber entitlement. |
| F09 Home | Hero, Popular mengikuti ordered-distinct feed + batch lokal; Recent maksimal 12, local-first lalu enrichment terbatas. Empty feed menghasilkan section kosong/fallback aman. | Detail/cover gagal tidak menghilangkan baris lokal. Offline memakai katalog/body sah. Cancel/generation baru menolak enrichment lama. | Plan memengaruhi akses aksi, bukan urutan data secara tidak terdokumentasi. Kembali Home tidak melipatgandakan refresh atau mereset state di luar source. | Tidak ada N+1 detail untuk Popular; render baris lokal mendahului unduhan gambar/detail. |
| F10 Library | Lua terkelola menentukan membership; dua folder Lua dan lokasi suspended didedup; batch katalog melengkapi kartu. Library kosong tetap stabil. | Steam/path/metadata tidak tersedia bukan alasan menambahkan seluruh installed game. Offline daftar lokal tetap dibaca. Cancel scan menolak hasil kunjungan lama. | Remove/restart/action memakai gate caller existing. Back/reopen menyegarkan state yang berubah setelah operasi. | Membership bukan seluruh installed Steam. Managed manifest dan plugin suspended berbeda state; operasi mutasi tercakup F23/F24. |
| F11 Detail & availability | Metadata dasar lalu detail kaya; installed/applied/availability benar. Prioritas route Bypass sebelum Sharing, termasuk target AppID dan duplicate entry. | Not-found, unavailable dan fetch error berbeda. Offline detail stale sesuai F08. Cancel/back/query baru menolak callback lama. | Add Game memeriksa `Game.IsPremium`; detail Sharing selalu Premium. Online-Fix tidak ditambah gate Premium generik yang tidak ada pada source. Dialog/Back menjaga exact entry. | Aksi belum disetujui tidak menulis apa pun. Gate Denuvo memakai proteksi final; konfirmasi Add/Remove dan restart mempunyai state terpisah. |
| F12 Bypass listing & kategori | Fix/new/steam/website index, filter/paging/hydration visible dan kategori all/vendor/Denuvo/Sharing sesuai. Duplicate AppID boleh beberapa kartu. | Feed invalid/unknown flags mengikuti fallback, bukan membuang identitas akun. Offline cache valid; cancel filter tidak menampilkan halaman lama. | Standard boleh listing Sharing; membuka detail mengikuti F11/F15/F16. Filter Premium/Standard bukan gate akses. Back mempertahankan kategori dan selected entry. | Preview Denuvo hanya build opt-in; tidak menulis ulang feed publik. Artwork boleh disalin tanpa menyalin akun/entitlement/routing. |

### Lisensi, Sharing dan integrasi lokal

| ID / capability | H / EMPTY | ERR / OFF / CAN | PLAN / NAV | EFFECT yang dibekukan |
| --- | --- | --- | --- | --- |
| F13 Lisensi & device identity | Load/activate/validate/save/deactivate memetakan plan/status; format store dan device ID sesuai acuan. Store kosong memulai gate. | Banned/reset/not-found/mismatch/offline/network-error berbeda. File lokal saja tidak memberi entitlement. Cancel/timeout tidak menyimpan hasil valid palsu. | Uji invalid/Standard/Premium dan perubahan plan. Reopen mengikuti store + validasi existing, bukan fake entitlement. | Device normalization/hash/cache/fallback dipertahankan. Banned/reset/not-found membersihkan store sebagaimana source. Tidak memakai key/hardware akun asli pada fixture. |
| F14 Profil Standard development | Launcher Debug memakai key/store profil terpisah dan hasil validasi Standard asli. Disabled profile mengikuti startup biasa. | Missing key/invalid/wrong plan/network/cancel berhenti dengan hasil yang sesuai; tidak memberi Standard otomatis. | Release mengabaikan pilihan profil development. Reopen tidak memakai file lisensi profil biasa/legacy secara silang. | Key privat hanya lokal; profile store/cleanup terpisah. Baseline mock license diberi label fixture dan tidak diklaim aktivasi nyata. |
| F15 Sharing website | Website index membawa app/access/account/category yang tepat; duplicate AppID dan linked launcher dipertahankan. Empty index sah tidak memakai entri yang ditarik tanpa aturan. | Stale identity/revision/route ditolak; revoked/unavailable/provider/network berbeda. Offline hanya fallback yang memang sah; cancel menolak halaman akun lama. | Listing Standard boleh, detail Premium. Tab/Back/reopen mempertahankan kartu tepat; perubahan capability OTP bukan perubahan identitas login. | Snapshot/provider/OTP/report tetap domain website. Tidak auto-rebind hanya berdasarkan AppID; artwork inheritance tidak mengganti account refs. |
| F16 Sharing native & renderer | Akun JSON membaca snapshot/asset melalui adapter lokal; GET/HEAD, guide/help, code/report membawa exact reference. Empty asset/rute menghasilkan 404 yang sesuai. | Origin/route/body/revision invalid ditolak dengan status terpisah (403/400/409/413). Cancel/dispose browser menolak callback lama. Guide offline bukan perpindahan kode ke provider lain. | Gate Premium pada detail tetap; visit mengikuti F19. Back/reopen membersihkan lifecycle/media dan menjaga selected entry. | Kredensial JSON tidak dikirim ke VPS untuk kode/laporan; hanya guide yang memakai jalur panduan. Remote content tidak memperoleh command filesystem/Steam pada target Tauri. |
| F17 Steam Guard | JSON memakai IMAP native; website memakai provider website. Kode valid, pending/no-email dan not_required berbeda. | Provider unavailable, expired identity, timeout/network/error bukan kode palsu. Cancel menghentikan request/poll yang tidak relevan. | Detail gate berlaku sebelum request; Standard denial memanggil nol provider. Back/reopen tidak mengirim request kode akun sebelumnya. | `dapatkan_kode=false` mengembalikan not_required tanpa IMAP/VPS/countdown/polling atau tombol salin kode palsu. Nilai OTP nyata tidak direkam ke fixture/log. |
| F18 Laporan & quota | Valid reason/note, satu pengiriman dan delivered/failed benar. Note kosong boleh bila kontrak menerimanya; reason invalid ditolak. | Limit, stale ref, send error dan offline tidak berubah menjadi delivered. Cancel/close/retry tidak mengirim dua kali. | Gate detail tetap; operasi terikat akun/access/revision. Reopen dialog sesudah sukses tidak auto-submit ulang. | Native dan server punya quota terpisah: jeda 5 menit, maksimal 3/hari per akun, reset 00.00 WIB. Kuota dan hasil disimpan pada scope sumber yang benar. |
| F19 Aturan kunjungan Sharing | Read acknowledgement diperlukan; pilihan suppress 48 jam dihormati. Belum pernah, versi berubah dan clock rollback menampilkan lagi. | File rusak/read fail tidak diam-diam menganggap diterima. Cancel/salah visit tidak menerima persetujuan lama. Offline N/A untuk aturan lokal. | Berlaku lintas plan pada entry yang diizinkan; tab/submenu/Back detail satu visit, keluar menu lain mengakhiri visit. | Write atomik notice lokal, version/time UTC untuk interval; reset quota WIB F18 tidak disamakan dengan reminder ini. |
| F20 Steam & filesystem Windows | Path/registry/library VDF/install scan/launch options, stop/start/restart dan restore state sesuai fixture. Tidak installed tidak sama dengan Lua membership. | Missing steam.exe, bad VDF/path, process hang, denied/locked dan timeout berbeda. Offline N/A untuk operasi lokal; cancel menghentikan urutan lanjutan. | Caller menentukan akses; Back tidak memulai ulang proses. Reopen merekonsiliasi state actual/managed. | Parent membuka Steam dengan izin biasa, stop bounded; launch options/shortcut memakai target AppID sesuai operasi. File/game/registry nyata tidak disentuh oleh baseline fixture. |
| F21 Helper & lease operasi | Child typed request, IPC handshake/progres/cancel/result; lock membuat mutasi lintas operasi/proses eksklusif. Empty/unknown operation ditolak. | Parent death, crash/UAC decline/timeout/input path salah diuji; denied bukan sharing violation. Offline N/A kecuali pekerjaan child yang memang network. | Parent UI tetap izin biasa; gate caller mendahului helper. Navigasi tidak melepas busy/lease sebelum owner selesai. | App switch `--operation-worker` dan `--plugin-maintenance` menerima argumen tepat; child tidak membuka UI/lisensi. Worker hanya kind bypass/restart/files/plugin yang dikenal. |
| F22 Antivirus & Defender | Deteksi/daftar exclusion dan hasil typed benar; tidak ada antivirus tetap hasil kosong yang sah. | Unsupported vendor, UAC decline, denied/locked/fail dibedakan; cancel tidak melanjutkan perubahan. Offline N/A. | Akses operasi di caller; reopen membaca status, tidak mengklaim perubahan hanya dari tombol. | Exclusion scoped sesuai kebutuhan sebelum menulis komponen. Semua uji otomatis memakai adapter; tidak mengubah Defender asli untuk baseline. |
| F23 NexaPlay Plugin | Paket resmi/manifest/hash/file groups, health dan toggle master/Steam Games/Cloud Fix sesuai. Sehat no-op, fitur off tetap off. | Paket/cache/deployer rusak ditolak; gagal update menjaga valid cache/backup. Cancel/UAC decline tidak diulang otomatis startup. Offline hanya kandidat tervalidasi yang diizinkan. | Settings/startup memakai orkestrasi yang sama; pending restart bertahan reopen dan kontrol busy terkunci. | State plugin di root terpisah dari Clear Data. Suspended Lua diperhitungkan. Stop/restart hanya saat perlu; UnRAR bypass bukan milik plugin. |
| F24 Add/Remove & Restart | Provider aktif berurutan, status angka/2xx, payload/Lua ganda/manifest, Remove dan restart manual menghasilkan outcome benar. Empty/missing Lua memicu source fallback. | Source gagal dapat fallback; commit gagal bukan provider gagal. Cancel berhenti. Uninstall-needed, locked/denied/disk/network dibedakan. | Add Premium game memerlukan Premium; Standard game mengikuti source. Busy/dialog/Back dan refreshed Library diuji; restart punya job sendiri. | Byte Lua final, BOM/newline dan manifest terjaga. Add tidak menutup/restart Steam. Restart sukses persis **`Berhasil Restart Steam.`**, kegagalan restart tidak mengubah sukses Add. |
| F25 Online-Fix catalog | Satu mapping authority; nonempty files = available, files=[]/[] = unavailable. Startup/detail/action berbagi gate. | Invalid whole snapshot ditolak; cooldown/backoff/ETag/304 benar. Gagal refresh mempertahankan body tetapi tidak membolehkan apply stale atau menyebut unavailable. Cancel tidak publish snapshot parsial. | Tidak menciptakan gate Premium baru; caller UI existing berlaku. Reopen proses melakukan revalidation pertama. | Tidak HEAD semua paket/kartu atau memilih sumber alternatif. Semua package dalam mapping adalah input wajib, bukan daftar fallback. |
| F26 Online-Fix apply/remove | Download mapped inputs, stage, backup bytes, flush journal, atomic replace dan Applied final; Remove memulihkan original dan menghapus file baru yang dimiliki. | Salah password/CRC/path/size, login/quota/truncated, not-installed, locks dan recovery rusak berbeda. Cancel/crash commit memulihkan atau menyisakan journal retry, tidak sukses palsu. | Tidak menambah blanket Premium check pada handler existing. Konfirmasi/Back/cancel menolak stale UI dan tetap busy sampai selesai. | File pengguna yang berubah tidak ditimpa Remove. Explicit password salah tidak fallback ke default. Semantik journal menentukan applied state, bukan bool saja. Lease dan stop/restore Steam dipakai. |
| F27 Bypass file | Display AppID dan EffectiveTargetAppId, folder/active account, multipart, launch config dan finalize sesuai selected entry. | UAC/folder cancel berhenti sebelum download; extractor/partial file/process error melaporkan outcome tepat. Offline download gagal jelas. | Entry/game Premium mengikuti gate source; UAC di awal. Back/cancel tidak menerima progres load/entry lama atau menjalankan ulang job. | Steam berhenti sebelum direct extraction; **GameFilesMayHaveChanged** tetap benar saat gagal/batal sesudah mutasi. Tidak menjanjikan journal/rollback penuh seperti F26. |
| F28 Tutorial, video & feedback | Tutorial sesuai AppID/kategori, thumbnail click-to-play, dialog dan feedback singkat; missing video aman. | Gagal media/network memberi fallback tanpa memblokir aksi lain. Cancel/back dispose media; tidak autoplay request baru saat reopen. | Gate detail berlaku; viewer tidak memberi hak operasi. Fokus/scroll/resize dipertahankan pada UI target. | Pesan proses/sukses melalui konstanta bersama; teknis tetap log. Pemilihan feedback berdasarkan error fase tidak mengubah outcome service. |
| F29 Settings, cache & reset | Load Games menggabungkan feed/patch + invalidasi terarah; Clear Cache berbeda dari Clear Data; status lisensi/plugin/update konsisten. | Partial feed/patch fail dilaporkan terpisah; offline bukan success penuh. Busy berakhir di finally; cancel/lifecycle mengikuti kontrak aksi masing-masing. | Tidak mengubah entitlement melalui Settings. Back/reopen membaca status/pending terbaru dan tidak mengulang reset. | Clear Cache mempertahankan katalog/feed sumber; Clear Data menghapus root client + relaunch, bukan root plugin. Skrip reset existing dan IO di ViewModel dicatat sebagai baseline/debt, bukan langsung dibawa ke frontend Rust. |
| F30 Log & diagnostics | Log/progres/crash mempertahankan event/order dan informasi tindakan yang relevan. Log kosong sah. | Log path/read/write gagal tidak menghasilkan sukses operasi palsu. Tidak ada jaringan langsung; cancel/timeout dapat dicatat tanpa hasil kerja lama mengubah UI. | N/A untuk plan. Reopen crash/log memberi data sesi yang benar tanpa menampilkan data akun pada halaman. | Rahasia/license key/password/email token/cookie/OTP tidak ditambahkan ke fixture, screenshot publik atau log baru. Migrasi log dibaca dengan redaksi dan epoch/session yang sesuai. |
| F31 Update aplikasi & rilis | Manifest version/URL/SHA/publishedAt/mandatory/releaseNotes, cooldown/force check, temp download dan handoff installer sesuai. No-update berbeda dari fetch fail. | Invalid manifest/hash, interrupted/empty download dan missing installer gagal jelas. Offline/cancel tidak meluncurkan installer. | Status tersedia lintas plan. Dismiss/reopen popup sesuai lifecycle; mandatory existing tidak menghapus pilihan menunda. | Updater membuat helper PowerShell, menunggu parent keluar dan membuka installer biasa; bukan silent install/relaunch otomatis. Schema/signature plugin Tauri tidak drop-in. Signing/installer/hash artifact final diuji terpisah P12. |

## Ledger bukti source dan fixture per capability

`S` berarti source/reference dibaca untuk membekukan kontrak; `T-existing` berarti
suite/fixture ada, bukan baru dijalankan oleh penyusun matriks ini. Laporan uji
ulang P00 milik sesi parent harus menyebut perintah/hasil aktual dan hash input.
Bukti tes 5 Desember tetap [historis](../checkpoints/2026-12-05-pembelajaran-arsitektur-verifikasi.md).

| Capability | Source kontrak (S) | Suite / fixture existing dan batas |
| --- | --- | --- |
| F01 Startup & shell | [App.xaml.cs](../../../NexaPlay/App.xaml.cs), [MainWindow.xaml.cs](../../../NexaPlay/MainWindow.xaml.cs) | T-existing / rencana: Build shell, cold/warm, offline, gagal startup. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F02 Navigasi & state halaman | [NavigationService.cs](../../../NexaPlay/Presentation/Navigation/NavigationService.cs) | T-existing / rencana: Back/reopen, cancel load, tab/submenu sharing. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F03 Games & query katalog | [SqliteCatalogRepository.cs](../../../NexaPlay/Infrastructure/Services/SqliteCatalogRepository.cs), [GamesViewModel.cs](../../../NexaPlay/Presentation/ViewModels/GamesViewModel.cs) | T-existing / rencana: SelfCheck: SQLite/search/filter/batch/daily browse. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F04 Bootstrap seed | [CatalogBootstrapService.cs](../../../NexaPlay/Infrastructure/Services/CatalogBootstrapService.cs) | T-existing / rencana: SelfCheck: seed/meta/count/quick_check/recovery. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F05 Patch katalog | [CatalogUpdateService.cs](../../../NexaPlay/Infrastructure/Services/CatalogUpdateService.cs) | T-existing / rencana: SelfCheck: chain/size/SHA/upsert/delete/rollback. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F06 Lima feed & invalidasi | [DynamicFeedRefreshService.cs](../../../NexaPlay/Infrastructure/Services/DynamicFeedRefreshService.cs), [CatalogRefreshState.cs](../../../NexaPlay/Infrastructure/Services/CatalogRefreshState.cs) | T-existing / rencana: SelfCheck: ETag/304/atomic writes/invalidation. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F07 Override katalog & detail | [NexaPlayOverrideService.cs](../../../NexaPlay/Infrastructure/Services/NexaPlayOverrideService.cs), [CatalogProtectionResolver.cs](../../../NexaPlay/Core/Helpers/CatalogProtectionResolver.cs) | T-existing / rencana: SelfCheck: sparse field, protection, generation. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F08 Cache gambar & detail | [CoverImageCacheService.cs](../../../NexaPlay/Infrastructure/Services/CoverImageCacheService.cs), [SteamStoreService.cs](../../../NexaPlay/Infrastructure/Services/SteamStoreService.cs) | T-existing / rencana: SelfCheck: detail/cover cache, clear epoch. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F09 Home | [HomeViewModel.cs](../../../NexaPlay/Presentation/ViewModels/HomeViewModel.cs) | T-existing / rencana: SelfCheck: home ordering, hydration; visual acceptance. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F10 Library | [LibraryViewModel.cs](../../../NexaPlay/Presentation/ViewModels/LibraryViewModel.cs), [ManagedManifestStore.cs](../../../NexaPlay/Infrastructure/Persistence/ManagedManifestStore.cs) | T-existing / rencana: AddGameChecks, AddGameSafetyChecks, PluginChecks. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F11 Detail & availability | [GameDetailViewModel.cs](../../../NexaPlay/Presentation/ViewModels/GameDetailViewModel.cs), [GameAvailabilityRules.cs](../../../NexaPlay/Core/Helpers/GameAvailabilityRules.cs) | T-existing / rencana: GameAvailabilityChecks, GameOperationFeedbackChecks. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F12 Bypass listing & kategori | [BypassGamesDataService.cs](../../../NexaPlay/Infrastructure/Services/BypassGamesDataService.cs), [BypassGamesViewModel.cs](../../../NexaPlay/Presentation/ViewModels/BypassGamesViewModel.cs) | T-existing / rencana: BypassDenuvoTabChecks, SteamSharingProtectionChecks. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F13 Lisensi & device identity | [LicenseService.cs](../../../NexaPlay/Infrastructure/Services/LicenseService.cs), [LicenseStore.cs](../../../NexaPlay/Infrastructure/Persistence/LicenseStore.cs), [DeviceIdHelper.cs](../../../NexaPlay/Infrastructure/Platform/DeviceIdHelper.cs) | T-existing / rencana: License fixture + StandardLicenseLauncherChecks. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F14 Profil Standard development | [StandardLicenseLauncher.cs](../../../NexaPlay/Infrastructure/Services/StandardLicenseLauncher.cs), [DevelopmentLicenseProfile.cs](../../../NexaPlay/Infrastructure/Services/DevelopmentLicenseProfile.cs) | T-existing / rencana: StandardLicenseLauncherChecks. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F15 Sharing website | [SteamSharingWebsiteSource.cs](../../../NexaPlay/Infrastructure/Services/SteamSharingWebsiteSource.cs), [SteamSharingAppAccess.cs](../../../NexaPlay/Core/Models/SteamSharingAppAccess.cs) | T-existing / rencana: SharedAccountPageChecks, backend Python suite. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F16 Sharing native & renderer | [NativeSharingPageService.cs](../../../NexaPlay/Infrastructure/Services/NativeSharingPageService.cs), [SteamSharingWebPanel.xaml.cs](../../../NexaPlay/Presentation/Views/Controls/SteamSharingWebPanel.xaml.cs), [steam-sharing](../../../NexaPlay/Assets/Web/steam-sharing) | T-existing / rencana: SharedAccountPageChecks, SteamSharingEmbedChecks.mjs. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F17 Steam Guard | [SteamGuardService.cs.example](../../../NexaPlay/Infrastructure/Services/SteamGuardService.cs.example) | T-existing / rencana: SteamGuardCodeChecks, backend identity/revision tests. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F18 Laporan & quota | [TelegramAccountReportService.cs.example](../../../NexaPlay/Infrastructure/Services/TelegramAccountReportService.cs.example), [AccountReportLimitStore.cs](../../../NexaPlay/Infrastructure/Persistence/AccountReportLimitStore.cs) | T-existing / rencana: AccountReportLimitChecks, backend reports. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F19 Aturan kunjungan Sharing | [SteamSharingNoticeService.cs](../../../NexaPlay/Infrastructure/Services/SteamSharingNoticeService.cs), [SteamSharingNoticeRules.cs](../../../NexaPlay/Core/Helpers/SteamSharingNoticeRules.cs) | T-existing / rencana: SteamSharingNoticeChecks. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F20 Steam & filesystem Windows | [SteamPlatformService.cs](../../../NexaPlay/Infrastructure/Platform/SteamPlatformService.cs), [SteamRestartCoordinator.cs](../../../NexaPlay/Infrastructure/Platform/SteamRestartCoordinator.cs), [SteamLaunchConfiguration.cs](../../../NexaPlay/Infrastructure/Platform/SteamLaunchConfiguration.cs) | T-existing / rencana: NativeOperationChecks, BypassTargetAppIdChecks. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F21 Helper & lease operasi | [NativeOperationProcess.cs](../../../NexaPlay/Infrastructure/Platform/NativeOperationProcess.cs), [NativeOperationWorker.cs](../../../NexaPlay/Infrastructure/Platform/NativeOperationWorker.cs), [GameOperationLease.cs](../../../NexaPlay/Infrastructure/Services/GameOperationLease.cs) | T-existing / rencana: NativeOperationChecks, AddGameSafetyChecks. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F22 Antivirus & Defender | [WindowsDefenderService.cs](../../../NexaPlay/Infrastructure/Platform/WindowsDefenderService.cs) | T-existing / rencana: NativeOperationChecks, PluginChecks dengan adapter fixture. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F23 NexaPlay Plugin | [NexaPlayPluginService.cs](../../../NexaPlay/Infrastructure/Services/NexaPlayPluginService.cs), [PluginEngine.cs](../../../NexaPlay/Infrastructure/Services/PluginEngine.cs), [PluginFileTransaction.cs](../../../NexaPlay/Infrastructure/Services/PluginFileTransaction.cs) | T-existing / rencana: PluginChecks. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F24 Add/Remove & Restart | [AddGameService.cs](../../../NexaPlay/Infrastructure/Services/AddGameService.cs), [AddGamePayloadBuilder.cs](../../../NexaPlay/Infrastructure/Services/AddGamePayloadBuilder.cs), [AddGameFileInstaller.cs](../../../NexaPlay/Infrastructure/Services/AddGameFileInstaller.cs) | T-existing / rencana: AddGameChecks, AddGameSafetyChecks. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F25 Online-Fix catalog | [OnlineFixCatalogService.cs](../../../NexaPlay/Infrastructure/Services/OnlineFixCatalogService.cs) | T-existing / rencana: OnlineFixChecks. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F26 Online-Fix apply/remove | [OnlineFixService.cs](../../../NexaPlay/Infrastructure/Services/OnlineFixService.cs), [OnlineFixFileTransaction.cs](../../../NexaPlay/Infrastructure/Services/OnlineFixFileTransaction.cs) | T-existing / rencana: OnlineFixChecks, OnlineFixPasswordChecks, archive fixtures. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F27 Bypass file | [BypassExecutionService.cs](../../../NexaPlay/Infrastructure/Services/BypassExecutionService.cs), [BypassArchiveDownloader.cs](../../../NexaPlay/Infrastructure/Services/BypassArchiveDownloader.cs), [EmbeddedBypassExtractor.cs](../../../NexaPlay/Infrastructure/Services/EmbeddedBypassExtractor.cs) | T-existing / rencana: BypassExecutionChecks, BypassTargetAppIdChecks. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F28 Tutorial, video & feedback | [BypassTutorialVideoService.cs](../../../NexaPlay/Infrastructure/Services/BypassTutorialVideoService.cs), [GameOperationFeedback.cs](../../../NexaPlay/Presentation/Helpers/GameOperationFeedback.cs) | T-existing / rencana: GameOperationFeedbackChecks + visual/keyboard. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F29 Settings, cache & reset | [SettingsViewModel.cs](../../../NexaPlay/Presentation/ViewModels/SettingsViewModel.cs) | T-existing / rencana: Cache/feed SelfCheck + reset fixture. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F30 Log & diagnostics | [AppLogService.cs](../../../NexaPlay/Infrastructure/Logging/AppLogService.cs), [App.xaml.cs](../../../NexaPlay/App.xaml.cs) | T-existing / rencana: Redaction fixture, crash/cancel/timeout diagnostics. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |
| F31 Update aplikasi & rilis | [AppUpdateService.cs](../../../NexaPlay/Infrastructure/Services/AppUpdateService.cs), [AppUpdateDialogContent.cs](../../../NexaPlay/Presentation/Helpers/AppUpdateDialogContent.cs), [README.md](../../../NexaPlay/release/README.md) | T-existing / rencana: SigningChecks.ps1, manifest/hash fixture, installed RC. Hasil uji ulang dan GUI perlu bukti checkpoint induk. |

## Matriks visual baseline

Gunakan fixture data/kredensial sintetis dan target binary Release yang hash-nya
dicatat. Setiap set memiliki dimensi window aktual, resolusi layar, DPI/scaling,
theme, plan, culture/timezone, seed/feed revision serta waktu capture. Gunakan
ukuran yang sama pada WinUI dan Tauri ketika membandingkan. User menyetujui mesin
ini sebagai acuan awal; ini tidak menggantikan acceptance perangkat rendah.

| ID | Capture minimum P00 | Variasi yang dinilai pada acceptance Rust |
| --- | --- | --- |
| V01 | Shell + Home dengan kartu fixture yang termuat | Cold/warm/loading, section empty, keyboard/sidebar, frame dan hero tidak bergeser. |
| V02 | Games dengan search/filter/paging dan kartu fixture | Query numeric/nama/tanda baca, nol hasil, reset filter, page boundary, scroll/focus. |
| V03 | Library populated atau empty yang diberi label fixture | Lua ganda/suspended dedup, status berubah sesudah Add/Remove, error scan/path. |
| V04 | Bypass list dan tab/kategori Denuvo | All/vendor/search/tier, duplicate AppID dan preservation selectedEntry. |
| V05 | Sharing list/tab + aturan kunjungan | Denuvo/3rd-Party/Reguler, tab/submenu/Back satu visit, suppression 48 jam. |
| V06 | Game Detail dengan data dasar dan detail fixture | Hero/screenshots/movie, installed/applied, availability/confirm/error/cancel. |
| V07 | Bypass/Sharing Detail akun sintetis atau file fixture | Jenis kartu, guide/video, exact access/account ref, scroll/dispose, pending/no-code. |
| V08 | Settings dengan lisensi/plugin/update fixture | Busy/pending restart, load partial failure, cache versus data scope dan version text. |
| V09 | Bukti fixture gate Standard pada entry Premium/Sharing dan Premium diterima; capture bila tersedia tanpa efek nyata | Invalid/license activation/retry, tidak ada provider/operation call setelah denial. Visual lengkap tetap acceptance tahap fitur/P13. |
| V10 | Dialog representatif bila fixture UI dapat membukanya tanpa memanggil operasi nyata | Keyboard, focus, tombol Close/Cancel, wrapping, scroll pada content panjang; bila belum dapat dicapture, catat gap visual sampai tahap fitur/P13. |
| V11 | Shell/Home dan Games pada ukuran window kedua | Breakpoint/kolom, sidebar/content/dialog tidak keluar viewport, keyboard focus terlihat. |

**Capture P00 selesai:** V01–V08 dan V11 minimum tersedia pada
[checkpoint baseline](../checkpoints/2026-12-09-p00-baseline-release.md).
[Manifest](../checkpoints/assets/2026-12-09-p00/capture-manifest.json) mencatat
SHA256 dan ukuran delapan route native pada scale 125%, plus Home/Games kecil.
Plan Premium dan data sintetis, ukuran/DPI serta batas fixture tercatat pada
checkpoint. RenderTargetBitmap diagnostik tidak menjadi oracle visual.
V09/V10 menggunakan kontrak/fixture pada P00; capture interaktif lengkap dan
operasi nyata tetap diuji pada tahap fitur/P13. Tidak ada klaim seluruh skenario
matriks telah dijalankan. [Corpus](../checkpoints/2026-12-09-p00-contract-fixtures.md)
menyimpan 326 observasi C# untuk persiapan differential test.

P00-05 dapat dibekukan sebagai kontrak source/fixture ketika seluruh baris dan
capture wajib memiliki bukti atau gap eksplisit, tetapi klaim “baseline visual
lengkap” memerlukan V01–V08 serta V11 yang relevan terisi. Gate P00 pada roadmap meminta
rekaman perilaku/screenshot ukuran/DPI sama; bila capture minimum itu belum ada,
status resmi P00-05 tetap `doing` sampai parent melengkapi atau pengguna secara
eksplisit menerima batas capture. Pemeriksaan transaksional/UAC/real provider
tidak harus dieksekusi di P00: acceptance fixture-nya dibekukan sekarang dan
implementasinya tetap diverifikasi pada tahap pemilik fitur serta P13.

## Permukaan kontrak publik

Ke-30 interface dipetakan pada Fxx di bawah. Signature lengkap/anggota fungsi,
properti dan event tetap sumber resmi `roadmap-data.contracts`; validator roadmap
membandingkannya dengan file `NexaPlay/Contracts`. Banyak helper/event/UI tidak
mempunyai interface sendiri, sehingga tabel ini melengkapi, bukan menggantikan,
ledger capability dan efek di atas.

| Interface | Capability pemilik | Anggota tercatat |
| --- | --- | --- |
| [INavigationService](../../../NexaPlay/Contracts/Navigation/INavigationService.cs) | F02 | 5 deklarasi/baris anggota pada JSON roadmap |
| [IAccountReportService](../../../NexaPlay/Contracts/Services/IAccountReportService.cs) | F18 | 2 deklarasi/baris anggota pada JSON roadmap |
| [IAddGameService](../../../NexaPlay/Contracts/Services/IAddGameService.cs) | F24 | 6 deklarasi/baris anggota pada JSON roadmap |
| [IAddGameSteamService](../../../NexaPlay/Contracts/Services/IAddGameSteamService.cs) | F20 | 3 deklarasi/baris anggota pada JSON roadmap |
| [IAppLogService](../../../NexaPlay/Contracts/Services/IAppLogService.cs) | F30 | 6 deklarasi/baris anggota pada JSON roadmap |
| [IAppUpdateService](../../../NexaPlay/Contracts/Services/IAppUpdateService.cs) | F31 | 5 deklarasi/baris anggota pada JSON roadmap |
| [IBypassExecutionService](../../../NexaPlay/Contracts/Services/IBypassExecutionService.cs) | F27 | 4 deklarasi/baris anggota pada JSON roadmap |
| [IBypassGamesDataService](../../../NexaPlay/Contracts/Services/IBypassGamesDataService.cs) | F12 | 6 deklarasi/baris anggota pada JSON roadmap |
| [IBypassSteamService](../../../NexaPlay/Contracts/Services/IBypassSteamService.cs) | F20 | 3 deklarasi/baris anggota pada JSON roadmap |
| [IBypassTutorialVideoService](../../../NexaPlay/Contracts/Services/IBypassTutorialVideoService.cs) | F28 | 1 deklarasi/baris anggota pada JSON roadmap |
| [ICatalogBootstrapService](../../../NexaPlay/Contracts/Services/ICatalogBootstrapService.cs) | F04 | 3 deklarasi/baris anggota pada JSON roadmap |
| [ICatalogRefreshState](../../../NexaPlay/Contracts/Services/ICatalogRefreshState.cs) | F06 | 2 deklarasi/baris anggota pada JSON roadmap |
| [ICatalogRepository](../../../NexaPlay/Contracts/Services/ICatalogRepository.cs) | F03 | 8 deklarasi/baris anggota pada JSON roadmap |
| [ICatalogUpdateService](../../../NexaPlay/Contracts/Services/ICatalogUpdateService.cs) | F05 | 1 deklarasi/baris anggota pada JSON roadmap |
| [ICoverImageCacheService](../../../NexaPlay/Contracts/Services/ICoverImageCacheService.cs) | F08 | 2 deklarasi/baris anggota pada JSON roadmap |
| [IDynamicFeedRefreshService](../../../NexaPlay/Contracts/Services/IDynamicFeedRefreshService.cs) | F06 | 2 deklarasi/baris anggota pada JSON roadmap |
| [ILicenseService](../../../NexaPlay/Contracts/Services/ILicenseService.cs) | F13 | 7 deklarasi/baris anggota pada JSON roadmap |
| [IMetadataService](../../../NexaPlay/Contracts/Services/IMetadataService.cs) | F03 | 10 deklarasi/baris anggota pada JSON roadmap |
| [INativeSharingPageService](../../../NexaPlay/Contracts/Services/INativeSharingPageService.cs) | F16 | 2 deklarasi/baris anggota pada JSON roadmap |
| [INexaPlayOverrideService](../../../NexaPlay/Contracts/Services/INexaPlayOverrideService.cs) | F07 | 5 deklarasi/baris anggota pada JSON roadmap |
| [INexaPlayPluginService](../../../NexaPlay/Contracts/Services/INexaPlayPluginService.cs) | F23 | 11 deklarasi/baris anggota pada JSON roadmap |
| [IOnlineFixCatalogService](../../../NexaPlay/Contracts/Services/IOnlineFixCatalogService.cs) | F25 | 2 deklarasi/baris anggota pada JSON roadmap |
| [IOnlineFixService](../../../NexaPlay/Contracts/Services/IOnlineFixService.cs) | F26 | 5 deklarasi/baris anggota pada JSON roadmap |
| [IStandardLicenseLauncher](../../../NexaPlay/Contracts/Services/IStandardLicenseLauncher.cs) | F14 | 2 deklarasi/baris anggota pada JSON roadmap |
| [ISteamGuardService](../../../NexaPlay/Contracts/Services/ISteamGuardService.cs) | F17 | 1 deklarasi/baris anggota pada JSON roadmap |
| [ISteamService](../../../NexaPlay/Contracts/Services/ISteamService.cs) | F20 | 8 deklarasi/baris anggota pada JSON roadmap |
| [ISteamSharingNoticeService](../../../NexaPlay/Contracts/Services/ISteamSharingNoticeService.cs) | F19 | 4 deklarasi/baris anggota pada JSON roadmap |
| [ISteamSharingWebsiteSource](../../../NexaPlay/Contracts/Services/ISteamSharingWebsiteSource.cs) | F15 | 3 deklarasi/baris anggota pada JSON roadmap |
| [ISteamStoreService](../../../NexaPlay/Contracts/Services/ISteamStoreService.cs) | F08 | 3 deklarasi/baris anggota pada JSON roadmap |
| [IWindowsDefenderService](../../../NexaPlay/Contracts/Services/IWindowsDefenderService.cs) | F22 | 5 deklarasi/baris anggota pada JSON roadmap |

## Entry point dan efek yang bukan interface

| Surface | Kontrak baseline yang dinilai | Capability |
| --- | --- | --- |
| App normal | DI → MainWindow → license flow → Home/warmup → background work; tidak menjalankan jalur child tanpa switch/argumen valid. | F01/F13/F14/F23/F31 |
| `--operation-worker <request-path>` | App hanya menerima bentuk tiga argumen command-line (termasuk executable); tanpa window/lisensi kedua. Input request, timeout, parent death, progres/cancel/result diuji fixture. | F20/F21/F24/F26/F27 |
| `--plugin-maintenance <request-path>` | Entry legacy maintenance tetap dikenal bila dipertahankan selama kompatibilitas; perubahan dukungannya dicatat saat cutover. | F21/F23 |
| Native worker kind | Hanya bypass/restart/files/plugin; unknown kind/path/Steam root invalid ditolak. | F21–F27 |
| Updater helper | File PowerShell di root update profil, parent PID/exit, installer tervalidasi dan outcome process launch; tidak dianggap public CLI flag app. | F31 |
| Clear Data helper | Delete hanya root client yang ditetapkan lalu relaunch; uji pada root fixture. Plugin, Steam, seed/source dan data profil lain tetap di luar scope. | F29 |
| XAML event/code-behind | Navigation, picker, dialog, resize/DPI, focus, media/WebView disposal dan dispatch/progress; signature service saja tidak mencakup ini. | F01/F02/F09–F12/F16/F28/F29 |
| External data effects | R2/catalog patches, GitHub feeds/plugin/update, Supabase license, website sharing/provider, native IMAP/report adalah domain berbeda. Fixture routes/requests menguji jumlah/payload/routing dan tidak memanggil produksi. | F04–F08/F13/F15–F18/F23–F27/F31 |

## Batas bekukan dan perubahan berikutnya

Sumber yang diketahui berbeda dari arahan ideal (contoh reset script/IO Settings,
copy teknis lama, atau coupling UI/service) tidak otomatis diperbaiki ketika port.
Catat case yang terpengaruh dan keputusan perubahannya. Snapshot yang dipakai
untuk baseline dapat mengganti license/provider/system adapter demi isolasi,
tetapi harus menyatakan bagian yang diganti dan bagian rendering/query asli.
Hasil snapshot demikian bukan bukti entitlement/server/Steam produksi sehat.

P00 ini tidak menyetujui frontend final, tokenizer FTS, engine arsip, versi crate
atau cutover. Keputusan lama tetap berlaku; risiko/kandidat/owner ada pada
[ledger unit/dependency](P00_UNIT_DEPENDENCY_LEDGER.md). Hasil Rust nantinya perlu
ditautkan kembali pada ID AC/V ini dan checkpoint task Pxx yang relevan.
