"""Isolate WebView2 overhead. Single diagnostic runs, excluded from the gate."""
import argparse
import json
from measure import EXE, FIXTURE, OUT, digest, prepare, sample

if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--isolated', action='store_true', help='Audit the shell and low-memory experiments')
    isolated = parser.parse_args().isolated
    prepare()
    data = []
    cases = [('normal', '')]
    if isolated:
        cases.extend([('games', ''), ('games', '--enable-low-end-device-mode'),
                      ('games', '--enable-low-end-device-mode --disable-gpu')])
    else:
        cases.extend([('games', '--js-flags=--optimize-for-size'), ('games', '--disable-gpu'),
                      ('games', '--disable-gpu --js-flags=--optimize-for-size')])
    for case, args in cases:
        run = sample(case == 'games', args, case, isolated=isolated)
        data.append(dict(case=case, args=args, **run))
        print(case, args, run['peak_tree_rss'], flush=True)
    if isolated:
        output = dict(binary=digest(EXE), fixture=digest(FIXTURE), results=data)
        (OUT/'ram-isolated.json').write_text(json.dumps(output, indent=2)+'\n')
    else:
        (OUT/'ram.json').write_text(json.dumps(data, indent=2)+'\n')
