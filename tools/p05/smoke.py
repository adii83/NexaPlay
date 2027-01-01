"""Exercise the Release WebView2 with a disposable profile and local HTTP fixtures."""
from contextlib import ExitStack
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from threading import Event, Thread
import json
import socket
import subprocess
import sys
import tempfile

from playwright.sync_api import sync_playwright, expect

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'p03'))
from games_ui import connect, play
from measure import EXE, OUT, digest, launch, prepare

PROBE = EXE.with_name('p05-probe.exe')
DEST = OUT.parent / '2026-12-29-p05'
ready, details = Event(), Event()
requests = []
feeds = {
    'popular': [20, 10, 30, 40],
    'new_fix': list(range(10, 141, 10)),
    'fix_games': {'games': [
        dict(appid=10, title='Alpha', category='denuvo', premium=True, target_appid=40),
        dict(appid=10, title='Beta', category='denuvo', publisher='Studio B'),
        dict(appid=30, title='Delta', category='ea')]},
    'steam_games': [dict(appid=20, title='Sharing Demo', category='steam-sharing', protection=True)],
    'website_index': [30],
}
rich = dict(store_data=dict(short_description='Local detail fixture', developers=['Studio A'],
                            publishers=['Publisher A'], release_date={'date':'2026'}),
            assets=dict(background_raw='/logo.png',screenshots=[
                dict(path_full='/logo.png',path_thumbnail='/logo.png'),
                dict(path_full='/logo.png',path_thumbnail='/logo.png')],
                movies=[dict(name='Demo',mp4={'max':'https://video.akamai.steamstatic.com/test.mp4'})]))


class Handler(BaseHTTPRequestHandler):
    def do_GET(self):
        key = self.path.lstrip('/')
        requests.append(key)
        if key in feeds and ready.wait(18):
            body = feeds[key]
        elif key == 'details/10.json' and details.wait(15):
            body = rich
        else:
            self.send_error(404)
            return
        data = json.dumps(body).encode()
        self.send_response(200)
        self.send_header('Content-Length',str(len(data)))
        self.end_headers()
        self.wfile.write(data)


def port_number():
    with socket.socket() as sock:
        sock.bind(('127.0.0.1', 0))
        return sock.getsockname()[1]


def args(port):
    return f'--remote-debugging-port={port} --remote-debugging-address=127.0.0.1'


def exercise(page, result, clip, on_sharing=None):
    errors = []
    page.on('pageerror', lambda error: errors.append(str(error)))
    page.on('console', lambda msg: print(msg.text[:240]) if msg.type == 'error' else None)
    page.route('https://**/*', lambda route: route.fulfill(body=clip,content_type='video/mp4')
        if route.request.url == 'https://video.akamai.steamstatic.com/test.mp4' else
        route.fulfill(body='<p>Offline player</p>',content_type='text/html')
        if route.request.url.startswith('https://www.youtube-nocookie.com/embed/') else route.abort())
    nav = lambda key: page.locator(f'nav [href="#{key}"]').click()
    back = lambda: page.locator('.topbar button').click()
    main = page.locator('main')
    visible = page.locator('.collection:visible')
    detail = page.locator('.detail')
    def snap(name):
        page.screenshot(path=DEST/(name+'.png'))
    page.get_by_text('Jelajahi Games', exact=False).wait_for()
    ready.set()
    expect(page.locator('.recent-strip button')).to_have_count(12,timeout=15000)
    ids = page.locator('.popular button').evaluate_all("nodes=>nodes.map(n=>n.ariaLabel.split('AppID ')[1])")
    assert ids == ['20','10','30','40'], ids
    assert not any(k.startswith('details/') for k in requests)
    result.update(recent=12, popular=ids)
    snap('home')
    page.locator('.home-panel .hero').click()
    expect(detail.locator('strong')).to_have_text('Beta')
    back()
    expect(page.locator('.home-panel .hero')).to_be_visible()
    nav('games')
    search = page.locator('.games-panel input[type=search]')
    search.fill('10')
    search.press('Enter')
    card = page.locator('.games-panel .game-card')
    expect(card).to_have_count(1)
    card.press('Enter')
    expect(detail.locator('strong')).to_have_text('Counter-Strike')
    expect(detail.locator('.facts')).to_contain_text('Terpasang')
    expect(detail.locator('.facts')).to_contain_text('Fix aktif')
    expect(detail.get_by_role('button', name='Remove Game')).to_be_enabled()
    expect(detail.get_by_role('button', name='Restart Steam')).to_be_enabled()
    assert not detail.locator('iframe,video').count()
    snap('game-detail')
    page.keyboard.press('Alt+ArrowLeft')
    expect(search).to_be_visible()
    assert search.input_value() == '10'
    assert card.evaluate('el=>el===document.activeElement')
    nav('library')
    expect(visible.locator('.game-card')).to_have_count(3)
    expect(visible.locator('.filter-hint')).to_contain_text('1 fix aktif')
    snap('library')
    libsearch = visible.locator('input[type=search]')
    libsearch.fill('20')
    expect(visible.locator('.game-card')).to_have_count(1)
    visible.locator('.game-card').click()
    expect(detail.locator('strong')).to_have_text('Team Fortress Classic')
    details.set()
    expect(detail).to_contain_text('Informasi tambahan belum tersedia.')
    page.wait_for_timeout(450)
    assert 'Local detail fixture' not in detail.inner_text()
    back()
    expect(libsearch).to_have_value('20')
    result.update(keyboardBack=True, libraryCount=3, fallback=True, lateRejected=True)
    nav('bypass')
    category = visible.locator('select')
    category.select_option('denuvo')
    expect(visible.locator('.game-card')).to_have_count(2)
    snap('bypass')
    visible.get_by_label('Premium',exact=True).uncheck()
    expect(visible.locator('.game-card')).to_have_count(1)
    expect(visible.locator('.game-card')).to_contain_text('Beta')
    visible.get_by_label('Premium',exact=True).check()
    expect(visible.locator('.game-card')).to_have_count(2)
    visible.locator('.game-card').nth(1).click()
    expect(detail.locator('strong')).to_have_text('Beta')
    expect(detail).to_contain_text('Local detail fixture')
    expect(detail.locator('.tutorial')).to_contain_text('App guide')
    assert not detail.locator('iframe,video').count()
    snap('detail')
    detail.locator('.thumbs button').last.click()
    expect(detail.locator('.thumbs button').last).to_have_attribute('aria-pressed','true')
    detail.locator('.trailer').click()
    for _ in range(60):
        if page.evaluate("document.querySelector('video')?.currentTime>0"):
            break
        page.wait_for_timeout(100)
    else:
        raise AssertionError('Trailer playback did not start')
    page.evaluate("window.oldPlayer=document.querySelector('video')")
    detail.locator('.tutorial').click()
    expect(detail.locator('iframe')).to_have_attribute('src', 'https://www.youtube-nocookie.com/embed/a1234567890?autoplay=1&rel=0&playsinline=1')
    expect(page.frame_locator('iframe').locator('p')).to_have_text('Offline player')
    assert page.evaluate("oldPlayer.paused && !oldPlayer.hasAttribute('src')")
    back()
    expect(category).to_have_value('denuvo')
    assert not page.locator('video,iframe').count()
    category.select_option('steam-sharing')
    if on_sharing:
        on_sharing(page)
    visible.get_by_text('Sharing Demo').click()
    expect(detail.locator('.tutorial')).to_contain_text('Category guide')
    back()
    expect(category).to_have_value('steam-sharing')
    category.select_option('steam-sharing-akun')
    expect(visible.locator('.game-card')).to_contain_text('Web')
    category.select_option('steam-sharing')
    expect(visible.locator('.game-card')).to_contain_text('Sharing Demo')
    result.update(duplicateSelection='Beta',tutorial=True,mediaDisposal=True)
    result['viewports']=[]
    for w,h,scale in [(800,560,1.25),(720,540,1.5),(360,480,2)]:
        cdp=page.context.new_cdp_session(page)
        cdp.send('Emulation.setDeviceMetricsOverride',dict(width=w,height=h,deviceScaleFactor=scale,mobile=False))
        page.wait_for_timeout(500)
        before=page.evaluate('[innerWidth,innerHeight,devicePixelRatio]')
        assert before[:2] == [w,h] and abs(before[2]-scale)<0.01, before
        samples={}
        def check_scale(key):
            sample=page.evaluate('[innerWidth,innerHeight,devicePixelRatio]')
            if abs(sample[2]-scale)>=0.01:
                # WebView2 can reset the emulated scale to the host monitor during navigation.
                cdp.send('Emulation.clearDeviceMetricsOverride')
                cdp.send('Emulation.setDeviceMetricsOverride',dict(width=w,height=h,deviceScaleFactor=scale,mobile=False))
                page.wait_for_timeout(350)
                sample=page.evaluate('[innerWidth,innerHeight,devicePixelRatio]')
            assert sample[:2]==[w,h] and abs(sample[2]-scale)<0.01, (key,sample)
            samples[key]=sample
            assert main.evaluate('m=>m.scrollWidth<=m.clientWidth+1'),(w,key)
        for key in ['home','library','bypass']:
            nav(key)
            page.wait_for_timeout(250)
            check_scale(key)
        visible.get_by_text('Sharing Demo').click()
        expect(detail.locator('strong')).to_have_text('Sharing Demo')
        check_scale('detail')
        if w==360:
            snap('detail-small')
        back()
        expect(category).to_have_value('steam-sharing')
        check_scale('back')
        result['viewports'].append(samples)
    assert not errors,errors
    result['requests']=requests


def run(on_sharing=None):
    prepare()
    DEST.mkdir(exist_ok=True)
    result={'binary':digest(PROBE)}
    with ThreadingHTTPServer(('127.0.0.1',0), Handler) as server, ExitStack() as stack, sync_playwright() as pw:
        Thread(target=server.serve_forever,daemon=True).start()
        stack.callback(server.shutdown)
        stack.callback(ready.set)
        stack.callback(details.set)
        base=f'http://127.0.0.1:{server.server_port}/'
        def setup(root):
            (root/'config').mkdir()
            (root/'config/catalog-sources.json').write_text(json.dumps(dict(
                details=base+'details/',feeds={k:base+k for k in feeds})))
            (root/'config/tutorials.json').write_text(json.dumps(dict(
                byAppId={'10':dict(title='App guide',videoId='a1234567890')},
                byCategory={'steam-sharing':dict(title='Category guide',videoId='b1234567890')})))
            for name in ['steam-fixture/config/lua/10.lua','steam-fixture/config/stplug-in/10.lua',
                         'plugin-fixture/suspended-lua/config/lua/20.lua','steam-fixture/config/stplug-in/30.lua',
                         'steam-fixture/config/lua/40.lua.disabled','steam-fixture/applied/10.flag']:
                path=root/name
                path.parent.mkdir(exist_ok=True,parents=True)
                path.touch()
        with tempfile.TemporaryDirectory() as tmp:
            path=Path(tmp)/'silent.mp4'
            subprocess.run(['ffmpeg','-loglevel','error','-f','lavfi','-i','color=c=blue:s=160x90:d=4','-an','-c:v','libx264','-movflags','faststart',str(path)],check=True)
            clip=path.read_bytes()
        port=port_number()
        with launch(True,args(port),case='normal',exe=PROBE,setup=setup):
            page=connect(pw,port)
            try:
                exercise(page,result,clip,on_sharing)
            except Exception:
                print(page.locator('main').inner_text()[:700],requests)
                raise
        port=port_number()
        with launch(True,args(port),exe=PROBE):
            result['games']={}
            play(connect(pw,port),result['games'],DEST)
    (DEST/'native.json').write_text(json.dumps(result,indent=2)+'\n')
    print(result)


if __name__=='__main__':
    run()
