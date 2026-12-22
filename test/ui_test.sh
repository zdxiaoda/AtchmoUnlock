#!/bin/bash
# Verifies the desktop UI fixes: entrance live dialog (PopupCanvas overlay) + in-live desktop menu (Esc).
# Leaves no process running. Screenshots -> BepInEx/screenshots and /tmp/opencode/uishots.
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
# Wait until the entrance flow is fully ready: "open 0 6" only works once DebugCommand is wired; probe via the log of the PopupCanvas fix.
wait_for "\[Ui\]" "$BEPLOG" 120
sleep 45
send "open 0 6"; sleep 4
send "diag buttons play"; sleep 2
send "diag ui"; sleep 2
send "shot u1_dialog.png"; sleep 4

send "close"; sleep 2

# Enter a live (retry until the lobby flow accepts it)
t=0
while [ "$t" -lt 240 ]; do if grep -q "StartLive:" "$PLAYER_LOG" 2>/dev/null; then break; fi; send "play $LIVE"; sleep 5; t=$((t+5)); done
grep -q "StartLive:" "$PLAYER_LOG" || { echo "TIMEOUT play"; "$HERE/stop_test.sh"; exit 1; }
wait_for "LocalRoomState: Pause => Play" "$PLAYER_LOG" 180 || { "$HERE/stop_test.sh"; exit 1; }
sleep 6

send "menu open"; sleep 2
send "shot u2_menu.png"; sleep 4
send "menu pause"; sleep 2
send "shot u3_menu_paused.png"; sleep 4
send "diag menu"; sleep 2
send "menu next"; sleep 6
send "shot u4_after_next.png"; sleep 4
send "menu down"; sleep 1
send "menu up"; sleep 1
send "menu close"; sleep 2
send "shot u5_menu_closed.png"; sleep 4

send "menu open"; sleep 2
send "menu exit"; sleep 12
send "shot u6_after_exit.png"; sleep 4
send "diag ui"; sleep 3

echo "--- log summary ---"
grep -E "\[Ui\]|\[Menu\]|\[Cmd\] (menu|open|close|exitlive)|\[Shot\]" "$BEPLOG" | sed 's/.*AtchmoUnlock\] //' | cut -c1-260
echo "--- errors ---"
grep -nE "Unhandled Trap|NullReference|Exception" "$PLAYER_LOG" | grep -vE "SocketException|OpenXR|XR_ERROR|xrCreate|xrEnumerate" | cut -c1-220 | tail -10

mkdir -p /tmp/opencode/uishots && cp "$GAME/BepInEx/screenshots/"*.png /tmp/opencode/uishots/ 2>/dev/null
"$HERE/stop_test.sh"
