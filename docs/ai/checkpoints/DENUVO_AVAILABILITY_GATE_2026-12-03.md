# Gate Denuvo dan detail langsung — 3 Desember 2026

Implementasi lokal mengikuti diagram final pengguna. Tidak ada push/deployment.

| Kondisi Add Game | Hasil |
| --- | --- |
| Game tidak berlabel Denuvo | Langsung Add Game tanpa lookup/peringatan baru |
| Denuvo, tersedia Bypass | Langsung Add Game |
| Denuvo, hanya tersedia Steam Sharing | Peringatan dengan Cek dahulu / Lanjutkan Add Game / Batal |
| Denuvo, tidak tersedia keduanya | Dihentikan dengan pesan belum tersedia |

Label yang menentukan peringatan adalah `Game.HasDenuvo` pada Games. Flag/kategori
Steam Sharing tidak menambahkan peringatan pada game yang tidak berlabel Denuvo.
Ketiga kategori Steam Sharing (Denuvo, 3rd-Party, Reguler) diperiksa bersama.

Tombol Cek Bypass memakai pemilihan sumber yang sama:

- Ada Bypass: `Bypass tersedia` / `Silakan Add Game untuk melanjutkan.` dengan
  tombol Buka Bypass, Add Game dan Batal.
- Hanya Steam Sharing + game Denuvo: peringatan yang sama dengan Add Game.
- Hanya Steam Sharing + game bukan Denuvo: buka satu detail langsung tanpa peringatan.
- Tidak ada sumber: informasi Bypass belum tersedia.

Peringatan Steam Sharing:

> Game Denuvo — Steam Sharing
>
> Game ini tersedia melalui Steam Sharing. Cek apakah bisa dimainkan di akun
> pribadi atau harus memakai akun sharing.

`Cek dahulu` membuka satu detail yang cocok dengan AppID persis, tanpa pencarian,
tab perantara atau pemilih akun. Bila ada beberapa akun, urutan data menentukan
entri pertama. Navigasi membawa FixEntry lengkap beserta SharingAppAccess agar
akun tidak dicari ulang/berganti. Premium dan pengakuan aturan Steam Sharing yang
sudah ada tetap dijalankan sebelum membuka detail.

Bypass didahulukan jika kedua sumber ada. Pencocokan Bypass memakai AppID langsung
terlebih dahulu, lalu target_appid; Steam Sharing hanya memakai AppID langsung.
Membuka detail tidak memulai Add Game/Bypass. Pilihan lanjut hanya berlaku pada
klik tersebut; Cek Bypass → Add Game tidak memunculkan peringatan dua kali. Jika
game sudah ditambahkan, pilihan itu memberi informasi, bukan membuka Remove Game.

Pemeriksaan dilakukan sesuai permintaan, bukan saat startup atau lewat polling.
Pembacaan katalog dipindahkan ke worker; state UI, dialog dan navigasi dikirim ke
DispatcherQueue. Aksi lain ditahan selama pemeriksaan. Navigasi membatalkan
pemeriksaan dan menutup dialog; hasil lama tidak diterapkan ke game baru.
Tidak ada perubahan API Add Game, Lua ganda/manifest, pemetaan instalasi, atau
manual clear cache/Restart Steam.

Pemeriksaan kondisi terarah: 95 assertion, mencakup semua tab/flag, non-Denuvo,
prioritas Bypass, target AppID, akun ganda, kecocokan AppID persis, preservasi
referensi akun, hasil kosong dan kedua jalur tombol. Seluruh regresi Debug dan
Release lulus. Build aplikasi x64 Debug/Release berhasil tanpa warning/error baru.
95 assertion juga lulus pada affinity satu CPU, processor count 1, dan batas heap
managed 128 MiB; ini menguji aturan, bukan kebutuhan RAM seluruh UI Windows.

Smoke UI pada executable Debug lokal berhasil:

- Phantom Blade Zero: Cek Bypass → Bypass tersedia → Buka Bypass membuka satu
  detail game yang sama, lalu kembali.
- Pilihan Add Game dari popup untuk game yang sudah ditambahkan menampilkan
  informasi Restart Steam; tidak membuka Remove Game atau memasang ulang.
- F1 25, AppID 3059520: Cek Bypass menampilkan peringatan Denuvo/Steam Sharing;
  Cek dahulu membuka detail Steam Sharing F1 25 langsung dengan AppID yang sama.
  Peringatan detail Denuvo yang sudah ada tetap ditampilkan.
- Aplikasi dapat ditutup normal setelahnya. Timeout pembaca UI awal disebabkan
  jendela terminimalkan; memulihkan jendela memungkinkan uji dilanjutkan.

Pemasangan pada Steam/game pengguna tidak dijalankan dalam smoke ini. Log
pemeriksaan/build berada di `.private/denuvo-gate-*.log`.
