---
type: "query"
date: "2026-12-03T15:41:52.474413+00:00"
question: "Bagaimana tujuan Cek dahulu/Cek Bypass bila Steam Sharing memiliki beberapa entri dengan AppID sama; berikan opsi terbaik"
contributor: "graphify"
outcome: "useful"
source_nodes: ["BypassListingIndex", "SteamSharingAppAccess", "BypassGamesPage"]
---

# Q: Bagaimana tujuan Cek dahulu/Cek Bypass bila Steam Sharing memiliki beberapa entri dengan AppID sama; berikan opsi terbaik

## Answer

Recommendation only, not implemented: use exact-AppID discovery and preserve distinct account/card identities. Single matching entry can open its detail directly; multiple entries in one category open that category filtered to the exact AppID; multiple categories use one filtered results view with all matching accounts and category labels so none are hidden. Never auto-select the first account. When a user chooses a card, preserve the full FixEntry/SharingAppAccess reference (existing OnGameCardClicked already passes selectedEntry), not merely AppID. Apply same one-result/multiple-result navigation to Bypass while retaining catalogue AppId versus target_appid mapping. Denuvo warning rules remain triggered only by the Games label.

## Outcome

- Signal: useful

## Source Nodes

- BypassListingIndex
- SteamSharingAppAccess
- BypassGamesPage