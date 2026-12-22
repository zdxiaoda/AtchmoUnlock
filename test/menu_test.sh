#!/bin/bash
# Quick in-live desktop menu / chapter test for a chosen live. Leaves no process running.
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
GAME="$HERE/AtchmoMod"
cd "$GAME" || exit 1
LIVE="${1:-112777}"
BEPLOG="$GAME/BepInEx/LogOutput.log"
PLAYER_LOG="$HOME/.wine/drive_c/users/xiaoda/AppData/LocalLow/NTT QONOQ, INC_/Atchmo/Player.log"
send() { printf '%s\n' "$1" > "$GAME/BepInEx/AtchmoMod.cmd"; }

"$HERE/stop_test.sh" >/dev/null 2>&1
rm -rf "$GAME/BepInEx/screenshots"
cp "$HERE/../dist/BepInEx/plugins/AtchmoMod/AtchmoMod.dll" "$GAME/BepInEx/plugins/AtchmoMod/"
"$HERE/start_test.sh"
L="$PLAYER_LOG"; for i in $(seq 1 90); do sleep 2; if grep -q "GUI_Audience_AtchmoEntrance_SettingWindow" "$L" 2>/dev/null; then break; fi; done
sleep 30
t=0
while [ "$t" -lt 300 ]; do if grep -q "StartLive:" "$L" 2>/dev/null; then break; fi; send "play $LIVE"; sleep 5; t=$((t+5)); done
grep -q "StartLive:" "$L" || { echo "TIMEOUT play"; "$HERE/stop_test.sh"; exit 1; }
for i in $(seq 1 120); do sleep 2; if grep -q "LocalRoomState: Pause => Play" "$L" 2>/dev/null; then break; fi; done
sleep 8
send "diag menu"; sleep 2
send "menu open"; sleep 2
send "menu next"; sleep 8
send "diag menu"; sleep 2
send "shot m1_next.png"; sleep 4
send "menu prev"; sleep 6
send "shot m2_prev.png"; sleep 4
send "menu close"; sleep 2
send "shot m3_closed.png"; sleep 3
grep -E "\[Menu\]|menu-state" "$BEPLOG" | sed 's/.*AtchmoUnlock\] //' | cut -c1-320
mkdir -p /tmp/opencode/uishots && cp "$GAME/BepInEx/screenshots/"*.png /tmp/opencode/uishots/ 2>/dev/null
"$HERE/stop_test.sh"
