# P08-03 dan P09-01 — 30 Desember 2026

Worktree NexaPlay-Rust, branch `codex/nexaplay-rust-migration`.
Melengkapi [pengujian operasi pada profil sementara](2026-12-30-p08-p09-operations.md).
Target batch ini adalah komunikasi helper dan verifikasi paket.
Tidak ada pemasangan plugin, perubahan Steam atau Defender, aktivasi akun,
pemanggilan skrip paket atau pemuatan DLL dari rilis.

## P08-03

[Helper Windows](../../../crates/nexaplay-helper/src/session.rs) mempunyai dua
proses dari executable yang sama. Parent menolak token elevated. Windows
menjalankan child melalui `runas` atas persetujuan UAC. Child memeriksa
token sendiri dan hanya menerima satu operasi pemeriksaan izin. Protokol
tidak menyediakan perintah shell, akses file, perubahan sistem, maupun
parameter dari WebView. Helper belum dikemas bersama installer.

- Pipe lokal satu instance memakai nama acak 256 bit dan menolak klien
  jaringan. Mode SECURITY_ANONYMOUS membatasi impersonasi. Parent membandingkan
  PID klien dengan handle proses dari peluncuran. Child memeriksa PID server,
  waktu pembuatan, citra proses, SID pengguna dan status token parent.
  Akun admin yang berbeda dari akun pemanggil ditolak.
- Handshake versi 1 memakai challenge terpisah 256 bit setelah pemeriksaan
  identitas OS. Frame JSON dibatasi 1 KiB dengan panjang u16 big endian.
  Batas sesi 6 detik berlaku setelah dialog UAC. Kode Windows 1223 dipetakan
  ke exit 3, kegagalan protokol ke exit 2.
- Pengujian host Windows dari proses medium integrity dengan `--probe`
  menghasilkan `progress=50`, `elevated=true cancelled=false` dan exit 0.
  Jalur lokal `--local` dan `--cancel` mengonfirmasi kedua hasil dengan
  `elevated=false`. Penolakan UAC dicakup adapter pada tes runtime.
  Dialog penolakan nyata tidak diuji.
- Tes native meliputi PID keliru, waktu mulai keliru, handle klien berbeda,
  koneksi putus, challenge berbeda, versi salah, permintaan asing dan panjang
  berlebih. Untuk membedakan kematian proses dari EOF, tes menghentikan
  proses Windows yang dipantau sambil mempertahankan kanal dupleks terbuka.
  Probe lease lama lulus cancel, crash, disconnect, timeout dan finish.

## P09-01

[Verifier resmi](../../../crates/nexaplay-runtime/src/operations/plugin/official.rs)
membaca endpoint GitHub tetap yang sama dengan PluginPackageSource.
Pemeriksaan dijalankan secara eksplisit pada profil sementara. Simulator UI
tetap memakai fixture. Pin script mengikuti PluginMaintenanceProcess.cs dan
tidak dapat ditukar dengan pin fixture. Klien HTTPS hanya menerima pengalihan
aset ke host distribusi GitHub yang terdaftar. Metadata, manifest dan ZIP
masing-masing dibatasi 512 KiB, 1 MiB dan 64 MiB. Versi rilis stabil dan
digest GitHub untuk kedua aset diwajibkan. Aset tanpa digest ditolak.

Rilis publik [1.0.2](https://github.com/adii83/steam-component/releases/tag/1.0.2)
lulus verifikasi 14 anggota. Pemeriksaan kedua memvalidasi ulang metadata,
manifest dan semua byte dari cache dengan hasil `reused=true`.

| Objek | SHA-256 |
| --- | --- |
| components-manifest.json | `1c5ecdec5d165467a1f58305b771cf729a0f0c75ec506b68f0299ad4674722e5` |
| steam-components.zip | `ae1563dfe7772e46a6e7454864230f0245a7ba9f51c6e12b5e657bd894b7303f` |
| Deploy-Local.ps1 | `b2c9dde14c116ad3749381310107ce49116cb7ae097cb2ee6781ab8842cac15b` |

Kandidat disimpan terpisah sebelum pengunduhan ZIP. Transaksi baru mengganti
cache resmi sesudah seluruh validasi lolos. Tes negatif memeriksa rilis draft,
prerelease, nama atau asal aset salah, duplikasi, ketidakcocokan pin, pembatalan,
arsip rusak dan perlindungan paket sebelumnya. Profil sementara dihapus
setelah probe. Verifikasi hash tidak menyatakan bahwa kode paket aman dijalankan.

## Reproduksi

```powershell
cargo test --locked -p nexaplay-helper
cargo clippy --locked -p nexaplay-helper --all-targets -- -D warnings
cargo build --locked -p nexaplay-helper
./target/debug/nexaplay-helper.exe --local
./target/debug/nexaplay-helper.exe --cancel
./target/debug/nexaplay-helper.exe --probe
cargo build --locked -p nexaplay-runtime --example operation_helper
python tools/p08/helper.py
cargo run --locked -p nexaplay-runtime --example plugin_verify
./tools/migration.ps1 Parity
./tools/migration.ps1 Check
python tools/check_migration_roadmap.py
graphify update .
git diff --check
```

rust-anything 5.2.0 menganalisis empat salinan C# di `target/p08-p09-baseline`.
NativeOperationProcess, NativeOperationWorker, PluginMaintenanceProcess dan
PluginPackage menghasilkan 0 ekspor yang dapat dijembatani, tanpa kesalahan
parsing. Bukti untuk unit asinkron dan Win32 berasal dari tes native, corpus
P00 serta probe Windows dan GitHub. Tidak ada klaim gate FFI untuk unit ini.

## Regresi

Parity memverifikasi 326 kasus C# acuan. Tes workspace dengan seluruh fitur
mencakup 64 tes runtime, 13 tes desktop, 4 tes helper termasuk proses uji,
6 tes profil dan 6 tes core. Svelte melaporkan 0 error dan 0 warning.

Probe Release WebView2 dengan fitur `lifecycle-probe` dibuat mengikuti
[langkah P09](2026-12-30-p08-p09-operations.md#reproduksi). Untuk menjaga
bukti awal, salinan binary bernama `target/release/p09-final-probe.exe`.
Harness `tools/p09/smoke.py` dan `tools/p09/regression.py` memakai nama ini
dan subfolder bukti `2026-12-30-p09-final` selama pengujian.

- [P09](assets/2026-12-30-p09-final/native.json) meliputi startup, opsi plugin,
  restore, kesehatan, Add, Remove, Restart, refresh daftar, penolakan arsip
  rusak, operasi bersamaan dan pembatalan.
- [P07](assets/2026-12-30-p09-final/p07/native.json) mencakup paket akun
  uji, penolakan pilihan usang, timeout dan pengalihan.
- [P06](assets/2026-12-30-p09-final/p06/native.json) dan
  [P05](assets/2026-12-30-p09-final/p06/p05/native.json) lulus pada binary
  probe yang sama. Data mencakup 18.936 game. Build bersamaan selama uji,
  sehingga hasil waktu respons tidak digunakan untuk menilai anggaran performa.

Build Release biasa melalui `./tools/migration.ps1 BuildRelease` berhasil.
SHA-256 executable `47d302e9de3bf76954e327ab37b5ce50e3adcf2036c7418492001454f8c4da45`.
Parity, Check, format, Clippy, validasi roadmap dan diff Git lulus.
Graphify memperbarui graph menjadi 7.073 node. Roadmap v1.3.1 menutup
P08 6/6 dan P09 7/7 dengan total 67/97. P10 belum dimulai.
