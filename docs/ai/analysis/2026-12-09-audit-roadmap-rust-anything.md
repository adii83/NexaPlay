# Audit roadmap setelah pemasangan rust-anything — 9 Desember 2026

## Kesimpulan

Urutan utama 14 tahap masih sesuai target: acuan → shell/profil uji → core →
Games → data/cache → halaman → lisensi → Sharing → helper Windows → operasi
lokal → rilis → cutover. Roadmap memerlukan penguatan gerbang awal dan bukti
per unit, bukan penggantian seluruh urutan dengan keluaran analyzer.

[Roadmap resmi](../reference/rust-migration-roadmap.html) diperbarui menjadi
**v1.1.0**: 96 task, 3/8 persiapan selesai, 0/88 port selesai. Lima task baru
tetap todo; seluruh ID dan status 91 task sebelumnya dipertahankan. Audit ini
tidak memulai scaffold, bridge, record, port, pemasangan compiler atau runtime app.

## Metode dan hasil analyzer

- Memeriksa skill lokal v5.2.0, `whole-app.md`, panduan C#, integrasi NexaPlay,
  handoff, roadmap, Graphify dan kontrak/source yang relevan.
- Menyalin 191 file source/project publik ke snapshot lokal ignored. Tiga
  implementasi kredensial diganti hanya di snapshot dengan `.cs.example` yang
  disanitasi; file asli privat tidak dibaca atau dijalankan. Snapshot bukan build
  lengkap: asset/seed/archive fixture tidak disalin. Tidak ada pengiriman source
  ke layanan luar.
- Menjalankan `rust-anything analyze <snapshot/NexaPlay> --lang csharp --whole-app
  --json`. Perintah berhasil, membaca 159 source files, mengelompokkan 19 unit
  pada tingkat folder/file: 11 ready, 8 caution, 1 parse error pada kelompok
  `Presentation/ViewModels/`. Parse error tool tidak berarti build C# rusak.
- `shape=library`, `ui_files=0`, `test_files=0` tidak sesuai keseluruhan produk:
  source `NexaPlay.csproj` adalah WinExe/UseWinUI, XAML tersedia, dan SelfCheck
  berada di project saudara. Hasil ini membatasi cakupan analyzer, bukan bukti
  UI atau tes tidak ada.
- `App.xaml.cs` dan beberapa kelompok interface/model mendapat status ready
  dengan exports/bridgeable=0. Status ready bukan bukti unit bisa langsung diport
  otomatis atau telah memiliki pengujian yang memadai.
- Kandidat `start_here` berupa `Presentation/Helpers/`, `Core/Helpers/`,
  `Infrastructure/Services/`, `Presentation/Views/Pages/`, bukan pilihan first
  unit yang sudah disetujui. Kelompok Core/Helpers memiliki 25 exports dan 11
  bridgeable menurut tool; tetap perlu memeriksa setiap signature dan perilaku.
- Tool menyarankan satu potongan Infrastructure yang terjalin sekitar 9.606 LOC
  dan satu potongan Presentation sekitar 7.715 LOC. Untuk target desktop baru,
  ini petunjuk boundary/coupling yang perlu dipecah lewat trait/DTO/adapter,
  bukan instruksi mengganti ribuan baris sekaligus.

JSON lengkap, ringkasan dan manifest snapshot berada di
`.private/roadmap-audit-20261209/`; output tool adalah bukti discovery statis,
bukan benchmark, hasil compile atau sertifikat parity desktop.

## Temuan dan koreksi rencana

| Temuan | Koreksi di roadmap | Batas |
| --- | --- | --- |
| Panduan tool generik tidak otomatis cocok dengan desktop WinUI/Tauri. | P00-08 memetakan unit/dependency/end state/cara uji; P13 memeriksa ledger capability dan fallback yang tidak dikenali tool. | `app front-door/lift` untuk CLI/server/library tidak dijadikan syarat mekanis yang salah untuk GUI. |
| Belum ada task eksplisit yang membuktikan satu leaf domain melalui karakterisasi/diff sebelum mengintegrasikan Games. | P02-07 menambahkan unit murni kecil, corpus C#↔Rust, error/encoding/numerik/culture dan gate yang sesuai; P02-06 membedakan bridge dari harness khusus. | Tidak menjalankan `go/profile/shadow/--batch` C# yang tidak didukung. |
| Kelayakan arsip, IMAP/MIME, crypto/device identity, bridge Sharing dan kemasan berpotensi baru gagal setelah banyak fitur diport. | P01-07/P01-08/P01-09 memprobe platform/kemasan, batas panel/command serta dependency berisiko. Implementasi lengkap tetap pada tahap fitur semula. | Probe hanya tugas rencana; kandidat crate/library belum dianggap lulus. |
| Query P03 memakai effective override, sedangkan bootstrap penuh baru P04. Identitas lisensi P06 juga mendahului helper mutasi P08. | P03-01 menyiapkan schema runtime minimal pada fixture/copy; P05 scanner read-only dan P06 adapter identity read-only diperjelas. | Tidak menggeser penulisan sistem/UAC ke tahap halaman baca. |
| Manifest updater existing dan updater Tauri tidak sama, sementara keputusan packaging baru eksplisit di akhir. | Keputusan awal P01 dan kompatibilitas P12-01/P12-03 diperjelas. | Tidak mengganti manifest publik, endpoint, signing atau installer pada audit ini. |

P00-05/P00-06 juga diperkuat: ledger mencakup event UI, helper/updater entry point,
state serta efek file/registry/proses/network. Coverage 30 interface tetap berguna,
tetapi bukan pembuktian seluruh behavior atau seluruh private helper.

## Dependensi yang harus ditutup sebelum perluasan port

PackageReference aktual mempunyai delapan dependency langsung. Analyzer menyebut
rusqlite cocok untuk Microsoft.Data.Sqlite, DI tidak membutuhkan container setara,
dan sejumlah paket lain unknown. Ini rekomendasi discovery, bukan pemilihan
dependency final. Namespace seperti `MailKit.Net` bukan paket independen baru.

| Existing | Kandidat pendekatan yang perlu dibuktikan |
| --- | --- |
| Microsoft.Data.Sqlite 8.0.20 | SQLite Rust pada worker; schema effective, patch, search/FTS, integer/null dan transaksi diuji. |
| Microsoft.Extensions.DependencyInjection 10.0.8 | Constructor/state/trait Rust, ownership dan lifetime eksplisit; tidak perlu clone container C#. |
| CommunityToolkit.Mvvm 8.4.2 | State/komponen frontend dan DTO Rust; command, busy/cancel serta lifecycle direbuild. |
| Microsoft.WindowsAppSDK 1.6.241114003 | Shell Tauri/WebView2 dan adapter Windows; XAML tidak dapat dipakai langsung. |
| Microsoft.Windows.SDK.BuildTools 10.0.28000.1839 | Verifikasi toolchain MSVC/linker/SDK yang dipakai build Rust/helper pada OS target. |
| SharpCompress 0.48.1 | Corpus ZIP/RAR/RAR5/7z/solid/multipart/encrypted-header/password dan hak redistribusi menjadi gate; belum memilih crate pengganti. |
| MailKit 4.16.0 / MimeKit sebagai pemakaian transitif | Kandidat IMAP/MIME/TLS, query/filter/encoding email dan timeout/cancel diuji pada server/fixture uji; tidak mengakses email asli. |
| System.Management 10.0.8 | Adapter Windows untuk WMI/device ID; pelestarian sumber hardware, normalisasi, hashing dan cache/fallback existing diuji. |

Tambahkan ke ledger BCL/interop yang tidak muncul sebagai PackageReference:
AES/encoding store lisensi, Win32/registry/COM/proses, WebView2 interception,
filesystem/journal, media/file picker, embedded UnRAR, dan signing/updater.
Target ini client bebas C#, bukan port Python server/Builder. Dependency yang
belum memiliki pengganti tidak boleh diatasi dengan mempertahankan C# diam-diam.

`SteamSharingCategories.IsSteamCategory` adalah contoh kandidat leaf murni
string→bool yang diperiksa dari source, bukan penunjukan otomatis first unit.
BypassAppIdRules memakai model/list dan prioritas rute, sehingga tidak boleh
dianggap semua method-nya didukung bridge hanya karena class static.

## Pemeriksaan sumber resmi Tauri

1. Custom commands yang diregistrasi Tauri tersedia untuk window/webview app secara
   default kecuali dibatasi; akses konten remote diatur terpisah. Karena panel
   Sharing dan tindakan Steam berada di produk yang sama, P01/P07 perlu probe
   batas invoke/remote serta validasi backend. Ini penguatan rencana bridge yang
   sudah ada, bukan perubahan scope audit keamanan. [Capabilities](https://v2.tauri.app/security/capabilities/).
2. WebView2 dan toolchain/linker MSVC adalah prasyarat Windows. Packaging memiliki
   pilihan pemasangan runtime dan minimum WebView2, sehingga uji shell terkemas
   perlu dilakukan sebelum P12. Tidak menyimpulkan kompatibilitas dari nomor
   TargetFramework C# saja. [Prerequisites](https://v2.tauri.app/start/prerequisites/),
   [Windows Installer](https://v2.tauri.app/distribute/windows-installer/).
3. Updater Tauri menggunakan informasi URL/version/signature beserta public key;
   manifest aplikasi NexaPlay existing memakai installerUrl/installerSha256.
   Maka plugin bukan drop-in. Roadmap tetap membuka adapter kontrak existing
   atau jalur endpoint terpisah, dengan signature updater dan Authenticode dinilai
   sesuai fungsinya. [Updater Tauri](https://v2.tauri.app/plugin/updater/).

Belum memilih versi Tauri/crate, tokenizer FTS, frontend final, engine arsip,
platform minimum atau angka SLA. Keputusan yang sudah disetujui pengguna tetap
berlaku; keputusan terbuka diselesaikan pada task yang relevan sebelum implementasi.

## Hasil akhir dan batas

Rencana sekarang lebih lengkap untuk migrasi bertahap. Kelayakan runtime masih
perlu dibuktikan oleh task P00/P01 yang terbuka; audit dokumen tidak menjamin
semua kandidat dependency kompatibel. Validator struktur/cakupan, browser HTML,
perubahan yang dilakukan dan batasnya dicatat pada
[checkpoint audit](../checkpoints/2026-12-09-audit-roadmap.md).
Sesi berhenti setelah koreksi rencana dan verifikasi artifact, sesuai permintaan.
