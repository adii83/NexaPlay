---
type: "query"
date: "2026-12-03T17:25:24.714162+00:00"
question: "NexaPlay utama mengambil paket GitHub; update berkala hanya 10 file root legacy, tidak mengelola Deploy-Local.ps1 folder dll atau UnRAR; bagaimana release dan seleksi file yang perlu diupdate tanpa menghapus setting?"
contributor: "graphify"
outcome: "useful"
source_nodes: ["GameOperationLease", "AppUpdateService"]
---

# Q: NexaPlay utama mengambil paket GitHub; update berkala hanya 10 file root legacy, tidak mengelola Deploy-Local.ps1 folder dll atau UnRAR; bagaimana release dan seleksi file yang perlu diupdate tanpa menghapus setting?

## Answer

User clarified main NexaPlay is the implementation target; Tools remains reference only. Refined design, not implemented: a dedicated component GitHub Releases repo with a versioned ZIP and signed manifest listing exactly the 10 NexaFiles allowlist and per-file SHA256. A combined bootstrap ZIP is possible, but Deploy-Local.ps1 and dll/cloud_redirect plus its SHA are initialization-only, not periodic version/hash-enforcement targets; UnRAR is excluded entirely. Keep current Deploy/CloudRedirect auto_update_dll behavior, overriding the earlier suggestion to disable it. Latest stable release discovery is followed by per-file content comparison: same hash leave unchanged, missing restore from verified cache/package, different hash update only that managed file, unrelated files/config/save never deleted. Version change alone does not force rewriting all 10 files. Run Deploy only for initial/needed setup under its merge/preserve semantics, never overwrite user config with a packaged template or force -ReplaceDll on CloudRedirect during periodic component update. While app is open, bounded cached background checks and conditional GitHub requests; stage new files and apply safely when Steam is not using them, with UAC helper only for privileged work and parent UI kept open. App updater and component updater versions should be isolated.

## Outcome

- Signal: useful

## Source Nodes

- GameOperationLease
- AppUpdateService