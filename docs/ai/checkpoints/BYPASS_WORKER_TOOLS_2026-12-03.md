# Mulai Bypass — worker, UnRAR tertanam, dan sinkronisasi Steam

Checkpoint 3 Desember 2026. Permintaan pengguna: samakan mekanisme Mulai Bypass
WinUI dengan NexaPlay Tools, terutama worker, extractor bawaan dan finalisasi Steam.

## Alur aktif

```mermaid
flowchart TD
    A[Mulai Bypass] --> B[Validasi akses lisensi]
    B --> U[Minta UAC dan tunggu worker siap]
    U --> C[Konfirmasi antivirus dan deteksi folder atau pilih manual]
    C --> D[Kirim folder ke worker yang sama dan ambil kunci operasi]
    D --> E[Validasi folder dan exclusion]
    E --> F[Unduh part berurutan dengan stream ke disk]
    F --> G[Validasi semua arsip, password, path dan ukuran]
    G --> S[Hentikan Steam dan tunggu exit]
    S --> H[Ekstraksi langsung ke folder game]
    H --> I{use_shortcut aktif?}
    I -->|Tidak| N[Buka Steam kembali dan tunggu siap]
    I -->|Ya| K[Temukan EXE dari exe_hint dan akun Steam aktif]
    K --> M[Retry lock sementara, tulis temporary, flush, replace dan backup VDF]
    M --> N
    N --> J[Selesai]
```

## Implementasi dan perilaku

- `IBypassExecutionService` / `BypassExecutionService` memiliki pekerjaan teknis.
  `RunPreparedAsync` meminta izin sebelum callback penyiapan folder; `RunAsync`
  tetap mendukung pemanggil dengan folder yang sudah tersedia. Pembaruan 5 Desember:
  [BYPASS_EARLY_UAC_2026-12-05.md](BYPASS_EARLY_UAC_2026-12-05.md).
  ViewModel hanya mengatur lisensi, dialog dan progres.
  Callback dikirim melalui DispatcherQueue dan diabaikan setelah halaman/game berubah.
- Navigasi keluar/memuat game lain membatalkan operasi. Proses UnRAR milik operasi
  dihentikan saat cancel/timeout; kedua pipe output dikuras bersamaan dengan buffer
  tetap sehingga output panjang tidak memblokir `WaitForExit`.
- `EmbeddedBypassExtractor` mengekstrak resource hanya ketika diperlukan, memverifikasi
  SHA256, lalu menjalankan UnRAR bawaan dengan argumen terpisah dan prioritas
  `BelowNormal`. Tidak bergantung pada WinRAR/7-Zip yang terpasang dan tidak membuka
  console tambahan. Hanya exit code 0 dianggap berhasil; code 1 juga gagal.
- UnRAR **7.13 x64**, 561872 bytes, sama dengan binary project Tools:
  `0d6b63ab2cf10c9b55eabc046580fcbf36c85f9459d3c2316493315674aadc72`.
  Resource aplikasi Debug sudah diverifikasi terhadap hash ini, bukan hanya source.
- Seluruh part diunduh berurutan, maksimum tiga percobaan. Unduhan memakai buffer
  80 KiB; batas per part 4 GiB, idle read 60 detik, halaman konfirmasi 256 KiB.
  Folder kerja unik per operasi. Progres dibatasi sekitar empat update per detik,
  dengan update langsung untuk perpindahan tahap.
- Metadata arsip diperiksa sebelum penulisan: maksimum 20000 entry dan 16 GiB hasil,
  penolakan traversal/link serta nama target duplikat. RAR multipart memakai UnRAR
  tertanam langsung ke folder game. ZIP existing tetap didukung lewat stream/CRC.
- `use_shortcut=true` tetap menjadi flag sinkronisasi seperti Tools; tidak lagi
  membuat shortcut desktop. `exe_hint` wajib menunjuk EXE yang benar. Jika kosong,
  file hilang atau sinkronisasi gagal, hasil bukan sukses. `use_shortcut=false`
  tidak menjalankan finalisasi/restart Steam.
- `BypassSteamService` memilih HKCU ActiveUser atau MostRecent loginusers.vdf,
  kemudian hanya menerima fallback satu profil. Tidak memilih profil dari mtime.
- Penghentian memakai helper Add Game yang sama: query path dengan akses Windows
  terbatas, hanya proses di bawah instalasi Steam tujuan, menunggu handle keluar
  dan keadaan kosong 500 ms. Tidak menghentikan SteamService atau instalasi lain.
- Lock VDF sementara dicoba ulang sampai 10 detik, dengan pemeriksaan Steam kembali.
  Read-only/struktur tidak valid gagal jelas. Tulisan temporary di direktori yang
  sama di-flush sebelum atomic replace; `.backup` mempertahankan byte semula,
  BOM/newline dipertahankan. Steam hanya dibuka setelah penulisan berhasil.
- Jalur baru tidak mengubah atribut ReadOnly appmanifest. Finalizer lama di
  `SteamPlatformService` tetap tersedia untuk kompatibilitas; Mulai Bypass memakai
  service baru. Helper parser VDF dipisahkan dan pencarian key dibatasi ke bloknya.
- `GameOperationLease` dipakai Add/Remove/Bypass dengan semaphore dalam proses dan
  file lock lintas salinan aplikasi. Tidak memiliki afinitas thread seperti mutex;
  OS melepaskan handle setelah proses mati. Pelepasan lintas proses bisa memerlukan
  jeda singkat; tes menunggu secara berbatas dan membuktikan operasi bisa masuk lagi.
- Perubahan Add Game dua Lua/cache sebelumnya tetap dipertahankan. Tidak mengubah
  source bot/Tools, backend, lisensi, VPS, installer atau feed rilis publik.

## Hasil pengujian

- Build aplikasi **Debug x64 dan Release x64 lulus**.
- Seluruh self-check Debug dan Release lulus, termasuk regresi Online-Fix 213
  assertion, Add Game 53 assertion, katalog/cache dan Steam Sharing yang sudah ada.
- **58 assertion Bypass** lulus: hash/repair helper, RAR5 dua volume dengan encrypted
  header, password salah, part hilang/rusak, file target terkunci, traversal dan CRC
  ZIP, worker RAR/ZIP end-to-end, part berurutan, admin/operation gate, cancel download
  dan setelah pemasangan, error jaringan, timeout extractor, drain stdout/stderr,
  akun aktif/MostRecent, Unicode/spasi, file VDF lock nyata sementara/permanen,
  read-only/malformed, backup/BOM, dan pelepasan file lock lintas proses.
- Uji keterbatasan: executable self-check Release dipasang ke CPU affinity 1,
  `DOTNET_PROCESSOR_COUNT=1`, `DOTNET_GCHeapHardLimit=0x08000000`. Seluruh 58 assertion
  lulus. Anak proses extractor berjalan dengan prioritas lebih rendah.
- Payload ZIP 16 MiB memakai sekitar **391–399 KiB alokasi managed** pada worker.
  Angka ini bukan RAM seluruh aplikasi atau memori native UnRAR; tidak menyatakan
  seluruh perangkat low-spec sudah diuji. Metadata/gambar WinUI tetap punya beban.
- Smoke UI Debug: Home → Bypass → pencarian A Plague Tale → detail dan tombol Mulai
  Bypass → Back, pencarian terjaga, aplikasi ditutup normal. Tidak ada crash teramati.
  Proses pemasangan penuh diuji memakai fixture teks melalui service, bukan dengan
  menekan instalasi ke game asli dari UI.

## Batas klaim

Seperti Tools, ekstraksi langsung bukan transaksi seluruh file game. Kegagalan atau
pembatalan saat ekstraksi bisa meninggalkan sebagian file yang sudah diganti. Hasil
menjelaskan kemungkinan ini dan meminta pengulangan, tanpa mengklaim rollback.
Penulisan VDF sendiri atomik dan gagal sinkronisasi tidak disamarkan sebagai sukses.

Game/registry Steam/Defender pengguna tidak dimodifikasi oleh tes. Child process,
registry dan konfigurasi yang dimutasi berada pada fixture. Pengujian game nyata,
kompatibilitas seluruh antivirus/disk/GPU dan jaminan bebas crash di setiap PC belum
tersedia. Log pemeriksaan ada di `.private/bypass-*.log`.
