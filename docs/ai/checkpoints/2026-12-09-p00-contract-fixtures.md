# P00-06 — corpus kontrak C# dan persiapan baseline query

Tanggal: 2026-12-09. Scope: **P00 saja**; tidak ada port Rust, `bridge`, gate Rust, P01 prototype atau perubahan source aplikasi/private.

## Hasil

[Harness net8](../../../tools/p00/Contracts/README.md) compile-link 31 source C# asli nonprivate. Build Release lulus dengan **0 warning, 0 error**. Corpus awal v1 berisi 296 kasus; [corpus aktif v2](../../../NexaPlay.SelfCheck/Fixtures/Migration/contracts-v2.jsonl) menambahkan observasi async/file/archive/IPC menjadi **326 input + expected**. Semua 326 kasus berhasil direplay tanpa menulis ulang expected. SHA256 v2: `c19792e43b3a16fc2435150979bdfd72eda3d3846b6f3274517bbdb44e470160`.

[Manifest revisi 2026-12-09.2](../../../NexaPlay.SelfCheck/Fixtures/Migration/fixture-manifest.json) membekukan **57 fingerprint** source/input dan menghubungkan semua 12 keluarga ke operasi serta case ID aktual. Referensi SelfCheck melengkapi oracle; seluruh keluarga kini memiliki observasi JSONL, bukan hanya spesifikasi atau nama source.

| Keluarga | Kasus | Observasi yang diekspor |
| --- | ---: | --- |
| CF01 kategori | 43 | ID/casing, kategori non-Steam, precedence third-party/Denuvo/account |
| CF02 availability/AppID | 22 | Route, selected entry, target/direct priority, duplicate/source order, next step |
| CF03 protection | 12 | Base/member dan override null/false/true |
| CF04 normalisasi/domain | 201 | Null, UTF-16 invalid, Unicode/rune/diacritic, 4 culture; tier/cover/fallback/copy identity |
| CF05 manifest | 16 | Input invalid/null/type/HTTPS/hash/size/schema/duplicates, ordered changed files |
| CF06 patch/override | 2 | Actual bootstrap + SQLite transaction schema1/2, upsert/delete, version rejection, effective override, ordered/duplicate IDs |
| CF07 feed | 9 | Actual Online-Fix parser dan fake HTTP invalid-refresh, cache known-good dipertahankan |
| CF08 identitas sintetis | 4 | Stable account/access IDs dari AppID+username dan exact native origin rules |
| CF09 quota | 1 multi-step | 8 parallel requests, normalized identity, 300s boundary, 3/day, restart, WIB reset, failed/uncertain delivery, persisted hashed state |
| CF10 journal | 2 | Commit/remove dan cancellation rollback; relative file paths, bytes, hash, transaction JSON dan cleanup |
| CF11 archive | 8 | RAR/plain/encrypted headers, ZIP AES, 7z; bytes hasil aktual dan wrong-password error |
| CF12 IPC | 6 | Actual fake child success/start/start-cache/permission/lock/cancel; request predicates, result/error, parent callback intent, zero leftover job files |

Perilaku tak terduga ikut dibekukan: malformed JSON manifest menghasilkan null, sedangkan schema string `"1"` melempar `InvalidOperationException`; invalid UTF-16 melempar `ArgumentException`. Ini karakterisasi source saat ini, bukan pembenaran memperbaikinya selama port.

## Isolasi dan batas

Setiap run memakai temp sandbox, logger inert, fake HTTP dan callback Steam sintetis; tidak mengakses AppData/Steam/layanan produksi. SQLite memakai seed copy dan path eksplisit. Shim `SafetyAppConstants` juga mengarahkan legacy-cache cleanup bootstrap ke sandbox: constructor path eksplisit saja belum mengisolasi cleanup itu. Tidak ada tiga `.cs` privat yang dikompilasi atau nilainya disalin.

IPC mempertahankan source request validation/transport/error mapping; hanya shell console-detachment diganti adapter harness. Real Steam fallback gagal tertutup. UAC, GUI lifecycle, live mail/report/auth dan full five-feed refresh bukan observasi corpus ini. CF07 memiliki observasi nyata untuk parser/refresh Online-Fix; lima feed utama dan source-specific Sharing/override perlu perluasan pada P04/P07, Online-Fix pada P10. Quota/identitas pada P07, IPC/UAC pada P08, journal/archive pada P10. Fixture ini cukup untuk **persiapan corpus P00-06**, bukan bukti parity semua implementasi atau jaminan seluruh edge case sudah lengkap. Rust adapters/differential replay dan seluruh integration gate tetap milik tahapnya.

Format JSONL memuat operasi, culture, input, serta output/error. File snapshots mencakup relative path, SHA256 dan Base64 bytes; state journal disertakan. Nilai volatil seperti nonce/PID/root sementara diekspor sebagai predicates/projection. Adapter Rust dapat menggunakan inputs dan expected tanpa harus mengeksekusi C#; pemetaan CLR error ke boundary Rust harus ditentukan dan perbedaan yang disengaja direview, bukan mengganti oracle.

## Verifikasi

```powershell
dotnet build tools/p00/Contracts/NexaPlay.P00.Contracts.csproj -c Release --nologo
dotnet tools/p00/Contracts/bin/Release/net8.0/NexaPlay.P00.Contracts.dll --verify
```

Hasil: `Verified 326 frozen C# cases; ... source/fixture manifest verified.` Corpus hash sebelum/sesudah sama. Negative control pada mekanisme recorder yang sama: expected pertama diganti pada salinan temp → mismatch dan exit1; `--record` ke oracle yang sudah ada → ditolak exit1. `--verify` tidak menjalankan generator atau menyimpan expected. Pembuatan initial hanya lewat `--record <new.jsonl>` dan tidak menimpa file existing. v1 dipertahankan sebagai rekaman awal; v2 menjadi default eksplisit setelah ekspansi cakupan direview.

## P00-04: query baseline

Runner memakai actual `SqliteCatalogRepository.QueryAsync`, 8 query, masing-masing 3 warmup +30 measured dengan Stopwatch, output/result fingerprint stabil per iterasi, version/row count/seed fingerprint. Full seed lokal: **163267 rows, catalog v13, 171016192 bytes**, SHA256 `52949732ea9f446a3c427860f22b063e17c88a992466e6c14171e09941d4d990`. Seed asli diverifikasi tidak berubah; full seed tidak disalin ke versioned fixture.

Run pertama overlap build GUI, sehingga **eksplorasi**, tersimpan di ignored `.private/p00-20261209/query-baseline-exploratory.json`. Jangan menjadikan timing eksplorasi sebagai baseline resmi. Runner/perintah berikut siap diulang oleh batch utama setelah GUI/build/capture/fixture workloads idle:

```powershell
dotnet tools/p00/Contracts/bin/Release/net8.0/NexaPlay.P00.Contracts.dll --benchmark .private/p00-20261209/query-baseline.json
```

Case IDs: `default`, `premium`, `standard`, `denuvo`, `genre`, `combined`, `exactappid`, `substring`. `denuvo` memakai flag `Protection=true` aktual. Filter floor hanya aktif pada default browse; fixed order seed `20261209`, offset0, limit48. AppID dan genre dipilih deterministik dari copy seed dan dicatat di JSON; substring `war`. Median = rata-rata sampel urut15/16; p95 = nearest-rank29/30. Source fingerprint repository/bootstrap sudah ada pada manifest. Waktu ini hanya repository query dengan warmed cache, bukan search UI/render latency, startup atau RAM proses tree.

Target awal yang disetujui pengguna: exact behavior, startup median dan query p95 maksimal +10%, RAM seluruh proses tree maksimal +15%; perangkat spek rendah tetap gate terpisah sebelum cutover. Task P00-04 secara keseluruhan tetap bergantung pada pengukuran resmi/GUI/RAM yang dikelola batch utama.
