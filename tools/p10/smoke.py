"""Online-Fix on a disposable WebView2 migration profile with inert ZIP bytes."""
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

PROBE = ROOT / 'target/release/p10-probe.exe'
DEST = ROOT / 'docs/ai/checkpoints/assets/2026-12-30-p10'


def run():
    fixture.prepare()
    fixture.mode = 'premium'
    DEST.mkdir(parents=True, exist_ok=True)
    with ThreadingHTTPServer(('127.0.0.1', 0), fixture.Handler) as server, sync_playwright() as pw:
        Thread(target=server.serve_forever, daemon=True).start()
        base = f'http://127.0.0.1:{server.server_port}/'

        def setup(root):
            fixture.config(root, base, 'license.dat')
            (root/'config/catalog-sources.json').write_text(json.dumps(
                dict(feeds={k: base+k for k in fixture.feeds})))
            online = root/'plugin-fixture/online'
            online.mkdir(parents=True)
            files = [dict(filename=f'part{i}.zip', gdrive_id=f'fixture-test-{i}') for i in range(2)]
            (online/'online_fix.json').write_text(json.dumps([dict(appid=10, files=files)]))
            for i, name in enumerate(['data.txt', 'unsteam.ini']):
                with ZipFile(online/files[i]['gdrive_id'], 'w') as archive:
                    archive.writestr('10/'+name, b'fixture-<appid>')
            steam = root/'steam-fixture'
            game = steam/'steamapps/common/Example'
            game.mkdir(parents=True)
            (steam/'steamapps/appmanifest_10.acf').write_text('"appid" "10"\n"installdir" "Example"\n')
            (game/'data.txt').write_bytes(b'original')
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
            game = steam/'steamapps/common/Example'
            card = page.locator('.games-panel .game-card')
            panel = page.locator('.detail .operations')
            def click(label):
                panel.get_by_role('button', name=label, exact=True).click()
            try:
                page.locator('.recent-strip button').first.wait_for(timeout=25000)
                page.locator('nav [href="#games"]').click()
                search = page.locator('.games-panel input[type=search]')
                search.fill('10')
                search.press('Enter')
                expect(card).to_have_count(1)
                card.click()
                click('Online-Fix')
                click('Batal')
                assert (game/'data.txt').read_bytes() == b'original'
                click('Online-Fix')
                click('Terapkan')
                expect(panel.locator('progress')).to_be_visible()
                expect(panel.get_by_role('button', name='Restart Steam')).to_be_disabled()
                click('Batalkan')
                expect(panel).to_contain_text('Proses dibatalkan.')
                assert (steam/'running').exists() and (game/'data.txt').read_bytes() == b'original'
                click('Online-Fix')
                click('Terapkan')
                expect(panel).to_contain_text('Online-Fix berhasil diterapkan.')
                assert (game/'data.txt').read_bytes() == b'fixture-<appid>'
                assert (game/'unsteam.ini').read_bytes() == b'fixture-10'
                log = game/'.nexaplay-onlinefix/10/transaction.json'
                assert json.loads(log.read_text())['State'] == 'Applied'
                (game/'data.txt').write_bytes(b'user')
                click('Online-Fix')
                click('Hapus')
                expect(panel).to_contain_text('File game berubah.')
                assert (game/'data.txt').read_bytes() == b'user' and log.exists()
                (game/'data.txt').write_bytes(b'fixture-<appid>')
                click('Online-Fix')
                click('Hapus')
                expect(panel).to_contain_text('file asli dipulihkan.')
                assert (game/'data.txt').read_bytes() == b'original'
                assert not (game/'unsteam.ini').exists() and not log.exists()
                click('Online-Fix')
                click('Terapkan')
                expect(panel.locator('progress')).to_be_visible()
                page.locator('.topbar button').click()
                expect(card).to_be_visible()
                card.click()
                expect(panel.get_by_role('button', name='Online-Fix')).to_be_enabled()
                assert (steam/'running').exists() and not log.exists()
                assert not errors, errors
                (DEST/'native.json').write_text(json.dumps(dict(probe=fixture.digest(PROBE),
                    confirm=True, cancel=True, busy=True, apply=True, restore=True,
                    protected=True, back=True, twoPackages=True), indent=2)+'\n')
                print('P10 WebView2 OK')
            except Exception:
                print(page.locator('body').inner_text()[-1200:], errors)
                raise
        server.shutdown()


if __name__ == '__main__':
    run()
