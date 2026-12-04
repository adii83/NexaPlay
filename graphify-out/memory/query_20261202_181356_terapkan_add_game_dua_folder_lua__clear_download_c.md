---
type: "query"
date: "2026-12-02T18:13:56.239002+00:00"
question: "Terapkan Add Game dua folder Lua, Clear Download Cache Steam, dan API otomatis dari atas seperti NexaPlay Tools dengan pengujian stabilitas."
contributor: "graphify"
outcome: "useful"
source_nodes: ["AddGameService", "AddGameFileInstaller", "AddGameSteamService"]
---

# Q: Terapkan Add Game dua folder Lua, Clear Download Cache Steam, dan API otomatis dari atas seperti NexaPlay Tools dengan pengujian stabilitas.

## Answer

Implemented AddGameFileInstaller (staged two-copy Lua, config/depotcache manifests, rollback), IAddGameSteamService/AddGameSteamService (target-installation stop, FlushConfig and restart/ready deadline), bundled Tools API priority over stale AppData with ordered fallback, Remove/Library two-folder support, and DispatcherQueue-safe Add dialog outcome. All Debug/Release self-checks and application x64 builds passed. Safety 53 assertions; 16 MiB manifest installer allocated about 460 KiB managed. Tests also passed at one logical processor and 128 MiB managed heap. Live API AppID 570 fell back from 404 at sources 1/2 to successful source 3; all installations used temporary Steam fixtures. Native UI smoke covered Home/Games/search/detail/cancel/unavailable dialog recovery without observed crash. Original Steam cache/game files were not modified by tests. No guarantee across all hardware; actual Add Game plus real Steam cache has not been exercised. Current docs ADD_GAME_STEAM_FLOW_2026-12-03.md. Steam Sharing remains deferred; no deployment.

## Outcome

- Signal: useful

## Source Nodes

- AddGameService
- AddGameFileInstaller
- AddGameSteamService