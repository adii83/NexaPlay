---
type: "query"
date: "2026-11-03T04:05:49.207528+00:00"
question: "Bagaimana memisahkan Steam Sharing Denuvo berdasarkan metadata lokal tanpa mengunduh semua detail dan menjaga halaman akun asli?"
contributor: "graphify"
outcome: "useful"
source_nodes: ["BypassGamesDataService", "SqliteCatalogRepository", "SteamSharingCategories", "BypassGameDetailPage"]
---

# Q: Bagaimana memisahkan Steam Sharing Denuvo berdasarkan metadata lokal tanpa mengunduh semua detail dan menjaga halaman akun asli?

## Answer

Steam feed remains the GitHub steam_games snapshot. Classification is now explicit boolean feed protection, then cached NexaPlay catalog override protection, then original SQLite games.protection, with unknown false/Akun. GetBaseProtectionByAppIdsAsync deliberately bypasses inferred runtime feed membership, which otherwise falsely marks every Steam row Denuvo. FixEntry.Category remains unchanged for original account layout/tutorial; HasDenuvo controls grouping. Warning moved entirely from listing to Denuvo detail visits. Debug x64 and all self-checks passed, covering precedence, no network detail calls, fallback, duplicate accounts, refresh and cancellation. Live listing has 15 Denuvo and 3 Akun; Resident Evil retains old category and opens the Denuvo detail warning.

## Outcome

- Signal: useful

## Source Nodes

- BypassGamesDataService
- SqliteCatalogRepository
- SteamSharingCategories
- BypassGameDetailPage