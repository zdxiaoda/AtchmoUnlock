#!/bin/bash
# Stops the Wine test instance started by start_test.sh.
set -u
cd "$(dirname "$0")/AtchmoMod" || exit 1
if [ -f wine.pgid ]; then
    PGID=$(cat wine.pgid)
    kill -9 -- "-$PGID" 2>/dev/null
    rm -f wine.pgid
fi
pkill -9 -x "Atchmo.exe" 2>/dev/null
pkill -9 -x "UnityCrashHandler64.exe" 2>/dev/null
sleep 1
wineserver -k >/dev/null 2>&1
sleep 1
echo "leftover Atchmo.exe: $(pgrep -c -x 'Atchmo.exe' || true)"
