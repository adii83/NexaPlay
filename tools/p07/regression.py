"""Exercise P06 and P05 on the P07 binary with separate evidence folders."""
from pathlib import Path
import sys

from playwright.sync_api import expect

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/p06'))
import smoke
import regression


def accept(page):
    dialog = page.locator('.sharing-notice[open]')
    expect(dialog).to_be_visible()
    dialog.locator('input').first.check()
    dialog.locator('input').last.check()
    dialog.get_by_text('Lanjutkan').click()
    expect(dialog).not_to_be_visible()


if __name__ == '__main__':
    smoke.PROBE = ROOT / 'target/release/p07-probe.exe'
    smoke.DEST = ROOT / 'docs/ai/checkpoints/assets/2026-12-30-p07/p06'
    smoke.DEST.mkdir(parents=True, exist_ok=True)
    smoke.run(accept)
    smoke.events = []
    regression.run(accept)
