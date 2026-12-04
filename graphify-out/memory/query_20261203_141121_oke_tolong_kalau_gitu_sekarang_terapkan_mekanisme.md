---
type: "query"
date: "2026-12-03T14:11:21.965830+00:00"
question: "oke tolong kalau gitu sekarang terapkan mekanisme ini dilokal, saya akan update ini jika sudah semuanya aman digithub nanti"
contributor: "graphify"
outcome: "useful"
source_nodes: ["FixEntry", "BypassAppIdRules", "BypassExecutionService", "BypassTargetAppIdChecks"]
---

# Q: oke tolong kalau gitu sekarang terapkan mekanisme ini dilokal, saya akan update ini jika sudah semuanya aman digithub nanti

## Answer

Expanded via project vocabulary: FixEntry, GetFixAsync, BypassExecutionService, HasFixAvailable, target_appid. Implementasi lokal selesai: TargetAppId opsional dengan fallback AppId; parser menolak mapping invalid; pencarian direct AppId diprioritaskan lalu target untuk bypass file; gerbang Denuvo mengenali keduanya; worker deteksi folder dan sinkronisasi Launch Options memakai EffectiveTargetAppId; API Add Game dan Lua tetap AppID pilihan; salinan kartu dan Home mempertahankan mapping. Build dan seluruh self-check Debug/Release lulus. 47 assertion target dan 58 worker juga lulus dengan satu CPU/heap managed 128 MiB. Game nyata belum diuji. Tidak ada commit/push/deploy atau perubahan feed aktif. Lihat NexaPlay/BYPASS_TARGET_APPID_2026-12-03.md.

## Outcome

- Signal: useful

## Source Nodes

- FixEntry
- BypassAppIdRules
- BypassExecutionService
- BypassTargetAppIdChecks