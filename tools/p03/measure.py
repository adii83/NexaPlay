"""Offline Games Release lifecycle-probe only. No daily profile, providers or Steam."""
import ctypes
from ctypes import wintypes
from contextlib import closing, contextmanager
import hashlib
import json
import os
from pathlib import Path
import shutil
import sqlite3
import statistics
import subprocess
import tempfile
import time

import psutil

ROOT = Path(__file__).resolve().parents[2]
EXE = ROOT / 'target/release/p03-probe.exe'
SEED = ROOT / 'NexaPlay/data/catalog/catalog_seed.sqlite'
FIXTURE = ROOT / '.private/p03/poster-seed.sqlite'
OUT = ROOT / 'docs/ai/checkpoints/assets/2026-12-28-p03'
P00 = OUT.parent / '2026-12-09-p00'
USER = ctypes.windll.user32
USER.PostMessageW.argtypes = [wintypes.HWND, wintypes.UINT, wintypes.WPARAM, wintypes.LPARAM]
USER.GetWindowThreadProcessId.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.DWORD)]
USER.GetWindowTextW.argtypes = [wintypes.HWND, wintypes.LPWSTR, ctypes.c_int]


def digest(path):
    with path.open('rb') as source:
        return hashlib.file_digest(source, 'sha256').hexdigest()


def prepare():
    assert digest(ROOT/'desktop/public/logo.png') == digest(ROOT/'NexaPlay/Assets/Square150x150Logo.scale-200.png')
    assert digest(SEED) == json.loads((P00/'query-baseline.json').read_text())['seedSha256']
    FIXTURE.parent.mkdir(parents=True, exist_ok=True)
    if not FIXTURE.exists():
        with tempfile.TemporaryDirectory(dir=FIXTURE.parent) as tmp:
            db = Path(tmp) / 'fixture.sqlite'
            shutil.copyfile(SEED, db)
            with closing(sqlite3.connect(db)) as conn:
                conn.execute("UPDATE games SET library_capsule='/logo.png' WHERE trim(library_capsule)<>''")
                conn.commit()
            db.rename(FIXTURE)


def window(pid):
    found = []
    @ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    def collect(hwnd, _):
        owner = wintypes.DWORD()
        USER.GetWindowThreadProcessId(hwnd, ctypes.byref(owner))
        if owner.value == pid and USER.IsWindowVisible(hwnd):
            title = ctypes.create_unicode_buffer(256)
            USER.GetWindowTextW(hwnd, title, 256)
            if title.value.startswith(('NexaPlay', 'P03-ready-')):
                found.append((hwnd, title.value))
        return True
    USER.EnumWindows(collect, 0)
    return found[0] if found else (None, '')


@contextmanager
def launch(warm, args='', zoom='1', case='games', *, exe=EXE, memory='default', setup=None):
    with tempfile.TemporaryDirectory(prefix='nexaplay-lifecycle-p03-', ignore_cleanup_errors=True) as tmp:
        root = Path(tmp) / 'org.nexaplay.migration'
        if warm:
            (root/'data').mkdir(parents=True)
            shutil.copyfile(FIXTURE, root/'data/catalog.sqlite')
        if setup is not None:
            setup(root)
        env = dict(os.environ, NEXAPLAY_LIFECYCLE_ROOT=tmp, NEXAPLAY_LIFECYCLE_CASE=case,
                   NEXAPLAY_LIFECYCLE_ZOOM=zoom, NEXAPLAY_PROBE_MEMORY=memory,
                   WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=args)
        # Honor the dedicated Tauri data directory even on hosts with a
        # global WebView2 user-data override. Never modify the parent env.
        env.pop('WEBVIEW2_USER_DATA_FOLDER', None)
        start = time.perf_counter()
        proc = subprocess.Popen([str(exe)], env=env, cwd=exe.parent)
        try:
            yield proc, root, start
        finally:
            hwnd, _ = window(proc.pid)
            if hwnd:
                USER.PostMessageW(hwnd, 0x10, 0, 0)
            try:
                if proc.wait(8) != 0:
                    raise RuntimeError(f'Probe exited with code {proc.returncode}')
            except subprocess.TimeoutExpired:
                proc.terminate()
                proc.wait(5)
                raise
            time.sleep(.5)


class IsolationAudit:
    """Keep RSS accounting unchanged. Reject unrelated profiles, never subtract them."""
    def __init__(self, exe=EXE):
        self.exe = exe
        self.existing = set(psutil.pids())
        self.other_webviews = sum(1 for p in psutil.process_iter(['name'])
                                  if (p.info['name'] or '').lower() == 'msedgewebview2.exe')
        self.free = psutil.virtual_memory().available
        self.checked = set()
        self.samples = 0
        self.peak_uss = 0
        self.peak_members = []
        psutil.cpu_percent()

    def check(self, child, parent, profile, args):
        if child.pid in self.existing or child.create_time() < parent.create_time():
            raise RuntimeError('Process predates the test')
        if child == parent:
            if Path(child.exe()) != self.exe:
                raise RuntimeError('Unexpected test binary')
        else:
            dirs = [Path(a.split('=', 1)[1]) for a in args if a.startswith('--user-data-dir=')]
            if child.name().lower() != 'msedgewebview2.exe' or dirs != [profile/'webview/EBWebView']:
                raise RuntimeError('Unexpected child binary or WebView2 profile')
        self.checked.add(child)

    def record(self, members, is_peak):
        self.samples += 1
        self.peak_uss = max(self.peak_uss, sum(m['uss'] for m in members))
        if is_peak:
            self.peak_members = members

    def report(self):
        if not any(m['role'] == 'renderer' for m in self.peak_members):
            raise RuntimeError('No WebView2 renderer at peak')
        return dict(samples=self.samples, checkedProcesses=len(self.checked),
                    otherWebviewsBefore=self.other_webviews, availableBytesBefore=self.free,
                    systemCpuPercent=psutil.cpu_percent(), peakTreeUss=self.peak_uss,
                    membersAtRssPeak=self.peak_members)


def snapshot(parent, root, audit):
    tree = [parent] + parent.children(recursive=True)
    breakdown = {}
    members = []
    rss = allocated = 0
    for child in tree:
        try:
            argv = child.cmdline()
            if audit and child not in audit.checked:
                audit.check(child, parent, root, argv)
            m = child.memory_full_info() if audit else child.memory_info()
            role = next((arg[7:] for arg in argv if arg.startswith('--type=')),
                        'host' if child.pid == parent.pid else 'browser')
            if audit:
                members.append(dict(role=role, rss=m.rss, uss=m.uss))
            breakdown[role] = breakdown.get(role, 0) + m.rss
            rss += m.rss
            allocated += m.private
        except psutil.NoSuchProcess:
            pass
    return len(tree), breakdown, members, rss, allocated


def process_cost(parent, root, audit):
    # Read counters once, after the RSS series, without changing any limit.
    import ctypes as c
    kernel = c.WinDLL('kernel32', use_last_error=True)
    kernel.OpenProcess.restype = wintypes.HANDLE
    kernel.GetProcessWorkingSetSizeEx.argtypes = [wintypes.HANDLE, c.POINTER(c.c_size_t),
                                                 c.POINTER(c.c_size_t), c.POINTER(wintypes.DWORD)]
    kernel.CloseHandle.argtypes = [wintypes.HANDLE]
    cpu = faults = reads = 0
    caps = []
    for child in [parent] + parent.children(recursive=True):
        audit.check(child, parent, root, child.cmdline())
        cpu += sum(child.cpu_times()[:2])
        faults += child.memory_info().num_page_faults
        reads += child.io_counters().read_bytes
        if child == parent:
            continue
        handle = kernel.OpenProcess(0x1000, False, child.pid)  # QUERY_LIMITED_INFORMATION
        if not handle:
            raise c.WinError(c.get_last_error())
        try:
            lo, hi, flags = c.c_size_t(), c.c_size_t(), wintypes.DWORD()
            if not kernel.GetProcessWorkingSetSizeEx(handle, c.byref(lo), c.byref(hi), c.byref(flags)):
                raise c.WinError(c.get_last_error())
            caps.append(hi.value if flags.value & 4 else None)
        finally:
            kernel.CloseHandle(handle)
    return dict(cpuSeconds=cpu, pageFaults=faults, readBytes=reads, childLimits=caps)


def sample(warm, args="", case="games", *, isolated=False, exe=EXE, memory="default"):
    audit = IsolationAudit(exe) if isolated else None
    with launch(warm, args, case=case, exe=exe, memory=memory) as (proc, root, start):
        parent = psutil.Process(proc.pid)
        ready, peak, private, processes = None, 0, 0, 0
        while time.perf_counter()-start < 25:
            sample_start = time.perf_counter()
            count, breakdown, members, rss, allocated = snapshot(parent, root, audit)
            processes = max(processes, count)
            if audit:
                audit.record(members, rss > peak)
            if rss > peak:
                peak = rss
                at_peak = breakdown
            private = max(allocated, private)
            hwnd, title = window(proc.pid)
            if hwnd and USER.IsIconic(wintypes.HWND(hwnd)):
                raise RuntimeError('Minimized window invalidates the active run')
            now = time.perf_counter()
            if case in ('normal', 'empty') and ready is None:
                log = root/'logs/lifecycle.jsonl'
                event = '"page_loaded"' if case == 'empty' else '"ui_ready"'
                if log.is_file() and event in log.read_text():
                    ready = now
            if ready is None and title.startswith('P03-ready-'):
                ready = now
            if ready and now-ready >= 3:
                assert (root/'data/catalog.sqlite').is_file() == (warm or case == 'games')
                result = dict(warm=warm, startupMs=(ready-start)*1000, cards=int(title.split('-')[-1]) if case=='games' else 0,
                            peak_tree_rss=peak, rss_at_peak=at_peak, peak_tree_private=private, max_processes=processes)
                if case == 'empty' or memory == 'low':
                    events = [json.loads(line) for line in (root/'logs/lifecycle.jsonl').read_text().splitlines()]
                    if case == 'empty' and any(e['event'] == 'ui_ready' for e in events):
                        raise RuntimeError('Shell started in empty fixture')
                    if memory == 'low':
                        if not any(e['event'] == 'memory_target' and e['low'] and e['confirmed'] for e in events):
                            raise RuntimeError('WebView2 did not confirm Low')
                        result['confirmedLow'] = True
                if audit:
                    result['isolation'] = audit.report()
                    if exe.name == 'p03-budget.exe':
                        result['cost'] = process_cost(parent, root, audit)
                return result
            time.sleep(max(0, .1 - (time.perf_counter() - sample_start)) if audit else .1)
        raise RuntimeError((title, (root/'logs/lifecycle.jsonl').read_text()))


def measure(isolated=False, *, exe=EXE, out=OUT):
    prepare()
    results = []
    aggregate = {}
    baseline = json.loads((P00/'ui-baseline.json').read_text())['aggregate']
    for mode in ['cold', 'warm']:
        runs = []
        for _ in range(5):
            row = sample(mode == 'warm', isolated=isolated, exe=exe)
            runs.append(row)
            print(mode, len(runs), round(row['startupMs']), 'ms', row['peak_tree_rss'], 'bytes', flush=True)
        results.extend(runs)
        ms = statistics.median(r['startupMs'] for r in runs)
        rss = statistics.median(r['peak_tree_rss'] for r in runs)
        aggregate[mode] = dict(median_startup_ms=ms, median_peak_tree_rss=rss,
                               startupRatio=ms/baseline[mode]['median_startup_ms'],
                               ramRatio=rss/baseline[mode]['median_peak_tree_rss'])
    data = dict(binary=digest(exe), fixture=digest(FIXTURE), seed=digest(SEED),
                results=results, aggregate=aggregate)
    filename = 'ui-isolated.json' if isolated else 'ui.json'
    (out/filename).write_text(json.dumps(data, indent=2)+'\n')
    print(aggregate)


if __name__ == '__main__':
    import argparse
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--isolated', action='store_true', help='Audit process ownership and measure unique memory')
    measure(parser.parse_args().isolated)
