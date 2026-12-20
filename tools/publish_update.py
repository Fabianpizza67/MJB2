"""The work behind tools\\publish-update.cmd. Stops at the first error, never prints secrets, never replaces a release that exists."""
import gzip
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tarfile
import time
import urllib.error
import urllib.request
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BUILDS = os.path.join(ROOT, "Builds")
READY = os.path.join(BUILDS, "release-ready")
OLD = os.path.join(BUILDS, "OLD-do-not-send")
NOTES = os.path.join(ROOT, "release-notes.txt")
WEBHOOK_FILE = os.path.join(ROOT, "Assets", "_Game", "Settings", "Local", "discord-webhook.txt")
MAX_NOTES = 1200
NOT_PUBLISHED = 3

# name in latest.json, folder in Builds, archive, files that must be there, files that can be started
CLIENTS = [
    ("windows", "Client-Windows", "Client-Windows.zip", "Game.exe", r"$^"),
    ("linux", "Client-Linux", "Client-Linux.tar.gz", "Game.x86_64", r"^(Game\.x86_64|[^/]*\.so(\.\d+)*)$"),
    ("mac", "Client-Mac", "Client-Mac.zip", "Game.app/Contents/Info.plist", r"^Game\.app/Contents/MacOS/"),
]


class Stop(Exception):
    pass


def say(text):
    print(text, flush=True)


def run(command, check=True, timeout=None):
    """Runs a program without a shell. Its output is only shown when it fails."""
    result = subprocess.run(command, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=timeout)
    if check and result.returncode != 0:
        raise Stop(os.path.basename(command[0]) + " " + " ".join(command[1:3]) + " failed:\n" + (result.stderr or result.stdout).strip()[-1500:])
    return result


def read_version():
    with open(os.path.join(ROOT, "Assets", "_Game", "Scripts", "Shared", "GameVersion.cs"), encoding="utf-8") as file:
        text = file.read()
    numbers = {}
    for name in ("Protocol", "PublishedBuild"):
        found = re.search(r"const int " + name + r" = (\d+);", text)
        if not found:
            raise Stop("GameVersion.cs has no number " + name + ".")
        numbers[name] = int(found.group(1))
    if numbers["PublishedBuild"] < 1:
        raise Stop("The build number in GameVersion.cs must be 1 or higher.")
    return numbers["PublishedBuild"], numbers["Protocol"]


def read_notes():
    if not os.path.exists(NOTES):
        raise Stop("release-notes.txt is missing in the project folder. Write in it what is new.")
    with open(NOTES, encoding="utf-8-sig") as file:
        notes = file.read().replace("\r", "").strip()
    if not notes or len(notes) > MAX_NOTES:
        raise Stop("release-notes.txt must have 1 to %d characters, it has %d." % (MAX_NOTES, len(notes)))
    return notes


def read_repo():
    address = run(["git", "remote", "get-url", "origin"]).stdout.strip()
    found = re.search(r"github\.com[:/]([^/]+)/(.+?)(\.git)?$", address)
    if not found:
        raise Stop("The git remote 'origin' is not on GitHub.")
    return found.group(1) + "/" + found.group(2)


def check_domain():
    with open(os.path.join(ROOT, "Assets", "_Game", "Net", "ServerEndpoint.cs"), encoding="utf-8") as file:
        if "CHANGE-ME" in file.read():
            raise Stop("ServerEndpoint.cs has no server domain filled in: these clients could not connect. See docs\\SERVER.md, step 1.")


def manifest_address(repo):
    return "https://github.com/" + repo + "/releases/latest/download/latest.json"


def fetch(address):
    request = urllib.request.Request(address, headers={"User-Agent": "publish-update", "Cache-Control": "no-cache"})
    return urllib.request.urlopen(request, timeout=60)


def check_number(repo, build):
    """The number must be new, otherwise nobody would get the update (or a release would be replaced)."""
    tag = "v%d" % build
    if run(["git", "ls-remote", "--tags", "origin", "refs/tags/" + tag]).stdout.strip():
        raise Stop("Release " + tag + " already exists. Raise PublishedBuild in Assets\\_Game\\Scripts\\Shared\\GameVersion.cs and build again (-build).")
    try:
        with fetch(manifest_address(repo)) as answer:
            published = json.load(answer).get("build", 0)
    except urllib.error.HTTPError as e:
        if e.code != 404:
            raise Stop("GitHub answered %d for the published latest.json." % e.code)
        published = 0
    except (urllib.error.URLError, ValueError) as e:
        raise Stop("The published latest.json could not be read: " + type(e).__name__)
    if published >= build:
        raise Stop("Build %d is already published and this is build %d. Raise PublishedBuild in GameVersion.cs and build again (-build)." % (published, build))


def editor_is_open():
    """An open Unity editor keeps this file locked; then the build has to happen inside that editor."""
    lock = os.path.join(ROOT, "Temp", "UnityLockfile")
    if not os.path.exists(lock):
        return False
    try:
        with open(lock, "r+b"):
            return False
    except OSError:
        return True


def build_clients():
    say("Building the three clients. This takes several minutes...")
    if editor_is_open():
        tool = shutil.which("unity")
        if not tool:
            raise Stop("The project is open in Unity. Close Unity and try again.")
        result = run([tool, "command", "script", "eval", "--project-path", ROOT, "--timeout", "3600", "--result-only",
                      "return CityGame.Core.EditorTools.BuildMenu.BuildClients();"], timeout=3700)
        text = result.stdout
        if "FAILED" in text or text.count("OK ") < len(CLIENTS):
            raise Stop("Building failed:\n" + text[-1500:])
        return
    with open(os.path.join(ROOT, "ProjectSettings", "ProjectVersion.txt"), encoding="utf-8") as file:
        version = re.search(r"m_EditorVersion: (\S+)", file.read()).group(1)
    unity = os.path.join(os.environ.get("ProgramFiles", "C:\\Program Files"), "Unity", "Hub", "Editor", version, "Editor", "Unity.exe")
    if not os.path.exists(unity):
        raise Stop("Unity " + version + " was not found.")
    log = os.path.join(ROOT, "Logs", "publish-build.log")
    result = run([unity, "-batchmode", "-quit", "-projectPath", ROOT, "-executeMethod", "CityGame.Core.EditorTools.BuildMenu.BuildClientsBatch", "-logFile", log], check=False, timeout=7200)
    if result.returncode != 0:
        raise Stop("Building failed, see Logs\\publish-build.log.")


def check_clients(build, protocol):
    """Each build wrote down what its own code says; an old build is never published under a new number."""
    for _, folder, _, program, _ in CLIENTS:
        if not os.path.exists(os.path.join(BUILDS, folder, program)):
            raise Stop("Builds\\" + folder + " has no game. Use -build.")
        info = os.path.join(BUILDS, folder + ".version.json")
        if not os.path.exists(info):
            raise Stop("Builds\\" + folder + " is from before the build numbers. Use -build.")
        with open(info, encoding="utf-8-sig") as file:
            found = json.load(file)
        if found["build"] != build or found["protocol"] != protocol:
            raise Stop("Builds\\%s is build %d, protocol %d, but GameVersion.cs says build %d, protocol %d. Use -build." % (folder, found["build"], found["protocol"], build, protocol))


def files_of(folder):
    """Every file of a client with its path in the archive, without what Unity says not to ship."""
    start = os.path.join(BUILDS, folder)
    for path, folders, names in os.walk(start):
        folders[:] = sorted(f for f in folders if not f.endswith("_DoNotShip") and not f.endswith("_BackUpThisFolder_ButDontShipItWithYourGame") and f != "update-work")
        for name in sorted(names):
            if not name.endswith(".pdb"):
                full = os.path.join(path, name)
                yield full, os.path.relpath(full, start).replace("\\", "/")


def put_away_old(build):
    """Archives of an earlier build move to OLD-do-not-send; nothing is deleted."""
    previous = "before-build%d" % build
    if os.path.exists(os.path.join(READY, "latest.json")):
        with open(os.path.join(READY, "latest.json"), encoding="utf-8") as file:
            number = json.load(file)["build"]
        if number == build:
            return
        previous = "build%d" % number
    os.makedirs(OLD, exist_ok=True)
    for _, folder, archive, _, _ in CLIENTS:
        path = os.path.join(BUILDS, archive)
        if os.path.exists(path):
            target = os.path.join(OLD, archive.replace(folder, folder + "-" + previous))
            if os.path.exists(target):
                raise Stop(target + " already exists.")
            os.replace(path, target)
            say("Moved the older " + archive + " to OLD-do-not-send.")


def make_zip(folder, path, executable):
    with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as archive:
        for full, name in files_of(folder):
            info = zipfile.ZipInfo.from_file(full, folder + "/" + name)
            info.compress_type = zipfile.ZIP_DEFLATED
            # As if it was made on Unix, so a Mac knows which file is the program.
            info.create_system = 3
            info.external_attr = (0o100755 if re.search(executable, name) else 0o100644) << 16
            with open(full, "rb") as source, archive.open(info, "w") as target:
                shutil.copyfileobj(source, target, 1 << 20)


def make_tar(folder, path, executable):
    with open(path, "wb") as raw, gzip.GzipFile(filename="", fileobj=raw, mode="wb", compresslevel=9) as packed, tarfile.open(fileobj=packed, mode="w", format=tarfile.GNU_FORMAT) as archive:
        for full, name in files_of(folder):
            info = tarfile.TarInfo(folder + "/" + name)
            info.size = os.path.getsize(full)
            info.mtime = int(os.path.getmtime(full))
            info.mode = 0o755 if re.search(executable, name) else 0o644
            with open(full, "rb") as source:
                archive.addfile(info, source)


def sha256(path):
    digest = hashlib.sha256()
    with open(path, "rb") as file:
        for block in iter(lambda: file.read(1 << 20), b""):
            digest.update(block)
    return digest.hexdigest()


def make_archives(repo, build, protocol, notes):
    put_away_old(build)
    shutil.rmtree(READY, ignore_errors=True)
    os.makedirs(READY)
    manifest = {"build": build, "protocol": protocol, "notes": notes}
    for name, folder, archive, _, executable in CLIENTS:
        say("Packing " + archive + "...")
        path = os.path.join(BUILDS, archive)
        (make_tar if archive.endswith(".tar.gz") else make_zip)(folder, path, executable)
        shutil.copy2(path, READY)
        manifest[name] = {
            "file": archive,
            "url": "https://github.com/%s/releases/download/v%d/%s" % (repo, build, archive),
            "size": os.path.getsize(path),
            "sha256": sha256(path),
        }
    with open(os.path.join(READY, "latest.json"), "w", encoding="utf-8", newline="\n") as file:
        json.dump(manifest, file, indent=2, ensure_ascii=False)
        file.write("\n")
    with open(os.path.join(READY, "notes.txt"), "w", encoding="utf-8", newline="\n") as file:
        file.write(notes + "\n")
    return manifest


def discord_text(build, notes):
    lines = [line.strip().lstrip("-* ").rstrip(".") for line in notes.split("\n") if line.strip()]
    return ("New game update, build %d: %s. Open the game and press Update on the login screen." % (build, "; ".join(lines)))[:1900]


def find_gh():
    for path in (shutil.which("gh"), os.path.join(os.environ.get("ProgramFiles", ""), "GitHub CLI", "gh.exe")):
        if path and os.path.exists(path):
            return path
    return None


def publish(gh, repo, build):
    branch = run([gh, "repo", "view", repo, "--json", "defaultBranchRef", "--jq", ".defaultBranchRef.name"]).stdout.strip()
    tag = "v%d" % build
    if run([gh, "release", "view", tag, "--repo", repo], check=False).returncode == 0:
        raise Stop("Release " + tag + " already exists.")
    say("Publishing release " + tag + " on GitHub (about 170 MB)...")
    files = [os.path.join(READY, archive) for _, _, archive, _, _ in CLIENTS] + [os.path.join(READY, "latest.json")]
    run([gh, "release", "create", tag, "--repo", repo, "--target", branch, "--title", "Build %d" % build, "--latest", "--notes-file", os.path.join(READY, "notes.txt")] + files, timeout=3600)


def verify(repo, manifest):
    """Looks at the release as a player does: without being logged in."""
    say("Checking what the public sees...")
    for attempt in range(12):
        try:
            with fetch(manifest_address(repo)) as answer:
                if json.load(answer) == manifest:
                    break
        except (urllib.error.URLError, ValueError):
            pass
        if attempt == 11:
            raise Stop("The release is there, but latest.json at the public address is not the new one. Look at it before telling anybody.")
        time.sleep(5)
    for name, _, archive, _, _ in CLIENTS:
        digest = hashlib.sha256()
        with fetch(manifest[name]["url"]) as answer:
            for block in iter(lambda: answer.read(1 << 20), b""):
                digest.update(block)
        if digest.hexdigest() != manifest[name]["sha256"]:
            raise Stop("The published " + archive + " is not the same file. Delete the release (see docs\\UPDATES.md).")
        say("  " + archive + " is right")


def post_to_discord(text):
    webhook = os.environ.get("CITYGAME_DISCORD_WEBHOOK", "").strip()
    if not webhook and os.path.exists(WEBHOOK_FILE):
        with open(WEBHOOK_FILE, encoding="utf-8-sig") as file:
            webhook = file.read().strip()
    if not webhook:
        say("Discord: no webhook set, so nothing was posted. The text is in Builds\\discord-message.txt.")
        return
    if not re.match(r"^https://(\w+\.)?discord(app)?\.com/api/webhooks/", webhook):
        raise Stop("The update is published, but the Discord webhook is not a Discord address. The text is in Builds\\discord-message.txt.")
    body = json.dumps({"content": text, "allowed_mentions": {"parse": []}}).encode("utf-8")
    request = urllib.request.Request(webhook, data=body, headers={"Content-Type": "application/json", "User-Agent": "publish-update"})
    try:
        with urllib.request.urlopen(request, timeout=30):
            say("Discord: the message is posted.")
    except urllib.error.HTTPError as e:
        raise Stop("The update is published, but Discord answered %d. The text is in Builds\\discord-message.txt." % e.code)
    except urllib.error.URLError:
        raise Stop("The update is published, but Discord could not be reached. The text is in Builds\\discord-message.txt.")


def main(arguments):
    unknown = [a for a in arguments if a not in ("-build", "-prepare")]
    if unknown:
        raise Stop("Unknown option " + unknown[0] + ". There are: -build and -prepare.")
    build, protocol = read_version()
    notes = read_notes()
    repo = read_repo()
    say("Build %d, protocol %d, for %s." % (build, protocol, repo))
    check_domain()
    check_number(repo, build)
    if "-build" in arguments:
        build_clients()
    check_clients(build, protocol)
    manifest = make_archives(repo, build, protocol, notes)
    text = discord_text(build, notes)
    with open(os.path.join(BUILDS, "discord-message.txt"), "w", encoding="utf-8", newline="\r\n") as file:
        file.write(text + "\n")
    say("Everything is ready in Builds\\release-ready.")
    if "-prepare" in arguments:
        return 0
    gh = find_gh()
    if not gh or run([gh, "auth", "status", "--hostname", "github.com"], check=False).returncode != 0:
        say("\nNOT PUBLISHED: " + ("GitHub's tool 'gh' is not logged in." if gh else "GitHub's tool 'gh' is not installed."))
        say("Type these lines in CMD, one by one:")
        if not gh:
            say("  winget install --id GitHub.cli")
            say("  (close CMD and open it again in the project folder)")
        say("  gh auth login")
        say("  tools\\publish-update.cmd")
        return NOT_PUBLISHED
    publish(gh, repo, build)
    verify(repo, manifest)
    say("Published: https://github.com/%s/releases/tag/v%d" % (repo, build))
    post_to_discord(text)
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main(sys.argv[1:]))
    except Stop as problem:
        say("\nSTOPPED: " + str(problem))
        sys.exit(1)
    except subprocess.TimeoutExpired as problem:
        say("\nSTOPPED: " + os.path.basename(problem.cmd[0]) + " took too long.")
        sys.exit(1)
