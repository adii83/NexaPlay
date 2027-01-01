"""Compare active WebView2 configurations and separate minimize/restore trials."""
import argparse
import json
import statistics
import time
from ctypes import wintypes

import psutil

from measure import (EXE, FIXTURE, OUT, USER, IsolationAudit, digest,
                     launch, measure, prepare, sample, snapshot, window)
from verify import valid_audit

BINARY = EXE.with_name('p03-memory.exe')
DEST = OUT / 'webview'
USER.ShowWindowAsync.argtypes = [wintypes.HWND, wintypes.INT]
USER.IsIconic.argtypes = [wintypes.HWND]
USER.IsWindowVisible.argtypes = [wintypes.HWND]


def show(pid, minimized):
    hwnd, title = window(pid)
    if not hwnd or not title.startswith('P03-ready-'):
        raise RuntimeError('No Games window belonging to this run')
    # SW_MINIMIZE / SW_SHOWNOACTIVATE. Only operate on our own fixture.
    if not USER.ShowWindowAsync(hwnd, 6 if minimized else 4):
        raise RuntimeError('Window transition failed')
    for _ in range(100):
        if bool(USER.IsIconic(hwnd)) == minimized:
            return
        time.sleep(.025)
    raise TimeoutError('Unexpected minimized state')


def targets(root):
    rows = [json.loads(line) for line in (root/'logs/lifecycle.jsonl').read_text().splitlines()]
    events = [e for e in rows if e['event'] == 'memory_target']
    if not all(event['confirmed'] for event in events):
        raise RuntimeError('Runtime did not confirm the requested memory target')
    return ['low' if e['low'] else 'normal' for e in events]


def phase(parent, root, audit, minimized):
    # Compare stable windows only. Startup and foreground peak are measured separately.
    time.sleep(.8)
    rss_values = []
    uss_values = []
    for _ in range(15):
        start = time.perf_counter()
        hwnd, title = window(parent.pid)
        if not title.startswith('P03-ready-') or bool(USER.IsIconic(hwnd)) != minimized:
            raise RuntimeError('The fixture changed state during a measurement')
        count, _, members, rss, _ = snapshot(parent, root, audit)
        if len(members) != count or not any(m['role'] == 'renderer' for m in members):
            raise RuntimeError('Incomplete process sample')
        rss_values.append(rss)
        uss_values.append(sum(m['uss'] for m in members))
        time.sleep(max(0, .1-(time.perf_counter()-start)))
    return dict(medianRss=statistics.median(rss_values), medianUss=statistics.median(uss_values),
                rssBytes=rss_values, ussBytes=uss_values)


def cycle(policy):
    audit = IsolationAudit(BINARY)
    with launch(True, exe=BINARY, memory=policy) as (proc, root, start):
        parent = psutil.Process(proc.pid)
        while not window(proc.pid)[1].startswith('P03-ready-'):
            if time.perf_counter()-start > 20 or proc.poll() is not None:
                raise TimeoutError('Games not ready')
            time.sleep(.1)
        before = phase(parent, root, audit, False)
        show(proc.pid, True)
        minimized = phase(parent, root, audit, True)
        show(proc.pid, False)
        after = phase(parent, root, audit, False)
        changes = targets(root)
        if changes != ([] if policy == 'control' else ['low', 'normal']):
            raise RuntimeError('Missing or unexpected target transition')
        return dict(policy=policy, before=before, minimized=minimized, restored=after, targets=changes,
                    verifiedProcesses=len(audit.checked), otherWebviewsBefore=audit.other_webviews)


def save(name, rows):
    data = dict(binary=digest(BINARY), fixture=digest(FIXTURE), results=rows)
    (DEST/name).write_text(json.dumps(data, indent=2)+'\n')


def active():
    rows = []
    for case in ['empty', 'games']:
        for memory, args in [('default', ''), ('low', ''), ('low', '--disable-gpu')]:
            row = sample(case == 'games', args, case, isolated=True, exe=BINARY, memory=memory)
            if not valid_audit(row):
                raise RuntimeError('Invalid process breakdown')
            rows.append(dict(case=case, memory=memory, args=args, **row))
            print(case, memory, args, round(row['peak_tree_rss']/2**20, 2), flush=True)
    save('active.json', rows)


def background():
    rows = []
    for policy in ['control', 'default', 'default', 'control', 'control', 'default']:
        row = cycle(policy)
        rows.append(row)
        print(policy, [round(row[k]['medianRss']/2**20, 2) for k in ('before','minimized','restored')], flush=True)
    save('background.json', rows)


def compare():
    rows = []
    for policy in ['unbounded', 'default', 'default', 'unbounded', 'unbounded', 'default']:
        row = sample(True, isolated=True, exe=BINARY, memory=policy)
        rows.append(dict(policy=policy, **row))
        print(policy, round(row['peak_tree_rss']/2**20, 2), row['cost'], flush=True)
    save('comparison.json', rows)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('part', choices=['active','background','series','compare'])
    parser.add_argument('--budget', action='store_true')
    args = parser.parse_args()
    if args.budget:
        BINARY = EXE.with_name('p03-budget.exe')
        DEST = OUT / 'budget'
    elif args.part == 'compare':
        parser.error('compare requires --budget')
    prepare()
    DEST.mkdir(exist_ok=True)
    if args.part == 'compare':
        compare()
    elif args.part == 'series':
        measure(isolated=True, exe=BINARY, out=DEST)
    elif args.part == 'active':
        active()
    else:
        background()
