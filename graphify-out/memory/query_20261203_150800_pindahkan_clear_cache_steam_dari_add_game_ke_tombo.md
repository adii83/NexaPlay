---
type: "query"
date: "2026-12-03T15:08:00.206739+00:00"
question: "Pindahkan clear cache Steam dari Add Game ke tombol Restart Steam; Add Game hanya menulis Lua/manifest dan sukses meminta Restart Steam"
contributor: "graphify"
outcome: "useful"
source_nodes: ["AddGameService", "IAddGameService", "GameDetailViewModel", "AddGameSafetyChecks"]
---

# Q: Pindahkan clear cache Steam dari Add Game ke tombol Restart Steam; Add Game hanya menulis Lua/manifest dan sukses meminta Restart Steam

## Answer

Implemented locally. AddGameCoreAsync no longer calls StopAsync or ClearDownloadCacheAndRestartAsync. Manual IAddGameService.RestartSteamAsync owns the shared operation lease and calls stop then clear/start. GameDetail Restart uses a concise busy/result dialog with DispatcherQueue updates and disables conflicting actions. Add Game success is exactly Game ditambahkan. Silahkan Restart Steam. Debug/Release builds and full self-checks passed, including 69 safety assertions proving no Steam calls during Add Game and manual restart ordering/failure/cancellation/concurrency. Local UI smoke Home-detail-close passed. Real user Steam untouched; no push/deploy. See MANUAL_STEAM_RESTART_2026-12-03.md.

## Outcome

- Signal: useful

## Source Nodes

- AddGameService
- IAddGameService
- GameDetailViewModel
- AddGameSafetyChecks