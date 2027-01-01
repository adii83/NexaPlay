"""Windows only. Run after building p04-probe.exe with lifecycle-probe."""
from contextlib import closing, ExitStack
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
from pathlib import Path
import socket
import sqlite3
import sys
from threading import Event, Thread

from playwright.sync_api import sync_playwright

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'p03'))
from games_ui import connect, play
from measure import EXE, OUT, digest, launch, prepare

PROBE = EXE.with_name('p04-probe.exe')
DEST = OUT.parent / '2026-12-28-p04'
ready = Event()
requests = []
bodies = {
    'manifest': dict(schema_version=1, minimum_supported_version=13, latest_version=13, patches=[]),
    'popular': [20, 10], 'new_fix': ['10'], 'fix_games': [{'appid': 10}],
    'steam_games': {'games': [{'appid': 20}]}, 'website_index': [],
    'overrides': {'10': {'catalog': {'title': 'Nexa Fixture Alpha', 'protection': False}}},
}


class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        key = self.path.lstrip('/')
        requests.append(key)
        if key not in bodies or not ready.wait(12):
            self.send_error(404)
            return
        body = json.dumps(bodies[key]).encode()
        self.send_response(200)
        self.send_header('Content-Length', str(len(body)))
        self.send_header('ETag', '"v1"')
        self.end_headers()
        self.wfile.write(body)


def run():
    prepare()
    DEST.mkdir(exist_ok=True)
    data = {'binary': digest(PROBE)}
    with ThreadingHTTPServer(('127.0.0.1', 0), Handler) as server, ExitStack() as cleanup, sync_playwright() as pw:
        Thread(target=server.serve_forever, daemon=True).start()

        cleanup.callback(server.shutdown)
        cleanup.callback(ready.set)

        def configure(root):
            base = f'http://127.0.0.1:{server.server_port}/'
            config = dict(manifest=base+'manifest', feeds={k:base+k for k in bodies if k != 'manifest'})
            (root/'config').mkdir()
            (root/'config/catalog-sources.json').write_text(json.dumps(config))

        def open_probe(setup=None):
            with socket.socket() as sock:
                sock.bind(('127.0.0.1', 0))
                port = sock.getsockname()[1]
            args = f'--remote-debugging-port={port} --remote-debugging-address=127.0.0.1'
            return launch(True, args, exe=PROBE, setup=setup), port

        probe, port = open_probe()
        with probe:
            play(connect(pw, port), data, DEST)
        probe, port = open_probe(configure)
        with probe as (_, root, _):
            page = connect(pw, port)
            page.locator(".game-card").first.wait_for()
            search = page.locator('input[type=search]')
            search.fill('10')
            search.press('Enter')
            page.get_by_text('Counter-Strike', exact=True).wait_for()
            ready.set()
            page.get_by_text('Nexa Fixture Alpha', exact=True).wait_for(timeout=15000)
            assert search.input_value() == '10'
            assert page.locator('.game-card').count() == 1
            assert page.locator('.game-card .protected').count() == 0
            assert sorted(requests) == sorted(bodies)
            with closing(sqlite3.connect((root/'data/catalog.sqlite').as_uri()+'?mode=ro', uri=True)) as db:
                assert db.execute('SELECT generation FROM migration_state').fetchone() == (1,)
                assert db.execute('SELECT COUNT(*) FROM migration_sources').fetchone() == (6,)
            data['localThenRefreshed'] = True
            data['requests'] = sorted(requests)
            page.screenshot(path=DEST/'refreshed.png')

    (DEST/'native.json').write_text(json.dumps(data, indent=2)+'\n')
    print(data)


if __name__ == '__main__':
    run()
