#!/bin/bash
# Smoke test runner for the Wine test copy (never leaves Atchmo.exe running).
# usage: smoke.sh [seconds-to-run] [extra game args...]
set -u
cd "$(dirname "$0")/AtchmoMod" || exit 1
SECS="${1:-25}"
if [ "$#" -gt 0 ]; then shift; fi

GAME_DIR="$(cd ../../../Atchmo && pwd)"
PLAYER_LOG="$HOME/.wine/drive_c/users/xiaoda/AppData/LocalLow/NTT QONOQ, INC_/Atchmo/Player.log"

rm -f BepInEx/LogOutput.log BepInEx/AtchmoMod.cmd "$PLAYER_LOG"
setsid env WINEDLLOVERRIDES="winhttp=n,b" WINEDEBUG=-all \
    wine Atchmo.exe -screen-fullscreen 0 -screen-width 1280 -screen-height 720 "$@" > wine_stdout.log 2>&1 &
PGID=$!

sleep "$SECS"

# Kill the whole process group created for this run only, then any leftover game processes by exact name.
kill -9 -- "-$PGID" 2>/dev/null
pkill -9 -x "Atchmo.exe" 2>/dev/null
pkill -9 -x "UnityCrashHandler64.exe" 2>/dev/null
sleep 1
wineserver -k >/dev/null 2>&1
sleep 1
echo "leftover Atchmo.exe: $(pgrep -c -x 'Atchmo.exe' || true)"
