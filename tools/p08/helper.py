"""Windows child-process probes using only temporary migration profiles."""
import json
import secrets
import subprocess
import tempfile
from pathlib import Path

EXE = Path(__file__).resolve().parents[2] / 'target/debug/examples/operation_helper.exe'


def send(p, kind, **fields):
    p.stdin.write(json.dumps(dict(kind=kind, **fields)) + '\n')
    p.stdin.flush()


def start(directory, busy=False):
    child = subprocess.Popen([EXE], cwd=directory, text=True, stdin=subprocess.PIPE,
                             stdout=subprocess.PIPE, creationflags=subprocess.CREATE_NO_WINDOW)
    nonce = secrets.token_hex(32)
    send(child, 'Hello', version=1, nonce=nonce)
    assert json.loads(child.stdout.readline()) == dict(ready=nonce, pid=child.pid)
    send(child, 'Probe', nonce=nonce)
    if busy:
        assert child.wait(timeout=8) == 2
    else:
        assert json.loads(child.stdout.readline()) == dict(progress=50)
    return child


with tempfile.TemporaryDirectory() as tmp:
    (Path(tmp) / 'org.nexaplay.migration/plugin-fixture').mkdir(parents=True)
    for case in ['cancel', 'crash', 'disconnect', 'timeout', 'finish']:
        with start(tmp) as child:
            with start(tmp, busy=True):
                pass
            if case == 'crash':
                child.kill()
            elif case == 'disconnect':
                child.stdin.close()
            elif case in ['finish', 'cancel']:
                send(child, case.title())
                result = 'ok' if case == 'finish' else 'cancelled'
                assert json.loads(child.stdout.readline()) == dict(result=result)
            status = child.wait(timeout=9)
            assert (status == 0) == (case in ['finish', 'cancel'])
            print(case, 'OK')
