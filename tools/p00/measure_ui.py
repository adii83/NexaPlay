"""Measure only the private P00 fixture binary, never the daily app or real Steam."""
import argparse
import ctypes
from ctypes import wintypes
import hashlib
import json
import os
import platform
import shutil
import sqlite3
import statistics
import subprocess
import time
from pathlib import Path

import psutil
from PIL import Image, ImageGrab

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / '.private/p00-20261209'
EXE = OUT / 'publish/NexaPlay.exe'
SEED = OUT / 'publish/data/catalog/catalog_seed.sqlite'
POSTER = OUT / 'publish/Assets/Square150x150Logo.scale-200.png'


def native_capture(run, pid, page):
    """Capture only this harness window, including its native composition surfaces."""
    user = ctypes.windll.user32
    user.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))
    user.GetForegroundWindow.restype = wintypes.HWND
    user.GetWindowRect.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.RECT)]
    user.SetForegroundWindow.argtypes = [wintypes.HWND]
    user.IsWindowVisible.argtypes = [wintypes.HWND]
    user.GetWindowThreadProcessId.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.DWORD)]
    windows = []
    callback = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    @callback
    def collect(hwnd, _):
        owner = wintypes.DWORD()
        user.GetWindowThreadProcessId(hwnd, ctypes.byref(owner))
        if owner.value == pid and user.IsWindowVisible(hwnd):
            rect = wintypes.RECT(); user.GetWindowRect(hwnd, ctypes.byref(rect))
            if rect.right - rect.left > 500:
                windows.append(hwnd)
        return True
    user.EnumWindows(collect, 0)
    if not windows:
        raise RuntimeError('No visible baseline window for capture')
    hwnd = windows[0]
    user.SetForegroundWindow(hwnd)
    time.sleep(.3)
    if user.GetForegroundWindow() != hwnd:
        raise RuntimeError('Baseline window not foreground; capture refused')
    rect = wintypes.RECT(); user.GetWindowRect(hwnd, ctypes.byref(rect))
    path = run / 'screenshots'; path.mkdir(exist_ok=True)
    ImageGrab.grab(bbox=(rect.left, rect.top, rect.right, rect.bottom)).save(path / (page + '-native.png'))


def wait_file(path, proc, timeout=45):
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        if path.exists():
            try:
                return json.loads(path.read_text(encoding='utf-8-sig'))
            except (json.JSONDecodeError, PermissionError):
                pass
        if proc.poll() is not None:
            raise RuntimeError(f'Baseline exited {proc.returncode}; inspect private crash log')
        time.sleep(.05)
    raise TimeoutError(str(path))


def convert(run):
    for info in (run / 'screenshots').glob('*.json'):
        meta = json.loads(info.read_text(encoding='utf-8'))
        pixels = info.with_suffix('.bgra').read_bytes()
        Image.frombytes('RGBA', (meta['width'], meta['height']), pixels, 'raw', 'BGRA').save(info.with_suffix('.png'))


def prepare(run, warm):
    assert run.resolve().is_relative_to(OUT.resolve())
    run.mkdir(parents=True, exist_ok=False)
    data = run / 'localappdata/NexaPlayP00Baseline'
    feeds = data / 'runtime_catalog_sources'
    feeds.mkdir(parents=True)
    with sqlite3.connect(f'file:{SEED.as_posix()}?mode=ro', uri=True) as conn:
        ids = [row[0] for row in conn.execute("SELECT appid FROM games WHERE price_normalized>=100000 AND library_capsule IS NOT NULL ORDER BY appid LIMIT 24")]
    (run / 'ids.json').write_text(json.dumps(ids), encoding='utf-8')
    entries = [dict(appid=ids[i], title=f'P00 Fixture {i+1}', category='other', poster=str(POSTER), premium=False,
                    files=[dict(part=1, filename='fixture.rar', gdrive_id='INERT-FIXTURE', gdrive_url='https://example.invalid/fixture.rar')]) for i in range(3)]
    steam = [dict(appid=ids[0], title='P00 Synthetic Account', category='steam-account', poster=str(POSTER),
                  username='fixture-user', password='fixture-password-NOT-REAL', dapatkan_kode=False, premium=False)]
    for name, body in {'appid_populer.json': ids, 'fix_games.json': {'games': entries},
                       'new_fix_games.json': {'games': entries}, 'steam_games.json': {'games': steam},
                       'steam_sharing_website.json': []}.items():
        (feeds / name).write_text(json.dumps(body), encoding='utf-8')
    if warm:
        (data / 'Data').mkdir()
        shutil.copyfile(SEED, data / 'Data/catalog.sqlite')
    return data


def run_once(name, warm, capture=False, size=None):
    run = OUT / 'runs' / name
    prepare(run, warm)
    env = dict(os.environ, LOCALAPPDATA=str(run / 'localappdata'), P00_ROOT=str(run),
               P00_CAPTURE='1' if capture else '0', P00_PLAN='Premium')
    if size:
        env['P00_SIZE'] = size
    proc = subprocess.Popen([str(EXE)], cwd=EXE.parent, env=env)
    parent = psutil.Process(proc.pid)
    samples, ready = [], None
    deadline = time.monotonic() + 45
    try:
        while time.monotonic() < deadline:
            if proc.poll() is not None:
                raise RuntimeError(f'Baseline exited {proc.returncode}: {run}')
            tree = [parent] + parent.children(recursive=True)
            rss = private = cpu = 0
            for item in tree:
                try:
                    m = item.memory_info()
                    rss += m.rss
                    private += getattr(m, 'private', 0)
                    c = item.cpu_times(); cpu += c.user + c.system
                except psutil.NoSuchProcess:
                    pass
            samples.append(dict(t=time.time(), rss=rss, private=private, cpu=cpu, processes=len(tree)))
            ready_path = run / 'ready.json'
            if ready is None and ready_path.exists():
                ready = wait_file(ready_path, proc)
                steady_end = time.monotonic() + 3
            if ready is not None and time.monotonic() >= steady_end:
                break
            time.sleep(.1)
        if ready is None:
            raise TimeoutError(f'Home not ready after 45s; see {run}')
        assert ready['cards'] > 0 and 'NexaPlayP00Baseline' in ready['appData'], 'No cards or wrong data root'
        result = dict(name=name, cold_data=not warm, ready=ready,
                      peak_tree_rss=max(s['rss'] for s in samples),
                      peak_tree_private=max(s['private'] for s in samples),
                      steady_tree_rss=statistics.median(s['rss'] for s in samples[-10:]),
                      tree_cpu_seconds=samples[-1]['cpu'], max_processes=max(s['processes'] for s in samples))
        (run / 'measurement.json').write_text(json.dumps(dict(result=result, samples=samples), indent=2), encoding='utf-8')
        if capture:
            native_capture(run, proc.pid, 'home')
            for page in ['games', 'library', 'bypass', 'sharing', 'detail', 'bypass-detail', 'settings']:
                command = json.dumps(dict(page=page))
                temp = run / 'command.tmp'; temp.write_text(command, encoding='utf-8'); temp.replace(run / 'command.json')
                deadline = time.monotonic() + 30
                while time.monotonic() < deadline:
                    if (run / 'capture-error.txt').exists():
                        raise RuntimeError((run / 'capture-error.txt').read_text(encoding='utf-8'))
                    done = run / 'capture-complete.json'
                    if done.exists() and done.read_text(encoding='utf-8') == command:
                        break
                    time.sleep(.1)
                else:
                    raise TimeoutError('Capture failed: ' + page)
                native_capture(run, proc.pid, page)
            convert(run)
            dest = OUT / ('screenshots-small' if size else 'screenshots')
            shutil.copytree(run / 'screenshots', dest, dirs_exist_ok=True)
        return result
    finally:
        # This PID and children were created by this harness; never target by process name.
        try:
            for child in parent.children(recursive=True):
                child.terminate()
            parent.terminate()
        except psutil.NoSuchProcess:
            pass
        proc.wait(timeout=15)


if __name__ == '__main__':
    ap = argparse.ArgumentParser()
    ap.add_argument('--smoke', action='store_true')
    ap.add_argument('--capture', action='store_true')
    ap.add_argument('--label', default=time.strftime('%H%M%S'))
    ap.add_argument('--size', help='capture-only second window size, e.g. 1000x700')
    args = ap.parse_args()
    if not POSTER.is_file():
        POSTER.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(ROOT / 'NexaPlay/Assets/Square150x150Logo.scale-200.png', POSTER)
    assert EXE.is_file() and SEED.is_file() and POSTER.is_file()
    # Only the published fixture seed is transformed; source seed remains read-only.
    with sqlite3.connect(SEED) as conn:
        conn.execute('UPDATE games SET library_capsule=? WHERE library_capsule IS NOT NULL', (str(POSTER),))
    results = []
    count = 1 if args.smoke else 5
    for mode in ('cold', 'warm'):
        for i in range(count):
            result = run_once(f'{args.label}-{mode}-{i+1}', mode == 'warm', capture=args.capture and mode == 'warm' and i == 0, size=args.size)
            results.append(result)
            print(f'{mode}-{i+1}: home/cards {result["ready"]["startupMs"]:.1f}ms; tree RSS {result["peak_tree_rss"]/1048576:.1f} MiB', flush=True)
    summary = dict(profile='C# Release offline fixture, synthetic license/services/local artwork; not production/network startup',
                   cold_definition='runtime DB absent; OS file cache not flushed',
                   machine=dict(os=platform.platform(), arch=platform.machine(), cpu=platform.processor(), logical_cpus=psutil.cpu_count(), physical_cpus=psutil.cpu_count(logical=False), ram_bytes=psutil.virtual_memory().total),
                   binary_sha256=hashlib.sha256(EXE.read_bytes()).hexdigest(),
                   assembly_sha256=hashlib.sha256(EXE.with_suffix('.dll').read_bytes()).hexdigest(),
                   fixture_sha256=hashlib.sha256(Path(__file__).with_name('UiFixture.cs').read_bytes()).hexdigest(),
                   runner_sha256=hashlib.sha256(Path(__file__).read_bytes()).hexdigest(),
                   published_seed_sha256=hashlib.sha256(SEED.read_bytes()).hexdigest(), results=results,
                   aggregate={mode: dict(median_startup_ms=statistics.median(x['ready']['startupMs'] for x in results if x['cold_data'] == (mode == 'cold')), median_peak_tree_rss=statistics.median(x['peak_tree_rss'] for x in results if x['cold_data'] == (mode == 'cold'))) for mode in ('cold','warm')})
    (OUT / ('ui-small.json' if args.size else 'ui-smoke.json' if args.smoke else 'ui-baseline.json')).write_text(json.dumps(summary, indent=2), encoding='utf-8')
