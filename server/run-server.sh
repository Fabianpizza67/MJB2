#!/bin/bash
# Started by systemd (cityserver.service), not by hand. Runs the game server with a pipe as its console, so
# cityserver-console can type commands and a stop signal becomes the clean "stop" command.
set -u
GAME_DIR="${GAME_DIR:-/opt/cityserver/game}"
PIPE="${CITY_CONSOLE_PIPE:-/run/cityserver/console}"

cd "$GAME_DIR" || exit 1
rm -f "$PIPE"
mkfifo -m 600 "$PIPE" || exit 1
# Opened for reading and writing, so the server never sees an end of input.
exec 3<>"$PIPE"

# A VM has no display; without this the normal Linux build crashes while looking for one.
export SDL_VIDEODRIVER=dummy

./cityserver.x86_64 -batchmode -nographics -logFile - "$@" <&3 &
server=$!
trap 'echo stop >&3' TERM INT

wait "$server"
code=$?
# wait also returns when a signal arrives; keep waiting until the server is really gone.
while kill -0 "$server" 2>/dev/null; do
    wait "$server"
    code=$?
done
wait "$server" 2>/dev/null
last=$?
[ "$last" -ne 127 ] && code=$last
rm -f "$PIPE"
exit "$code"
