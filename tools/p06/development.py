"""Check the Debug Standard launcher through the actual WebView2 entry point."""
from contextlib import ExitStack
from http.server import ThreadingHTTPServer
import json
import os
import socket
from threading import Thread
from unittest.mock import patch

from playwright.sync_api import expect, sync_playwright

import smoke


def run():
    smoke.prepare()
    smoke.DEST.mkdir(exist_ok=True)
    binary = smoke.ROOT / "target/debug/p06-probe.exe"
    result = {"probe": smoke.digest(binary)}
    with ThreadingHTTPServer(("127.0.0.1", 0), smoke.Handler) as server, ExitStack() as stack, sync_playwright() as pw:
        Thread(target=server.serve_forever, daemon=True).start()
        stack.callback(server.shutdown)
        base = f"http://127.0.0.1:{server.server_port}/"
        stack.enter_context(patch.dict(os.environ, {"NEXAPLAY_LICENSE_PROFILE": "standard"}))

        def setup(root):
            smoke.config(root, base, "license.dat")
            key = root / "config/debug-key.txt"
            key.write_text(smoke.KEY.lower())
            os.environ["NEXAPLAY_STANDARD_KEY_FILE"] = str(key)

        with socket.socket() as sock:
            sock.bind(("127.0.0.1", 0))
            port = sock.getsockname()[1]
        flags = f"--remote-debugging-port={port} --remote-debugging-address=127.0.0.1"
        smoke.mode = "premium"
        with smoke.launch(True, flags, case="license", exe=binary, setup=setup) as (_, root, _):
            page = smoke.connect(pw, port)
            dev = root / "license/development-licenses/standard"
            expect(page.get_by_role("alert")).to_contain_text("Paket tidak sesuai")
            assert not page.locator("nav, #license-key").count()
            assert not (dev / "license.dat").exists()
            smoke.mode = "standard"
            page.get_by_text("Coba lagi", exact=True).click()
            expect(page.locator(".profile-label")).to_contain_text("Standard")
            page.locator('nav [href="#settings"]').click()
            expect(page.locator(".preferences")).to_contain_text("Pengembangan")
            assert (dev / "license.dat").is_file()
            assert (dev / "device_id.cache").read_text() == smoke.VECTOR["device"]
            assert (root / "license/license.dat").read_text() == smoke.VECTOR["encoded"]
            assert not (root / "license/device_id.cache").exists()
            assert smoke.events == ["validate-premium", "validate-standard"]
            result.update(standardIsolated=True, events=smoke.events)
    (smoke.DEST / "development.json").write_text(json.dumps(result, indent=2) + "\n")
    print(result)


if __name__ == "__main__":
    run()
