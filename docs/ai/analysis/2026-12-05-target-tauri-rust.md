# Target Tauri dan penghapusan C# — 5 Desember 2026

## Preferensi pengguna dan status

Pengguna memperjelas bahwa targetnya memindahkan seluruh implementasi C# ke
Rust secara bertahap, sambil mempertahankan tampilan premium/elegan dan performa
pada perangkat spek rendah. Pengguna menyetujui SQLite katalog, Python backend
Steam Sharing, Python Catalog Builder serta kontrak R2/Supabase tetap.

Pengguna mengajukan Rust + Tauri + WebView + Tokio + Reqwest + SQLite/FTS5 +
windows-rs. Arah ini layak dan kini menjadi rekomendasi sesuai target tersebut.
Frontend Svelte/TypeScript di bawah adalah rekomendasi tambahan, belum pilihan
yang disetujui pengguna. Pembahasan ini belum meminta scaffold/port/deploy.

Usulan hybrid WinUI/C# pada
[analisis sebelumnya](2026-12-05-rekomendasi-migrasi-rust.md) adalah alternatif
untuk mempertahankan UI native existing, bukan lagi target utama setelah
klarifikasi penghapusan C#.

## Koreksi penting: frontend existing

UI utama sekarang adalah XAML WinUI 3 dan C# ViewModel/code-behind. WebView Tauri
merender HTML/CSS/JavaScript, sehingga XAML tidak dapat digunakan langsung.
Yang dipertahankan adalah desain, aset yang sesuai, layout, copy dan kontrak
perilaku; kode presentasi utama ditulis ulang ke frontend web.

Asset HTML/CSS/JS panel sharing yang sudah ada mungkin dapat digunakan sebagian,
tetapi bridge CoreWebView2, interception request, routing akun, cancellation dan
lifecycle harus diadaptasi dan diuji. Reuse asset tidak berarti kompatibilitas
bridge otomatis. UI GameHub lama tidak dijadikan basis untuk membawa kembali
startup dan routing legacy.

Target client bebas C#: native business logic dan integrasi sistem memakai Rust;
UI Svelte/TypeScript dikompilasi menjadi asset web. Ini tidak berarti setiap
dependency ditulis dalam Rust: WebView2 dan SQLite tetap dipakai. Node/Vite
diperlukan sebagai tooling build frontend, bukan server Node saat aplikasi rilis.

## Stack yang direkomendasikan

| Area | Target |
| --- | --- |
| Desktop shell | Tauri 2, satu window/WebView utama pada awal. |
| UI | Svelte + TypeScript + Vite, asset SPA lokal. |
| Core dan use case | Rust crates tanpa ketergantungan DOM atau shell Tauri. |
| Async I/O | Runtime Tokio yang dikelola Tauri, dipakai bersama. |
| HTTP | Reqwest client reusable, timeout/pool/streaming dan concurrency terbatas. |
| Katalog | SQLite via rusqlite pada executor/worker database terpisah. |
| Search | FTS5 sebagai index turunan lokal berversi; perilaku perlu dipilih dan diuji. |
| Windows | windows-rs untuk API Windows sesuai fitur yang diperlukan. |
| Privileged operations | Helper Rust on-demand dengan kontrak IPC terbatas dan ber-version. |
| Server/admin | Python Sharing dan SQLite server existing; Builder Python; R2 dan Supabase tetap. |

Supabase saat ini dipakai oleh kontrak lisensi. Database SQLite backend Sharing
adalah domain lain; usulan ini tidak memindahkan akun/akses/laporan Sharing ke
Supabase. Format seed, patch, override dan referensi kartu dipertahankan selama
migrasi kecuali ada perubahan kontrak yang direncanakan tersendiri.

```mermaid
flowchart TD
    UI[Svelte TypeScript HTML CSS] -->|typed commands dan channels| T[Tauri Rust adapter]
    T --> C[Rust use cases dan domain]
    C --> DB[Worker SQLite dan FTS5]
    C --> HTTP[Reqwest ke layanan existing]
    C --> CACHE[Cache gambar feed dan detail]
    C --> WIN[windows-rs integrasi Windows]
    T -->|operasi yang memerlukan izin| W[Rust helper Administrator]
    W --> OPS[Steam plugin dan file game]
```

## Boundary dan lifecycle

- Rust core menjadi pemilik business logic, persistence dan job. Frontend hanya
  state tampilan/interaksi dan data halaman yang diperlukan.
- Commands menggunakan DTO kecil per batch/halaman; progres memakai channel/event
  terbatas, request/job identity dan pembatalan. Jangan kirim katalog penuh ke JS
  atau progres setiap byte.
- Pekerjaan database, hash, dekompresi dan scan tidak berjalan pada UI thread atau
  memblokir async executor. Gunakan worker database/dedicated thread atau
  spawn_blocking yang concurrency-nya dibatasi. Tokio bukan pengganti batas kerja.
- Tauri menyediakan runtime Tokio; jangan membuat runtime/thread pool baru per
  command/subsistem. Blocking tasks yang sudah mulai tidak otomatis berhenti dengan
  abort; cancellation harus kooperatif dan hasil operasi harus mencatat partial
  changes/recovery seperti kontrak existing.
- Parent UI tetap izin pengguna biasa. UAC hanya untuk helper sesuai kebutuhan
  operasi; bypass mempertahankan kebijakan izin di awal yang sudah disepakati.
  Parent tetap mengurus startup Steam dengan izin pengguna biasa.
- Background launcher adalah job manager Rust yang dapat hidup tanpa UI ketika
  ada kebutuhan, bukan daemon baru yang wajib selalu berjalan. Mode tray opsional
  harus menguji destroy/recreate WebView dibanding hide; hidden UI masih dapat
  menyimpan resource.
- Domain akun/access/account/revision, target AppID, quota, lease operasi, cache
  epoch, patch chain, backup/journal dan failure semantics harus tetap parity.

## FTS5 dan kompatibilitas pencarian

FTS5 token/prefix search tidak sama dengan LIKE substring existing. Untuk
mempertahankan pencarian potongan nama, evaluasi trigram terhadap corpus nyata;
query full-text trigram kurang dari tiga karakter mempunyai batasan. AppID tetap
lookup numerik langsung. Putuskan normalisasi nama, Unicode/tanda baca, ranking
dan fallback sebelum mengganti hasil pencarian.

Index perlu mewakili nama effective setelah runtime override, bukan hanya nama
dasar seed. Upsert/delete patch dan refresh override harus memperbarui index
secara konsisten. FTS index dapat dibangun ulang sebagai data turunan lokal;
jangan ubah schema publik R2/Builder hanya untuk prototype search client.
Bangun index di background tanpa menahan first render, gunakan fallback yang
terdefinisi selama index belum siap, dan ukur ukuran/waktu pembangunan index.

## Performa dan tampilan

Tauri menghilangkan kebutuhan runtime .NET pada client akhir, tetapi WebView2
tetap mempunyai biaya browser/renderer/helper. Tidak ada bukti perbandingan RAM
atau startup NexaPlay Tauri versus versi existing pada sesi ini.

Pertahankan desain visual lewat token warna/spacing/typography, komponen kartu
dan dialog bersama, serta acceptance screenshot pada window size/DPI yang sama.
Terapkan pagination atau virtualisasi, gambar sesuai ukuran render, lazy video,
cache/eviction terukur, animasi singkat, dan render ulang yang dibatasi. Progres,
cancel, Back, error serta fokus keyboard masuk acceptance, bukan hanya screenshot.

## Migrasi bertahap yang disarankan

1. Rekam baseline Release dan kontrak/fixture existing. Buat port terpisah agar
   aplikasi lama tetap menjadi acuan perilaku selama pengembangan.
2. Buat Rust core independen dan shell Tauri minimal; bawa satu jalur Games dengan
   database copy/fixture, pencarian, paging, poster dan filter. Bandingkan hasil
   serta memory/frame time/p95 latency pada perangkat rendah.
3. Port bootstrap, patch, feed, override, cache dan Library secara utuh per boundary;
   satu pemilik penulisan setiap state, tanpa refresh engine C#/Rust paralel pada
   data aktif yang sama.
4. Rebuild Home, detail, Settings dan lisensi dengan desain existing. Port panel
   Sharing dan adapter native JSON/website sambil mempertahankan identitas sumber.
5. Port Add/Remove, Online-Fix, plugin, bypass dan helper elevated dengan fixture
   cancel, lock, UAC decline, crash/recovery serta restart Steam. Jangan menganggap
   rust archive crate sudah setara seluruh fixture RAR/7z/ZIP existing.
6. Validasi installer/update/signing, migrasi state, rollback distribusi dan parity
   pada aplikasi baru. Akhirkan dependency client ke C# setelah seluruh flow lulus.

Tidak perlu memasukkan WinUI ke dalam Tauri atau mengganti seluruh UI serta
operasi privileged dalam satu batch. Pekerjaan bisa bertahap per modul/halaman
dalam aplikasi baru; aplikasi lama tetap acuan sampai cutover, bukan runtime wajib
di client akhir.

## Sumber resmi dan batas verifikasi

- [Tauri process model](https://v2.tauri.app/concept/process-model/): core Rust dan WebView HTML/CSS/JS.
- [Tauri frontend configuration](https://v2.tauri.app/start/frontend/): static asset/SPA dan Vite.
- [Tauri commands](https://v2.tauri.app/develop/calling-rust/): async command dan channels.
- [Tauri async runtime](https://docs.rs/tauri/latest/tauri/async_runtime/index.html): runtime Tokio bersama.
- [Tokio blocking work](https://docs.rs/tokio/latest/tokio/task/fn.spawn_blocking.html): batas concurrency dan abort.
- [Reqwest](https://docs.rs/reqwest/latest/reqwest/).
- [rusqlite](https://docs.rs/rusqlite/latest/rusqlite/).
- [SQLite FTS5](https://sqlite.org/fts5.html): tokenizer, trigram dan konsistensi index.
- [Rust for Windows](https://microsoft.github.io/windows-docs-rs/doc/windows/).

Sesi ini menilai rancangan dan mendokumentasikan klarifikasi pengguna. Tidak ada
perubahan source/dependency, port, benchmark prototipe, build, deployment atau
pengujian runtime baru. Svelte/TypeScript, pilihan tokenizer dan detail crate
workspace masih rekomendasi. Implementasi berikutnya mengikuti permintaan
pengguna, dimulai dari baseline dan satu jalur end-to-end.
