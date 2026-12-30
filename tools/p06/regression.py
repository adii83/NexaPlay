"""Run the P05 scenarios in a disposable Premium session on the P06 probe."""
from contextlib import contextmanager
from http.server import ThreadingHTTPServer
import importlib.util
from threading import Thread

import smoke


def run(on_sharing=None):
    spec = importlib.util.spec_from_file_location("p05", smoke.ROOT / "tools/p05/smoke.py")
    p05 = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(p05)
    p05.PROBE = smoke.PROBE
    p05.DEST = smoke.DEST / "p05"
    smoke.DEST.mkdir(exist_ok=True)
    smoke.mode = "premium"
    with ThreadingHTTPServer(("127.0.0.1", 0), smoke.Handler) as server:
        Thread(target=server.serve_forever, daemon=True).start()
        base = f"http://127.0.0.1:{server.server_port}/"

        @contextmanager
        def authorized(*args, setup=None, **kwargs):
            def configure(root):
                if setup:
                    setup(root)
                smoke.config(root, base, "license.dat")

            with smoke.launch(*args, setup=configure, **kwargs) as launched:
                yield launched

        p05.launch = authorized
        try:
            p05.run(on_sharing)
            assert smoke.events == ["validate-premium"] * 2
        finally:
            server.shutdown()


if __name__ == "__main__":
    run()
