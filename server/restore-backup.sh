#!/bin/bash
# Puts an older copy of the database back. Use:
#   sudo bash restore-backup.sh                 shows the backups
#   sudo bash restore-backup.sh <file>          restores that one (asks first)
set -euo pipefail
[ "$(id -u)" -eq 0 ] || { echo "Run this with sudo."; exit 1; }
CONFIG=/opt/cityserver/game/server.config.json
setting() {
    python3 -c 'import json,sys; print(json.load(open(sys.argv[1])).get(sys.argv[2], sys.argv[3]))' "$CONFIG" "$1" "$2"
}
DB="$(setting db_name cityserver)"
DIR="$(setting backup_dir /var/backups/cityserver)"
SQL="$(command -v mariadb || command -v mysql)"

if [ $# -lt 1 ]; then
    echo "Backups in $DIR (newest first):"
    ls -1t "$DIR"/city-*.sql.gz 2>/dev/null || echo "  none yet"
    exit 0
fi
FILE="$1"
[ -f "$FILE" ] || FILE="$DIR/$1"
[ -f "$FILE" ] || { echo "File not found: $1"; exit 1; }
gzip -t "$FILE" || { echo "That file is damaged."; exit 1; }

if [ "${2:-}" != "--yes" ]; then
    echo "Everything that happened in the game after $(basename "$FILE") will be lost."
    read -r -p "Type YES to continue: " answer
    [ "$answer" = "YES" ] || { echo "Nothing was changed."; exit 1; }
fi

# Copied first: the safety backup below may remove the oldest file, which can be this one.
WORK="$(mktemp /root/city-restore.XXXXXX)"
trap 'rm -f "$WORK"' EXIT
cp "$FILE" "$WORK"
systemctl stop cityserver
echo "Making a backup of how it is now, just in case..."
/usr/local/sbin/cityserver-backup
"$SQL" -e "DROP DATABASE \`$DB\`; CREATE DATABASE \`$DB\` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;"
gzip -dc "$WORK" | "$SQL" "$DB"
# Recordings that the older database knows and that are gone now. Nothing that is there is changed.
MEDIA="$(setting media_dir "")"
MEDIA="${MEDIA:-/var/lib/cityserver/media}"
if [ -d "$DIR/recordings" ]; then
    install -d -o cityserver -g cityserver -m 750 "$MEDIA" "$MEDIA/recordings"
    for path in "$DIR"/recordings/*.show; do
        [ -f "$path" ] || continue
        target="$MEDIA/recordings/$(basename "$path")"
        [ -e "$target" ] || install -o cityserver -g cityserver -m 640 "$path" "$target"
    done
fi
systemctl start cityserver
echo "Restored. The server is starting again."
