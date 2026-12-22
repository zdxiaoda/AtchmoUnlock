#!/bin/bash
# Quick HUD visual check: live -> follow mode -> freecam on (jump) -> freecam off. Leaves no process running.
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
GAME="$HERE/AtchmoMod"
cd "$GAME" || exit 1
LIVE="${1:-132010}"
BEPLOG="$GAME/BepInEx/LogOutput.log"
PLAYER_LOG="$HOME/.wine/drive_c/users/xiaoda/AppData/LocalLow/NTT QONOQ, INC_/Atchmo/Player.log"

send() { printf '%s\n' "$1" > "$GAME/BepInEx/AtchmoMod.cmd"; }
wait_for() { local pat="$1" file="$2" timeout="${3:-60}" t=0; while [ "$t" -lt "$timeout" ]; do if grep -qE -- "$pat" "$file" 2>/dev/null; then return 0; fi; sleep 1; t=$((t+1)); done; echo "TIMEOUT '$pat'"; return 1; }

"$HERE/stop_test.sh" >/dev/null 2>&1
rm -rf "$GAME/BepInEx/screenshots"
cp "$HERE/../dist/BepInEx/plugins/AtchmoMod/AtchmoMod.dll" "$GAME/BepInEx/plugins/AtchmoMod/"
"$HERE/start_test.sh"
wait_for "GUI_Audience_AtchmoEntrance_SettingWindow" "$PLAYER_LOG" 180 || { "$HERE/stop_test.sh"; exit 1; }
sleep 25
send "shot h0_lobby.png"; sleep 4
t=0
while [ "$t" -lt 240 ]; do if grep -q "StartLive:" "$PLAYER_LOG" 2>/dev/null; then break; fi; send "play $LIVE"; sleep 5; t=$((t+5)); done
grep -q "StartLive:" "$PLAYER_LOG" || { echo "TIMEOUT play"; "$HERE/stop_test.sh"; exit 1; }
wait_for "LocalRoomState: Pause => Play" "$PLAYER_LOG" 180 || { "$HERE/stop_test.sh"; exit 1; }
sleep 6
send "shot h1_live_off.png"; sleep 3
send "follow on"; sleep 2
send "shot h1b_follow.png"; sleep 3
send "follow off"; sleep 1
send "freecam on"; sleep 2; send "select 1"; sleep 1; send "jump"; sleep 2
send "shot h2_freecam.png"; sleep 3
send "orbit"; sleep 2
send "shot h3_orbit.png"; sleep 3
send "freecam off"; sleep 2
send "shot h4_after.png"; sleep 3
grep -E "\[Hud\]|\[FreeCam\]|\[Video\]" "$BEPLOG" | sed 's/.*AtchmoUnlock\] //' | cut -c1-200
mkdir -p /tmp/opencode/hudshots && cp "$GAME/BepInEx/screenshots/"*.png /tmp/opencode/hudshots/ 2>/dev/null
"$HERE/stop_test.sh"
