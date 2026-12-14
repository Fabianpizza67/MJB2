#!/bin/bash
# Type commands to the running server:
#   sudo cityserver-console            talk to the server, Ctrl+C to leave (the server keeps running)
#   sudo cityserver-console list       one command
PIPE=/run/cityserver/console
if [ "$(id -u)" -ne 0 ]; then
    echo "Run this with sudo."
    exit 1
fi
if [ ! -p "$PIPE" ]; then
    echo "The server is not running. Start it with: sudo systemctl start cityserver"
    exit 1
fi
if [ $# -gt 0 ]; then
    since="$(date '+%Y-%m-%d %H:%M:%S')"
    printf '%s\n' "$*" > "$PIPE"
    sleep 2
    journalctl -u cityserver --since "$since" -o cat --no-pager
    exit 0
fi
echo "Connected. Type help for the commands, Ctrl+C to leave."
journalctl -u cityserver -f -n 10 -o cat &
follow=$!
trap 'kill "$follow" 2>/dev/null' EXIT
while IFS= read -r line; do
    printf '%s\n' "$line" > "$PIPE"
done
