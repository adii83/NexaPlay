# Tab Denuvo Bypass — build pengujian lokal

Urutan: Semua, Ubisoft, EA, Rockstar, PlayStation, Denuvo, Other.
`fix_games.json.category = "denuvo"` dikenali parser dan filter Bypass. Tab ini
terpisah dari Steam Sharing Denuvo. Identitas enum lama tetap; Denuvo ditambahkan
di akhir enum agar nilai SteamAccount/SteamSharing yang tersimpan tidak berubah.

## Data pengujian

`data/testing/bypass-categories.local.json` berisi 47 pasangan AppID/category:
46 berasal dari Other, 1 dari EA (Dead Space). Dipilih dari 180 entri feed lokal
dengan flag efektif SQLite `has_denuvo=1` dan `requires_third_party=0`, termasuk
runtime override katalog. Tidak ada AppID berstatus tidak diketahui dalam snapshot.
Data autentikasi, file unduhan, target_appid, exe_hint dan use_shortcut tidak disalin
ke override dan tidak diubah. Hanya kategori model di memori yang ditimpa.

Override hanya ditanam jika build memakai `/p:NexaPlayDenuvoPreview=true`.
Debug dan Release lokal saat checkpoint ini memakai opsi tersebut. Build biasa
tanpa opsi membaca category feed apa adanya, termasuk nilai denuvo bila nanti
ditambahkan ke sumber resmi. Refresh feed tidak menulis balik override atau
menghilangkannya dari build pengujian. Home/new_fix memakai pemetaan yang sama.
Tidak ada unduhan detail per game atau pembacaan SQLite tambahan saat membuka tab.

## Validasi

- Native Debug/Release berhasil dengan opsi preview.
- SelfCheck kategori: 17 assertion pada build normal dan 17 pada preview, mencakup
  category eksplisit, isolasi override, pencarian, tier, Other, Semua, Steam Sharing,
  pemetaan target dan pelestarian data eksekusi. Seluruh regresi Debug preview lulus.
- Desktop WinUI: urutan tab diverifikasi; Dead Space tampil di Denuvo dan kosong
  di EA/Other; Planet Zoo tampil di Denuvo dan kosong di Other; Odyssey kosong di
  Denuvo dan tampil di Ubisoft. Pencarian dan pergantian tab bekerja.
- UI memakai profil plugin sementara agar pengujian daftar tidak menerapkan plugin,
  meminta UAC, atau mengubah Steam/Defender. Jendela uji ditutup setelah pemeriksaan.
- Hash feed cache dan `Data/__nexaplay-metadata/fix_games.json` tetap identik.
  Hasil audit/log tersimpan di `.private/denuvo-tab-*`. Tidak ada commit/push.
