---
type: "query"
date: "2026-11-03T03:42:29.046921+00:00"
question: "saya ingin menambahkan kategori bypass dari steam sharing dan membaginya menjadi, Steam Sharing Bypass, dan juga Steam Sharing Akun, semua sekarang yang ada di steam sharing biasa, itu masuk kategori Steam Sharing Bypass kecuali 1 yang ada label Akun Steam itu masuk Steam Sharing Akun, saya ingin menghapus labelnya dan hanya membuat 2 kategori ini dulu. tolong untuk buatkan ini dan pelajari terlebih dahulu"
contributor: "graphify"
outcome: "useful"
source_nodes: ["BypassGamesViewModel", "FixEntry", "BypassGamesPage"]
---

# Q: saya ingin menambahkan kategori bypass dari steam sharing dan membaginya menjadi, Steam Sharing Bypass, dan juga Steam Sharing Akun, semua sekarang yang ada di steam sharing biasa, itu masuk kategori Steam Sharing Bypass kecuali 1 yang ada label Akun Steam itu masuk Steam Sharing Akun, saya ingin menghapus labelnya dan hanya membuat 2 kategori ini dulu. tolong untuk buatkan ini dan pelajari terlebih dahulu

## Answer

Expanded graph vocabulary: bypass, games, category, steam, badge, fix, entry. Verified BypassGamesViewModel and FixEntry: the old combined steam-sharing route loaded all steam_games entries; the AKUN STEAM badge identifies GameCategory.SteamSharing while ordinary entries parse as SteamAccount. Added two UI tabs through SteamSharingCategories without changing feed enums, credentials or detail tutorials; removed card/detail badge; premium gate covers both tabs and card clicks preserve row identity. Debug x64 build and --steam-sharing-only regression check passed. Local executable UI observed 17 Bypass cards and one Akun card (Resident Evil Requiem).

## Outcome

- Signal: useful

## Source Nodes

- BypassGamesViewModel
- FixEntry
- BypassGamesPage