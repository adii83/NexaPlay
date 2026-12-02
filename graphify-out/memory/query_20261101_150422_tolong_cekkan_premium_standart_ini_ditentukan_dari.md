---
type: "query"
date: "2026-11-01T15:04:22.734414+00:00"
question: "tolong cekkan premium standart ini ditentukan dari price asal dari mana"
contributor: "graphify"
outcome: "useful"
source_nodes: ["GameEntry", "SqliteCatalogRepository", "MetadataService", "Catalog Premium Tier Rule"]
---

# Q: tolong cekkan premium standart ini ditentukan dari price asal dari mana

## Answer

Expanded vocab: premium standard price classification catalog steam tier. Verified current source: GameEntry.IsPremium uses stored SQLite CatalogTier first and only falls back to PriceNormalized >=135000 when tier blank. Bundled seed v7 has premium_threshold 135000, usd_to_idr 17500, and 0 price/tier mismatches. release/README.md loc L95 identifies external Catalog Builder. Verified external src/catalog_core.py resolve_price L265: nexaplay_override catalog.price_normalized > override_data.price_normalized > steam_data.price_normalized > R2 store_data.price_overview.final USD cents converted with configured 17500 or IDR final_formatted digits > 0. build_row L417 generates tier from resolved price >= premium_threshold. MetadataService L226 overlays runtime price but preserves stored tier, so price-only override does not recalculate tier. BypassGamesDataService L190/L276 uses source JSON premium boolean independently.

## Outcome

- Signal: useful

## Source Nodes

- GameEntry
- SqliteCatalogRepository
- MetadataService
- Catalog Premium Tier Rule