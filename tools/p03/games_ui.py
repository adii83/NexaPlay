"""Run the Games UI checks against a disposable lifecycle-probe WebView2."""
import argparse
import json
import math
import socket
import time
from urllib.request import urlopen

from playwright.sync_api import sync_playwright
from measure import EXE, ROOT, OUT, digest, launch, prepare, window


def connect(pw, port):
    for _ in range(100):
        try:
            with urlopen(f'http://127.0.0.1:{port}/json/version', timeout=.5) as response:
                ws = json.load(response)['webSocketDebuggerUrl']
            browser = pw.chromium.connect_over_cdp(ws)
            for _ in range(80):
                for context in browser.contexts:
                    for page in context.pages:
                        if page.url.startswith('http://tauri.localhost/'):
                            page.set_default_timeout(6000)
                            return page
                time.sleep(.1)
        except OSError:
            pass
        time.sleep(.1)
    raise TimeoutError('No disposable Games WebView')


def play(page, results, out=OUT):
    def wait_for(predicate):
        for _ in range(120):
            if page.evaluate(predicate):
                return
            page.wait_for_timeout(50)
        raise TimeoutError(predicate)

    search = page.locator('input[type=search]')
    cards = page.locator('.game-card')
    hint = page.locator('#search-hint')
    pager = page.locator('.games-pager input')
    main = page.locator('main')
    wait_for("document.title.startsWith('P03-ready-')")
    assert cards.count() == 40 and hint.inner_text() == '18.936 game'
    results['initial'] = [cards.count(), hint.inner_text()]
    results['scale'] = page.evaluate('devicePixelRatio')
    results['poster'] = cards.first.locator('img').evaluate('img => [img.clientWidth,img.clientHeight,img.naturalWidth]')
    page.screenshot(path=out/'games.png')
    page.evaluate("""() => {
        window.framesMs = [];
        let last;
        function record(ts) { if(last) framesMs.push(ts-last); last=ts; requestAnimationFrame(record); }
        requestAnimationFrame(record);
        window.calls = [];
        const realFetch = window.fetch;
        window.fetch = async (...args) => {
            if(!String(args[0]).includes('games_query')) return realFetch(...args);
            const query = JSON.parse(args[1].body).request;
            calls.push(query);
            const response = await realFetch(...args);
            if (window.failNext) {
                window.failNext = false;
                return new Response('{"code":"catalog_failed"}',{status:400,
                    headers:{'Tauri-Response':'error','Content-Type':'application/json'}});
            }
            if (query.search === 'delayed') await new Promise(r=>setTimeout(r,650));
            return response;
        };
    }""")
    def settled():
        wait_for("!document.querySelector('#search-hint').textContent.includes('Memuat')")
        page.evaluate('() => new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(()=>r(true))))')

    def find(text):
        search.fill(text)
        search.press('Enter')
        settled()

    search.focus()
    search.press('Tab')
    assert page.locator('button[aria-label=Cari]').evaluate("el=>el===document.activeElement && getComputedStyle(el).outlineStyle!=='none'")
    results['keyboard'] = True
    search.fill('wa')
    assert 'minimal' in hint.inner_text() and cards.count() == 0
    start = time.perf_counter()
    search.fill('counter')
    wait_for("document.querySelector('#search-hint').textContent.includes('97 game')")
    settled()
    results['searchDebouncedMs'] = (time.perf_counter()-start)*1000
    assert cards.count() == 40
    page.wait_for_timeout(500)
    assert page.evaluate("calls.some(q=>q.search==='counter' && q.offset===40 && q.limit===40)")
    page.get_by_text('Berikutnya', exact=True).click()
    settled()
    assert pager.input_value() == '2'
    assert page.evaluate("document.activeElement.matches('.game-card')")
    main.evaluate('el=>el.scrollTop=300')
    page.locator('nav a[href="#home"]').click()
    page.get_by_text('Kembali', exact=True).click()
    wait_for("location.hash==='#games' && !!document.querySelector('.games-pager')")
    assert search.input_value() == 'counter' and pager.input_value() == '2'
    assert main.evaluate('el=>el.scrollTop') >= 299
    results['backPageScroll'] = True
    pager.fill('3')
    pager.press('Enter')
    settled()
    assert cards.count() == 17 and page.get_by_text('Berikutnya', exact=True).is_disabled()
    results['lastPage'] = cards.count()
    find('counter-strike')
    assert 'Counter-Strike' in cards.all_inner_texts()[0] or cards.filter(has_text='AppID 10 ·').count() == 1
    find('no-such-title-776655')
    assert page.get_by_text('Game tidak ditemukan').is_visible()
    search.fill('delayed')
    search.press('Enter')
    page.wait_for_timeout(130)
    assert 'Memuat' in hint.inner_text()
    find('10')
    page.wait_for_timeout(800)
    assert cards.count()==1 and 'Counter-Strike' in cards.inner_text()
    results['staleIgnored'] = True
    page.evaluate('window.failNext=true')
    find('war')
    page.locator('[role=alert] button').click()
    settled()
    assert '3.036 game' in hint.inner_text()
    results['retry'] = True
    page.locator('button[aria-controls=filters]').click()
    start = time.perf_counter()
    page.locator('select').first.select_option('premium')
    settled()
    results['tierFilterMs'] = (time.perf_counter()-start)*1000
    assert cards.count() > 0 and all('PREMIUM' in c.upper() for c in cards.all_inner_texts())
    search.fill('')
    search.press('Enter')
    settled()
    page.locator('select').last.select_option('protected')
    settled()
    page.get_by_label('Action', exact=True).check()
    settled()
    assert cards.count() > 0 and all('DENUVO' in c.upper() for c in cards.all_inner_texts())
    page.get_by_label('RPG', exact=True).check()
    settled()
    assert page.evaluate("calls.some(q=>q.genres.includes('Role-Playing') && q.genres.includes('Action Game'))")
    results['combinedBrowse'] = hint.inner_text()
    page.get_by_text('Atur ulang').click()
    settled()
    assert hint.inner_text()=='18.936 game'
    page.locator('button[aria-controls=filters]').click()
    frames = sorted(page.evaluate("framesMs"))
    results['framesMs'] = dict(n=len(frames), median=frames[len(frames)//2],
                               p95=frames[math.ceil(len(frames)*.95)-1], maximum=max(frames))
    assert page.evaluate("calls.length > 0 && calls.every(q=>q.limit<=60)")
    results['maxLimit'] = page.evaluate('Math.max(...calls.map(q=>q.limit))')
    results['viewports'] = []
    for width, height, scale in [(800,560,1.25), (720,540,1.5), (360,480,2)]:
        page.context.new_cdp_session(page).send('Emulation.setDeviceMetricsOverride',
            dict(width=width,height=height,deviceScaleFactor=scale,mobile=False))
        page.wait_for_timeout(500)
        settled()
        assert main.evaluate('m=>m.scrollWidth<=m.clientWidth+1') and page.evaluate('document.documentElement.scrollWidth<=innerWidth')
        results['viewports'].append([width,height,page.evaluate('devicePixelRatio'),cards.count()])
        if width==800:
            page.screenshot(path=out/'games-small.png')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--memory', action='store_true', help='Also exercise minimize/restore on the memory probe')
    parser.add_argument('--budget', action='store_true', help='Exercise the resident memory budget')
    args = parser.parse_args()
    args.memory |= args.budget
    exe = EXE.with_name('p03-memory.exe') if args.memory else EXE
    out = OUT/'webview' if args.memory else OUT
    if args.budget:
        exe, out = EXE.with_name('p03-budget.exe'), OUT/'budget'
    out.mkdir(exist_ok=True)
    prepare()
    results = {}
    with socket.socket() as sock:
        sock.bind(('127.0.0.1',0))
        port = sock.getsockname()[1]
    if args.budget:
        from measure import IsolationAudit
        audit = IsolationAudit(exe)
    with sync_playwright() as pw, launch(True, f'--remote-debugging-port={port} --remote-debugging-address=127.0.0.1', exe=exe) as (proc, root, _):
        page = connect(pw, port)
        try:
            play(page, results, out)
            if args.budget:
                import psutil
                from measure import process_cost, snapshot
                # Audit is created before spawning the fixture, as in measure.py.
                parent = psutil.Process(proc.pid)
                snapshot(parent, root, audit)
                before = process_cost(parent, root, audit)
                intervals = page.evaluate("""async () => {
                    const main = document.querySelector('main');
                    const times = [];
                    let last;
                    for (let frame = 0; frame <= 360; frame++) {
                        const ts = await new Promise(requestAnimationFrame);
                        if (last !== undefined) times.push(ts-last);
                        last = ts;
                        main.scrollTop = (main.scrollHeight-main.clientHeight)
                            * (1-Math.cos(frame*Math.PI/60))/2;
                    }
                    return times;
                }""")
                after = process_cost(parent, root, audit)
                results['scroll'] = dict(samplesMs=intervals, before=before, after=after)
                assert len(intervals) == 360 and all(t > 0 for t in intervals)
            if args.memory:
                from webview_memory import show, targets
                search = page.locator('input[type=search]')
                search.fill('counter')
                search.press('Enter')
                page.get_by_text('97 game', exact=True).wait_for()
                page.get_by_text('Berikutnya', exact=True).click()
                pager = page.locator('.games-pager input')
                for _ in range(60):
                    if pager.input_value() == '2':
                        break
                    page.wait_for_timeout(50)
                assert pager.input_value() == '2'
                main = page.locator('main')
                main.evaluate('m=>m.scrollTop=300')
                first = page.locator('.game-card').first.inner_text()
                for _ in range(3):
                    show(proc.pid, True)
                    time.sleep(.6)
                    show(proc.pid, False)
                    page.wait_for_timeout(500)
                    assert pager.input_value() == '2' and search.input_value() == 'counter'
                    assert page.locator('.game-card').first.inner_text() == first
                    assert main.evaluate('m=>m.scrollTop') >= 299
                results['restoreTargets'] = targets(root)
                assert results['restoreTargets'] == ['low','normal'] * 3
                search.fill('10')
                search.press('Enter')
                page.get_by_text('Counter-Strike', exact=True).wait_for()
                assert page.locator('.game-card').count() == 1
                results['searchAfterRestore'] = True
                results['binary'] = digest(exe)
        except Exception:
            print(window(proc.pid), page.url, page.evaluate("window.calls?.slice(-4)"), page.locator('main').inner_text()[:110], results)
            page.screenshot(path=ROOT/'.private/p03/error.png')
            raise
    (out/'interactions.json').write_text(json.dumps(results, indent=2)+'\n')
    print({k:v for k,v in results.items() if k != 'scroll'})
