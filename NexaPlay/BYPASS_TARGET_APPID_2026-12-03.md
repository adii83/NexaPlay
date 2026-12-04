# Pemetaan AppID Bypass — 3 Desember 2026

Implementasi lokal selesai. Pengguna akan memperbarui feed GitHub sendiri.

Tambahkan `target_appid` pada entri yang sudah ada di array `games` dalam
`fix_games.json`. Pertahankan title, category, files, password, exe_hint dan
flag lainnya. Contoh berikut hanya menunjukkan dua field identitas:

```json
{
  "appid": 4435490,
  "target_appid": 1938090
}
```

| Pemakaian | AppID pada contoh |
| --- | --- |
| Identitas katalog/kartu dan paket Bypass | 4435490 |
| API Add Game dan nama Lua pada kedua folder Steam | 4435490 |
| Deteksi otomatis folder instalasi ketika Mulai Bypass | 1938090 |
| Launch Options Steam ketika `use_shortcut: true` | 1938090 |
| Identitas progres Bypass | 4435490 |

Gerbang Denuvo mengenali entri berdasarkan `appid` ataupun `target_appid`.
Game yang dipilih tetap menentukan AppID permintaan API Add Game: memilih
4435490 mengunduh 4435490, memilih 1938090 mengunduh 1938090. Pemetaan ini
tidak mengubah isi Lua, URL paket, password, kategori atau pilihan premium.

`target_appid` boleh berupa integer positif atau string integer positif.
Field yang hilang/null memakai `appid` seperti sebelumnya. Target invalid
membuat entri tersebut dilewati, sedangkan entri valid lainnya tetap dibaca.
Worker juga menolak target invalid sebelum mengunduh atau mengganti file.
Pencarian memilih kecocokan `appid` terlebih dahulu, kemudian target; pemetaan
tidak ditelusuri secara berantai. Entri Steam Account/Steam Sharing tetap
menggunakan pencocokan AppID langsung.

Target dipertahankan ketika kartu disalin/diperkaya. Home Recent dapat menemukan
paket dari target, dengan identitas paket katalog tetap dipertahankan. Worker
menentukan target dari FixEntry yang sama untuk deteksi folder dan sinkronisasi,
termasuk setelah pengguna memilih folder secara manual. Ekstraksi tetap berjalan
di worker dengan pembatalan, progres terbatas dan kunci operasi bersama.

## Verifikasi

- Build aplikasi x64 Debug dan Release berhasil.
- Seluruh self-check Debug dan Release berhasil, termasuk regresi Add Game,
  Steam Sharing, Online-Fix dan 58 assertion worker Bypass sebelumnya.
- 47 assertion khusus target AppID berhasil: parser, format invalid, legacy,
  salinan kartu, prioritas pencarian, gerbang Denuvo, pemilihan paket, deteksi
  folder, pembatalan, progres, API Add Game dan dua folder Lua.
- Worker dengan service sinkronisasi Steam produksi menulis `1938090` ke VDF
  sementara, menjaga Launch Options `4435490`, serta menyimpan backup asli.
- 47 assertion target dan 58 assertion worker juga lulus dengan affinity satu
  inti CPU, `DOTNET_PROCESSOR_COUNT=1` dan heap managed dibatasi 128 MiB.
  Payload 16 MiB pada uji tersebut mengalokasikan sekitar 358 KiB managed.

Semua mutasi pada pengujian ini memakai fixture sementara; Steam, Defender dan
game pengguna tidak dimodifikasi. Game nyata belum dijalankan dengan mapping
baru. Hasil sumber daya terbatas menguji service/self-check, bukan jaminan
kebutuhan RAM seluruh UI atau bebas crash pada setiap perangkat.

Log tersedia di `.private/bypass-target-*.log`. Jalankan kembali:

```powershell
dotnet run --project NexaPlay.SelfCheck/NexaPlay.SelfCheck.csproj -- --bypass-target-only
dotnet run --project NexaPlay.SelfCheck/NexaPlay.SelfCheck.csproj
```

Belum ada commit, push, deployment atau perubahan feed/cache aktif pengguna.
