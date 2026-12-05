# Launcher tambahan

Dua launcher harian tetap di root workspace:

- [run_nexaplay.bat](../../run_nexaplay.bat): build dan jalankan profil utama.
- [run_nexaplay_standard.bat](../../run_nexaplay_standard.bat): profil pengujian Standard.

Gunakan BAT berikut hanya sesuai kebutuhan:

| BAT | Keperluan |
| --- | --- |
| [run_nexaplay_local.bat](run_nexaplay_local.bat) | Pengujian Steam Sharing lokal/fixture; argumen diteruskan ke `tools/Run-SteamSharingLocal.ps1`. |
| [run_nexaplay_vps.bat](run_nexaplay_vps.bat) | Mode VPS khusus, termasuk opsi pemeriksaan jalur lama; argumen diteruskan ke `tools/Run-SteamSharingVps.ps1`. |
| [tambah_akun_steam_sharing.bat](tambah_akun_steam_sharing.bat) | Membuka pengelola akun manual dari project `E:\MyProjectt\steam-sharing`, dengan perilaku penyimpanan/pembaruan yang sama seperti sebelumnya. |

BAT dapat dibuka dari folder ini atau dipanggil dengan path lengkap dari folder
kerja lain. Wrapper lokal/VPS menghitung letak helper dari `%~dp0..\..\tools\`.
Helper PowerShell tetap di `tools/`, sehingga perhitungan root di helper tidak
berubah. Penataan ini tidak mengubah profil, lisensi, atau mekanisme akun.
