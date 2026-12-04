# Embedded Bypass extraction helper

UnRAR 7.13 x64 freeware, Copyright (c) 1993–2025 Alexander Roshal.

Copied without modification from the user-owned NexaPlay Tools source:
`bot_tele_nexaplay/nexaplay_local/client/assets/legacy/UnRAR.exe`.
Size: 561872 bytes. SHA256:
`0d6b63ab2cf10c9b55eabc046580fcbf36c85f9459d3c2316493315674aadc72`.

Embedded as `NexaPlay.Bypass.UnRAR.exe` in app and SelfCheck. The runtime verifies
this hash before running the helper. Replacing the helper requires updating the
expected hash and rerunning encrypted multipart/corruption/locking tests.
