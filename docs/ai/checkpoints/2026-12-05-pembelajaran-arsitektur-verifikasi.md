# Pembelajaran arsitektur dan verifikasi — 5 Desember 2026

Permintaan pengguna: pelajari seluruh proyek terlebih dahulu, terutama backend,
database, frontend dan komponen pendukung. Peta hasil pembelajaran:
[arsitektur menyeluruh](../analysis/2026-12-05-peta-arsitektur-menyeluruh.md).

## Hasil pemeriksaan

| Pemeriksaan | Perintah/metode | Hasil sesi ini |
| --- | --- | --- |
| Client native | MSBuild VS18 `NexaPlay/NexaPlay.csproj /restore /p:Configuration=Debug /p:Platform=x64 /nologo /v:minimal` | Exit 0; output Debug x64 berhasil dibangun. |
| SelfCheck lengkap | `dotnet run --project NexaPlay.SelfCheck/NexaPlay.SelfCheck.csproj --configuration Debug` | Exit 0, final `Self-check passed`. |
| Sharing tambahan | Perintah SelfCheck dengan `--no-build -- --steam-sharing-only` | Exit 0; mencakup SharedAccountPage dan SteamGuardCode yang tidak dipanggil jalur default penuh. |
| Builder | `python -m unittest discover -s tests -q` dari folder Catalog Builder | 55 tes, OK, 3,293 detik. |
| Backend sharing | `python -m unittest discover -s tests -q` dari `E:\MyProjectt\steam-sharing` | 273 tes, OK, satu skip, 13,344 detik. |
| SQLite | Koneksi URI `mode=ro`, schema/index/meta/count, `PRAGMA quick_check` | Seed dan master v13, 163.267 baris; keduanya `ok`. |
| Kesetaraan database | SHA-256 serialisasi seluruh baris terurut pada `games` dan `catalog_meta` | Kedua tabel identik antara seed dan master. |
| XAML | XML parse App, MainWindow dan seluruh XAML di Presentation | Tidak ada parse error; build juga mengompilasi XAML. |
| JSON versi | Parsing manifest publish Builder dan manifest aplikasi lokal | Catalog latest 13/minimum 2; app 1.1.0, mandatory false. |

SelfCheck meliputi antara lain operasi child/IPC 62 assertions, plugin 118,
availability 95, feedback 23, Online-Fix 213, Add Game safety 72, bypass worker 66,
target AppID 47, cache/feed/SQLite dan bundel seed. Angka tersebut hanya kelompok
yang dicetak suite, bukan jumlah total seluruh assertion. WARNING session bot pada
tes Python berasal dari skenario penolakan/misconfiguration yang diuji; suite tetap
OK. Satu skip backend terkait pemeriksaan khusus Linux pada host Windows.

## Batas dan perubahan

- Pengujian memakai fixture/temp/mock sesuai suite existing. Tidak meminta OTP,
  mengirim laporan Telegram nyata, mengaktifkan lisensi nyata atau memasang game
  ke instalasi Steam pengguna.
- Tidak melakukan GUI smoke/F5, pemeriksaan VPS/HTTPS live, publish Release,
  signing installer, deployment, upload R2, commit atau push.
- Tidak membaca isi database akun produksi atau menyalin literal kredensial.
- Tidak mengubah source implementasi aplikasi. Perubahan sesi adalah dokumentasi
  pembelajaran/handoff serta output navigasi/memory Graphify yang memang dihasilkan
  saat query/path/explain/reflect. Tidak perlu rebuild aplikasi setelah edit prose.
- Langkah berikutnya bergantung pada permintaan fitur berikutnya; gunakan peta
  arsitektur untuk menentukan titik perubahan dan verifikasi spesifik yang relevan.
