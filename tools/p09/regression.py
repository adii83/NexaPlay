"""Rerun the P07, P06 and P05 scenarios on the current P09 release probe."""
from pathlib import Path
from runpy import run_path

ROOT = Path(__file__).resolve().parents[2]
PROBE = ROOT / 'target/release/p09-probe.exe'
DEST = ROOT / 'docs/ai/checkpoints/assets/2026-12-30-p09'
sharing = run_path(str(ROOT/'tools/p07/smoke.py'))
run = sharing['run']
run.__globals__.update(PROBE=PROBE, DEST=DEST/'p07')
run()
earlier = run_path(str(ROOT/'tools/p07/regression.py'))
license_tests = earlier['smoke']
license_tests.PROBE = PROBE
license_tests.DEST = DEST/'p06'
license_tests.events = []
license_tests.mode = 'standard'
license_tests.run(earlier['accept'])
license_tests.events = []
earlier['regression'].run(earlier['accept'])
