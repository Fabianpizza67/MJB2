#!/bin/bash
# Installs a new server build. Use:  sudo bash update-server.sh /path/to/Server
# /path/to/Server is the copied Builds/Server folder. Settings, database and logs are kept.
set -euo pipefail
[ "$(id -u)" -eq 0 ] || { echo "Run this with sudo."; exit 1; }
NEW="${1:-}"
GAME=/opt/cityserver/game
OLD=/opt/cityserver/game.old
HERE="$(cd "$(dirname "$0")" && pwd)"

if [ -z "$NEW" ] || [ ! -f "$NEW/cityserver.x86_64" ] || [ ! -d "$NEW/migrations" ]; then
    echo "Use: sudo bash update-server.sh /path/to/Server   (the folder with cityserver.x86_64 and migrations in it)"
    exit 1
fi
[ -f "$GAME/server.config.json" ] || { echo "Run setup-vm.sh first."; exit 1; }

STAGE="$(mktemp -d /opt/cityserver/new.XXXXXX)"
trap 'rm -rf "$STAGE"' EXIT
cp -r "$NEW/." "$STAGE/"
cp -p "$GAME/server.config.json" "$STAGE/server.config.json"
# Keep the edited car, phone and health numbers too (they are made from the defaults only when missing).
if [ -f "$GAME/vehicles.config.json" ]; then cp -p "$GAME/vehicles.config.json" "$STAGE/vehicles.config.json"; fi
if [ -f "$GAME/player.config.json" ]; then cp -p "$GAME/player.config.json" "$STAGE/player.config.json"; fi
if [ -f "$GAME/life.config.json" ]; then cp -p "$GAME/life.config.json" "$STAGE/life.config.json"; fi
# The server cannot write in its own folder, so a missing car config is made here from the example (the same numbers as the defaults).
if [ ! -f "$STAGE/vehicles.config.json" ] && [ -f "$STAGE/vehicles.config.example.json" ]; then
    cp "$STAGE/vehicles.config.example.json" "$STAGE/vehicles.config.json"
fi
# The same for the phone and health numbers.
if [ ! -f "$STAGE/player.config.json" ] && [ -f "$STAGE/player.config.example.json" ]; then
    cp "$STAGE/player.config.example.json" "$STAGE/player.config.json"
fi
if [ ! -f "$STAGE/life.config.json" ] && [ -f "$STAGE/life.config.example.json" ]; then
    cp "$STAGE/life.config.example.json" "$STAGE/life.config.json"
fi
chown -R root:cityserver "$STAGE"
chmod -R u=rwX,g=rX,o= "$STAGE"
chmod 750 "$STAGE" "$STAGE/cityserver.x86_64"

echo "Saving and stopping the server..."
systemctl stop cityserver || true
# The newest backup script, when it is beside this one.
if [ -f "$HERE/backup.sh" ]; then install -o root -g root -m 755 "$HERE/backup.sh" /usr/local/sbin/cityserver-backup; fi
if [ -f "$GAME/cityserver.x86_64" ]; then
    /usr/local/sbin/cityserver-backup || { echo "The backup failed, nothing was changed."; systemctl start cityserver; exit 1; }
fi
rm -rf "$OLD"
mv "$GAME" "$OLD"
mv "$STAGE" "$GAME"

systemctl start cityserver
echo "Waiting for the server to be ready..."
for _ in $(seq 60); do
    if journalctl -u cityserver --since "-70s" -o cat --no-pager | grep -q "^\[Server\] Ready:" && systemctl is-active -q cityserver; then
        echo "The new version is running."
        exit 0
    fi
    sleep 1
done
echo "The new version did not become ready. The last log lines:"
journalctl -u cityserver -n 25 -o cat --no-pager
echo "To go back: sudo systemctl stop cityserver; sudo rm -rf $GAME; sudo mv $OLD $GAME; sudo systemctl start cityserver"
exit 1
