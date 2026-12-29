"""Called by .git/hooks/post-commit: sends feature/online-server to the public repository after the secret check. See docs/UPDATES.md, "The code on GitHub".

Never forces, never touches another branch or a tag, and always ends with exit code 0: the commit is already made and stays, whatever happens here.
"""
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BRANCH = "feature/online-server"
LONGEST = 180


def git(*arguments):
    return subprocess.run(["git", "-C", ROOT, *arguments], capture_output=True, text=True, encoding="utf-8", errors="replace").stdout.strip()


def main():
    if git("symbolic-ref", "--short", "-q", "HEAD") != BRANCH:
        return
    commit = git("rev-parse", "HEAD")
    check = subprocess.run([sys.executable, os.path.join(ROOT, "tools", "check_secrets.py"), commit], timeout=LONGEST)
    if check.returncode != 0:
        print("NOT PUSHED: the secret check stopped it. The commit is only on this computer.", flush=True)
        return
    log = os.path.join(ROOT, git("rev-parse", "--git-common-dir"), "auto-push.log")
    environment = dict(os.environ, GIT_TERMINAL_PROMPT="0", GCM_INTERACTIVE="never")
    # Exactly the commit that was checked. The output goes to a file, so a hanging helper of git cannot keep the commit waiting.
    command = ["git", "-C", ROOT, "-c", "push.followTags=false", "-c", "http.postBuffer=104857600", "-c", "http.lowSpeedLimit=1000", "-c", "http.lowSpeedTime=30",
               "push", "origin", commit + ":refs/heads/" + BRANCH]
    with open(log, "w", encoding="utf-8") as file:
        code = subprocess.run(command, stdin=subprocess.DEVNULL, stdout=file, stderr=file, env=environment, timeout=LONGEST).returncode
    if code == 0:
        print("Pushed %s to %s on GitHub." % (commit[:7], BRANCH), flush=True)
    else:
        print("NOT PUSHED: git push failed, see .git/auto-push.log. The commit is safe; the next commit tries again.", flush=True)


if __name__ == "__main__":
    try:
        main()
    except Exception as problem:
        print("NOT PUSHED: " + type(problem).__name__ + ". The commit is safe; the next commit tries again.", flush=True)
    sys.exit(0)
