"""Looks for secrets in commits before they go to the public repository. Never prints a value, only the file, the commit and what kind of thing it is.

    python tools/check_secrets.py            everything in HEAD that is not on GitHub yet
    python tools/check_secrets.py <commit>   the same for another commit

Exit code 0: nothing found. 1: something found. 2: the check itself did not work; then nothing may be pushed either.
It compares with the real values of this computer (server.config.json, Assets/_Game/Settings/Local, the domain in ServerEndpoint.cs) and with
the forms that keys, tokens, webhooks, logins, addresses and mail addresses have. Something harmless that is found again and again: add it below.
"""
import collections
import json
import os
import re
import subprocess
import sys
import threading

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LOCAL = os.path.join(ROOT, "Assets", "_Game", "Settings", "Local")

# Fields of the local files that are no secret: the same for everybody, or the public name of the admin app.
PUBLIC_FIELDS = {"type", "auth_uri", "token_uri", "auth_provider_x509_cert_url", "universe_domain", "package_name", "configuration_version",
                 "db_port", "game_port", "log_dir", "backup_dir", "project_id", "key_alias"}
SHORTEST = 6

# Made up addresses in the tests, and version numbers that look like an address.
ALLOWED_IPS = {"0.0.0.0", "255.255.255.255", "1.2.3.4", "1.0.0.0"}
ALLOWED_IP_STARTS = ("127.", "192.0.2.", "198.51.100.", "203.0.113.")
ALLOWED_MAIL = re.compile(r"@(?:[\w-]+\.)*(?:example\.(?:com|org|net|invalid)|domain\.tld|users\.noreply\.github\.com|anthropic\.com)$", re.I)
ALLOWED_WORDS = re.compile(r"change-?me|example|placeholder|your[-_ ]|<[^>]*>|\{[^}]*\}|\$", re.I)
TEST_FILES = re.compile(r"/Editor/[^/]*(?:Test|Database)[^/]*\.cs$|/AutoClient[^/]*\.cs$")

FORBIDDEN_NAMES = re.compile(r"(?:^|/)(?:server\.config\.json|secrets\.json|google-services\.json|[^/]*service-account[^/]*\.json|discord-webhook[^/]*|local\.properties|\.env(?:\.[^/]*)?|id_(?:rsa|ed25519|ecdsa)[^/]*"
                             r"|[^/]*\.(?:jks|keystore|pem|p12|pfx|ppk|key|kdbx|sql\.gz|dump))$|Assets/_Game/Settings/Local/|Assets/ThirdParty/", re.I)

FORMS = [
    ("private key", re.compile(r"-----BEGIN [A-Z ]*PRIVATE KEY-----[\\nr\s\"'+]*[A-Za-z0-9+/]{40,}"), None),
    ("private key", re.compile(r"(?<![A-Za-z0-9+/])MII[EJ][A-Za-z0-9+/]{100,}"), None),
    ("key of a service", re.compile(r"\bgh[pousr]_[A-Za-z0-9]{30,}|\bgithub_pat_\w{20,}|\bglpat-[\w-]{20,}|\bA[KS]IA[0-9A-Z]{16}\b|\bAIza[\w-]{35}|\bsk-[A-Za-z0-9_-]{20,}|\b[sr]k_live_\w{20,}|\bxox[abeprs]-[\w-]{10,}|\bya29\.[\w-]{20,}"), None),
    ("webhook URL", re.compile(r"discord(?:app)?\.com/api/webhooks/\d{5,}/[\w-]{10,}|hooks\.slack\.com/services/\w+/\w+"), "://"),
    ("webhook URL", re.compile(r"discord(?:app)?\.com/api/webhooks/\d{5,}"), "webhooks"),
    ("signed token", re.compile(r"\beyJ[\w-]{15,}\.eyJ[\w-]{10,}\."), "eyJ"),
    ("login in an address", re.compile(r"\b[a-z]{2,10}://[^\s/:@\"'<>{}$]{2,60}:[^\s/@\"'<>{}$]{3,60}@"), "://"),
]
WRITTEN = re.compile(r"\b(\w*(?:passw(?:or)?d|pwd|secret|api_?key|auth_?token|access_?token))[\"']?\s*[:=]\s*[\"']([^\"'\s]{6,})[\"']", re.I)
IN_CONNECTION = re.compile(r"\b(?:pwd|password)=([^;\s\"'&]{6,})(?=;)", re.I)
IP = re.compile(r"(?<![\w.])(?:\d{1,3}\.){3}\d{1,3}(?![\w]|\.\d)")
MAIL = re.compile(r"(?<![\w.+-])[\w.+-]{1,64}@[\w-]+(?:\.[\w-]+)*\.[a-z]{2,}", re.I)


def git(*arguments, data=None):
    result = subprocess.run(["git", "-C", ROOT, *arguments], input=data, capture_output=True)
    if result.returncode != 0:
        raise RuntimeError("git " + arguments[0] + " failed")
    return result.stdout


def own_values():
    """(where it comes from, the value) for every real value on this computer. Only for comparing."""
    found = []

    def add(name, value):
        value = str(value).strip()
        if len(value) >= SHORTEST and not value.startswith(("127.0.0.1", "0.0.0.0", "localhost")):
            found.append((name, value))
            if "://" in value:
                host = re.sub(r"^\w+://", "", value).split("/")[0].split(":")[0]
                if host.count(".") and not host.endswith("googleapis.com"):
                    found.append((name, host))
            # A key of several lines can also stand somewhere with its line ends written out.
            found.extend((name, line) for line in value.split("\n") if "\n" in value and len(line) >= 30 and "-----" not in line)

    def walk(name, thing):
        if isinstance(thing, dict):
            for key, value in thing.items():
                if key not in PUBLIC_FIELDS:
                    walk(name + " " + key, value)
        elif isinstance(thing, list):
            for value in thing:
                walk(name, value)
        elif isinstance(thing, str):
            add(name, thing)

    files = [os.path.join(ROOT, "server.config.json"), os.path.join(ROOT, "secrets.json")]
    if os.path.isdir(LOCAL):
        files += [os.path.join(LOCAL, name) for name in sorted(os.listdir(LOCAL)) if not name.endswith(".meta")]
    for path in files:
        if not os.path.isfile(path):
            continue
        name = os.path.basename(path)
        with open(path, "rb") as file:
            raw = file.read()
        if b"\0" in raw:
            continue
        text = raw.decode("utf-8-sig")
        try:
            walk(name, json.loads(text))
        except ValueError:
            for line in text.splitlines():
                key, mark, value = line.partition("=")
                if not mark or " " in key.strip() or "://" in key:
                    add(name, line)
                elif key.strip() not in PUBLIC_FIELDS:
                    add(name + " " + key.strip(), value)
    if os.environ.get("CITYGAME_DISCORD_WEBHOOK"):
        add("CITYGAME_DISCORD_WEBHOOK", os.environ["CITYGAME_DISCORD_WEBHOOK"])
    with open(os.path.join(ROOT, "Assets", "_Game", "Net", "ServerEndpoint.cs"), encoding="utf-8-sig") as file:
        for domain in re.findall(r'"((?:[a-z0-9-]+\.)+[a-z]{2,})"', file.read()):
            add("domain in ServerEndpoint.cs", domain)
    if not found:
        raise RuntimeError("no local values to compare with")
    return found


def look_for_forms(text, path, report):
    for kind, form, needs in FORMS:
        if (needs is None or needs in text) and form.search(text):
            report(kind)
    for match in IP.finditer(text):
        ip = match.group(0)
        if max(map(int, ip.split("."))) <= 255 and ip not in ALLOWED_IPS and not ip.startswith(ALLOWED_IP_STARTS) and not (ip.startswith("10.") and TEST_FILES.search("/" + path)):
            report("IP address")
    if "@" in text:
        for match in MAIL.finditer(text):
            if not ALLOWED_MAIL.search(match.group(0)):
                report("mail address")
    if not TEST_FILES.search("/" + path):
        for form, group in ((WRITTEN, 2), (IN_CONNECTION, 1)):
            for match in form.finditer(text):
                if not ALLOWED_WORDS.search(match.group(group)):
                    report("password or key written out")


def objects(listing):
    """Reads many objects with one git process."""
    process = subprocess.Popen(["git", "-C", ROOT, "cat-file", "--batch"], stdin=subprocess.PIPE, stdout=subprocess.PIPE)

    def feed():
        for name in listing:
            process.stdin.write(name.encode() + b"\n")
        process.stdin.close()

    threading.Thread(target=feed, daemon=True).start()
    for name in listing:
        head = process.stdout.readline().split()
        if len(head) != 3:
            raise RuntimeError("an object could not be read")
        data = process.stdout.read(int(head[2]))
        process.stdout.read(1)
        yield name, head[1], data


def large_file(data):
    """What Git LFS uploads for this pointer, or None when it is no pointer."""
    found = re.match(rb"version https://git-lfs\.github\.com/spec/v1\n(?:.*\n)*?oid sha256:([0-9a-f]{64})\n", data) if len(data) < 1024 else None
    if not found:
        return None
    oid = found.group(1).decode()
    folder = git("rev-parse", "--path-format=absolute", "--git-common-dir").decode().strip()
    with open(os.path.join(folder, "lfs", "objects", oid[:2], oid[2:4], oid), "rb") as file:
        return file.read()


def main(arguments):
    commit = git("rev-parse", "--verify", (arguments[0] if arguments else "HEAD") + "^{commit}").decode().strip()
    new = [commit, "--not", "--remotes=origin"]
    commits = git("rev-list", *new).decode().split()
    if not commits:
        print("Secret check: nothing new.")
        return 0
    own = [(name, form) for name, value in own_values() for form in (value.encode("utf-8"), value.encode("utf-16-le"))]
    found = collections.OrderedDict()

    # core.quotepath only changes how names look; every object is read once, the oldest first.
    paths = collections.OrderedDict()
    for line in reversed(git("rev-list", "--objects", *new).decode("utf-8", "replace").splitlines()):
        name, _, path = line.partition(" ")
        if path:
            paths[name] = path
    seen = set()
    count = 0
    for name, kind, data in objects(list(paths)):
        path = paths[name]

        def report(what, name=name, path=path):
            found.setdefault((path, what), name)

        if FORBIDDEN_NAMES.search(path):
            report("file that must stay on this computer")
        if kind != b"blob":
            continue
        count += 1
        large = large_file(data)
        for content in (data, large) if large is not None else (data,):
            for source, value in own:
                if value in content:
                    report("real value: " + source)
        if large is not None or b"\0" in data[:8000]:
            continue
        lines = [line for line in data.split(b"\n") if line not in seen]
        seen.update(lines)
        look_for_forms(b"\n".join(lines).decode("utf-8", "replace"), path, report)

    lines = []
    for (path, what), name in found.items():
        first = git("log", "--reverse", "--format=%h", "--find-object=" + name, *new).decode().split()
        lines.append("  %s  %s: %s" % (first[0] if first else "(merge)", path, what))
    for entry in git("log", "--format=%h%x00%B%x01", *new).decode("utf-8", "replace").split("\x01"):
        short, _, message = entry.strip().partition("\0")
        kinds = {"real value: " + source for source, value in own if value in message.encode("utf-8")}
        look_for_forms(message, "", kinds.add)
        lines += ["  %s  (commit message): %s" % (short, what) for what in sorted(kinds)]
    print("Secret check: %d commits, %d files, %d found." % (len(commits), count, len(lines)))
    for line in lines:
        print(line)
    return 1 if lines else 0


if __name__ == "__main__":
    try:
        sys.exit(main(sys.argv[1:]))
    except Exception as problem:
        # Only the kind of problem: a message could hold a piece of a file.
        print("Secret check did not work (" + (str(problem) if type(problem) is RuntimeError else type(problem).__name__) + ").")
        sys.exit(2)
