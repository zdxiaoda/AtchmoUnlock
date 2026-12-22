# Third-Party Notices

AtchmoUnlock release packages (the `AtchmoUnlock-v*.zip` assets) include the unmodified
BepInEx 5.4.23.6 win_x64 loader files alongside the AtchmoUnlock plugin/patcher binaries.

## BepInEx 5.4.23.6

- Project: <https://github.com/BepInEx/BepInEx>
- Release used: <https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6>
- Corresponding source code: <https://github.com/BepInEx/BepInEx/tree/v5.4.23.6> (and release source archive attached to the release above)
- License: GNU Lesser General Public License, version 2.1 (LGPL-2.1)
- Full license text included in this repository / release package: `LICENSE-LGPL-2.1.txt`

Files redistributed from the official `BepInEx_win_x64_5.4.23.6.zip` release under `dist/`:

- `winhttp.dll` (Unity Doorstop loader used by BepInEx)
- `doorstop_config.ini`
- `.doorstop_version`
- `BepInEx/core/*` (BepInEx core assemblies, Harmony/MonoMod/Mono.Cecil components and their XML docs)

The BepInEx files are redistributed unmodified. Any changes you make to BepInEx itself must be
made against the upstream source above and comply with LGPL-2.1. This project's own source code
is at <https://github.com/zdxiaoda/AtchmoUnlock> and is licensed separately under
MIT + NO CLAUDE License (MITNC-1.0), see `LICENSE`; that license does not apply to BepInEx.

## AtchmoUnlock

- Source code: <https://github.com/zdxiaoda/AtchmoUnlock>
- License: MIT + NO CLAUDE License (MITNC-1.0), see `LICENSE`
