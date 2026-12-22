# vendor

`bepinex/` is the extracted `BepInEx_win_x64_5.4.23.6.zip` from the official BepInEx release:

- Project: https://github.com/BepInEx/BepInEx
- Release: https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6
- License: LGPL-2.1

It is kept here so `build.sh` can compile against `BepInEx.dll` / `0Harmony.dll` / `Mono.Cecil.dll`
and assemble the drop-in overlay in `dist/` without network access. The same core files are what
`dist/` ships to the game folder.
