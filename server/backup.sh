#!/bin/bash
# Makes one compressed copy of the database and keeps the newest 7. Runs every night at 04:00
# (cityserver-backup.timer) and before every update and restore. By hand: sudo cityserver-backup
set -euo pipefail
umask 077
KEEP=7
CONFIG=/opt/cityserver/game/server.config.json
[ "$(id -u)" -eq 0 ] || { echo "Run this with sudo."; exit 1; }

setting() {
    python3 -c 'import json,sys; print(json.load(open(sys.argv[1])).get(sys.argv[2], sys.argv[3]))' "$CONFIG" "$1" "$2"
}
DB="$(setting db_name cityserver)"
DIR="$(setting backup_dir /var/backups/cityserver)"
DUMP="$(command -v mariadb-dump || command -v mysqldump)"

mkdir -p "$DIR"
chmod 700 "$DIR"
file="$DIR/city-$(date +%Y%m%d-%H%M%S).sql.gz"
trap 'rm -f "$file.part"' EXIT
"$DUMP" --single-transaction --quick --routines "$DB" | gzip > "$file.part"
mv "$file.part" "$file"
echo "Backup written: $file"

ls -1t "$DIR"/city-*.sql.gz | tail -n +$((KEEP + 1)) | xargs -r rm -f --
