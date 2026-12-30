# Uji Games P03

Jalankan dari root worktree Rust pada Windows x64 dengan toolchain migrasi,
Python 3.12, psutil dan Playwright. Siapkan seed distribusi lokal yang sama
dengan P00. Semua pengukuran memakai copy. Jalankan satu per satu saat host
tidak sedang membangun proyek lain. Profil uji terpisah memungkinkan aplikasi harian tetap terbuka.

```powershell
$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"
$assets = 'docs/ai/checkpoints/assets/2026-12-28-p03'
.\tools\migration.ps1 Parity
.\tools\migration.ps1 Check
.\tools\migration.ps1 BuildDebug
Push-Location desktop
try {
    npm.cmd run tauri -- build --no-bundle --features lifecycle-probe -- --locked
    if ($LASTEXITCODE) { throw 'Build probe gagal' }
    Copy-Item ../target/release/nexaplay-migration.exe ../target/release/p03-probe.exe
} finally { Pop-Location }
.\tools\migration.ps1 BuildRelease
cargo run --release --locked -p nexaplay-runtime --example catalog_probe -- NexaPlay/data/catalog/catalog_seed.sqlite | Set-Content -Encoding ascii "$assets/query.json"
python tools/p03/fts_probe.py | Set-Content -Encoding ascii "$assets/fts.json"
python tools/p03/measure.py
python tools/p03/ram.py
python tools/p03/games_ui.py
python tools/p03/verify.py
```

- Build normal terakhir mengembalikan executable utama tanpa fitur probe.
  Skrip UI seri awal memakai salinan build khusus `p03-probe.exe`. Jangan menyalin build normal ke nama itu.
- Perintah di atas menulis ulang bukti P03. Simpan run eksploratif di
  `.private` atau ubah folder hasil untuk checkpoint baru. Jangan mengubah P00.
- `measure.py` membuat fixture di `.private/p03/poster-seed.sqlite` sekali
  dengan logo PNG P00 untuk poster nonkosong. Tiap proses memiliki profil
  baru di Temp. Lima cold tanpa DB runtime, lima warm dengan DB disalin lebih
  dulu, tanpa flush cache OS. Sampel seluruh pohon proses setiap sekitar
  100 ms sampai tiga detik setelah poster terlihat siap dan dua frame berlalu.
  Probe membuka Games langsung. Baseline WinUI membuka Home.
- `ram.py` mengukur satu shell kosong dan tiga variasi WebView2 secara
  terpisah. Opsi ini hanya untuk diagnosis. Aplikasi normal dan pengukuran resmi
  tetap memakai target Normal selama jendela aktif.
- `games_ui.py` memakai CDP loopback hanya untuk proses uji tersendiri.
  Uji ini mengamati permintaan, menunda satu hasil dan menyuntikkan satu
  kegagalan. Screenshot dan frame interval berasal dari WebView2. Viewport
  tambahan memakai emulasi skala. Tidak ada flag CDP pada build normal.
- `verify.py` membaca ulang bukti tersimpan dan membandingkannya dengan P00.
  Kode keluar 1 bila ada syarat yang gagal. Periksa juga hasil interaksi
  dan screenshot. Kelulusan numerik sendiri belum menutup seluruh P03.


## Uji terpisah saat aplikasi lain terbuka

Untuk mengulang pengukuran pada binary dan fixture yang sama dengan ui.json,
gunakan perintah berikut sesudah menyiapkan p03-probe.exe. Bukti seri awal
dan baseline P00 tetap tersimpan.

```powershell
python -m unittest discover -s tools/p03 -v
python tools/p03/measure.py --isolated
python tools/p03/ram.py --isolated
python tools/p03/verify.py --isolated
```

- `measure.py --isolated` memeriksa identitas binary, waktu pembuatan, PID yang
  sudah ada sebelum peluncuran, serta direktori profil sementara setiap proses
  WebView2 di pohon uji. Jika ada proses asing, pengukuran berhenti. Perintah ini
  menulis `ui-isolated.json` berisi lima cold dan lima warm. Data aplikasi lain
  terbatas pada jumlah WebView2 sebelum tes dan statistik CPU/RAM sistem.
- `ram.py --isolated` menulis `ram-isolated.json`. Bandingkan shell kosong,
  Games default dan dua percobaan mode perangkat dengan memori terbatas.
  Flag hanya berlaku pada proses uji. Hasil diagnostik tidak masuk seri resmi.
- `verify.py --isolated` membandingkan hash binary dan fixture dengan seri awal,
  memeriksa jumlah RSS per peran dan menerapkan ambang RSS P00. Jika binary
  sengaja berubah, simpan bukti lama dan buat ulang seri standar pada build baru.
- RSS menghitung memori fisik yang dipetakan setiap proses. Halaman bersama
  bisa dihitung lebih dari sekali. USS hanya menghitung halaman yang unik bagi
  masing-masing proses. Puncak RSS dan USS dihitung terpisah. USS digunakan
  untuk diagnosis. P00 tetap memakai RSS termasuk semua proses WebView2 milik
  aplikasi. Aplikasi lain masih dapat memengaruhi beban CPU dan tekanan memori.

## Pengujian penggunaan memori WebView2

Bukti khusus batch ini berada di subfolder `webview`. Build khusus memakai
fitur `lifecycle-probe` yang sama. Nama binary berbeda untuk mempertahankan
bukti pengujian terdahulu. Jalankan tiap langkah secara berurutan.

```powershell
$env:PATH = "$env:USERPROFILE\.cargo\bin;$env:PATH"
$assets = 'docs/ai/checkpoints/assets/2026-12-28-p03/webview'
Push-Location desktop
try {
    npm.cmd run tauri -- build --no-bundle --features lifecycle-probe -- --locked
    if ($LASTEXITCODE) { throw 'Build probe gagal' }
    Copy-Item ../target/release/nexaplay-migration.exe ../target/release/p03-memory.exe
} finally { Pop-Location }
.\tools\migration.ps1 BuildRelease
python tools/p03/webview_memory.py active
python tools/p03/webview_memory.py background
python tools/p03/webview_memory.py series
python tools/p03/games_ui.py --memory
cargo run --release --locked -p nexaplay-runtime --example catalog_probe -- NexaPlay/data/catalog/catalog_seed.sqlite | Set-Content -Encoding ascii "$assets/query.json"
python tools/p03/verify.py --memory
```

- `active` membandingkan HTML minimal dan Games. Opsi Low selama aktif dan
  tanpa GPU hanya untuk diagnosis di proses terpisah. Build normal menggunakan
  target Normal selama jendela aktif.
- `background` mengukur tiga kontrol dan tiga run dengan optimasi. Hanya
  jendela milik PID uji yang diminimalkan dan dipulihkan. Tiap fase menunggu
  800 ms, kemudian mengambil 15 sampel sekitar 100 ms sekali. Gunakan median
  per fase, lalu median dari tiga run. Periksa hasil pembacaan kembali
  MemoryUsageTargetLevel di log setelah kembali ke ukuran normal.
- `series` memakai lima cold dan lima warm terisolasi, tanpa flag eksperimen.
  Jangan minimalkan jendela ini. Perhitungan terhadap P00 selalu memakai
  puncak RSS semua proses pada seri ini. Angka saat diminimalkan hanya
  untuk mengevaluasi perubahan perilaku latar belakang.
- `games_ui.py --memory` memeriksa state halaman dan pencarian baru setelah
  tiga siklus minimize/restore. CDP hanya pada proses uji interaksi.
- `verify.py --memory` menguji kecocokan bukti dan ambang P00. Pertahankan
  hasil kegagalan bila RSS melebihi ambang.
- `query-before-appid.json` mengarsipkan pengukuran sebelum optimasi AppID.
  `query.json` berisi pengukuran kode saat ini. Jangan timpa arsip sebelumnya.
- Pada Release normal, periksa jendela NexaPlay Migration milik proses yang
  baru diluncurkan. Minimalkan, pulihkan, lalu tutup. Saring log lifecycle
  di profil `org.nexaplay.migration` menurut PID dan waktu peluncuran.
  [Bukti smoke](../../docs/ai/checkpoints/assets/2026-12-28-p03/webview/release-smoke.json)
  memperlihatkan dua event `memory_target` terkonfirmasi dan exit 0.
