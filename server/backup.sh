#!/bin/bash
# Makes one compressed copy of the database and keeps the newest 7, and one copy of the television recordings. Runs every night at 04:00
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

# The recordings are files that never change. There is one copy of each, not one for every night. A file that was deleted in the game stays here as long as the databases above.
# Web videos are left out: a rejected one has to be gone at once, and an approved one can be fetched and looked at again.
MEDIA="$(setting media_dir "")"
FROM="${MEDIA:-/var/lib/cityserver/media}/recordings"
TO="$DIR/recordings"
if [ -d "$FROM" ]; then
    mkdir -p "$TO"
    free="$(df -Pm "$DIR" | awk 'NR == 2 { print $4 }')"
    new=0
    for path in "$FROM"/*.show; do
        [ -f "$path" ] || continue
        name="$(basename "$path")"
        if [ -f "$TO/$name" ] && [ "$(stat -c %s "$path")" = "$(stat -c %s "$TO/$name")" ]; then
            touch "$TO/$name"
        elif [ "$free" -gt 2000 ]; then
            cp "$path" "$TO/$name.part"
            mv "$TO/$name.part" "$TO/$name"
            touch "$TO/$name"
            new=$((new + 1))
            free=$((free - $(stat -c %s "$path") / 1048576 - 1))
        else
            echo "WARNING: not enough room, the other recordings are not in the backup."
            break
        fi
    done
    find "$TO" -type f -mtime +"$KEEP" -delete
    echo "Recordings in the backup: $(find "$TO" -type f -name '*.show' | wc -l), new: $new, $(du -sm "$TO" | cut -f1) MB"
fi

ls -1t "$DIR"/city-*.sql.gz | tail -n +$((KEEP + 1)) | xargs -r rm -f --
