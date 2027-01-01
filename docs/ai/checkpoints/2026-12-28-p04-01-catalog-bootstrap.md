# P04-01 — Bootstrap dan recovery seed katalog

Tanggal 28 Desember 2026, worktree `NexaPlay-Rust`, branch
`codex/nexaplay-rust-migration`.

## Perubahan

- `CatalogStore::open` memvalidasi runtime yang sudah ada. Runtime korup atau
  berschema tidak valid diarsipkan sebagai `catalog.corrupt.<timestamp>...sqlite`
  sebelum seed dipublish ulang.
- Seed dipindahkan melalui temporary file yang di-flush dan divalidasi dengan
  `PRAGMA quick_check`, schema, metadata versi dan keberadaan baris `games`
  sebelum publish atomik.
- Schema runtime tetap additive untuk kolom flag dan tabel override.
- Ditambahkan tes runtime korup yang diarsipkan, seed kosong yang ditolak tanpa
  publish, seed corrupt, schema invalid dan copy seed tanpa mutasi sumber.

## Verifikasi

```text
cargo fmt --all
cargo test -p nexaplay-runtime --locked   # 14 passed
cargo test --workspace --all-features --locked
cargo clippy --workspace --all-targets --all-features --locked -- -D warnings
```

P04-01 selesai. Task berikutnya adalah P04-02, dengan tetap memakai copy,
profile migrasi dan fixture terisolasi.
