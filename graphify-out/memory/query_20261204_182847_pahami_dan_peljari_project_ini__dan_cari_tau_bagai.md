---
type: "query"
date: "2026-12-04T18:28:47.952675+00:00"
question: "pahami dan peljari project ini, dan cari tau bagaimana cara merubah manual dari mana untuk data dai game standart premium atau berlabel denuvo atau tidaknya"
contributor: "graphify"
outcome: "useful"
source_nodes: ["GameEntry", "SqliteCatalogRepository", "MetadataService", "NexaPlayOverrideService", "BypassGamesDataService", "SteamSharingWebsiteSource"]
---

# Q: pahami dan peljari project ini, dan cari tau bagaimana cara merubah manual dari mana untuk data dai game standart premium atau berlabel denuvo atau tidaknya

## Answer

Graph search used catalog, premium, standard, tier, denuvo, metadata and override. Verified on local source and read-only SQLite v11: Games uses SQLite tier, computed by Builder from catalog.price_normalized >= 135000. JSON tier has no effect; publish a price correction through Catalog Builder to regenerate tier, then Settings > Load Games. Games Denuvo uses catalog.protection; this supersedes protection inferred from fix_games/new_fix_games membership and base SQLite. Steam Sharing Denuvo uses catalog.has_denuvo as a runtime override (Builder derives its base from drm_notice); explicit steam_games.json protection or VPS manual card categories can take precedence. Bypass tab Denuvo uses fix_games.json category, and feed tier uses its own premium boolean. Production overrides live in Nexaplay-Metadata-Override/main/nexaplay_override.json. Synthetic Builder check verified the exact tier boundary and that has_denuvo JSON affects client only.

## Outcome

- Signal: useful

## Source Nodes

- GameEntry
- SqliteCatalogRepository
- MetadataService
- NexaPlayOverrideService
- BypassGamesDataService
- SteamSharingWebsiteSource