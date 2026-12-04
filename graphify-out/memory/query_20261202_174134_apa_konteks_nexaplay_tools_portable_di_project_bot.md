---
type: "query"
date: "2026-12-02T17:41:34.720745+00:00"
question: "Apa konteks NexaPlay Tools portable di project bot_tele_nexaplay sebagai referensi Add Game dan Bypass?"
contributor: "graphify"
outcome: "useful"
source_nodes: ["AddGameService", "BypassGameDetailViewModel"]
---

# Q: Apa konteks NexaPlay Tools portable di project bot_tele_nexaplay sebagai referensi Add Game dan Bypass?

## Answer

User meminta mempelajari source portable Tools untuk konteks, belum meminta migrasi. Source D:/My Project/NEXAPLAY/Bot/bot_tele_nexaplay/nexaplay_local/client adalah C++20 Win32 ImGui DirectX11, target NexaPlay.exe judul NexaPlay Tools. Backend FastAPI SQLite memberi tiket/grant per AppID. Resource Steam dan CloudRedirect disiapkan initializer. Add Game menulis Lua ke dua folder config/stplug-in dan config/lua, manifest config/depotcache, lalu FlushConfig/restart. Bypass memakai multipart katalog fix_games, UnRAR embedded, optional Launch Options tanpa shortcut desktop. Ada Remove Game dan updater DPAPI. NexaPlay utama berbeda: AddGameService memilih Lua AppID ke stplug-in dan manifest root depotcache; BypassGameDetailViewModel staging/copy, optional desktop shortcut, FinalizeBypassAsync. Dokumentasi rilis terakhir yang dibaca mencatat Tools 1.1.5 tanggal 30 November 2026; live VPS tidak diperiksa. Analisis source saja, tidak ada operasi Steam/game atau perubahan source. Masalah Steam Sharing utama tetap ditunda.

## Outcome

- Signal: useful

## Source Nodes

- AddGameService
- BypassGameDetailViewModel