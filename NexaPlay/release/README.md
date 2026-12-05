# NexaPlay Release Packaging

## Catatan komunikasi v1.1.0 — 5 Desember 2026

### Catatan singkat untuk aplikasi (pembaruan setelah publikasi 1.1.0)

Manifest lokal aktif dan generated sudah memakai enam poin berikut. Versi, URL,
SHA-256 installer, publishedAt dan mandatory tidak berubah:

```json
"releaseNotes": [
  "1.000+ akun Steam Sharing: Denuvo, 3rd-Party, dan Reguler.",
  "Penambahan tab Denuvo pada Bypass Games.",
  "Perbaikan Steam Cloud Error dan Achievement yang tidak muncul.",
  "Pengaturan plugin dan tombol Restart Steam di Settings.",
  "Penyempurnaan pilihan akun, Steam Guard, panduan, dan laporan.",
  "Perbaikan Add Game, Bypass, dan berbagai bug aplikasi."
]
```

Ini fragment field JSON, bukan manifest lengkap. Catatan aplikasi berupa teks
biasa tanpa heading Markdown, URL ikon SVG, awalan bullet, atau spasi untuk
meratakan tanda titik dua. Renderer sudah menyediakan bullet. Naskah GitHub dan
Discord yang lebih lengkap di bawah terpisah dari isi releaseNotes aplikasi.

Perubahan teks dapat di-push ke manifest untuk pengguna versi terpasang; hasil
terlihat setelah pemeriksaan update berikutnya. Untuk mengambil segera, gunakan
Check for Updates. Tidak perlu mengganti installer atau menghitung ulang hash
installer hanya karena teks manifest berubah.

Kode pop-up berikutnya memakai AppUpdateDialogContent bersama untuk startup dan
dialog dari Settings: header singkat, jarak antar poin 5 DIP, indent bullet tetap,
font 14/line height 20, pembungkus baris dan area scroll vertikal maksimal
320 DIP yang menyesuaikan tinggi jendela. Tombol dialog tetap di luar area notes.
Baris kosong/spasi berulang dan bullet manual dibersihkan pada dialog. Kartu
Release Notes di halaman Settings tetap memakai renderer yang sebelumnya.

Perubahan tata letak memerlukan installer/build berikutnya (misalnya 1.1.1).
Versi 1.0.6 yang sedang menampilkan pemberitahuan masih memakai layout lamanya;
catatan ringkas di manifest membantu pengguna tersebut sekarang. Jangan mengganti
installer 1.1.0 yang sudah terbit dengan binary berbeda tanpa versi rilis baru.
Build Debug x64 lulus; kedua JSON lolos parser dan field selain notes identik.
Hash installer lokal masih cocok. Uji desktop dilakukan pengguna, bukan agent.

Naskah GitHub dan Discord berikut berasal dari persiapan rilis 1.1.0 setelah
1.0.6. Pengguna kini telah merilis 1.1.0; perubahan teks manifest tidak mengubah
binary tersebut. Untuk rilis berikutnya, ubah manifest publik hanya setelah
installer versi baru siap diunduh.
Pemeriksaan terbaru: R2, master, state dan manifest Builder sudah versi 13,
riwayat patch cocok termasuk 11-v1, dan patch 13 schema 2 lolos ukuran/SHA-256.
Seed installer sudah diperbarui dari master versi 13 (163.267 game); seluruh
baris games/catalog_meta cocok dengan master dan SQLite quick_check lulus.
Jika Daily Update berikutnya menghasilkan versi 14 atau lebih baru, ulangi
penyalinan seed sesudah publish katalog selesai dan sebelum publish aplikasi.
Feed resmi fix_games.json sudah memuat category denuvo, sehingga build normal
memakai tab tersebut tanpa mengaktifkan override preview.
Untuk kategori Bypass, cukup sebut penataan kategori dan tab Denuvo; jangan
menyebut jumlah AppID pengujian/preview dalam pengumuman pengguna.

### GitHub Releases

**NexaPlay v1.1.0 — Pembaruan Steam Sharing, Bypass, dan Plugin**

Pembaruan ini menghadirkan navigasi yang lebih terstruktur, pengaturan plugin
yang lebih jelas, serta penyempurnaan alur penggunaan game.

- **Steam Sharing:** menu tersendiri dengan kategori Denuvo, 3rd-Party, dan Reguler.
- **Pilihan akun:** beberapa akun untuk game yang sama ditampilkan sebagai kartu
  terpisah, dengan tampilan kredensial, Steam Guard, dan bantuan yang konsisten.
- **Bypass Games:** penataan kategori dan penambahan tab Denuvo.
- **Proses Bypass:** perbaikan deteksi folder game, permintaan izin Administrator
  di awal proses, serta penanganan kegagalan dan pembatalan.
- **NexaPlay Plugin:** kontrol terpisah untuk Steam Games dan Steam Cloud Fix,
  dilengkapi tombol Restart Steam serta indikator proses pada Settings.
- **Add Game:** penambahan game tetap membiarkan Steam terbuka; Restart Steam
  dapat dijalankan setelah penambahan selesai.
- **Panduan dan laporan:** tutorial ditata ulang, pesan Steam Guard diperjelas,
  dan pengiriman laporan diberi umpan balik serta pembatasan pengiriman berulang.
- **Navigasi:** perbaikan pencarian, pagination, scroll, dan tombol Kembali pada
  Steam Sharing; pesan proses dan hasil dibuat lebih ringkas dan konsisten.

Lisensi Standard dapat melihat daftar Steam Sharing. Akses detail akun tetap
khusus Premium.

Komunitas dan bantuan: [Discord NexaPlay ID](https://discord.gg/85EXaPK2Yd).

### Pengumuman Discord

**NexaPlay v1.1.0 — Pembaruan Fitur**

Pembaruan terbaru membawa:

- Menu Steam Sharing tersendiri: Denuvo, 3rd-Party, dan Reguler.
- Pilihan akun serta tampilan Steam Guard dan panduan yang lebih rapi.
- Penataan kategori Bypass Games dan tab Denuvo baru.
- Pengaturan NexaPlay Plugin dan tombol Restart Steam pada Settings.
- Perbaikan proses Bypass, Add Game, laporan akun, dan navigasi.

Lisensi Standard tetap dapat melihat daftar Steam Sharing; detail akun khusus
Premium.

Unduh installer terbaru melalui [GitHub Releases](https://github.com/adii83/NexaPlay/releases).
Setelah memperbarui aplikasi, gunakan **Settings → Load Games** untuk memeriksa
pembaruan daftar game.

### Tautan komunitas pada aplikasi

`MainWindow.DiscordInviteUrl` menggunakan `https://discord.gg/85EXaPK2Yd`.
Buka Discord, Salin Link, dan fallback dialog semuanya memakai konstanta tersebut.
Verifikasi read-only Discord API: HTTP 200, guild NexaPlay ID, expires_at=null
pada 5 Desember 2026. Build aplikasi Debug x64 lulus. Undangan tidak diterima
otomatis dan tidak ada pengumuman yang dikirim oleh agent.

Folder ini berisi file bantu untuk flow release dan auto update NexaPlay berbasis `setup.exe`.

## Ringkasan Alur

App NexaPlay melakukan update check seperti ini:

1. App membaca versi saat ini dari `AppConstants.AppVersion`.
2. App mengambil manifest update dari:
   `https://raw.githubusercontent.com/adii83/NexaPlay/main/NexaPlay/release/update-stable.json`
3. App membandingkan:
   - versi terpasang di app
   - field `version` di `update-stable.json`
4. Jika versi manifest lebih tinggi, dialog update akan muncul.
5. Jika user setuju, app mengunduh file installer dari `installerUrl` di manifest.
6. Setelah download selesai, app menutup dirinya dan membuka `NexaPlay-Setup.exe` biasa.
7. User melanjutkan proses install/update dari wizard installer.

Karena itu, setiap rilis harus menjaga sinkronisasi 4 hal ini:

- versi di `AppConstants.AppVersion`
- versi di `release/NexaPlaySetup.iss`
- tag GitHub Release, mis. `v1.1.0`
- field `version` di `update-stable.json`

## Rule Paling Penting

- Jangan update manifest ke versi baru sebelum asset installer versi itu benar-benar sudah ter-upload ke GitHub Release.
- Kalau manifest lebih dulu menunjuk ke versi baru, app user akan langsung melihat dialog update meskipun asset release belum siap.
- Untuk rilis pertama, manifest boleh tetap menunjuk ke versi yang sama dengan app yang sedang dirilis.
- Untuk mengetes auto update sungguhan, harus ada 2 versi:
  - versi lama sudah terpasang
  - versi baru sudah ada di GitHub Release dan manifest sudah diperbarui

## Berkas repository dan berkas lokal

### Sementara: tiga kelompok kredensial hanya lokal

Ketiga file berikut di-ignore dan dilepas dari index Git. File serta isi lokal
tetap dipakai build seperti sebelumnya; mekanisme aplikasi tidak berubah.

| File lokal | Field yang dikosongkan pada template |
| --- | --- |
| `Core/Constants/SteamSharingWebsiteSettings.cs` | `AccessUserName`, `AccessPassword` |
| `Infrastructure/Services/SteamGuardService.cs` | `myEmail`, `appPassword` |
| `Infrastructure/Services/TelegramAccountReportService.cs` | `BotToken`, `ChatId` |

Pada clone baru, jalankan dari folder project `NexaPlay` sebelum build:

```powershell
Copy-Item -LiteralPath '.\Core\Constants\SteamSharingWebsiteSettings.cs.example' `
  -Destination '.\Core\Constants\SteamSharingWebsiteSettings.cs'
Copy-Item -LiteralPath '.\Infrastructure\Services\SteamGuardService.cs.example' `
  -Destination '.\Infrastructure\Services\SteamGuardService.cs'
Copy-Item -LiteralPath '.\Infrastructure\Services\TelegramAccountReportService.cs.example' `
  -Destination '.\Infrastructure\Services\TelegramAccountReportService.cs'
```

Isi keenam field di atas pada salinan lokal. Jangan jalankan perintah penyalinan
ulang di workspace yang sudah memiliki file lokal berisi kredensial. Ketiga
template `.cs.example` mempertahankan implementasi dan konstanta publik, dengan
field kredensial kosong, serta tidak dikompilasi sebagai source C#.
Jika memperbaiki implementasi file lokal, perbarui template dengan perubahan
yang sama dan kosongkan kredensial sebelum commit. Jangan menaruh kredensial
pada template/dokumentasi/graph.

Penghapusan file dari GitHub terbaru baru berlaku setelah commit dan push.
Ignore/untrack tidak menghapus riwayat lama atau rahasia yang sudah tertanam pada
installer. Pemindahan autentikasi ke server dan penggantian kredensial ditunda
sesuai instruksi pengguna. Tidak ada commit/push atau perubahan VPS pada langkah ini.

Bukti penanganan website awal: `.private/website-credential-ignore-20261205/`.
Backup dan verifikasi perluasan ke ketiganya:
`.private/all-credentials-ignore-20261205/` di root workspace. Aturan ignore,
penghapusan source privat dan template disiapkan di index; perubahan pengguna
lainnya tidak ikut di-stage.

Verifikasi ketiganya: build Debug x64 lulus; hash seluruh file lokal identik
dengan sebelum perubahan. Ketiga source privat sudah tidak dilacak dan ketiga
template kosong sudah dilacak. Implementasi template cocok dengan file lokal
setelah pengosongan kredensial dan perapian whitespace. Pencarian alamat email,
App Password, token bot, Chat ID dan password website pada kandidat file Git
(termasuk graph/cache) tidak menemukan salinan lain. Username website tidak
dipakai sebagai pola audit karena dapat sama dengan nama publik proyek.
Graph kode diperbarui; file privat yang di-ignore dikeluarkan dari graph aktif,
sementara arsip graph dipertahankan.

`.gitignore` mempertahankan source, XAML/aset, dokumentasi, skrip build/signing,
`update-stable.json`, fixture pengujian, extractor UnRAR yang ditanam, serta
**seluruh hasil/arsip graphify**. Skill/hooks graphify bersama juga tetap masuk Git.

Berkas berikut hanya lokal: `.private`, private key/certificate signing, `.env`
dan konfigurasi kredensial, lisensi/sesi/cookie, database/seed, backup, log,
cache IDE, hasil build/publish, installer dan manifest generated. Seed installer
disiapkan dari Catalog Builder seperti langkah penyalinan di panduan ini; ukuran
SQLite besar dan tidak disimpan pada repository sumber. Installer final diunggah
sebagai asset GitHub Releases.

Pengecualian arsip dibatasi pada fixture pengujian. Template `.env.example` dan
`secrets.example.json` tetap boleh dilacak, tetapi isinya harus data contoh.

Pada 5 Desember 2026, PFX dan empat berkas lokal/backup yang sebelumnya tracked
dikeluarkan dari index Git; seluruh file tetap ada di disk. Penghapusan dari
index perlu ikut commit berikutnya. Ini tidak menghapus salinan pada commit lama.
Jika private key/kredensial pernah dipublikasikan, perlakukan sebagai terekspos
dan lakukan penggantian melalui pengelola layanan/sertifikat yang sesuai.

73 pemeriksaan aturan ignore lulus, termasuk graphify, UnRAR, fixture, manifest
rilis aktif dan berkas privat. Tidak ada berkas yang masih dilacak sekaligus
diabaikan, dan tidak ditemukan kandidat unggahan di atas 90 MiB saat pemeriksaan.

**Pemeriksaan isi tetap diperlukan sebelum push:** `.gitignore` tidak menyensor
password/token di dalam source, dokumentasi atau graph. Audit lokal masih
menemukan literal kredensial pada source yang perlu dipisahkan dari source publik.
Rincian hanya berupa lokasi/nama temuan, tanpa nilai rahasia, disimpan di
`.private/gitignore-audit-20261205/credential-presence.json`.

## Lokasi File Penting

- Versi app runtime:
  `NexaPlay/Core/Constants/AppConstants.cs`
- Versi installer:
  `NexaPlay/release/NexaPlaySetup.iss`
- Template manifest:
  `NexaPlay/release/update-stable.json`
- Generator manifest:
  `NexaPlay/release/Generate-UpdateManifest.ps1`
- Generator icon app:
  `NexaPlay/release/Generate-AppIcon.ps1`

## Urutan Rilis Yang Benar

Setiap kali mau merilis versi baru, ikuti urutan ini:

1. Samakan versi app dan installer.
2. Publish aplikasi dalam konfigurasi `Release`.
3. Verifikasi file wajib di folder publish.
4. Sign file hasil publish dengan `sign-build.ps1`.
5. Compile `NexaPlaySetup.iss` memakai Inno Setup.
6. Sign `NexaPlay-Setup.exe` dengan `sign-installer.ps1`.
7. Verifikasi signature aplikasi dan installer.
8. Upload installer final yang sudah ditandatangani ke GitHub Release.
9. Generate manifest dan SHA-256 dari installer final tersebut.
10. Commit manifest baru ke `main`.
11. Setelah manifest masuk `main`, barulah app user akan mulai mendeteksi versi baru.

Signing harus dilakukan pada posisi tersebut. Menandatangani file mengubah isi binary, sehingga SHA-256 manifest yang dihitung sebelum `sign-installer.ps1` tidak lagi valid.

## Checklist Rilis Berikutnya: 1.0.6 ke 1.1.0

Contoh target rilis ini adalah `1.1.0`; versi publik sebelumnya `1.0.6`.
Samakan nomor versi app, installer, tag, dan manifest ketika benar-benar merilis.
Langkah di bawah tidak otomatis mengubah nomor versi pada file proyek.

Gunakan folder proyek aplikasi untuk seluruh perintah relatif di bawah:

```powershell
Set-Location -LiteralPath "D:\My Project\NEXAPLAY\Apps\NexaPlay\NexaPlay"
```

### 1. Ubah versi app

Ubah:

```csharp
public const string AppVersion = "1.1.0";
```

di:

`NexaPlay/Core/Constants/AppConstants.cs`

### 2. Ubah versi installer

Ubah:

```iss
#define MyAppVersion "1.1.0"
```

di:

`NexaPlay/release/NexaPlaySetup.iss`

### 3. Perbarui bundled catalog seed

Selesaikan Daily Update/Publish katalog di
`E:\Program NexaPlay\NexaPlay Catalog Builder` terlebih dahulu. Cocokkan versi
master, state, manifest lokal, dan R2. Tutup proses Builder/penulis SQLite sebelum
memakai Copy-Item agar seluruh perubahan WAL sudah tersimpan ke file utama.
Salin master terbaru (bukan snapshot baseline versi 2) ke seed aplikasi:

```powershell
Copy-Item `
  -LiteralPath "E:\Program NexaPlay\NexaPlay Catalog Builder\output\catalog.sqlite" `
  -Destination "D:\My Project\NEXAPLAY\Apps\NexaPlay\NexaPlay\data\catalog\catalog_seed.sqlite" `
  -Force
```

Verifikasi `catalog_meta.catalog_version` sesuai `output\publish\catalog_manifest.json -> latest_version`.
Nomor katalog tidak harus sama dengan nomor aplikasi: misalnya katalog 12/13
dibundel dalam aplikasi 1.1.0. Jika katalog berubah sesudah seed disalin, ulangi
copy dan publish aplikasi sebelum signing/compile installer. WAL yang masih aktif
memerlukan snapshot SQLite backup, bukan menyalin file utama saja.
Seed hanya disalin saat membuat release. Runtime user tetap berada di
`%LocalAppData%\NexaPlay\Data\catalog.sqlite` dan tidak boleh ditimpa installer.
Jangan memakai snapshot R2 atau menambahkan download full SQLite.

### 4. Clean dan publish app

Jalankan dari folder `NexaPlay`. Script dalam folder `release` menyelesaikan path dari lokasi file script, sehingga checkout dapat dipindahkan tanpa mengubah path internal. Clean `bin` dan `obj` memastikan apphost dibentuk ulang dengan icon terbaru:

```powershell
Remove-Item ".\bin", ".\obj" -Recurse -Force
dotnet publish .\NexaPlay.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true
```

Output publish default:

```text
bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\
```

### 5. Verifikasi output publish

Cek minimal file penting ini ada:

```powershell
Get-ChildItem ".\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish"
Get-ChildItem ".\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\Assets"
Get-ChildItem ".\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\data"
Get-Item ".\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\data\catalog\catalog_seed.sqlite"
```

Minimal harus ada:

- `NexaPlay.exe`
- `Assets\Icons\app.ico`
- `Assets\logo.svg`
- `Assets\logo_text.svg`
- `Assets\Web\youtube-player.html`
- `Assets\Web\steam-sharing\app\v1\assets\game.html`
- `Assets\Web\steam-sharing\app\v1\assets\account-ui.js`
- `data\api.json`
- `data\steam_web_appids.json`
- `data\catalog\catalog_seed.sqlite`

Seed hasil publish harus sama dengan seed proyek yang baru disalin:

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath `
  ".\data\catalog\catalog_seed.sqlite", `
  ".\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\data\catalog\catalog_seed.sqlite"
```

Verifikasi juga icon yang benar-benar tertanam di `NexaPlay.exe`, karena taskbar memakai embedded icon tersebut, bukan icon shortcut:

```powershell
Add-Type -AssemblyName System.Drawing
$publishDir = ".\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish"
$embeddedIcon = [System.Drawing.Icon]::ExtractAssociatedIcon((Resolve-Path "$publishDir\NexaPlay.exe"))
$embeddedIcon.ToBitmap().Save((Join-Path $env:TEMP "NexaPlay-embedded-icon.png"))
Invoke-Item (Join-Path $env:TEMP "NexaPlay-embedded-icon.png")
```

Pastikan preview menampilkan logo terbaru. Jika masih logo lama, jangan lanjut signing; clean `bin`/`obj` lalu publish ulang.

### 6. Sign hasil publish

Jalankan setelah publish dan verifikasi file, tetapi sebelum compile Inno Setup:

```powershell
& ".\release\sign-build.ps1"
```

Script ini menandatangani file hasil publish dan memverifikasi `NexaPlay.exe`. Script tidak menjalankan publish ulang. Jika publish dijalankan lagi setelah tahap ini, ulangi signing karena file hasil publish telah diganti.

Prasyarat signing:

- Windows SDK dengan `signtool.exe` x64;
- `release\nexaplay.pfx` tersedia secara lokal;
- sertifikat masih valid untuk code signing;
- koneksi ke timestamp server tersedia.

`nexaplay.pfx` dan password-nya tidak boleh di-commit ke repository.

### 7. Build installer Inno Setup

Compile file:

`release\NexaPlaySetup.iss`

Jika `ISCC.exe` sudah ada:

```powershell
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" ".\release\NexaPlaySetup.iss"
```

Output installer default:

```text
release\output\NexaPlay-Setup.exe
```

### 8. Sign installer final

Jalankan hanya setelah `NexaPlay-Setup.exe` selesai dibuat:

```powershell
& ".\release\sign-installer.ps1"
```

Jangan compile ulang Inno Setup setelah tahap ini. Compile ulang akan mengganti installer yang sudah ditandatangani dan signing harus diulang.

### 9. Verifikasi signature

Kedua script signing sudah menjalankan `signtool verify`. Pemeriksaan tambahan dapat dilakukan dengan:

```powershell
Get-AuthenticodeSignature `
  ".\bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\NexaPlay.exe" |
  Format-List Status, StatusMessage, SignerCertificate

Get-AuthenticodeSignature `
  ".\release\output\NexaPlay-Setup.exe" |
  Format-List Status, StatusMessage, SignerCertificate
```

Pastikan status signature valid sebelum upload.

### 10. Upload installer ke GitHub Release

Buat release/tag:

```text
v1.1.0
```

Upload asset:

```text
NexaPlay-Setup.exe
```

Contoh URL asset final:

```text
https://github.com/adii83/NexaPlay/releases/download/v1.1.0/NexaPlay-Setup.exe
```

### 11. Generate manifest final

Setelah installer final yang sudah ditandatangani di-upload, baru generate manifest:

```powershell
.\release\Generate-UpdateManifest.ps1 `
  -Version 1.1.0 `
  -InstallerPath "output\NexaPlay-Setup.exe" `
  -InstallerUrl "https://github.com/adii83/NexaPlay/releases/download/v1.1.0/NexaPlay-Setup.exe"
```

Script ini akan:

- hitung SHA-256 installer
- generate file:
  `release\update-stable.generated.json`

### 12. Commit manifest ke repo

`releaseNotes` harus berupa array string: satu poin per elemen. Jangan menempel
seluruh catatan Markdown sebagai string dengan baris baru mentah; itu JSON tidak
valid. Aplikasi sudah memberi bullet pada setiap elemen, sehingga awalan `-`
tidak perlu ditulis. Gunakan generator dengan `-ReleaseNotes @("Poin pertama.",
"Poin kedua.")` agar tanda kutip/newline di-escape oleh serializer.

`mandatory` harus boolean `false`/`true`, bukan string. Pada implementasi saat
ini, `true` mengubah label Settings menjadi "Update wajib tersedia"; dialog
startup/Settings tetap memiliki "Nanti". Flag tersebut belum memblokir penggunaan
versi lama dan tidak mengunduh/memasang otomatis. Default `false` tetap digunakan
untuk pembaruan biasa; enforcement update wajib memerlukan implementasi tersendiri.

Salin isi `update-stable.generated.json` ke:

`NexaPlay/release/update-stable.json`

Lalu commit ke branch `main`.

Manifest yang aktif dibaca app adalah:

```text
https://raw.githubusercontent.com/adii83/NexaPlay/main/NexaPlay/release/update-stable.json
```

### 13. Efek ke user

Pengguna 1.0.6 mendeteksi pembaruan setelah manifest publik menunjuk ke installer
1.1.0 yang sudah tersedia. Aplikasi 1.1.0 tidak menawarkan versi yang sama sebagai
pembaruan. Jangan menaikkan manifest aktif sebelum installer final siap.

## Checklist Rilis Update Berikutnya

Contoh setelah rilis fitur ini: user sudah punya `1.1.0`, lalu Anda ingin merilis
perbaikan `1.1.1`. Ulangi langkah penyalinan seed jika master katalog berubah.

### 1. Naikkan versi app ke `1.1.1`

- `AppConstants.AppVersion` -> `1.1.1`
- `NexaPlaySetup.iss` -> `1.1.1`

### 2. Publish dan verifikasi app

```powershell
dotnet publish .\NexaPlay.csproj -c Release -p:Platform=x64 -r win-x64 --self-contained true
```

Verifikasi file wajib dan hash seed di folder publish seperti pada checklist di atas.

### 3. Sign hasil publish

```powershell
& ".\release\sign-build.ps1"
```

### 4. Build installer

```powershell
& "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" ".\release\NexaPlaySetup.iss"
```

### 5. Sign dan verifikasi installer

```powershell
& ".\release\sign-installer.ps1"

Get-AuthenticodeSignature ".\release\output\NexaPlay-Setup.exe" |
  Format-List Status, StatusMessage, SignerCertificate
```

### 6. Upload installer ke GitHub Release `v1.1.1`

Upload asset final yang sudah ditandatangani:

```text
NexaPlay-Setup.exe
```

### 7. Generate manifest `1.1.1`

Hitung manifest hanya dari installer final yang sudah ditandatangani:

```powershell
.\release\Generate-UpdateManifest.ps1 `
  -Version 1.1.1 `
  -InstallerPath "output\NexaPlay-Setup.exe" `
  -InstallerUrl "https://github.com/adii83/NexaPlay/releases/download/v1.1.1/NexaPlay-Setup.exe"
```

### 8. Commit manifest baru ke `main`

Setelah `update-stable.json` di branch `main` berubah ke `1.1.1`, maka:

- app user yang masih `1.1.0` akan mendeteksi update
- dialog update akan muncul
- app akan download installer `1.1.1`

## Kapan Manifest Diupdate?

Jawaban singkatnya:

- **Upload installer ke GitHub Release dulu**
- **baru update manifest**

Jangan dibalik.

Urutan yang aman:

1. publish app
2. sign hasil publish
3. build `setup.exe`
4. sign dan verifikasi `setup.exe`
5. upload `setup.exe` final ke GitHub Release
6. pastikan URL asset benar-benar hidup
7. generate manifest final dari installer yang sudah ditandatangani
8. commit `update-stable.json`

## Cara Menahan Dialog Update Sementara

Kalau Anda belum siap menampilkan update ke user:

- jangan naikkan field `version` di `update-stable.json`
- biarkan sama dengan versi app yang sedang live

Contoh:

- app live = `1.0.6`
- manifest = `1.0.6`

Maka dialog update tidak akan muncul.

## Sertifikat Self-Signed dan Unknown Publisher

File `nexaplay.cer` yang berasal dari sertifikat self-signed hanya dipercaya pada komputer yang memasang sertifikat tersebut ke certificate store yang sesuai. Dampaknya:

- komputer yang sudah memercayai sertifikat dapat menampilkan publisher dari signature;
- komputer lain yang belum memasangnya masih dapat menampilkan `Unknown Publisher` atau peringatan certificate chain;
- Microsoft SmartScreen tetap dapat menampilkan `Windows protected your PC` karena reputasi file/certificate terpisah dari validitas signature;
- distribusi publik tanpa instalasi `.cer` manual memerlukan sertifikat code-signing dari CA tepercaya.

Jangan membuat installer yang otomatis memasang sertifikat self-signed ke `Trusted Root Certification Authorities`. Perubahan trust root harus dilakukan secara sadar oleh pemilik komputer atau administrator. Jangan commit `nexaplay.pfx`, file private key, atau password certificate.

## Troubleshooting

### Dialog update muncul padahal belum siap

Penyebab paling umum:

- `update-stable.json` sudah berisi versi lebih tinggi
- atau cache lokal update masih menyimpan hasil check lama

File cache lokal:

```text
%LOCALAPPDATA%\NexaPlay\app_update_state.json
```

Kalau perlu, hapus file itu lalu restart app.

### Setelah install muncul error jaringan

Pastikan Anda memakai installer yang dibangun dari publish release terbaru.

Jangan hanya compile ulang `.iss` kalau folder publish lama belum diperbarui.

Urutan aman:

1. `dotnet publish`
2. compile `Inno Setup`
3. uninstall build lama
4. install build baru

### Logo SVG tidak ikut

Sekarang `Assets/logo.svg` dan `Assets/logo_text.svg` sudah dipaksa ikut ke output publish.

Kalau logo tetap hilang:

- cek folder publish
- cek installer dibangun dari publish terbaru
- reinstall dari installer terbaru

### Icon desktop/taskbar tidak berubah

Sekarang icon exe, shortcut desktop, Start Menu, dan wizard installer memakai:

```text
Assets\Icons\app.ico
```

Kalau source icon PNG berubah, urutan refresh yang aman:

1. ganti `Assets\Icons\logo.png`
2. jalankan:

```powershell
.\release\Generate-AppIcon.ps1
```

3. publish ulang app
4. compile ulang `NexaPlaySetup.iss`
5. uninstall build lama
6. install ulang build baru

## Catatan Tambahan

- Runtime manifest update dibaca dari repo `adii83/NexaPlay`, bukan repo lain.
- Silent arguments update saat ini:
  kosong, karena updater sekarang membuka installer biasa agar user melanjutkan pemasangan manual
- File `release\update-stable.generated.json` hanya artefak bantu, tidak perlu disimpan permanen di repo.

## Signing retry dan melanjutkan proses (2026-10-27)

sign-build.ps1 melewati file yang sudah lolos SignTool verify /pa /tw: signature dan timestamp valid.
File yang belum valid dicoba maksimal tiga kali dengan jeda dua detik; setiap hasil sign wajib diverifikasi.
Error ASN.1/SignerSign tidak otomatis berarti password PFX salah. Periksa output SignTool dan hasil percobaan ulang.

Dari folder project NexaPlay, lanjutkan seluruh signing hasil publish:

```powershell
.\release\sign-build.ps1
```

Untuk satu file atau mengubah jumlah percobaan:

```powershell
.\release\sign-build.ps1 -OnlyFiles System.Management.dll
.\release\sign-build.ps1 -MaxAttempts 5
```

Gunakan -ForceResign hanya ketika sengaja ingin mengganti signature yang sudah valid.
Script tidak melakukan publish ulang. Setelah signing selesai, lanjut compile installer, sign installer,
lalu hitung SHA-256 installer final seperti urutan rilis di atas.

Verifikasi policy tanpa private key atau akses jaringan:

```powershell
powershell -NoProfile -File ..\NexaPlay.SelfCheck\SigningChecks.ps1
```
