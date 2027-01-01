"""P12 native update UI. License and feeds are local, packages stay inert."""
from http.server import ThreadingHTTPServer
import json
from pathlib import Path
import socket
import sys
from threading import Thread
from playwright.sync_api import expect, sync_playwright

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/p06'))
import smoke as fixture

PROBE = ROOT / 'target/release/p12-probe.exe'
DEST = ROOT / 'docs/ai/checkpoints/assets/2026-12-30-p12'


def manifest(version):
    return json.dumps(dict(version=version, installerUrl='https://fixture.test/setup.exe',
                           installerSha256='ab'*32, mandatory=True,
                           publishedAt='2026-12-05T06:37:58+07:00',
                           releaseNotes=['  Catatan versi uji  ', ' ']))


def run():
    fixture.prepare()
    DEST.mkdir(parents=True, exist_ok=True)
    with ThreadingHTTPServer(('127.0.0.1', 0), fixture.Handler) as server, sync_playwright() as pw:
        Thread(target=server.serve_forever, daemon=True).start()
        base = f'http://127.0.0.1:{server.server_port}/'

        def setup(root):
            fixture.config(root, base, 'license.dat')
            (root/'config/catalog-sources.json').write_text(json.dumps(
                dict(feeds={k: base+k for k in fixture.feeds})))
            (root/'config/update-stable.json').write_text(manifest('2.0.0'))

        with socket.socket() as sock:
            sock.bind(('127.0.0.1', 0))
            port = sock.getsockname()[1]
        flags = f'--remote-debugging-port={port} --remote-debugging-address=127.0.0.1'
        with fixture.launch(True, flags, case='license', exe=PROBE, setup=setup) as (_, root, _):
            page = fixture.connect(pw, port)
            page.set_default_timeout(18000)
            page.route('https://**/*', lambda route: route.abort())
            errors = []
            page.on('pageerror', lambda e: errors.append(str(e)))
            path = root/'config/update-stable.json'
            page.locator('#update-title').wait_for(timeout=35000)
            page.get_by_text('Nanti',exact=True).click()
            path.write_text(manifest('2.1.0'))
            page.locator('nav a[href="#settings"]').click()
            panel = page.locator('.preferences')
            expect(panel).to_contain_text('Versi 2.0.0 tersedia')
            expect(panel).to_contain_text('Catatan versi uji')
            expect(panel).to_contain_text('Pembaruan penting')
            check = panel.get_by_role('button', name='Periksa pembaruan')
            check.click()
            expect(panel).to_contain_text('Versi 2.1.0 tersedia')
            path.write_text('invalid')
            check.click()
            expect(panel).to_contain_text('Pembaruan belum dapat diperiksa')
            expect(panel).to_contain_text('Versi 2.1.0 tersedia')
            path.write_text(manifest('0.1.0'))
            check.click()
            expect(panel).to_contain_text('Versi sudah terbaru')
            expect(panel).not_to_contain_text('Pembaruan penting')
            assert not errors, errors
            (DEST/'native.json').write_text(json.dumps(dict(probe=fixture.digest(PROBE),
                plan=fixture.mode, dismissMandatory=True, cooldown=True, forced=True,
                cachedOnError=True, current=True), indent=2)+'\n')
            print('P12 WebView2 OK')
        server.shutdown()


if __name__ == '__main__':
    run()
