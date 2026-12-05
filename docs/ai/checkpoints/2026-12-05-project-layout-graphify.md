# Penataan workspace dan upgrade Graphify

Tanggal: 5 Desember 2026. Scope: workspace NexaPlay dan instalasi Graphify global.

## Perubahan

Graphify global dinaikkan dari 0.9.46 ke 0.9.126 melalui `uv tool upgrade graphifyy`.
Skill Codex proyek dan referensinya dipasang ulang dari paket yang sama memakai
`graphify install --project --platform codex`. Hook Codex tetap berupa pemeriksaan
tanpa aksi; arahan pembacaan graph berasal dari AGENTS root.

Sebanyak 28 dokumen analisis/progres/referensi/riwayat dipindahkan ke `docs/ai/`.
Handoff aktif sekarang `docs/ai/AI_HANDOFF_PROMPT.md`. Indeks dan aturan penempatan
baru ada pada `docs/ai/README.md` serta AGENTS root. README aplikasi, rilis, aset
dan fixture tetap di lokasi komponen. Semua isi riwayat dipertahankan; perapian
ini terutama memindahkan file dan memperbaiki rujukan, bukan menghapus riwayat.
`recovered_edits.md` tetap hanya lokal di `docs/ai/history/` dengan aturan ignore.

Tiga BAT tambahan dipindahkan ke `scripts/launchers/`: mode lokal, mode VPS dan
tambah akun manual. Wrapper lokal/VPS sekarang memakai `%~dp0..\..\tools\`;
helper PowerShell tetap di `tools/`. Kedua BAT harian di root dipertahankan:
`run_nexaplay.bat` dan `run_nexaplay_standard.bat`.

## Backup dan batas pekerjaan

Backup penuh graph sebelum perubahan: `.private/project-cleanup-20261205/graphify-out/`
(1.089 file, 123.015.378 byte), dengan `graph-backup-sha256.json`. Skill lama,
snapshot dokumen/launcher/config/index Git serta daftar dependensi lama tersedia
di folder backup yang sama. `moves.json` merekam setiap path lama dan baru.
Versi lama dapat dipasang ulang dengan `uv tool install --reinstall graphifyy==0.9.46`
jika rollback alat diperlukan; pulihkan graph/skill dari backup sesuai kebutuhan.

Kredensial lokal yang sebelumnya di-ignore tetap lokal. Tidak ada deployment VPS,
perubahan akun nyata, pengiriman Telegram, commit, push atau penggantian installer.
Desktop tetap diuji pengguna.

## Validasi

- Build Debug x64 lulus setelah penataan; tidak ada perubahan pada source aplikasi.
- Seratus tautan Markdown lokal yang diperiksa mempunyai target valid.
- Kedua BAT harian identik secara hash dengan backup sebelum perubahan.
- Ketiga BAT tambahan dijalankan dari folder kerja lain memakai executable tiruan:
  target helper/entrypoint dan penerusan argumen benar. Tidak ada aplikasi,
  provider akun, wizard nyata atau laporan Telegram yang dijalankan oleh tes.
- Parser PowerShell menerima seluruh helper launcher dan Generate-AppIcon.ps1.
- `graphify --version` dan stamp skill menunjukkan 0.9.126; isi SKILL.md sama
  dengan paket terpasang. Hook Codex dapat dijalankan tanpa error.
- Pembaruan AST awal berhasil; ekstraksi semantik memperbarui rujukan dokumen
  yang dipindahkan. Snapshot dan memory historis tetap dipertahankan.

File BAT, `.cs.example`, installer `.iss` dan beberapa tipe aset tidak memiliki
extractor pada Graphify, sehingga graph bukan indeks lengkap seluruh file.
BAT diverifikasi lewat tes pemanggilan, sedangkan `.cs.example` tetap merupakan
template tanpa kredensial dan bukan source yang dikompilasi. Log dan hasil
pemeriksaan rinci ada di folder backup privat yang sama.
