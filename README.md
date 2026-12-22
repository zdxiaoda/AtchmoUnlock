**English** | [简体中文](README_CN.md)

# AtchmoUnlock

An offline enhancement mod for *Atchmo* (PC / Unity, no longer sold). Powered by BepInEx 5.

**Play without a VR headset** — AtchmoUnlock lets the original VR-only game run on a normal desktop monitor with keyboard and mouse.

- **No VR headset required** — runs on a standard flat-screen desktop display
- **Offline play** — no Steam / network connection required
- **All archive Lives unlocked** — every archive Live and Steam DLC show is playable
- **Free camera / semi-free follow camera / orbit camera** — mouse + keyboard control for viewing and screenshots
- **In-game video / graphics settings** — FSR 1.0, upscale presets, shadows, textures, anti-aliasing, frame limit and more
- **FPS counter** (on by default) and **bottom debug input field** (hidden by default)
- Chinese / English UI and an in-Live desktop menu

> ## Disclaimer
> This game is no longer being sold, so this repository is published for players who already own the game to play offline and preserve it.
> **You must use a legally obtained copy of the game and its DLC to use this mod.**
> If the official rights holder has any objection to this project, please contact me and I will take it down immediately.
> This project does not distribute the game itself or any pirated content; it only contains mod code and BepInEx loader files.
>
> This project is not affiliated with or authorized by NTT QONOQ, Inc. Using this project may violate the original *Atchmo* License Agreement; please check your local laws and the original license terms before use.

Tested natively on Windows; behavior under Linux + Wine is the same.

---

## Screenshots

| HUD (Lobby) | HUD (Free camera) |
|---|---|
| ![Lobby](https://github.com/zdxiaoda/AtchmoUnlock/releases/download/v1.1.0/screenshot_lobby.png) | ![Free camera](https://github.com/zdxiaoda/AtchmoUnlock/releases/download/v1.1.0/screenshot_freecam.png) |
| **HUD (Semi-free follow camera)** | **Video / graphics settings** |
| ![Follow](https://github.com/zdxiaoda/AtchmoUnlock/releases/download/v1.1.0/screenshot_follow.png) | ![Video settings](https://github.com/zdxiaoda/AtchmoUnlock/releases/download/v1.1.0/screenshot_video_settings.png) |

---

## Download & Install

1. Open **Releases** on the repository page and download the latest `AtchmoUnlock-v1.1.0.zip`.
2. Extract it into your game folder — the folder that contains the original `Atchmo\` directory, for example:

```
TacitlyFree\
  Atchmo\                 <- original game (never modified)
  AtchmoUnlock\           <- extracted mod files
```

3. Run the **same script** inside it and choose Install / Start / Uninstall from the menu.

### Windows

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\AtchmoUnlock\AtchmoUnlock.ps1
```

You can also right-click `AtchmoUnlock.ps1` → "Run with PowerShell". Requires Windows PowerShell 5.1 or newer (built into Windows).

### Linux (Ubuntu + Wine)

```bash
bash AtchmoUnlock/AtchmoUnlock.sh
```

Install Wine first if needed (`sudo apt install -y wine`). **Launch the game through this script** — it sets the `WINEDLLOVERRIDES` variable that Wine requires for BepInEx. If keyboard input does not respond right after launch, click once inside the game window to give it focus (a Wine / window-manager focus quirk).

Menu options:

| Option | Action |
|---|---|
| `1` | Install / update: create or update the `AtchmoMod\` copy; original `Atchmo\` stays untouched |
| `2` | Start the game |
| `3` | Uninstall: remove the `AtchmoMod\` copy (keeps the original game and saves) |

Command-line usage is also supported:

```bash
# Linux
bash AtchmoUnlock/AtchmoUnlock.sh install
bash AtchmoUnlock/AtchmoUnlock.sh run
bash AtchmoUnlock/AtchmoUnlock.sh uninstall

# Windows
powershell -NoProfile -ExecutionPolicy Bypass -File .\AtchmoUnlock\AtchmoUnlock.ps1 install
powershell -NoProfile -ExecutionPolicy Bypass -File .\AtchmoUnlock\AtchmoUnlock.ps1 run
powershell -NoProfile -ExecutionPolicy Bypass -File .\AtchmoUnlock\AtchmoUnlock.ps1 uninstall
```

Installation only creates the `AtchmoMod\` copy; the ~24 GB `StreamingAssets` folder is shared through symlinks / an NTFS junction, so it uses no extra disk space. Re-running install only updates the mod files.

---

## In-Game Controls

After entering the lobby, click any archive Live card to play. Inside a Live:

| Key | Action |
|---|---|
| `Esc` / `Tab` | Open / close the Live menu (resume, pause, chapters, cameras, video settings, exit Live) |
| `F8` | Open / close the video / graphics settings panel |
| `F9` | Show / hide the FPS counter (bottom-right, on by default) |
| `F10` | Show / hide the bottom debug input field (hidden by default) |
| `F` | Toggle the free camera |
| `B` | Toggle the semi-free follow camera (follows the game camera; mouse = limited look offset, WASD = small movement, `R` resets) |
| `W` `A` `S` `D` / `E` `Q` | Move / rise / descend (free and semi-free camera modes) |
| Mouse move / wheel | Look around / change move speed or orbit distance |
| `Shift` / right mouse button | Move faster / slower |
| `1`–`9` / `0` | Select / clear an actor (used by `G` and `V`) |
| `G` / `V` | Jump in front of the selected actor / toggle orbit-follow on the actor |
| `R` | Reset the free camera or follow offsets |
| `H` | Show / hide the top-left HUD card |
| `F5` / `F6` | Quick toggle FSR / cycle upscale quality |

> When the free camera, follow camera or orbit camera is active, the game's original `WASD` stage-camera switching is disabled automatically to avoid conflicts. It works again after turning the mod cameras off.
>
> The bottom debug input field is hidden by default; press `F10` or enable "Debug console / 底部控制台" in the `F8` panel to show it. The FPS counter is on by default and can be toggled from the last two rows of the `F8` panel.

---

## Uninstall & Saves

Choose `3` in the same script menu. Only the `AtchmoMod\` copy is removed; the original `Atchmo\` folder and your game saves/settings are left untouched.

- Logs: `AtchmoMod\BepInEx\LogOutput.log`
- Settings: `AtchmoMod\BepInEx\config\com.tacitly.atchnomod.cfg` (most options are editable in-game with `F8` and saved automatically)

---

## Build from Source

The Git repository contains source code only; compiled binaries (`dist/`, BepInEx DLLs, release zip) are attached to **Releases** and are ignored by Git.

Requirements:

- .NET SDK (Linux or Windows) — `dotnet --version` should work
- Original Atchmo game installed in the sibling folder `../Atchmo` (build reads DLLs from `../Atchmo/Atchmo_Data/Managed`)
- BepInEx 5.4.23.6 x64 extracted into `vendor/bepinex/`

### 1. Prepare BepInEx

Download `BepInEx_win_x64_5.4.23.6.zip` from <https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6> and extract it so the tree looks like:

```
vendor/bepinex/
  winhttp.dll
  doorstop_config.ini
  .doorstop_version
  BepInEx/core/...
```

### 2. Build

Run from the repository root (the folder containing `build.sh`):

```bash
bash build.sh
```

This builds the preloader patcher and runtime plugin, and assembles the complete drop-in overlay in `dist/`:

```
dist/
  winhttp.dll
  doorstop_config.ini
  .doorstop_version
  BepInEx/core/...
  BepInEx/patchers/AtchmoMod.Patcher.dll
  BepInEx/plugins/AtchmoMod/AtchmoMod.dll
  BepInEx/config/AtchmoMod.patcher.ini
```

You can install/test this local build directly with `bash AtchmoUnlock.sh install` (or `-File .\AtchmoUnlock.ps1 install` on Windows).

### 3. Package a Release (optional)

Put the scripts, READMEs and the freshly built `dist/` into a folder named `AtchmoUnlock/`, then zip it:

```bash
mkdir -p release/AtchmoUnlock
cp README.md README_CN.md LICENSE LICENSE-LGPL-2.1.txt THIRD_PARTY_NOTICES.md AtchmoUnlock.sh AtchmoUnlock.ps1 release/AtchmoUnlock/
cp -a dist release/AtchmoUnlock/
(cd release && zip -qr ../AtchmoUnlock-v1.1.0.zip AtchmoUnlock)
```

Attach `AtchmoUnlock-v1.1.0.zip` to the GitHub Release; do not commit `dist/`, `vendor/bepinex/`, `release/`, or the zip to Git.

---

## FAQ

**The mod doesn't seem to load?**
Make sure you start the game via the script's "Start game" option. On Linux, running `wine Atchmo.exe` directly will not load BepInEx.

**First load into the lobby is slow?**
Under Wine the first load can take tens of seconds. Please wait.

**Where are FSR 4 / frame generation?**
The game uses Unity 2022.3 + URP 14, which only ships FSR 1.0. This mod therefore provides FSR 1.0 + render-scale presets + sharpening, not FSR 4 or frame generation.

---
## License

This project is released under the **MIT + NO CLAUDE License (MITNC-1.0)** — see [LICENSE](LICENSE). It is MIT-style permissive terms for everyone except Anthropic, PBC and its affiliates (including Claude).

This project bundles BepInEx 5 (in the Release package), licensed under LGPL-2.1. See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and [LICENSE-LGPL-2.1.txt](LICENSE-LGPL-2.1.txt); BepInEx source code: <https://github.com/BepInEx/BepInEx> (release tag `v5.4.23.6`).
