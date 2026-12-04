---
type: "query"
date: "2026-12-03T15:26:21.708044+00:00"
question: "saya ingin memberikan gate atau aturan baru, namun cuman sekadar popup peringatan, dimana disini untuk game yang berlabel denuvo dia mengecek bypass dan steamsharing kan saat add game namun disini steam sharing sudah berbeda dengan ada 3 kategory. apakah ini sudah sesuai atau belum, ini dulu. popup kondisi peringatannya nanti"
contributor: "graphify"
outcome: "useful"
source_nodes: ["GameDetailViewModel", "BypassAppIdRules", "BypassGamesDataService", "SteamSharingCategories"]
---

# Q: saya ingin memberikan gate atau aturan baru, namun cuman sekadar popup peringatan, dimana disini untuk game yang berlabel denuvo dia mengecek bypass dan steamsharing kan saat add game namun disini steam sharing sudah berbeda dengan ada 3 kategory. apakah ini sudah sesuai atau belum, ini dulu. popup kondisi peringatannya nanti

## Answer

Read-only check: GameDetailViewModel.AddGameAsync runs the gate only when Game.HasDenuvo. GetSteamGamesAsync merges JSON and website/local application entries before any category UI filtering. The three sidebar categories are Denuvo, 3rd-Party and Reguler; SteamSharingCategories classifies by RequiresThirdParty then HasDenuvo. HasAvailableRoute accepts direct/mapped Bypass or an exact AppId in the combined Steam entries, so all three categories are covered. It does not enforce category-specific rules or verify that an account/access is currently usable. No route still returns early and blocks Add Game; it is not a continue-able warning yet. User requested conditions/popup later; no application code changed.

## Outcome

- Signal: useful

## Source Nodes

- GameDetailViewModel
- BypassAppIdRules
- BypassGamesDataService
- SteamSharingCategories