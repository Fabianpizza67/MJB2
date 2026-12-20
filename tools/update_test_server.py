"""The work behind tools\\update-test-server.cmd: gives Builds\\release-ready to a game on this computer, as GitHub would."""
import http.server
import json
import os
import sys
import urllib.parse

READY = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Builds", "release-ready")
PORT = 8765


class Handler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=READY, **kwargs)

    def do_GET(self):
        if urllib.parse.urlparse(self.path).path != "/latest.json":
            return super().do_GET()
        with open(os.path.join(READY, "latest.json"), encoding="utf-8") as file:
            manifest = json.load(file)
        for name in ("windows", "linux", "mac"):
            manifest[name]["url"] = "http://127.0.0.1:%d/%s" % (self.server.server_address[1], manifest[name]["file"])
        body = json.dumps(manifest).encode("utf-8")
        self.send_response(200)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)


def main():
    if not os.path.exists(os.path.join(READY, "latest.json")):
        print("Builds\\release-ready has no latest.json. Run tools\\publish-update.cmd -prepare first.")
        return 1
    with http.server.ThreadingHTTPServer(("127.0.0.1", PORT), Handler) as server:
        print("The update is at http://127.0.0.1:%d/latest.json, for this computer only. Close this window to stop." % PORT, flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            pass
    return 0


if __name__ == "__main__":
    sys.exit(main())
