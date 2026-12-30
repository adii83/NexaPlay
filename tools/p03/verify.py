"""Evaluate the frozen P00 performance criteria without changing the oracle."""
import argparse
import json
from pathlib import Path
import statistics
import sys

ASSETS = Path(__file__).resolve().parents[2] / 'docs/ai/checkpoints/assets'
BASELINE = ASSETS / '2026-12-09-p00'
RESULTS = ASSETS / '2026-12-28-p03'


def read(directory, name):
    return json.loads((directory/name).read_text(encoding='utf-8-sig'))


def valid_audit(row):
    audit = row['isolation']
    members = audit['membersAtRssPeak']
    totals = {}
    for member in members:
        role = member['role']
        totals[role] = totals.get(role, 0) + member['rss']
    return (all(sum(m['role'] == role for m in members) == 1 for role in ('host', 'browser'))
            and 'renderer' in totals and totals == row['rss_at_peak']
            and audit['checkedProcesses'] >= len(members)
            and all(0 <= m['uss'] <= m['rss'] for m in members)
            and sum(m['uss'] for m in members) <= audit['peakTreeUss'] <= row['peak_tree_rss']
            and audit['samples'] > 0)


def valid_profiles(rows):
    expected = {(case, policy, args) for case in ('empty', 'games')
                for policy, args in (('default', ''), ('low', ''), ('low', '--disable-gpu'))}
    return (len(rows) == len(expected)
            and {(r['case'], r['memory'], r['args']) for r in rows} == expected
            and all(valid_audit(r) and r['cards'] == (40 if r['case'] == 'games' else 0)
                    and (r['memory'] != 'low' or r.get('confirmedLow')) for r in rows))


def valid_cycles(rows):
    for policy in ['control', 'default']:
        group = [row for row in rows if row['policy'] == policy]
        if len(group) != 3:
            return False
        for row in group:
            expected = ['low', 'normal'] if policy == 'default' else []
            if row['targets'] != expected or row['verifiedProcesses'] < 2:
                return False
            for key in ('before', 'minimized', 'restored'):
                phase = row[key]
                for metric in ('rss', 'uss'):
                    values = phase[metric+'Bytes']
                    if len(values) != 15 or statistics.median(values) != phase['median'+metric.title()]:
                        return False
    return len(rows) == 6


def verify(isolated=False, *, memory=False, budget=False):
    isolated = isolated or memory
    directory = RESULTS/(("budget" if budget else "webview") if memory else "")
    query = read(BASELINE, 'query-baseline.json')
    ui = read(BASELINE, 'ui-baseline.json')['aggregate']
    limits = query['thresholds']
    actual = read(directory, 'query.json')
    measured = read(directory, 'ui-isolated.json' if isolated else 'ui.json')
    checks = {'seed': measured['seed'] == query['seedSha256']}
    if isolated:
        original = read(RESULTS, 'ui.json')
        if memory:
            active = read(directory, 'active.json')
            background = read(directory, 'background.json')
            interactions = read(directory, 'interactions.json')
            checks['same-build-and-fixture'] = (
                measured['fixture'] == original['fixture'] == active['fixture'] == background['fixture']
                and measured['binary'] == active['binary'] == background['binary'] == interactions['binary'])
            checks['profiles'] = valid_profiles(active['results'])
            checks['minimize-restore'] = (valid_cycles(background['results'])
                and interactions['restoreTargets'] == ['low', 'normal'] * 3
                and interactions['searchAfterRestore'])
        else:
            checks['same-build-and-fixture'] = all(measured[k] == original[k] for k in ('binary', 'fixture'))
        checks['process-ownership'] = all(valid_audit(row) for row in measured['results'])
    for case, row in zip(query['queries'], actual, strict=True):
        name = case['id']
        checks[name+'-parity'] = (all(case[k] == row[k] for k in
            ('id', 'totalCount', 'returnedRows', 'resultSha256', 'warmup'))
            and row['catalogVersion'] == query['catalogVersion'])
        samples = sorted(row['samplesMs'])
        checks[name+'-p95'] = (len(samples) == case['iterations'] and statistics.median(samples) == row['medianMs']
                              and samples[28] == row['p95Ms'] and samples[28] <= case['p95Ms']*limits['queryP95Ratio'])
    for mode, baseline in ui.items():
        rows = [r for r in measured['results'] if r['warm'] == (mode == 'warm')]
        checks[mode+'-samples'] = len(rows) == 5 and all(
            r['cards'] == 40 and r['max_processes'] > 1 and sum(r['rss_at_peak'].values()) == r['peak_tree_rss']
            for r in rows)
        for key, source, ratio in [('startup', 'startupMs', 'startupMedianRatio'),
                                   ('ram', 'peak_tree_rss', 'processTreeRamRatio')]:
            field = 'median_startup_ms' if key == 'startup' else 'median_peak_tree_rss'
            median = statistics.median(r[source] for r in rows)
            checks[mode+'-'+key] = median == measured['aggregate'][mode][field] and median <= limits[ratio]*baseline[field]
    return checks


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--isolated', action='store_true', help='Verify the separate process audit against the same RSS limits')
    parser.add_argument('--memory', action='store_true', help='Check the WebView2 experiment and foreground RSS series')
    parser.add_argument('--budget', action='store_true', help='Use the candidate working-set budget evidence')
    args = parser.parse_args()
    checks = verify(args.isolated, memory=args.memory, budget=args.budget)
    failures = [name for name, passed in checks.items() if not passed]
    print(f'{len(checks)-len(failures)}/{len(checks)} checks passed. Failures: {failures}')
    sys.exit(bool(failures))
