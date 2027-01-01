---
type: "query"
date: "2026-12-05T14:26:06.571669+00:00"
question: "Rekomendasi kombinasi arsitektur NexaPlay dengan Rust untuk desktop premium responsif dan perangkat spek rendah"
contributor: "graphify"
outcome: "useful"
source_nodes: ["GamesViewModel", "SqliteCatalogRepository", "MainWindow", "SteamSharingWebPanel", "NativeOperationWorker"]
---

# Q: Rekomendasi kombinasi arsitektur NexaPlay dengan Rust untuk desktop premium responsif dan perangkat spek rendah

## Answer

Expanded vocabulary: catalog sqlite repository cache native operation worker metadata image startup. Recommendation proposal only: retain WinUI 3 with thin C# presentation adapters, move suitable local service boundaries into reusable Rust core, retain SQLite and separate Python server/Builder. C ABI DLL for normal core work; on-demand elevated Rust helper for privileged jobs. No comparative Rust prototype or RAM benchmark yet. Source inspection found candidate UI-thread synchronous SQLite through async ADO.NET, fixed 1200ms startup policy, image decode and WebView lifecycle candidates. Rust is not an automatic fix for these. Rust plus Slint is a candidate if removing .NET becomes an explicit requirement; Tauri entails WebView UI and is not proven lighter than existing WinUI. Detailed proposal and primary-source links: docs/ai/analysis/2026-12-05-rekomendasi-migrasi-rust.md. No code migration or accepted stack decision.

## Outcome

- Signal: useful

## Source Nodes

- GamesViewModel
- SqliteCatalogRepository
- MainWindow
- SteamSharingWebPanel
- NativeOperationWorker