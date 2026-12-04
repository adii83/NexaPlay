---
type: "query"
date: "2026-12-03T16:22:06.246092+00:00"
question: "oke sekarang terapkan sesuai diagram final ini di lokal, ingat popup hanya untuk game berlabel Denuvo, cek dahulu langsung buka satu detail sesuai AppID. uji sampai berhasil dan tetap ringan, jangan push github dulu"
contributor: "graphify"
outcome: "useful"
source_nodes: ["GameAvailabilityRules", "GameAvailability", "GameDetailViewModel", "GameDetailPage", "GameAvailabilityChecks"]
---

# Q: oke sekarang terapkan sesuai diagram final ini di lokal, ingat popup hanya untuk game berlabel Denuvo, cek dahulu langsung buka satu detail sesuai AppID. uji sampai berhasil dan tetap ringan, jangan push github dulu

## Answer

Implemented locally: GameAvailabilityRules prioritizes non-Steam Bypass exact AppId then target_appid; otherwise exact Steam Sharing AppId from all three categories, preserving first source entry/account reference. Games.HasDenuvo alone gates Add Game warning; non-Denuvo Add Game skips the lookup. Cek Bypass shows Bypass available or the same sharing-only warning; opening detail never installs. Scoped continue avoids double warnings and cannot turn installed-game Cek action into Remove. Premium/rules gates retained. Worker lookup, DispatcherQueue dialogs/navigation, cancellation and busy guards added without startup polling. Builds and full self-checks Debug/Release pass, 95 new assertions also pass one CPU/128MiB managed heap. UI smoke: Phantom Blade Zero popup and direct Bypass detail, installed-game guard, F1 25 sharing warning and direct matching AppID detail. No real game installation, no push/deploy. See DENUVO_AVAILABILITY_GATE_2026-12-03.md.

## Outcome

- Signal: useful

## Source Nodes

- GameAvailabilityRules
- GameAvailability
- GameDetailViewModel
- GameDetailPage
- GameAvailabilityChecks