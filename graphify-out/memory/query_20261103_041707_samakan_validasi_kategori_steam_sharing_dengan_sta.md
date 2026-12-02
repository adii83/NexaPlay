---
type: "query"
date: "2026-11-03T04:17:07.005751+00:00"
question: "Samakan validasi kategori Steam Sharing dengan status Denuvo di halaman Games"
contributor: "graphify"
outcome: "corrected"
correction: "Use final Games protection including runtime overlays for category validation; do not classify from base protection alone."
source_nodes: ["BypassGamesDataService", "SqliteCatalogRepository", "SteamSharingCategories"]
---

# Q: Samakan validasi kategori Steam Sharing dengan status Denuvo di halaman Games

## Answer

Correction: classification must use the effective Games protection value, not raw games.protection. GetEffectiveProtectionByAppIdsAsync now reuses EffectiveCatalogSql and reads COALESCE(catalog_runtime_overrides.protection,games.protection) in local batches. Explicit feed protection remains first priority; absent catalog rows fall back to Akun. Removed the separate cached override dependency. Original detail category and detail-only warning remain intact. Debug x64 and all self-checks passed, including base false/runtime true matching Games. Live UI confirms Crimson Desert in Denuvo, 18 total Denuvo entries, and no warning on listing.

## Outcome

- Signal: corrected
- Correction: Use final Games protection including runtime overlays for category validation; do not classify from base protection alone.

## Source Nodes

- BypassGamesDataService
- SqliteCatalogRepository
- SteamSharingCategories