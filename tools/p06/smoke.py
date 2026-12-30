"""Windows WebView2 P06 acceptance. No production access or real license keys."""
from contextlib import ExitStack, contextmanager
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
from pathlib import Path
import socket
import sqlite3
import sys
from threading import Event, Thread
import time
from unittest.mock import patch

from playwright.sync_api import sync_playwright, expect

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/p03'))
from measure import EXE, OUT, digest, launch, prepare
from games_ui import connect, play

PROBE = EXE.with_name('p06-probe.exe')
DEST = OUT.parent / '2026-12-29-p06'
VECTOR = json.loads(Path(__file__).with_name('vector.json').read_text())
KEY = 'NXP-TEST-TEST-TEST-TEST'
events = []
mode = 'standard'
hold = Event()
feeds = dict(popular=[20,10],new_fix=[10,20],fix_games=[dict(appid=10,title='Test',premium=True)],
             steam_games=[dict(appid=20,title='Sharing Demo',category='steam-sharing',protection=True)],
             website_index=[30],overrides={'20':{'catalog':{'protection':False}}})


class Handler(BaseHTTPRequestHandler):
    def log_message(self,*args):
        pass

    def reply(self, value, code=200):
        body = json.dumps(value).encode()
        self.send_response(code)
        self.send_header('Content-Type','application/json')
        self.send_header('Content-Length', str(len(body)))
        self.end_headers()
        try:
            self.wfile.write(body)
        except OSError:
            pass

    def do_POST(self):
        assert self.path == '/rest/v1/rpc/activate_license'
        assert self.headers['apikey'] == 'test-only'
        assert self.headers['Authorization'] == 'Bearer test-only'
        assert self.headers['Prefer'] == 'return=representation'
        data = json.loads(self.rfile.read(int(self.headers['Content-Length'])))
        assert data == dict(p_license_key=KEY, p_device_id=VECTOR['device'])
        selected = mode
        events.append('validate-'+selected)
        if selected == 'disconnect':
            self.connection.shutdown(socket.SHUT_RDWR)
            return
        if selected == 'http':
            return self.reply({},403)
        if selected == 'hold':
            hold.wait(16)
            return self.reply(dict(status='success',plan='premium'))
        if selected in ('standard','premium'):
            return self.reply(dict(status='success',plan=selected))
        self.reply(dict(status='error',reason=selected))

    def do_GET(self):
        key = self.path.lstrip('/')
        events.append(key)
        if key not in feeds:
            self.reply({},404)
        else:
            self.reply(feeds[key])


def config(root,base,copy=None):
    directory = root/'config'
    directory.mkdir(exist_ok=True,parents=True)
    data = dict(schemaVersion=1,license=dict(url=base,anonKey='test-only',storeSecret='synthetic-only-06'))
    (directory/'secrets.json').write_text(json.dumps(data))
    if copy:
        (root/'license').mkdir(exist_ok=True)
        (root/'license'/copy).write_text(VECTOR['encoded'])


def run(on_sharing=None):
    global mode
    prepare()
    DEST.mkdir(exist_ok=True)
    results={'probe':digest(PROBE),'statuses':[]}
    with ThreadingHTTPServer(('127.0.0.1',0),Handler) as server, ExitStack() as stack, sync_playwright() as pw:
        Thread(target=server.serve_forever,daemon=True).start()
        stack.callback(server.shutdown)
        stack.callback(hold.set)
        base=f'http://127.0.0.1:{server.server_port}/'
        stack.enter_context(patch.dict(os.environ, {'NEXAPLAY_LICENSE_PROFILE':'standard',
                                                   'NEXAPLAY_STANDARD_KEY_FILE':'missing-test-key.txt'}))

        @contextmanager
        def session(setup, case='license'):
            with socket.socket() as sock:
                sock.bind(('127.0.0.1',0))
                port=sock.getsockname()[1]
            flags=f'--remote-debugging-port={port} --remote-debugging-address=127.0.0.1'
            with launch(True,flags,case=case,exe=PROBE,setup=setup) as (_,root,_):
                page=connect(pw,port)
                page.set_default_timeout(12000)
                errors=[]
                page.on('pageerror',lambda e:errors.append(str(e)))
                page.route('https://**/*',lambda route:route.abort())
                try:
                    yield page,root
                    assert not errors, errors
                    for log in (root/'logs').glob('*.jsonl'):
                        text=log.read_text()
                        assert all(s not in text for s in [KEY,VECTOR['device'],'synthetic-only-06','test-only'])
                except Exception:
                    print('Failure', events, page.locator('body').inner_text()[:600],errors)
                    raise

        def setup(root):
            config(root,base)
            (root/'config/catalog-sources.json').write_text(json.dumps(dict(feeds={k:base+k for k in feeds})))
            (root/'config/update-status.json').write_text('{"latest":"2.5.0"}')
            for file in ['plugin-fixture/state.txt','steam-fixture/steam.exe','steam-fixture/steamapps/appmanifest_20.acf']:
                path=root/file
                path.parent.mkdir(exist_ok=True,parents=True)
                path.write_text('keep')
        with session(setup) as (page,root):
            entry=page.locator('#license-key')
            entry.wait_for()
            assert not events and not page.locator('nav').count()
            page.screenshot(path=DEST/'activation.png')
            blocked=page.evaluate("""async () => {
              try { await window.__TAURI_INTERNALS__.invoke('browse',{schemaVersion:1,request:{kind:'home',offset:0,limit:5}}); }
              catch(e) {return e.code;}
            }""")
            assert blocked=='license_required',blocked
            def activate():
                entry.fill('  '+KEY.lower()+'  ')
                page.get_by_role('button',name='Aktifkan',exact=True).click()
            mode='hold'
            activate()
            for _ in range(60):
                if events:break
                page.wait_for_timeout(50)
            assert events==['validate-hold']
            page.get_by_text('Batalkan',exact=True).click()
            expect(page.get_by_role('alert')).to_contain_text('dibatalkan')
            hold.set()
            page.wait_for_timeout(300)
            assert not (root/'license/license.dat').exists()
            results['cancelled']=True
            for mode,word in [('banned','diblokir'),('reset','direset'),('not_found','tidak ditemukan'),
                              ('wrong_device','perangkat lain'),('http','tidak valid'),('disconnect','belum dapat dihubungi')]:
                activate()
                expect(page.get_by_role('alert')).to_contain_text(word,timeout=12000)
                assert not page.locator('nav').count()
                results['statuses'].append(mode)
            hold.clear()
            mode='hold'
            activate()
            expect(page.get_by_role('alert')).to_contain_text('Koneksi terputus',timeout=15000)
            results['statuses'].append('offline')
            hold.set()
            assert not any(k in feeds for k in events)
            mode='standard'
            activate()
            page.locator('#update-title').wait_for()
            assert page.locator('.home-panel').is_visible()
            page.screenshot(path=DEST/'update.png')
            page.get_by_text('Nanti',exact=True).click()
            expect(page.locator('.recent-strip button')).to_have_count(2,timeout=12000)
            assert KEY not in page.locator('body').inner_text()
            assert KEY not in (root/'license/license.dat').read_text()
            assert (root/'license/device_id.cache').read_text()==VECTOR['device']
            assert not (root/'license/development-licenses/standard/license.dat').exists()
            assert events.index('validate-standard')<events.index('popular')
            results['releaseIgnoresDevelopment']=True
            nav=lambda key:page.locator(f'nav a[href="#{key}"]').click()
            nav('sharing')
            if on_sharing:
                on_sharing(page)
            page.locator('.collection:visible').get_by_text('Sharing Demo',exact=True).click()
            expect(page.locator('#premium-title')).to_be_visible()
            page.screenshot(path=DEST/'premium-required.png')
            page.get_by_text('Kembali ke daftar').click()
            expect(page.locator('.collection:visible select')).to_have_value('steam-sharing')
            nav('games')
            search=page.locator('.games-panel input[type=search]')
            search.fill('20')
            search.press('Enter')
            expect(page.locator('.games-panel .game-card')).to_have_count(1)
            page.locator('.games-panel .game-card').click()
            expect(page.locator('.detail strong')).to_have_text('Team Fortress Classic')
            assert 'Denuvo' not in page.locator('.facts').inner_text()
            assert 'Game ini dilindungi' not in page.locator('.detail').inner_text()
            page.locator('.routes button').first.click()
            expect(page.locator('#premium-title')).to_be_visible()
            page.get_by_text('Kembali ke daftar').click()
            expect(page.locator('.detail strong')).to_have_text('Team Fortress Classic')
            results['standardListAndProtectedDetail']=True
            nav('settings')
            expect(page.locator('.preferences')).to_contain_text('Terdeteksi')
            page.screenshot(path=DEST/'settings.png')
            page.get_by_label('Tampilan ringkas').check()
            expect(page.locator('.notice')).to_have_text('Pilihan tersimpan.')
            nav('home')
            page.wait_for_timeout(300)
            assert not page.locator('dialog[open]').count()
            nav('settings')
            expect(page.get_by_label('Tampilan ringkas')).to_be_checked()
            page.get_by_text('Load Games',exact=True).click()
            expect(page.locator('.notice')).to_have_text('Daftar game sudah diperbarui.',timeout=12000)
            assert events.count('popular')==2
            def count():
                db=sqlite3.connect((root/'data/catalog.sqlite').as_uri()+'?mode=ro',uri=True)
                try:
                    return db.execute('SELECT count(*) FROM migration_sources').fetchone()[0]
                finally:
                    db.close()
            assert count()==6
            for folder in ['details','covers']:
                (root/'cache'/folder/'test.bin').write_bytes(b'test')
            page.get_by_text('Clear Cache',exact=True).click()
            expect(page.locator('.notice')).to_contain_text('dibersihkan')
            assert count()==6 and not list((root/'cache').glob('*/test.bin'))
            assert (root/'license/license.dat').exists()
            page.get_by_text('Clear Data',exact=True).click()
            page.get_by_text('Batal',exact=True).click()
            assert count()==6
            page.get_by_text('Clear Data',exact=True).click()
            started=time.monotonic()
            page.get_by_role('button',name='Atur ulang',exact=True).click()
            entry.wait_for(timeout=90000)
            results['resetSeconds']=round(time.monotonic()-started,2)
            assert count()==0 and not (root/'license/license.dat').exists()
            assert not (root/'license/device_id.cache').exists()
            assert (root/'plugin-fixture/state.txt').read_text()=='keep'
            assert (root/'steam-fixture/steam.exe').read_text()=='keep'
            assert (root/'config/secrets.json').exists()
            results['resetIsolation']=True
            mode='premium'
            activate()
            expect(page.locator('.recent-strip button')).to_have_count(2,timeout=12000)
            nav('sharing')
            if on_sharing:
                on_sharing(page)
            page.locator('.collection:visible').get_by_text('Sharing Demo',exact=True).click()
            expect(page.locator('.detail strong')).to_have_text('Sharing Demo')
            results['premiumDetail']=True
            nav('settings')
            expect(page.get_by_label('Tampilan ringkas')).not_to_be_checked()
            cdp=page.context.new_cdp_session(page)
            cdp.send('Emulation.setDeviceMetricsOverride',dict(width=360,height=480,deviceScaleFactor=2,mobile=False))
            page.wait_for_timeout(450)
            assert page.locator('main').evaluate('m=>m.scrollWidth<=m.clientWidth+1')
            page.screenshot(path=DEST/'settings-small.png')
            page.get_by_text('Nonaktifkan',exact=True).click()
            page.get_by_text('Nonaktifkan lisensi',exact=True).click()
            entry.wait_for()
            assert not (root/'license/license.dat').exists()
            results['deactivated']=True

        def corrupt(root):
            config(root,base,'license.dat')
            (root/'license/license.dat').write_text('invalid')
        before=len(events)
        with session(corrupt) as (page,root):
            expect(page.get_by_role('alert')).to_contain_text('tidak valid')
            assert len(events)==before and not page.locator('nav').count()
        results['invalidCopyRejected']=True
        for mode in ['reset','banned','not_found']:
            with session(lambda root:config(root,base,'license.dat')) as (page,root):
                page.locator('#license-key').wait_for()
                assert not (root/'license/license.dat').exists()
        results['revocations']=True
        mode='standard'
        with session(lambda root:config(root,base,'gamehub-copy.dat')) as (page,root):
            expect(page.locator('.profile-label')).to_contain_text('Standard')
            assert (root/'license/license.dat').exists() and not (root/'license/gamehub-copy.dat').exists()
            results['legacyRevalidated']=True
        mode='premium'
        with session(lambda root:config(root,base,'license.dat'),'games') as (page,root):
            results['games']={}
            play(page,results['games'],DEST)
        results['events']=events
        (DEST/'native.json').write_text(json.dumps(results,indent=2)+'\n')
        print(results)


if __name__=='__main__':
    run()
