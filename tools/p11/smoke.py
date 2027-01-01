"""Exercise the local permission helper and isolated file operation from WebView2."""
from http.server import ThreadingHTTPServer
import json
from pathlib import Path
import socket
import sys
from threading import Thread
from zipfile import ZipFile
from playwright.sync_api import expect, sync_playwright

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/p06'))
import smoke as fixture

PROBE = ROOT / 'target/release/p11-probe.exe'
DEST = ROOT / 'docs/ai/checkpoints/assets/2026-12-30-p11'


def run():
    fixture.prepare()
    fixture.mode = 'premium'
    DEST.mkdir(parents=True, exist_ok=True)
    fixture.feeds['fix_games'] = [
        dict(appid=10, target_appid="20", title='Test Target', premium=True, category='ea',
             files=[dict(part=1, filename='sample.zip', gdrive_url='https://fixture.test/sample.zip')]),
        dict(appid=10, target_appid=0, category='ea', title='Invalid')]
    with ThreadingHTTPServer(('127.0.0.1', 0), fixture.Handler) as server, sync_playwright() as pw:
        Thread(target=server.serve_forever, daemon=True).start()
        base = f'http://127.0.0.1:{server.server_port}/'

        def setup(root):
            fixture.config(root, base, 'license.dat')
            (root/'config/catalog-sources.json').write_text(json.dumps(
                dict(feeds={k: base+k for k in fixture.feeds})))
            source = root/'plugin-fixture/bypass/10'
            source.mkdir(parents=True)
            with ZipFile(source/'sample.zip', 'w') as archive:
                archive.writestr('inert.txt', b'fixture')
            steam = root/'steam-fixture'
            (steam/'steamapps/common/Example').mkdir(parents=True)
            (steam/'steamapps/appmanifest_20.acf').write_text('"appid" "20"\n"installdir" "Example"\n')
            (steam/'running').write_bytes(b'normal')

        with socket.socket() as sock:
            sock.bind(('127.0.0.1', 0))
            port = sock.getsockname()[1]
        flags = f'--remote-debugging-port={port} --remote-debugging-address=127.0.0.1'
        with fixture.launch(True, flags, case='license', exe=PROBE, setup=setup) as (_, root, _):
            page = fixture.connect(pw, port)
            page.set_default_timeout(12000)
            page.route('https://**/*', lambda route: route.abort())
            errors = []
            page.on('pageerror', lambda e: errors.append(str(e)))
            steam = root/'steam-fixture'
            target = steam/'steamapps/common/Example/inert.txt'
            panel = page.locator('.detail .operations')
            def click(label):
                panel.get_by_role('button', name=label, exact=True).click()
            try:
                page.locator('.recent-strip button').first.wait_for(timeout=25000)
                page.locator('nav [href="#bypass"]').click()
                listing = page.locator('.collection:visible')
                listing.locator('select').select_option('ea')
                card = listing.locator('.game-card')
                expect(card).to_have_count(1)
                card.click()
                expect(page.locator('.detail')).to_contain_text('Target AppID 20')
                click('Mulai Bypass')
                click('Batal')
                assert not target.exists()
                click('Mulai Bypass')
                click('Lanjutkan')
                expect(panel.locator('progress')).to_be_visible()
                expect(panel.get_by_role('button', name='Mulai Bypass')).to_be_disabled()
                click('Batalkan')
                expect(panel).to_contain_text('Proses dibatalkan.')
                assert not target.exists()
                click('Mulai Bypass')
                click('Lanjutkan')
                expect(panel).to_contain_text('Bypass berhasil diterapkan.')
                assert target.read_bytes() == b'fixture'
                assert (steam/'running').exists()
                click('Mulai Bypass')
                click('Lanjutkan')
                expect(panel.locator('progress')).to_be_visible()
                page.locator('.topbar button').click()
                expect(card).to_be_visible()
                card.click()
                expect(panel.get_by_role('button', name='Mulai Bypass')).to_be_enabled()
                expect(panel.locator('[role=status]')).to_have_count(0)
                assert (steam/'running').exists() and not errors, errors
                (DEST/'native.json').write_text(json.dumps(dict(probe=fixture.digest(PROBE),
                    helper=fixture.digest(PROBE.with_name('nexaplay-helper.exe')), display=10,
                    target=20, confirm=True, cancel=True, busy=True, apply=True,
                    invalidTargetRejected=True, back=True), indent=2)+'\n')
                print('P11 WebView2 OK')
            except Exception:
                print(page.locator('body').inner_text()[-1200:], errors)
                raise
        server.shutdown()


if __name__ == '__main__':
    run()
