"""Disposable FTS5 comparison. Never creates an index on the seed or runtime."""
import json
import sqlite3
import tempfile
import time
from contextlib import closing
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SEED = ROOT / 'NexaPlay/data/catalog/catalog_seed.sqlite'


def probe(folder, tokenizer):
    target = Path(folder) / (tokenizer + '.sqlite')
    with closing(sqlite3.connect(target, uri=True)) as db:
        db.execute('ATTACH DATABASE ? AS seed', (SEED.as_uri() + '?mode=ro&immutable=1',))
        db.execute('CREATE TEMP TABLE overlay(appid INTEGER PRIMARY KEY, normalized_name TEXT)')
        db.execute("INSERT INTO overlay VALUES(10,'fixturealias war')")
        db.execute("""CREATE TEMP VIEW effective AS
                   SELECT g.appid, coalesce(o.normalized_name,g.normalized_name) AS name
                   FROM seed.games g LEFT JOIN overlay o USING(appid)""")
        db.commit()
        start = time.perf_counter()
        db.execute(f"CREATE VIRTUAL TABLE idx USING fts5(name, tokenize='{tokenizer}')")
        db.execute("INSERT INTO idx(rowid,name) SELECT appid,name FROM effective")
        db.commit()
        elapsed = (time.perf_counter() - start) * 1000
        cases = []
        for term in ('a', 'ar', 'war', 'counter strike', 'fixturealias', 'fixtureali', 'cafe', '東京'):
            expected = [r[0] for r in db.execute(
                'SELECT appid FROM effective WHERE name LIKE ? ORDER BY name,appid', ('%'+term+'%',))]
            matched = [r[0] for r in db.execute(
                'SELECT rowid FROM idx WHERE idx MATCH ? ORDER BY rank,rowid', ('"'+term+'"',))]
            cases.append(dict(term=term, like=len(expected), match=len(matched),
                              sameSet=set(matched) == set(expected), sameRank=matched == expected,
                              overrideFound=10 in matched))
        return dict(tokenizer=tokenizer, bytes=target.stat().st_size, buildMs=elapsed, cases=cases)


if __name__ == '__main__':
    with tempfile.TemporaryDirectory() as folder:
        print(json.dumps(dict(sqlite=sqlite3.sqlite_version,
                              results=[probe(folder, t) for t in ('unicode61', 'trigram')]), indent=2))
