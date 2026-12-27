# P02 selesai — 27 Desember 2026

## Ringkasan

P02-01 sampai P02-07 selesai pada worktree Rust branch
`codex/nexaplay-rust-migration`. Implementasi memakai tiga crate baru.

- `nexaplay-core` berisi aturan katalog, availability, kategori, normalisasi
  pencarian, identity sharing, typed selection dan trait listing.
- `nexaplay-runtime` meminjam Tokio handle milik Tauri. Executor memiliki
  admission bounded, semaphore blocking terbatas, JobId, progress bounded,
  cooperative cancellation dan pemeriksaan hasil stale pada `Page::accept`.
- `nexaplay-profile` menulis layout dan preferences schema 1 secara atomic.
  Data rusak dipindahkan ke backup, schema baru, ukuran berlebih, lock sibuk dan
  path redirected ditolak tanpa menimpa sumber. Log lifecycle memuat event typed
  tanpa payload atau path.
- Main Tauri mendaftarkan executor dan snapshot domain kosong. Tidak ada command
  fitur atau provider produksi yang ditambahkan.

## Parity dan gate

Oracle immutable `contracts-v2.jsonl` tetap SHA-256
`c19792e43b3a16fc2435150979bdfd72eda3d3846b6f3274517bbdb44e470160`.
Harness Rust menjalankan 278 case owner P02 serta 4 case identity supplementary.
Hasil struktural cocok untuk kategori, availability, protection, next-step,
normalisasi, fix/game projections dan identity. Null, ordering, duplicate
selection, invalid UTF-16, casing, origin dan error projection diuji.

Leaf `SteamSharingCategories.IsSteamCategory` direkam ulang dari acuan C# pada
233 case. `rust-anything diff` exact 233/233 dan `gate` lulus. CLI mencatat
bridge call lebih lambat karena overhead lintas proses. Itu tidak dipakai sebagai
klaim performa fungsi Rust dan scaffold C# hanya berada di direktori private.

Perintah lulus

- `python tools/check_migration_roadmap.py`
- `.	oolsmigration.ps1 Parity`
- `.	oolsmigration.ps1 Check`
- `.	oolsmigration.ps1 BuildDebug`
- `.	oolsmigration.ps1 BuildRelease`
- `rust-anything build/diff/bench/gate` pada leaf private
- `agent-desktop` Release smoke Home → Games → Kembali → Close

Check melaporkan frontend tanpa diagnostic, format, workspace test dan Clippy
tanpa warning. Uji runtime mencakup SQLite, hash, directory scan, gzip
decompression, queue saturation, cancellation before dispatch, cancellation
inside worker, stale result, atomic recovery, unknown schema, oversize and log
redaction. Hash data harian migration tetap sama dalam catatan isolasi P01.

## Batas verifikasi

Uji dilakukan pada Windows 11 x64 build 26300 dengan Rust 1.100.1 MSVC,
Node 24.15.0, .NET SDK 10.0.404, Tauri 2.13.1 dan agent-desktop 1.3.1.
Windows 10 1809 x64 build 17763, WebView2 offline, installer bersih, provider,
Steam, kredensial dan data produksi belum digunakan. Kewajiban itu tetap pada
P10-08 dan P12-03 sesuai keputusan pengguna.

Corpus dan log sanitized berada di
[assets P02](assets/2026-12-27-p02/). `verification.json` mencatat versi,
jumlah case, hash, test list, permission normal dan batas host. Tidak ada
scaffold, DLL, credential atau path private yang disimpan pada repository.
