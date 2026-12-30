"""P09 WebView2. All game and plugin bytes are inert local fixtures."""
from hashlib import sha256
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

PROBE = ROOT / 'target/release/p09-probe.exe'
DEST = ROOT / 'docs/ai/checkpoints/assets/2026-12-30-p09'


def digest(data):
    return sha256(data).hexdigest()


def release(root):
    folder = root/'plugin-fixture/release'
    folder.mkdir(parents=True)
    bootstrap = {'initialize.ps1': b'inert', 'Deploy-Local.ps1': b'fixture-deployer-v1',
                 'dll/cloud_redirect.dll': b'cloud',
                 'dll/cloud_redirect.dll.sha256': digest(b'cloud').encode()}
    managed = {'demo/game.bin': b'games', 'demo/base.bin': b'shared', 'cloud.bin': b'cloud'}
    package = folder/'steam-components.zip'
    with ZipFile(package, 'w') as z:
        for key, data in {**bootstrap, **managed}.items():
            z.writestr(key, data)
    manifest = folder/'components-manifest.json'
    manifest.write_text(json.dumps(dict(schema=1, version='1.0.0',
        package=dict(asset=package.name, sha256=digest(package.read_bytes())),
        bootstrap_files={k:digest(v) for k,v in bootstrap.items()},
        managed_files={k:digest(v) for k,v in managed.items()},
        file_groups={'demo/game.bin':'steam_games','cloud.bin':'cloud_fix'})))
    assets = [dict(name=p.name, digest='sha256:'+digest(p.read_bytes()),
                   browser_download_url='https://github.com/adii83/steam-component/releases/download/v1/'+p.name)
              for p in (manifest,package)]
    (folder/'release.json').write_text(json.dumps(dict(draft=False,prerelease=False,assets=assets)))


def run():
    fixture.prepare()
    fixture.mode='premium'
    DEST.mkdir(parents=True,exist_ok=True)
    with ThreadingHTTPServer(('127.0.0.1',0),fixture.Handler) as server, sync_playwright() as pw:
        Thread(target=server.serve_forever,daemon=True).start()
        base=f'http://127.0.0.1:{server.server_port}/'

        def setup(root):
            fixture.config(root,base,'license.dat')
            (root/'config/catalog-sources.json').write_text(json.dumps(dict(feeds={k:base+k for k in fixture.feeds})))
            release(root)
            data=root/'plugin-fixture/providers/data'
            data.mkdir(parents=True)
            (data/'api.json').write_text(json.dumps(dict(api_list=[dict(url='fixture://missing'),dict(url='fixture://demo-{appid}')])))
            with ZipFile(data.parent/'demo-10.zip','w') as z:
                z.writestr('10.lua',b'-- fixture\r\n')
                z.writestr('10.manifest',b'fixture')
            original=root/'plugin-fixture/components/demo'
            original.mkdir(parents=True)
            (original/'base.bin').write_bytes(b'original')
        with socket.socket() as sock:
            sock.bind(('127.0.0.1',0))
            port=sock.getsockname()[1]
        flags=f'--remote-debugging-port={port} --remote-debugging-address=127.0.0.1'
        with fixture.launch(True,flags,case='license',exe=PROBE,setup=setup) as (_,root,_):
            page=fixture.connect(pw,port)
            page.set_default_timeout(12000)
            page.route('https://**/*',lambda route:route.abort())
            errors=[]
            page.on('pageerror',lambda e:errors.append(str(e)))
            nav=lambda key:page.locator(f'nav [href="#{key}"]').click()
            button=lambda label:page.locator('main').get_by_role('button',name=label,exact=True)
            plugin=root/'plugin-fixture'
            components=plugin/'components'
            steam=root/'steam-fixture'
            try:
                page.locator('.recent-strip button').first.wait_for(timeout=20000)
                nav('settings')
                expect(page.locator('.preferences')).to_contain_text('Versi 1.0.0')
                assert (components/'demo/base.bin').read_bytes()==b'shared'
                games=page.get_by_role('checkbox',name='Steam Games')
                games.click()
                expect(games).not_to_be_checked()
                assert not (components/'demo/game.bin').exists()
                page.screenshot(path=DEST/'settings.png')
                nav('games')
                search=page.locator('.games-panel input[type=search]')
                search.fill('10')
                search.press('Enter')
                card=page.locator('.games-panel .game-card')
                expect(card).to_have_count(1)
                card.click()
                button('Add Game').click()
                expect(button('Remove Game')).to_be_visible()
                assert not (steam/'running').exists()
                for folder in ['lua','stplug-in']:
                    assert (plugin/f'suspended-lua/config/{folder}/10.lua').read_bytes()==b'-- fixture\r\n'
                assert (steam/'config/depotcache/10.manifest').read_bytes()==b'fixture'
                nav('library')
                expect(page.locator('.collection:visible .game-card')).to_have_count(1)
                button('Restart Steam').click()
                expect(page.locator('.collection:visible .operations')).to_contain_text('Berhasil Restart Steam.')
                assert (steam/'running').read_bytes()==b'FlushConfig=1'
                page.screenshot(path=DEST/'library.png')
                button('Restart Steam').click()
                expect(button('Batalkan')).to_be_visible()
                busy=page.evaluate("""async () => {
                  try {await window.__TAURI_INTERNALS__.invoke('game_operation',
                    {schemaVersion:1,job:123456,request:{kind:'health'}})}
                  catch(error){return error.code}
                }""")
                assert busy=='busy'
                button('Batalkan').click()
                expect(page.locator('.collection:visible .operations')).to_contain_text('Proses dibatalkan.')
                assert (steam/'running').read_bytes()==b'normal'
                nav('settings')
                games.click()
                expect(games).to_be_checked()
                assert (steam/'config/lua/10.lua').is_file()
                assert (steam/'running').read_bytes()==b'normal'
                master=page.get_by_role('checkbox',name='Plugin',exact=True)
                master.click()
                expect(master).not_to_be_checked()
                assert (components/'demo/base.bin').read_bytes()==b'original'
                master.click()
                expect(master).to_be_checked()
                cloud=page.get_by_role('checkbox',name='Steam Cloud Fix')
                cloud.click()
                expect(cloud).not_to_be_checked()
                assert not (components/'cloud.bin').exists()
                # A corrupt candidate must never replace the verified cache.
                archive=plugin/'release/steam-components.zip'
                good=archive.read_bytes()
                archive.write_bytes(b'bad')
                button('Cek Kesehatan').click()
                expect(page.locator('.preferences .operations [role=alert]')).to_be_visible()
                assert (plugin/'packages/steam-components.zip').read_bytes()==good
                assert (plugin/'packages/candidate.json').is_file()
                archive.write_bytes(good)
                button('Cek Kesehatan').click()
                expect(page.locator('.preferences .operations')).to_contain_text('Plugin siap digunakan.')
                assert not (components/'cloud.bin').exists()
                nav('library')
                page.locator('.collection:visible .game-card').click()
                button('Remove Game').click()
                expect(button('Add Game')).to_be_visible()
                page.locator('.topbar button').click()
                expect(page.locator('.collection:visible')).to_contain_text('Library masih kosong.')
                assert not errors,errors
                (DEST/'native.json').write_text(json.dumps(dict(probe=fixture.digest(PROBE),
                    startup=True,suspended=True,restore=True,cloudOff=True,health=True,
                    add=True,remove=True,restart=True,libraryRefresh=True,corruptRejected=True,
                    busy=True,cancel=True),indent=2)+'\n')
                print('P09 OK')
            except Exception:
                print(page.locator('body').inner_text()[-1100:],errors)
                raise
        server.shutdown()


if __name__=='__main__':
    run()
