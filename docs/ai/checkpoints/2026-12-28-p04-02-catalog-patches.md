# P04-02 — Manifest dan patch katalog

Tanggal 28 Desember 2026, worktree `NexaPlay-Rust`, branch
`codex/nexaplay-rust-migration`.

## Perubahan

- Menambahkan `catalog_update` runtime dengan parser manifest dan patch versi
  1/2 yang menolak schema, path relatif, ukuran, SHA-256, versi duplikat,
  konflik ID, tier dan bentuk JSON yang invalid.
- Chain manifest harus lengkap dari versi lokal hingga `latest_version`.
- `CatalogStore::apply_patch` menerapkan upsert/delete dan update metadata versi
  dalam satu transaksi SQLite. Kegagalan trigger simulasi membuktikan versi dan
  baris sebelumnya tetap utuh setelah update terinterupsi.
- Verifikasi digest patch memakai SHA-256 dan tidak menyentuh seed sumber.

## Verifikasi

```text
cargo fmt --all
cargo test -p nexaplay-runtime --locked   # 17 passed
cargo clippy -p nexaplay-runtime --all-targets --locked -- -D warnings
```

Downloader manifest dan feed bersama tetap menjadi P04-03.
