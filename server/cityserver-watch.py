#!/usr/bin/env python3
"""Watches the game server from outside it and tells the paired admin device once when it is down and once when it is back.

Started every minute by cityserver-watch.timer, installed by setup-admin-app.sh. It runs on the same machine as the server, so it
cannot tell anything when the whole machine or the internet connection is down. Never prints keys or addresses of devices.
"""
import base64
import json
import os
import shutil
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.parse
import urllib.request

CONFIG = os.environ.get("CITY_WATCH_CONFIG", "/opt/cityserver/game/server.config.json")
STATE = os.path.join(os.environ.get("STATE_DIRECTORY", "/var/lib/cityserver-watch"), "state.json")
ACCESS_URL = "https://oauth2.googleapis.com/token"
SEND_URL = "https://fcm.googleapis.com/v1/projects/%s/messages:send"
TRIES = 3
SECONDS_BETWEEN = 10


def read_json(path, default):
    try:
        with open(path, encoding="utf-8") as file:
            return json.load(file)
    except (OSError, ValueError):
        return default


def write_state(state):
    part = STATE + ".part"
    with open(os.open(part, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600), "w", encoding="utf-8") as file:
        json.dump(state, file)
    os.replace(part, STATE)


def is_healthy(config):
    port = str(config.get("auth_bind", "0.0.0.0:8080")).rsplit(":", 1)[-1]
    try:
        with urllib.request.urlopen("http://127.0.0.1:%s/health" % port, timeout=5) as answer:
            return answer.status == 200
    except (OSError, ValueError):
        return False


def healthy_after_some_tries(config):
    """A restart takes some seconds, so one failure is no news."""
    for attempt in range(TRIES):
        if is_healthy(config):
            return True
        if attempt + 1 < TRIES:
            time.sleep(SECONDS_BETWEEN)
    return False


def device_address(config, state):
    """From the database; when that is away too, the one of last time."""
    client = shutil.which("mariadb") or shutil.which("mysql")
    if client:
        query = "SELECT push_token FROM admin_devices WHERE revoked_at IS NULL AND push_token IS NOT NULL ORDER BY id DESC LIMIT 1"
        result = subprocess.run([client, "-N", "-B", str(config.get("db_name", "cityserver")), "-e", query], capture_output=True, text=True, timeout=20, check=False)
        if result.returncode == 0:
            state["device"] = result.stdout.strip()
    return state.get("device", "")


def encode(data):
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode("ascii")


def sign(text, private_key):
    """openssl only takes the key from a file: a private one that is gone right after."""
    handle, path = tempfile.mkstemp(dir=os.path.dirname(STATE))
    try:
        with os.fdopen(handle, "w", encoding="ascii") as file:
            file.write(private_key)
        return subprocess.run(["openssl", "dgst", "-sha256", "-sign", path], input=text.encode("ascii"), capture_output=True, timeout=20, check=True).stdout
    finally:
        os.remove(path)


def post(url, data, headers):
    request = urllib.request.Request(url, data=data, headers=headers, method="POST")
    with urllib.request.urlopen(request, timeout=20) as answer:
        return json.load(answer)


def send(account, device, title, body, only_check=False):
    now = int(time.time())
    claim = {"iss": account["client_email"], "scope": "https://www.googleapis.com/auth/firebase.messaging", "aud": ACCESS_URL, "iat": now, "exp": now + 3600}
    text = encode(b'{"alg":"RS256","typ":"JWT"}') + "." + encode(json.dumps(claim).encode("utf-8"))
    form = {"grant_type": "urn:ietf:params:oauth:grant-type:jwt-bearer", "assertion": text + "." + encode(sign(text, account["private_key"]))}
    access = post(ACCESS_URL, urllib.parse.urlencode(form).encode("ascii"), {"Content-Type": "application/x-www-form-urlencoded"})["access_token"]
    message = {
        "token": device, "notification": {"title": title, "body": body}, "data": {"screen": "home"},
        "android": {"priority": "HIGH", "notification": {"channel_id": "alerts", "tag": "server-watch"}},
    }
    post(SEND_URL % account["project_id"], json.dumps({"validate_only": only_check, "message": message}).encode("utf-8"),
         {"Content-Type": "application/json", "Authorization": "Bearer " + access})


def main():
    config = read_json(CONFIG, {})
    state = read_json(STATE, {"down": False})
    down = not healthy_after_some_tries(config)
    device = device_address(config, state)
    if down != state.get("down", False):
        print("The server is down." if down else "The server is back up.")
        account = read_json(str(config.get("fcm_service_account_file", "")), None)
        if not account or not device:
            print("Nobody was told: " + ("no device is paired." if account else "the key file for notifications is missing."))
            state["down"] = down
        else:
            try:
                send(account, device, "Server down" if down else "Server back up", "The server does not answer." if down else "The server answers again.")
                state["down"] = down
            except urllib.error.HTTPError as problem:
                print("The notification was refused: HTTP %d." % problem.code)
                # 400 and 404: the device does not exist any more, so trying again is no use.
                if problem.code in (400, 404):
                    state["down"] = down
            except (OSError, KeyError, ValueError, subprocess.SubprocessError) as problem:
                # The state stays as it was, so the next minute tries again.
                print("The notification could not be sent: %s." % type(problem).__name__)
    write_state(state)
    return 0


if __name__ == "__main__":
    sys.exit(main())
