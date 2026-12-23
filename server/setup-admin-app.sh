#!/bin/bash
# Switches the private admin API on, with notifications and the watcher. Run as root on the VM, after update-server.sh:
#   sudo bash setup-admin-app.sh <username of the owner> [key file of the Firebase service account]
# Without a key file there are no notifications; run it again with one to add them. Safe to run again. Restarts the server.
set -euo pipefail
[ "$(id -u)" -eq 0 ] || { echo "Run this with sudo."; exit 1; }
OWNER="${1:-}"
KEY="${2:-}"
HERE="$(cd "$(dirname "$0")" && pwd)"
CONFIG=/opt/cityserver/game/server.config.json
KEYS=/opt/cityserver/keys
[[ "$OWNER" =~ ^[A-Za-z0-9_]{3,16}$ ]] || { echo "Use: sudo bash setup-admin-app.sh <username of the owner> [key file]"; exit 1; }
[ -f "$CONFIG" ] || { echo "Run setup-vm.sh first."; exit 1; }
if [ -n "$KEY" ]; then
    python3 -c 'import json,sys; k=json.load(open(sys.argv[1])); assert k["project_id"] and k["client_email"] and k["private_key"]' "$KEY" 2>/dev/null \
        || { echo "That is not the key file of a service account."; exit 1; }
    install -d -o root -g cityserver -m 750 "$KEYS"
    install -o root -g cityserver -m 640 "$KEY" "$KEYS/fcm-service-account.json"
fi

cp -p "$CONFIG" "$CONFIG.before-admin-app"
python3 - "$CONFIG" "$OWNER" "$KEYS/fcm-service-account.json" <<'PY'
import json, os, sys
path, owner, key = sys.argv[1:]
config = json.load(open(path))
config["admin_owner"] = owner
config["fcm_service_account_file"] = key if os.path.exists(key) else ""
with open(path + ".new", "w") as f:
    json.dump(config, f, indent=4)
    f.write("\n")
os.replace(path + ".new", path)
PY
chown root:cityserver "$CONFIG"
chmod 640 "$CONFIG"

install -o root -g root -m 755 "$HERE/cityserver-watch.py" /opt/cityserver/tools/cityserver-watch.py
install -o root -g root -m 644 "$HERE/cityserver-watch.service" /etc/systemd/system/cityserver-watch.service
install -o root -g root -m 644 "$HERE/cityserver-watch.timer" /etc/systemd/system/cityserver-watch.timer
systemctl daemon-reload
systemctl restart cityserver
systemctl enable -q cityserver-watch.timer
systemctl restart cityserver-watch.timer
echo "Done. Now pair the device in the app. Check with: sudo cityserver-console adminapp list"
