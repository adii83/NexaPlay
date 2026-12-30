"""P07 WebView2 probe. All HTTP traffic for accounts goes to the disposable fixture."""
from contextlib import ExitStack
from http.server import ThreadingHTTPServer
import json
from pathlib import Path
import socket
import sqlite3
import sys
from threading import Thread
import time

from playwright.sync_api import expect, sync_playwright

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / 'tools/p06'))
import smoke as license_fixture

PROBE = ROOT / 'target/release/p07-probe.exe'
DEST = ROOT / 'docs/ai/checkpoints/assets/2026-12-30-p07'
A, B, C, D = [f'{x*8}-{x*4}-{x*4}-{x*4}-{x*12}' for x in 'abcd']
API = '/api/app/v1/steam-sharing/20'
card = dict(appid=20, access_id=A, account_id=B, category='third-party')
feeds = dict(license_fixture.feeds, steam_games=[
    dict(appid=20, title='Local Alpha', username='private-alpha', password='hidden-alpha',
         category='steam-sharing', dapatkan_kode=False, protection=True, poster='/logo.png'),
    dict(appid=20, title='Local Beta', username='private-beta', password='hidden-beta',
         category='steam-sharing', dapatkan_kode=True, protection=True)],
    website_index=dict(api_version=1, cards=[dict(card, password='hidden-web-index'), card, dict(card, account_id=D, category='regular')]))
events = []
requests = []
state = dict(revision=7, available=True, delay=0, redirect=False)


class Handler(license_fixture.Handler):
    def do_GET(self):
        events.append(self.path)
        assert not self.headers.get('Authorization')
        if self.path == API:
            if state['redirect']:
                self.send_response(302)
                self.send_header('Location', '/forbidden')
                self.end_headers()
                return
            time.sleep(state['delay'])
            return self.reply(dict(api_version=1, appid=20, accesses=[dict(access_id=A,accounts=[
                dict(account_id=D, revision=4, platform='steam',code=dict(required=False)),
                dict(account_id=B, revision=state['revision'], platform='steam', password='hidden-web',
                     code=dict(available=state['available'])),
                dict(account_id=C, revision=8, platform='ea',code=dict(expired=True))])]))
        if self.path[1:] in feeds:
            return self.reply(feeds[self.path[1:]])
        self.reply({},404)

    def do_POST(self):
        if self.path == '/rest/v1/rpc/activate_license':
            return super().do_POST()
        events.append(self.path)
        body = json.loads(self.rfile.read(int(self.headers['Content-Length'])))
        if self.path=='/native-report':
            assert body['chat_id']=='fixture-only' and 'AppID 20' in body['text']
            assert 'private-' not in body['text'] and 'hidden-' not in body['text']
            assert 'locked' in body['text'] and 'test' in body['text']
            return self.reply(dict(ok=True))
        assert self.path == f'{API}/accesses/{A}/accounts/{B}/report'
        assert body == dict(revision=7,reason='locked',note='test')
        assert self.headers['Idempotency-Key']
        requests.append(self.headers['Idempotency-Key'])
        if len(requests)>1:
            return self.reply(dict(api_version=1,retry_after_seconds=300),429)
        time.sleep(.25)
        self.reply(dict(api_version=1,delivered=True))


def exercise(page,root,mode,results):
    nav=lambda key: page.locator(f'nav [href="#{key}"]').click()
    tab=lambda label:page.locator('.sharing-tabs').get_by_text(label,exact=True).click()
    back=lambda:page.locator('.topbar button').click()
    notice=page.locator('.sharing-notice[open]')
    cards=page.locator('.collection:visible .game-card')
    panel=page.locator('.sharing-panel')
    invoke=lambda req: page.evaluate("""async request=>{
      try{return await window.__TAURI_INTERNALS__.invoke("sharing",{schemaVersion:1,request})}
      catch(e){return e.code}
    }""",req)
    def accept(remember=False):
        expect(notice).to_be_visible()
        proceed=notice.get_by_text('Lanjutkan')
        expect(proceed).to_be_disabled()
        notice.locator('input').first.check()
        if remember:
            notice.locator('input').last.check()
        proceed.click()
        expect(notice).not_to_be_visible()
    expect(page.locator('.recent-strip button')).to_have_count(2,timeout=20000)
    nav('sharing')
    expect(notice).to_be_visible()
    page.screenshot(path=DEST/'rules.png')
    page.keyboard.press('Escape')
    expect(page.locator('.home-panel')).to_be_visible()
    nav('sharing')
    accept()
    expect(cards).to_have_count(2)
    expect(cards.locator('.badge')).to_have_count(0)
    assert invoke(dict(kind='snapshot',appId=20,selection=dict(generation=0,index=0),url='https://invalid.test/'))=='invalid_payload'
    if mode=='standard':
        assert invoke(dict(kind='snapshot',appId=20,selection=dict(generation=0,index=0)))=='premium_required'
        cards.get_by_text('Local Alpha').click()
        expect(page.locator('#premium-title')).to_be_visible()
        page.get_by_text('Kembali ke daftar').click()
        expect(cards).to_have_count(2)
        assert API not in events
        results['standard']=True
        return
    cards.get_by_text('Local Alpha').click()
    expect(panel).to_contain_text('Tidak Diperlukan')
    expect(panel.locator('.guard-status')).to_have_count(1)
    assert not panel.get_by_text('Periksa status').count()
    first=panel.locator('h3').inner_text()
    page.screenshot(path=DEST/'local.png')
    dialog=page.locator('.sharing-report[open]')
    file=root/'data/sharing.sqlite'
    def count():
        db=sqlite3.connect(file.as_uri()+'?mode=ro',uri=True)
        try:
            return db.execute('SELECT COUNT(*) FROM reports').fetchone()[0]
        finally:
            db.close()
    def report():
        panel.get_by_text('Laporkan Masalah').first.click()
        dialog.locator('select').select_option('locked')
        dialog.locator('textarea').fill('test')
        button=dialog.get_by_text('Kirim Laporan')
        button.evaluate('(b)=>{b.click();b.click()}')
        expect(dialog.get_by_text('Selesai')).to_be_visible()
    def close():
        dialog.get_by_text('Selesai').click()
    panel.get_by_text('Laporkan Masalah').click()
    dialog.get_by_text('Batal').click()
    assert count()==0
    report()
    expect(dialog).to_contain_text('terkirim')
    close()
    report()
    expect(dialog).to_contain_text('Batas laporan')
    close()
    assert count()==1 and API not in events and events.count('/native-report')==1
    back()
    cards.get_by_text('Local Beta').click()
    expect(panel).to_contain_text('belum tersedia')
    assert panel.locator('h3').inner_text()!=first
    panel.get_by_text('Periksa status').click()
    expect(panel).to_have_attribute('aria-busy','false')
    assert API not in events
    with sqlite3.connect((root/'data/catalog.sqlite').as_uri()+'?mode=ro',uri=True) as db:
        cached=db.execute("SELECT body FROM migration_sources WHERE kind='website_index'").fetchone()[0]
        assert 'hidden-web-index' not in cached and len(json.loads(cached))==2
        assert 'hidden-' not in db.execute("SELECT body FROM migration_sources WHERE kind='steam_games'").fetchone()[0]
    back()
    tab('Pihak Ketiga')
    expect(cards).to_have_count(1)
    expect(cards).to_contain_text('Web')
    tab('Pihak Ketiga')
    expect(cards).to_have_count(1)
    expect(cards.locator('img')).to_have_attribute('src','/logo.png')
    page.screenshot(path=DEST/'list.png')
    cards.click()
    expect(panel).to_contain_text('bbbbbbbb')
    expect(panel).to_contain_text('cccccccc')
    expect(panel).not_to_contain_text('dddddddd')
    expect(panel).to_contain_text('kedaluwarsa')
    assert 'hidden-' not in page.locator('body').inner_text()
    expect(page.locator('#page-title')).to_have_text('Detail Steam Sharing')
    expect(panel).to_contain_text('EA')
    panel.scroll_into_view_if_needed()
    page.screenshot(path=DEST/'website.png')
    state['available']=False
    panel.get_by_text('Periksa status').first.click()
    expect(panel).to_contain_text('belum tersedia')
    expect(panel).to_contain_text('bbbbbbbb')
    report()
    expect(dialog).to_contain_text('terkirim')
    close()
    assert len(requests)==1
    report()
    expect(dialog).to_contain_text('5 menit')
    close()
    assert count()==1 and len(set(requests))==2
    state['revision']=9
    panel.get_by_text('Periksa status').first.click()
    expect(panel).to_contain_text('Pilihan akun berubah')
    expect(panel.get_by_text('Laporkan Masalah').first).to_be_disabled()
    back()
    page.locator('.sharing-submenu').get_by_text('Reguler').click()
    expect(page.locator('.sharing-tabs').get_by_text('Reguler')).to_have_attribute('aria-pressed','true')
    expect(cards).to_contain_text('Reguler')
    cards.click()
    expect(panel).to_contain_text('dddddddd')
    expect(panel).not_to_contain_text('bbbbbbbb')
    cdp=page.context.new_cdp_session(page)
    cdp.send('Emulation.setDeviceMetricsOverride',dict(width=360,height=480,deviceScaleFactor=2,mobile=False))
    panel.scroll_into_view_if_needed()
    page.wait_for_timeout(400)
    assert page.locator('main').evaluate('m=>m.scrollWidth<=m.clientWidth+1')
    assert page.locator('main').evaluate('m=>m.scrollHeight>m.clientHeight')
    page.screenshot(path=DEST/'small.png')
    cdp.send('Emulation.clearDeviceMetricsOverride')
    back()
    nav('home')
    nav('sharing')
    accept(True)
    page.locator('.sharing-tabs .rules').click()
    notice.get_by_text('Tutup').click()
    nav('home')
    nav('sharing')
    expect(cards).to_have_count(1)
    expect(notice).not_to_be_visible()
    state['redirect']=True
    cards.click()
    expect(panel).to_contain_text('belum dapat dimuat')
    assert '/forbidden' not in events
    state.update(redirect=False, delay=7)
    panel.get_by_role('button', name='Coba lagi',exact=True).click()
    expect(panel).to_contain_text('belum dapat dimuat',timeout=11000)
    state['delay']=1
    panel.get_by_role('button', name='Coba lagi',exact=True).click()
    expect(panel).to_contain_text('Memuat akun')
    nav('home')
    page.wait_for_timeout(1300)
    assert not panel.count() and not dialog.count()
    assert all('/code' not in path for path in events)
    for log in (root/'logs').glob('*.jsonl'):
        assert all(word not in log.read_text() for word in ['private-alpha','hidden-','private-beta',A,B,C])
    results.update(premium=True,staleRejected=True, nativeReports=count(), websiteRequests=len(requests),
                   timeout=True, redirectRejected=True, disposed=True, visits=True, small=True)


def run():
    license_fixture.prepare()
    DEST.mkdir(exist_ok=True,parents=True)
    results=dict(probe=license_fixture.digest(PROBE))
    with ThreadingHTTPServer(('127.0.0.1',0),Handler) as server, ExitStack() as stack, sync_playwright() as pw:
        Thread(target=server.serve_forever,daemon=True).start()
        stack.callback(server.shutdown)
        base=f'http://127.0.0.1:{server.server_port}/'
        def setup(root):
            license_fixture.config(root,base,'license.dat')
            config=root/'config/secrets.json'
            data=json.loads(config.read_text())
            data['accountReports']=dict(botToken='fixture-only',chatId='fixture-only')
            config.write_text(json.dumps(data))
            (root/'config/catalog-sources.json').write_text(json.dumps(dict(feeds={k:base+k for k in feeds})))
        for mode in ['standard','premium']:
            license_fixture.mode=mode
            with socket.socket() as sock:
                sock.bind(('127.0.0.1',0))
                port=sock.getsockname()[1]
            flags=f'--remote-debugging-port={port} --remote-debugging-address=127.0.0.1'
            with license_fixture.launch(True,flags,case='license',exe=PROBE,setup=setup) as (_,root,_):
                page=license_fixture.connect(pw,port)
                page.set_default_timeout(12000)
                errors=[]
                page.on('pageerror',lambda e:errors.append(str(e)))
                page.route('https://**/*',lambda route:route.abort())
                try:
                    exercise(page,root,mode,results)
                    assert not errors,errors
                except Exception:
                    print(mode,events,errors,page.locator('body').inner_text()[-900:])
                    raise
    results['events']=events
    (DEST/'native.json').write_text(json.dumps(results,indent=2)+'\n')
    print(results)


if __name__=='__main__':
    run()
