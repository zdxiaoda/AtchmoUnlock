#!/bin/bash
# Builds both projects and assembles the complete drop-in overlay in mod/dist/.
# Requires: dotnet SDK (Linux or Windows); the game's Managed DLLs at ../Atchmo/Atchmo_Data/Managed.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
cd "$HERE"

echo "[1/3] building preloader patcher..."
dotnet build src/AtchmoMod.Patcher/AtchmoMod.Patcher.csproj -c Release -nologo -v quiet

echo "[2/3] building runtime plugin..."
dotnet build src/AtchmoMod/AtchmoMod.csproj -c Release -nologo -v quiet

echo "[3/3] assembling dist overlay..."
DIST="$HERE/dist"
mkdir -p "$DIST/BepInEx/config" "$DIST/BepInEx/plugins/AtchmoMod" "$DIST/BepInEx/patchers"
rm -rf "$DIST/BepInEx/core"
cp -r vendor/bepinex/BepInEx/core "$DIST/BepInEx/core"
cp vendor/bepinex/winhttp.dll vendor/bepinex/doorstop_config.ini vendor/bepinex/.doorstop_version "$DIST/"
cp src/AtchmoMod.Patcher/AtchmoMod.patcher.ini "$DIST/BepInEx/config/AtchmoMod.patcher.ini"

echo "done. dist contents:"
find "$DIST" -maxdepth 4 -type f | sed "s|$HERE/||" | sort
