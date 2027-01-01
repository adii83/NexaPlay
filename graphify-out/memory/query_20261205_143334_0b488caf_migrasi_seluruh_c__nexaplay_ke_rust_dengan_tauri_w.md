---
type: "query"
date: "2026-12-05T14:33:34.198619+00:00"
question: "Migrasi seluruh C# NexaPlay ke Rust dengan Tauri WebView Tokio Reqwest SQLite FTS5 windows-rs sambil mempertahankan desain"
contributor: "graphify"
outcome: "useful"
source_nodes: ["MainWindow", "NativeOperationWorker", "SqliteCatalogRepository", "SteamSharingWebPanel"]
---

# Q: Migrasi seluruh C# NexaPlay ke Rust dengan Tauri WebView Tokio Reqwest SQLite FTS5 windows-rs sambil mempertahankan desain

## Answer

User clarified all C# should be removed gradually, and accepted keeping catalog SQLite, Python Sharing and Builder, R2 and Supabase contracts. Updated recommendation: Tauri 2 Rust core with a proposed Svelte TypeScript Vite frontend. Current main UI is WinUI XAML, so design assets and behavior can be preserved but presentation code must be rebuilt for WebView. Prior WinUI-CSharp hybrid proposal is superseded as final target. SQLite Sharing server remains separate from Supabase licensing. Use shared Tauri Tokio runtime, bounded blocking jobs and cooperative cancellation, Reqwest reusable client, dedicated rusqlite executor, FTS5 derived index matching effective override names and patch changes, and on-demand Rust elevated helper. No Rust prototype, benchmark or implementation authorized in this discussion. Detailed current proposal: docs/ai/analysis/2026-12-05-target-tauri-rust.md.

## Outcome

- Signal: useful

## Source Nodes

- MainWindow
- NativeOperationWorker
- SqliteCatalogRepository
- SteamSharingWebPanel