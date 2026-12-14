#!/bin/bash
# Prepares a fresh Debian or Ubuntu VM for the game server. Run as root:  sudo bash setup-vm.sh
# Safe to run again: the database, its password and your settings are kept.
# The VM sits behind your own nginx, so this installs no web server and no certificates.
set -euo pipefail
[ "$(id -u)" -eq 0 ] || { echo "Run this with sudo."; exit 1; }
command -v apt-get >/dev/null || { echo "This script is for Debian or Ubuntu."; exit 1; }
HERE="$(cd "$(dirname "$0")" && pwd)"
GAME=/opt/cityserver/game
TOOLS=/opt/cityserver/tools
CONFIG="$GAME/server.config.json"
SECRET=/etc/cityserver/database.env
DB=cityserver
DBUSER=cityserver
umask 022

echo "== 1/6 Programs"
export DEBIAN_FRONTEND=noninteractive
apt-get update -q
apt-get install -y -q mariadb-server ufw openssl python3 ca-certificates

echo "== 2/6 Your nginx host"
setting() {
    [ -f "$CONFIG" ] || return 0
    python3 -c '
import json, sys
value = json.load(open(sys.argv[1])).get(sys.argv[2], "")
print(" ".join(value) if isinstance(value, list) else value)' "$CONFIG" "$1"
}
OLD_NGINX="$(setting trusted_proxy_ips)"
NGINX="${NGINX_IP:-}"
while ! python3 -c 'import ipaddress,sys; ipaddress.ip_address(sys.argv[1])' "$NGINX" 2>/dev/null; do
    [ -t 0 ] || { echo "Set NGINX_IP to the LAN IP address of your nginx host."; exit 1; }
    read -r -p "LAN IP address of your nginx host${OLD_NGINX:+ [$OLD_NGINX]}: " NGINX
    NGINX="${NGINX:-$OLD_NGINX}"
done

echo "== 3/6 User and folders"
id cityserver >/dev/null 2>&1 || useradd --system --home-dir /var/lib/cityserver --shell /usr/sbin/nologin cityserver
install -d -o root -g cityserver -m 750 /opt/cityserver "$GAME"
install -d -o root -g root -m 755 "$TOOLS"
install -d -o root -g root -m 700 /etc/cityserver /var/backups/cityserver
install -o root -g root -m 755 "$HERE/run-server.sh" "$TOOLS/run-server.sh"
install -o root -g root -m 755 "$HERE/cityserver-console.sh" /usr/local/sbin/cityserver-console
install -o root -g root -m 755 "$HERE/backup.sh" /usr/local/sbin/cityserver-backup

echo "== 4/6 Database"
cat > /etc/mysql/mariadb.conf.d/90-cityserver.cnf <<'CNF'
[mysqld]
bind-address = 127.0.0.1
innodb_buffer_pool_size = 512M
CNF
systemctl enable -q mariadb
systemctl restart mariadb
if [ ! -s "$SECRET" ]; then
    (umask 077; echo "CITY_DB_PASSWORD=$(openssl rand -hex 24)" > "$SECRET")
fi
chown root:root "$SECRET"
chmod 600 "$SECRET"
PASSWORD="$(sed -n 's/^CITY_DB_PASSWORD=//p' "$SECRET")"
SQL="$(command -v mariadb || command -v mysql)"
# Through standard input, so the password never shows up in the process list.
"$SQL" <<SQL
DROP USER IF EXISTS ''@'localhost';
DROP USER IF EXISTS ''@'$(hostname)';
DROP USER IF EXISTS 'root'@'%';
DROP DATABASE IF EXISTS test;
CREATE DATABASE IF NOT EXISTS \`$DB\` CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
CREATE USER IF NOT EXISTS '$DBUSER'@'localhost' IDENTIFIED BY '$PASSWORD';
CREATE USER IF NOT EXISTS '$DBUSER'@'127.0.0.1' IDENTIFIED BY '$PASSWORD';
ALTER USER '$DBUSER'@'localhost' IDENTIFIED BY '$PASSWORD';
ALTER USER '$DBUSER'@'127.0.0.1' IDENTIFIED BY '$PASSWORD';
GRANT ALL PRIVILEGES ON \`$DB\`.* TO '$DBUSER'@'localhost';
GRANT ALL PRIVILEGES ON \`$DB\`.* TO '$DBUSER'@'127.0.0.1';
FLUSH PRIVILEGES;
SQL
unset PASSWORD

python3 - "$CONFIG" "$NGINX" "$DB" "$DBUSER" <<'PY'
import json, os, sys
path, nginx, db, user = sys.argv[1:]
config = {
    "game_port": 7790, "auth_bind": "0.0.0.0:8080", "trusted_proxy_ips": [], "max_players": 32,
    "db_host": "127.0.0.1", "db_port": 3306, "db_name": db, "db_user": user,
    "login_log_days": 30, "money_log_days": 90, "admin_log_days": 365,
    "backup_dir": "/var/backups/cityserver", "log_dir": "/var/log/cityserver",
}
if os.path.exists(path):
    config.update(json.load(open(path)))
config["trusted_proxy_ips"] = [nginx]
with open(path + ".new", "w") as f:
    json.dump(config, f, indent=4)
    f.write("\n")
os.replace(path + ".new", path)
PY
chown root:cityserver "$CONFIG"
chmod 640 "$CONFIG"

echo "== 5/6 Firewall"
GAME_PORT="$(setting game_port)"
AUTH_PORT="$(setting auth_bind)"
AUTH_PORT="${AUTH_PORT##*:}"
SSH_PORTS="$(sshd -T 2>/dev/null | awk '$1 == "port" { print $2 }' || true)"
for port in ${SSH_PORTS:-22}; do
    ufw allow "$port/tcp" comment 'SSH' >/dev/null
done
# Rules of an earlier run (another nginx address or port) are removed first, newest number first.
ufw status numbered | sed -n 's/^\[ *\([0-9]*\)\].*cityserver.*/\1/p' | sort -rn | while read -r number; do
    ufw --force delete "$number" >/dev/null
done
ufw default deny incoming >/dev/null
ufw default allow outgoing >/dev/null
ufw allow proto udp from "$NGINX" to any port "$GAME_PORT" comment 'cityserver game' >/dev/null
ufw allow proto tcp from "$NGINX" to any port "$AUTH_PORT" comment 'cityserver login' >/dev/null
ufw --force enable >/dev/null
ufw status

echo "== 6/6 Services"
# The console prints player addresses, so the system log is kept no longer than the login log.
install -d /etc/systemd/journald.conf.d
printf '[Journal]\nMaxRetentionSec=30day\n' > /etc/systemd/journald.conf.d/cityserver.conf
systemctl restart systemd-journald
install -o root -g root -m 644 "$HERE/cityserver.service" /etc/systemd/system/cityserver.service
cat > /etc/systemd/system/cityserver-backup.service <<'UNIT'
[Unit]
Description=Backup of the city game database

[Service]
Type=oneshot
ExecStart=/usr/local/sbin/cityserver-backup
UNIT
cat > /etc/systemd/system/cityserver-backup.timer <<'UNIT'
[Unit]
Description=Nightly backup of the city game database

[Timer]
OnCalendar=*-*-* 04:00:00
Persistent=true

[Install]
WantedBy=timers.target
UNIT
systemctl daemon-reload
systemctl enable -q cityserver
systemctl enable -q --now cityserver-backup.timer

echo
echo "Done. This VM: $(hostname -I | awk '{print $1}')   login port $AUTH_PORT/tcp, game port $GAME_PORT/udp (only from $NGINX)"
if [ -f "$GAME/cityserver.x86_64" ]; then
    systemctl restart cityserver
    echo "The server was restarted with these settings."
else
    echo "Next: sudo bash update-server.sh /path/to/Server"
fi
