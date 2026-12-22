#!/usr/bin/env bash
# AtchmoUnlock - one script for install / run / uninstall (Linux + Wine).
#
# Usage:
#   bash AtchmoUnlock.sh                 interactive menu
#   bash AtchmoUnlock.sh install [SourceGameDir] [DestModDir]
#   bash AtchmoUnlock.sh run [game args...]
#   bash AtchmoUnlock.sh uninstall [DestModDir] [--yes]
#
# By default the original ../Atchmo folder is NOT modified; the script creates/updates
# a separate ../AtchmoMod copy (game files symlinked, ~24 GB StreamingAssets not duplicated).
set -euo pipefail

SELF="$(basename "${BASH_SOURCE[0]}")"
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(dirname "$HERE")"
SRC_DEFAULT="$ROOT/Atchmo"
DEST_DEFAULT="${ATCHMO_MOD_DIR:-$ROOT/AtchmoMod}"
DIST="$HERE/dist"
MARKER=".atchmo-mod-install"

die() { echo "error: $*" >&2; exit 1; }

need_dist() {
    [ -f "$DIST/BepInEx/plugins/AtchmoMod/AtchmoMod.dll" ] || \
        die "dist folder is incomplete (missing dist/BepInEx/plugins/AtchmoMod/AtchmoMod.dll). Re-download the release package."
}

do_install() {
    local src="${1:-$SRC_DEFAULT}"
    local dest="${2:-$DEST_DEFAULT}"

    need_dist
    [ -f "$src/Atchmo.exe" ] || die "Atchmo.exe not found in source folder: $src"
    src="$(cd "$src" && pwd)"
    mkdir -p "$dest"
    dest="$(cd "$dest" && pwd)"

    if [ "$src" = "$dest" ]; then
        die "destination must be a separate copy folder, not the original Atchmo folder"
    fi

    echo "Installing AtchmoUnlock"
    echo "  original game : $src"
    echo "  mod copy      : $dest"

    # Symlink top-level game files into the mod copy (no extra disk space for StreamingAssets).
    for p in "$src"/* "$src"/.[!.]* "$src"/..?*; do
        [ -e "$p" ] || [ -L "$p" ] || continue
        local name
        name="$(basename "$p")"
        if [ -e "$dest/$name" ] || [ -L "$dest/$name" ]; then
            continue
        fi
        ln -s "$p" "$dest/$name"
    done

    # Overlay BepInEx + open-collector DLLs without nesting.
    cp -a "$DIST/." "$dest/"
    : > "$dest/$MARKER"

    echo
    echo "Install complete. Start the game with:"
    echo "    bash \"$HERE/$SELF\" run"
    echo
    echo "Logs     : $dest/BepInEx/LogOutput.log"
    echo "Settings : $dest/BepInEx/config/com.tacitly.atchnomod.cfg"
}

do_run() {
    local game="$DEST_DEFAULT"
    [ -f "$game/Atchmo.exe" ] || die "modded copy not found at $game. Run install first."
    command -v wine >/dev/null 2>&1 || die "wine not found. Install it with: sudo apt install -y wine"

    echo "Starting Atchmo... (if the keyboard does not respond, click once inside the game window to focus it)"
    cd "$game"
    export WINEDLLOVERRIDES="winhttp=n,b${WINEDLLOVERRIDES:+;$WINEDLLOVERRIDES}"
    export WINEDEBUG="${WINEDEBUG:--all}"
    exec wine Atchmo.exe "$@"
}

do_uninstall() {
    local dest="$DEST_DEFAULT"
    local assume_yes=0
    while [ "$#" -gt 0 ]; do
        case "$1" in
            -y|--yes) assume_yes=1 ;;
            *) dest="$1" ;;
        esac
        shift
    done

    if [ ! -e "$dest" ] && [ ! -L "$dest" ]; then
        echo "Nothing to uninstall: $dest does not exist."
        return 0
    fi
    [ -L "$dest" ] && die "$dest is a symlink; refusing to delete it."
    [ -d "$dest" ] || die "$dest is not a directory; refusing to delete it."

    local dest_real root_real here_real src_real=""
    dest_real="$(cd "$dest" && pwd -P)"
    root_real="$(cd "$ROOT" && pwd -P)"
    here_real="$(cd "$HERE" && pwd -P)"
    if [ -d "$ROOT/Atchmo" ]; then
        src_real="$(cd "$ROOT/Atchmo" && pwd -P)"
    fi

    if [ "$dest_real" = "/" ] || [ "$dest_real" = "$HOME" ] || [ "$dest_real" = "$root_real" ] \
       || [ "$dest_real" = "$here_real" ]; then
        die "refusing to delete protected directory: $dest_real"
    fi
    if [ -n "$src_real" ] && [ "$dest_real" = "$src_real" ]; then
        die "refusing to delete protected directory: $dest_real"
    fi
    if [ ! -f "$dest/Atchmo.exe" ]; then
        die "$dest does not look like an AtchmoMod install copy (missing Atchmo.exe). Refusing to delete."
    fi
    if [ ! -f "$dest/winhttp.dll" ] && [ ! -d "$dest/BepInEx" ]; then
        die "$dest does not look like an AtchmoMod install copy (missing BepInEx). Refusing to delete."
    fi
    if [ ! -f "$dest/$MARKER" ]; then
        echo "warning: marker $MARKER not found; deleting after safety checks."
    fi

    if [ "$assume_yes" -ne 1 ]; then
        local answer=""
        read -r -p "Delete $dest_real ? [y/N] " answer || true
        case "$answer" in
            y|Y|yes|YES) ;;
            *) echo "Cancelled."; return 0 ;;
        esac
    fi

    # rm -rf removes symlinks themselves without following them, so the original Atchmo folder stays intact.
    rm -rf -- "$dest_real"
    [ ! -e "$dest_real" ] || die "failed to remove $dest_real"

    echo "Removed: $dest_real"
    echo "Original game folder was not modified."
    echo "Game saves/settings under the Wine prefix were kept."
}

usage() {
    cat <<EOF
AtchmoUnlock usage:
  bash $SELF                 interactive menu
  bash $SELF install [SourceDir] [DestDir]
  bash $SELF run [game args...]
  bash $SELF uninstall [DestDir] [--yes]
EOF
}

action="${1:-}"

case "$action" in
    install) shift; do_install "$@" ;;
    run) shift; do_run "$@" ;;
    uninstall|remove) shift; do_uninstall "$@" ;;
    "")
        while true; do
            echo
            echo "AtchmoUnlock"
            echo "  1) Install / update mod copy (Atchmo -> AtchmoMod)"
            echo "  2) Start game"
            echo "  3) Uninstall (remove AtchmoMod copy)"
            echo "  0) Exit"
            read -r -p "Choose [0-3]: " choice || exit 0
            case "$choice" in
                1) do_install ;;
                2) do_run ;;
                3) do_uninstall ;;
                0|q|Q) exit 0 ;;
                *) echo "Invalid choice." ;;
            esac
        done
        ;;
    -h|--help|help) usage ;;
    *) usage; exit 1 ;;
esac
