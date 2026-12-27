# P00 baseline tools

Run only from the Rust migration worktree. These tools characterize C# before any
Rust scaffold/port; they are not shipping code or a production launcher.

## Contract corpus and repository query

Use [Contracts/README.md](Contracts/README.md). `--verify` replays the immutable
synthetic JSONL oracle; `--record` is an explicit new-oracle operation and refuses
overwrite. Query timing uses a disposable copy of the full local seed. Do not
run benchmarks at the same time as builds, GUI samples or other heavy workloads.

## Isolated Release UI snapshot

1. Run `python tools/p00/prepare_baseline.py`. It copies tracked public NexaPlay
   files, the local seed, and sanitized `.cs.example` implementations into
   `.private/p00-20261209/source`; it never copies the three private originals.
2. Publish that snapshot using Visual Studio MSBuild (from repository root):

   ```powershell
   & 'C:/Program Files/Microsoft Visual Studio/18/Community/MSBuild/Current/Bin/MSBuild.exe' `
     '.private/p00-20261209/source/NexaPlay/NexaPlay.csproj' /restore /t:Publish `
     /p:Configuration=Release /p:Platform=x64 /p:RuntimeIdentifier=win-x64 `
     /p:SelfContained=true "/p:PublishDir=$((Get-Location).Path)\.private\p00-20261209\publish\" /nologo /v:minimal
   ```

3. Run `python tools/p00/measure_ui.py --smoke --capture --label visual-01` for
   eight pages, then the same command with a new label and `--size 1000x700` for
   the second physical window size. Keep the desktop available for foreground
   native capture. Capture refuses if another window owns the foreground.
4. After builds/captures finish, run
   `python tools/p00/measure_ui.py --label baseline-01` for five cold-data and
   five warm-data samples. Each label creates fresh run directories and refuses
   reuse. Python needs `psutil` and `Pillow`.

The snapshot changes the AppData folder, DI service composition, initial tutorial
thumbnail, diagnostics and a two-render ready marker. `UiFixture.cs` replaces
license/provider/system/network service adapters with synthetic responses; keeps
real metadata/bootstrap/SQLite/feed readers; and provides local artwork/details.
The runner transforms only the **published** seed's non-null `library_capsule`
values to the local poster. The original seed is unchanged. Never measure the
daily app using these scripts, or substitute its launcher/executable.

Each process receives its own `LOCALAPPDATA` and validated `P00_ROOT`.
Measurement records main PID plus descendants every 100 ms through three seconds
after Home ready. It closes only those PIDs. Cold-data means no runtime DB; the
OS file cache is not flushed. Ready requires loaded Home cards and two rendering
events after the startup overlay closes. CPU/RAM cover this startup/Home interval,
not the peak of every later operation. The profile is offline fixture Release,
not production entitlement/network timing.

Native `*-native.png` files are the visual baseline. WinUI `RenderTargetBitmap`
outputs are diagnostic: they can omit WebView/composition surfaces or produce
overlapping content. Inspect native images before accepting capture. Navigation
is direct fixture frame navigation; it does not certify all sidebar/Back/cancel
interactions. No operation button is clicked, and mutating fixture calls fail.

Snapshots, source fingerprints, full seed, builds and raw samples stay ignored in
`.private`. Reviewed summaries, selected synthetic screenshots and checkpoint
evidence are saved under `docs/ai/checkpoints/`. Compare Rust using
[the frozen acceptance method](../../docs/ai/reference/P00_ACCEPTANCE_AND_CUTOVER.md).
