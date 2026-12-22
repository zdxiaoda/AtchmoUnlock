#!/bin/bash
# End-to-end Wine smoke test: video settings, free cam, semi-follow camera, FSR. Leaves no process running.
# usage: full_test.sh [liveNumber]
set -u
HERE="$(cd "$(dirname "$0")" && pwd)"
GAME="$HERE/AtchmoMod"
cd "$GAME" || exit 1
LIVE="${1:-132010}"
BEPLOG="$GAME/BepInEx/LogOutput.log"
PLAYER_LOG="$HOME/.wine/drive_c/users/xiaoda/AppData/LocalLow/NTT QONOQ, INC_/Atchmo/Player.log"

send() { printf '%s\n' "$1" > "$GAME/BepInEx/AtchmoMod.cmd"; }
wait_for() { # pattern file timeout_seconds
  local pat="$1" file="$2" timeout="${3:-60}" t=0
  while [ "$t" -lt "$timeout" ]; do
    if grep -qE -- "$pat" "$file" 2>/dev/null; then return 0; fi
    sleep 1; t=$((t+1))
  done
  echo "TIMEOUT waiting for '$pat' in $(basename "$file")"
  return 1
}

"$HERE/stop_test.sh" >/dev/null 2>&1
rm -rf "$GAME/BepInEx/screenshots"
cp "$HERE/../dist/BepInEx/plugins/AtchmoMod/AtchmoMod.dll" "$GAME/BepInEx/plugins/AtchmoMod/"
"$HERE/start_test.sh"

# Wait until the lobby GUI exists, then keep sending "play" until the flow actually accepts it.
wait_for "GUI_Audience_AtchmoEntrance_SettingWindow" "$PLAYER_LOG" 180 || { "$HERE/stop_test.sh"; exit 1; }
t=0
while [ "$t" -lt 240 ]; do
  if grep -q "StartLive:" "$PLAYER_LOG" 2>/dev/null; then break; fi
  send "play $LIVE"; sleep 5; t=$((t+5))
done
grep -q "StartLive:" "$PLAYER_LOG" || { echo "TIMEOUT: play command never accepted"; "$HERE/stop_test.sh"; exit 1; }
echo "StartLive detected after ~${t}s of retries"

wait_for "LocalRoomState: Pause => Play" "$PLAYER_LOG" 180 || { "$HERE/stop_test.sh"; exit 1; }
sleep 8
send "shot 02_live_original.png"; sleep 4

send "follow on"; sleep 2
send "shot 03_follow.png"; sleep 4
send "follow off"; sleep 1

send "freecam on"; sleep 2
send "select 1"; sleep 1
send "jump"; sleep 2
send "shot 04_freecam_actor1.png"; sleep 4

send "select 2"; sleep 1
send "orbit"; sleep 2
send "shot 05_freecam_orbit2.png"; sleep 4

send "pose 0 0.6 9 180 -5"; sleep 1
send "shot 06_freecam_wide.png"; sleep 4

send "freecam off"; sleep 2
send "shot 08_freecam_off.png"; sleep 4

send "gfx quality 50"; send "gfx shadows high"; send "gfx textures high"; send "gfx cameraaa smaa"; send "gfx framelimit 60"
send "gfx status"; sleep 2
send "gfx menu"; sleep 2
send "shot 09_video_menu.png"; sleep 4
send "gfx close"; sleep 1

send "fsr off"; sleep 3
send "shot 10_fsr_off.png"; sleep 4
send "fsr 0.5"; sleep 3
send "shot 11_fsr_050.png"; sleep 4
send "fsr 0.67"; sleep 2

echo "--- log summary ---"
grep -E "\[Video\]|\[FreeCam\]|\[Shot\]|\[Hud\]|\[VideoMenu\]" "$BEPLOG" | sed 's/.*AtchmoUnlock\] //' | cut -c1-230
echo "--- errors ---"
grep -nE "Unhandled Trap|NullReference|Exception" "$PLAYER_LOG" | grep -vE "SocketException|OpenXR|XR_ERROR|xrCreate|xrEnumerate" | cut -c1-200 | tail -8

mkdir -p /tmp/opencode/shots
cp "$GAME/BepInEx/screenshots/"*.png /tmp/opencode/shots/ 2>/dev/null
"$HERE/stop_test.sh"
