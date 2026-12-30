# P05 — Home, Library dan halaman detail

29 Desember 2026, Windows x64, worktree `NexaPlay-Rust`, branch
`codex/nexaplay-rust-migration`. [Roadmap](../reference/rust-migration-roadmap.html#P05).
Prasyarat P04 lulus 6/6. Acuan perilaku berasal dari ViewModel WinUI,
BypassListingIndex, AddGameService, BypassGamesDataService, GameAvailabilityRules,
BypassTutorialVideoService dan GameOperationFeedback.

## Perubahan dan bukti

| ID | Implementasi dan pengujian |
| --- | --- |
| P05-01 | [Home](../../../desktop/src/HomePanel.svelte) membaca snapshot lokal dan memulai pembaruan bersama setelah render. Popular mengikuti urutan ID, melewati metadata yang tidak tersedia dan bisa ditambah per kelompok. Recent maksimal 12. Hero memilih entri pertama dengan gambar. Pengayaan setelah render membaca override dan hero tersimpan berukuran terbatas. Uji memastikan kartu tidak memicu permintaan jaringan detail. |
| P05-02 | [Library](../../../crates/nexaplay-runtime/src/catalog/browse/library.rs) membaca file tingkat teratas di `config/stplug-in` dan `config/lua` di bawah `steam-fixture` dan `plugin-fixture/suspended-lua`. Urutan waktu modifikasi lalu pembuatan terbaru, dedup AppID, metadata batch, pencarian nama/AppID, 10 per halaman. Nama tanpa metadata menjadi App diikuti ID. File .lua.disabled dihitung untuk status terpasang di detail saja. Manifest Steam di luar koleksi tidak menambah anggota. Flag uji `steam-fixture/applied/<id>.flag` mewakili fix aktif. |
| P05-03 | [Detail](../../../desktop/src/DetailPanel.svelte) menampilkan metadata lokal, status dan pilihan terlebih dahulu. `details` opsional di `config/catalog-sources.json` adalah URL dasar direktori berkas AppID.json. Pembacaan memakai cache P04. [Proyeksi media](../../../crates/nexaplay-runtime/src/catalog/browse/media.rs) menyaring field dan host. Uji menahan respons pertama, membuka game lain, menjalankan fallback 404, memilih screenshot dan memutar MP4 lokal tanpa suara. |
| P05-04 | [Indeks](../../../crates/nexaplay-runtime/src/catalog/browse.rs) memakai generation SQLite, data ringan dan lookup metadata per halaman. Urutan alfabetis, tier, kategori termasuk Denuvo, pihak ketiga dan Steam Sharing, urutan harian akun, serta pencarian dinormalisasi. Jalur detail memprioritaskan AppID langsung, target lalu Sharing. Pemilihan eksplisit memakai generation, posisi sumber dan AppID. Uji menolak ID tertukar atau generation kedaluwarsa. Baris akun mentah tetap di backend. |
| P05-05 | [Shell](../../../desktop/src/App.svelte) menyimpan fokus dan scroll per posisi riwayat. Filter, halaman dan pencarian tetap pada panel asal. Pindah panel membatalkan timer dan menolak hasil lama. Pemanggil yang pergi tidak menghentikan unduhan cache yang dipakai bersama. Video dihentikan dan sumbernya dilepas, iframe dibongkar. Uji memakai Enter, Alt+Left, Back dan emulasi ukuran/DPI WebView2. |
| P05-06 | Pemilihan video dari snapshot lokal opsional `config/tutorials.json` menurut byAppId, byCategory, default dan fallback acuan. Pemutar baru dibuat setelah klik. Panduan akun dan Sharing memakai kategori pilihan. [Pesan bersama](../../../desktop/src/browse.svelte.ts) menyediakan GameOperationFeedback.RestartSteamSuccess. [Pemilihan pesan gagal Rust](../../../crates/nexaplay-core/src/feedback.rs) diuji terhadap C#. Tombol operasi tahap berikutnya nonaktif. |

## Parity C# dan Rust

rust-anything 5.2.0 menemukan 8 unit ViewModels, 7 caution, 1 ready,
1 parse error dan 0 UI terdeteksi. Alur instance, Task dan UI diuji lewat
[tes runtime](../../../crates/nexaplay-runtime/src/catalog/browse/tests.rs)
serta [smoke WebView2](../../../tools/p05/smoke.py). Pemeriksaan CLI terpisah
memakai salinan GameOperationFeedback.cs dalam `.private/p05/leaf` dengan
Leaf.csproj net8.0, ImplicitUsings dan Nullable aktif, Compile Remove
`rust/**/*.cs`. Ikuti [pola P02](../reference/P02_CORE_RUNTIME.md) dengan
`bridge GameOperationFeedback.cs --end-state scaffold --name feedback-rs`
dan [24 masukan tambahan](assets/2026-12-29-p05/inputs.jsonl) dari SelfCheck,
kasus tanpa detail dan fase steam-cache. Adapter port.rs sementara memanggil
`Ok(feedback::failure_message(detail.as_deref(), phase.as_deref()).to_owned())`
dari salinan modul produksi. Format scaffold sebelum gate.

- Diff exact dan gate lulus **224/224**. [24 hasil C#](assets/2026-12-29-p05/feedback.jsonl)
  diputar ulang di tes workspace. Fuzz held-out C# tidak didukung.
- Bench dispatcher JSON sementara 29.664 ns per panggilan dibanding 6.592 ns
  pada acuan, 4,5 kali lebih lambat. Dispatcher dan DLL .NET tidak dikirim
  dalam client. Angka ini tidak mengukur pemanggilan Rust langsung.
- Parity juga memverifikasi integritas 326 kasus beku P00, SHA-256
  `c19792e43b3a16fc2435150979bdfd72eda3d3846b6f3274517bbdb44e470160`.

## Cara menguji

Dari root migrasi dengan Rust, Node, WebView2, Python Playwright dan FFmpeg.

```powershell
$env:Path = "$HOME/.cargo/bin;$env:Path"
.\tools\migration.ps1 Parity
.\tools\migration.ps1 Check
cargo clippy --locked -p nexaplay-migration --all-targets -- -D warnings
python -m unittest discover -s tools/p03 -v
.\tools\migration.ps1 BuildDebug
Push-Location desktop
try {
    npm.cmd run tauri -- build --no-bundle --features lifecycle-probe -- --locked
    if ($LASTEXITCODE) { throw 'Build probe gagal' }
    Copy-Item ../target/release/nexaplay-migration.exe ../target/release/p05-probe.exe
} finally { Pop-Location }
.\tools\migration.ps1 BuildRelease
python tools/p05/smoke.py
python tools/check_migration_roadmap.py
graphify update .
git diff --check
```

## Hasil verifikasi

- P05-01 sampai P05-06 lulus. Roadmap v1.2.9 menjadi 43/97 tugas dan 35/89
  butir port dan fondasi. Berikutnya P06-01, identitas perangkat dan kontrak
  Supabase memakai fixture sintetis.
- Build normal Debug dan Release, Svelte tanpa error atau peringatan, format,
  Clippy workspace semua fitur dan desktop normal lulus. 57 tes Rust lulus
  (6 core, 13 desktop, 6 profile, 32 runtime), ditambah 5 tes isolasi Python.
- [Hasil WebView2](assets/2026-12-29-p05/native.json) menunjukkan 12 Recent
  dan Popular 20, 10, 30, 40. Tiga game Library unik dengan satu fix aktif.
  Dua entri Denuvo bernomor 10 tetap terpisah. Memilih Beta membuka Beta.
  MP4 bergerak setelah klik. Saat beralih ke tutorial, video berhenti dan
  sumber dilepas. Pemutar tutorial memuat halaman pengganti lokal. Kembali
  menutup panel. Regresi Games memeriksa 40 kartu dari 18.936 game, filter,
  retry, paging, posisi scroll, fokus dan penolakan hasil lama.
- Uji saat kompilasi sempat melewati timeout awal enam detik. Pengulangan
  sesudah kompilasi selesai lulus dengan timeout yang sama. WebView2 sempat
  kembali ke skala monitor 125% setelah emulasi 200%. Probe memeriksa dan
  bila perlu memasang ulang skala sebelum menilai tiap layar pada 800×560
  (125%), 720×540 (150%) dan 360×480 (200%). Ini pengujian emulasi.
- SHA-256 Release normal `cc6e03bfdd83447cc549eb8445cb81b73adab63b1abc46dab4879c1d2eb675e2`.
  Probe `1ca042912a33db2bc2384913795881ffe297bb97e02356f2abffb7d314a33c06`.
  Rekaman CLI lokal 224 kasus `9ac012b6fde875c706df49bf264e0e776ba08dbee234e35cf2b15230743ccd7c`.

[Tampilan Home](assets/2026-12-29-p05/home.png) ·
[Games](assets/2026-12-29-p05/games.png) ·
[Detail dasar](assets/2026-12-29-p05/game-detail.png) ·
[Library](assets/2026-12-29-p05/library.png) ·
[Bypass](assets/2026-12-29-p05/bypass.png) ·
[Detail Bypass](assets/2026-12-29-p05/detail.png) ·
[Ukuran kecil](assets/2026-12-29-p05/detail-small.png)

## Batas verifikasi

Pengujian memakai profil sementara, salinan seed, logo lokal pengganti poster,
feed dan detail HTTP loopback, serta respons media yang dicegat Playwright.
Koneksi YouTube dan CDN sebenarnya, format streaming HLS/DASH, layanan produksi,
akun, Steam dan data harian tidak diuji. Dukungan pemutaran mengikuti codec
WebView2. Tanpa sumber feed dan tanpa snapshot, Home menawarkan navigasi ke
Games. Pengujian ini tidak mengulang anggaran memori P03. Windows 10 1809 x64
bersih dan WebView2 offline tetap dijadwalkan di P10-08 dan P12-03.
