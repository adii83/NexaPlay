"""The parent exits only after the Rust helper has acknowledged the dummy."""
from pathlib import Path
from tempfile import TemporaryDirectory
import json
import shutil
import subprocess
import sys
import hashlib

ROOT = Path(__file__).resolve().parents[2]
PROBE = ROOT/'target/release/examples/p12_handoff.exe'
DEST = ROOT/'docs/ai/checkpoints/assets/2026-12-30-p12'


def run():
    with TemporaryDirectory(prefix='NexaPlay P12 ') as tmp:
        folder = Path(tmp)
        setup = folder/'setup.exe'
        result = folder/'dummy-result'
        with subprocess.Popen([sys.executable, '-c', 'import sys;sys.stdin.read(1)'],
                              stdin=subprocess.PIPE) as parent:
            cmd = [PROBE, str(parent.pid)]
            for mode in ['missing', 'modified']:
                if mode == 'modified':
                    setup.write_bytes(b'inert')
                refused = subprocess.run(cmd, cwd=tmp, capture_output=True, timeout=10)
                assert refused.returncode != 0 and not refused.stdout and not result.exists()
            shutil.copyfile(PROBE, setup)
            with subprocess.Popen(cmd, cwd=tmp, stdout=subprocess.PIPE) as helper:
                try:
                    assert helper.stdout.readline() == b'ready\n'
                    assert parent.poll() is None and helper.poll() is None and not result.exists()
                    try:
                        setup.write_bytes(b'modified')
                    except PermissionError:
                        pass
                    else:
                        raise AssertionError('Installer must stay locked')
                finally:
                    parent.communicate(b'x', timeout=10)
                assert parent.returncode == helper.wait(timeout=10) == 0
            assert result.read_bytes() == b'ok'
        DEST.mkdir(parents=True, exist_ok=True)
        (DEST/'handoff.json').write_text(json.dumps(dict(
            dummySha256=hashlib.sha256(PROBE.read_bytes()).hexdigest(),
            missingRejected=True, modifiedRejected=True, locked=True,
            waitedForParent=True, dummyLaunched=True),indent=2)+'\n')
        print('P12 parent exit and dummy OK')


if __name__ == '__main__':
    run()
