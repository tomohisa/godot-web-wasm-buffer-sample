from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path


class DemoHandler(SimpleHTTPRequestHandler):
    extensions_map = {**SimpleHTTPRequestHandler.extensions_map, ".wasm": "application/wasm"}

    def end_headers(self):
        self.send_header("Cross-Origin-Opener-Policy", "same-origin")
        self.send_header("Cross-Origin-Embedder-Policy", "require-corp")
        self.send_header("Cache-Control", "no-store")
        super().end_headers()


site = Path(__file__).resolve().parent / "build/site"
with ThreadingHTTPServer(("127.0.0.1", 18765), partial(DemoHandler, directory=str(site))) as server:
    print("http://127.0.0.1:18765/", flush=True)
    server.serve_forever()
