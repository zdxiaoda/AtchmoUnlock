#!/bin/bash
# Starts the Wine test copy in its own process group and records the PGID in wine.pgid.
# Stop it with stop_test.sh (always run it after manual tests).
set -u
cd "$(dirname "$0")/AtchmoMod" || exit 1
if [ -f wine.pgid ]; then
    OLD=$(cat wine.pgid)
    kill -9 -- "-$OLD" 2>/dev/null
    pkill -9 -x "Atchmo.exe" 2>/dev/null
    wineserver -k >/dev/null 2>&1
fi
PLAYER_LOG="$HOME/.wine/drive_c/users/xiaoda/AppData/LocalLow/NTT QONOQ, INC_/Atchmo/Player.log"
rm -f BepInEx/LogOutput.log BepInEx/AtchmoMod.cmd "$PLAYER_LOG" "$HOME/.wine/drive_c/users/xiaoda/AppData/LocalLow/NTT QONOQ, INC_/Atchmo/TermsApproved.txt"
setsid env WINEDLLOVERRIDES="winhttp=n,b" WINEDEBUG=-all \
    wine Atchmo.exe -screen-fullscreen 0 -screen-width 1280 -screen-height 720 "$@" > wine_stdout.log 2>&1 &
echo $! > wine.pgid
echo "started pgid=$(cat wine.pgid)"
