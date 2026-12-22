[English](README.md) | **简体中文**

# AtchmoUnlock

《Atchmo》（PC / Unity，已停止售卖）的离线增强 Mod。使用 BepInEx 5。

**无需 VR 设备即可游玩** —— 让原本需要 VR 头显的游戏可以直接在普通显示器上用键盘鼠标运行。

- **无需 VR 运行**：普通平面显示器 + 键盘鼠标即可游玩
- **离线运行**：不连接 Steam / 网络，直接进入游戏
- **解锁全部档案 Live**：所有档案 Live 和 Steam DLC 场次均可播放
- **自由相机 / 半自由跟随相机 / 环绕相机**：桌面键鼠控制，方便观赏和截图
- **游戏内视频 / 画质设置**：FSR 1.0、超分档位、阴影、纹理、抗锯齿、帧率上限等
- **FPS 显示**（默认开启）和 **底部调试输入框**（默认隐藏）
- 中 / 英文界面，Live 内桌面菜单

> ## 免责声明
> 本游戏已经停止售卖，因此公开本仓库供已拥有游戏的玩家离线使用和保存。
> **必须使用合法获得的游戏本体和 DLC 才能使用本 Mod。**
> 如果官方对本项目有任何意见，请联系我，我会立即下架。
> 本项目不提供游戏本体、不包含任何盗版内容，仅包含 Mod 代码和 BepInEx 加载文件。
>
> 本项目与 NTT QONOQ, Inc. 无关联，也未获得其授权；使用本项目可能违反原《Atchmo 使用许可协议》，请自行确认当地法律及许可条款后再使用。

Windows 原生已实测通过；Linux + Wine 下表现一致。

---

## 截图

| HUD（大厅） | HUD（自由相机） |
|---|---|
| ![大厅](https://github.com/zdxiaoda/AtchmoUnlock/releases/download/v1.1.0/screenshot_lobby.png) | ![自由相机](https://github.com/zdxiaoda/AtchmoUnlock/releases/download/v1.1.0/screenshot_freecam.png) |
| **HUD（半自由跟随相机）** | **视频 / 画质设置** |
| ![半自由跟随](https://github.com/zdxiaoda/AtchmoUnlock/releases/download/v1.1.0/screenshot_follow.png) | ![画质设置](https://github.com/zdxiaoda/AtchmoUnlock/releases/download/v1.1.0/screenshot_video_settings.png) |

---

## 下载与安装

1. 打开仓库右侧的 **Releases**，下载最新的 `AtchmoUnlock-v1.1.0.zip`。
2. 解压到游戏目录，也就是包含原版 `Atchmo\` 文件夹的那一层，例如：

```
TacitlyFree\
  Atchmo\                 <- 原版游戏（不会被修改）
  AtchmoUnlock\           <- 解压出来的 Mod
```

3. 运行里面的**同一个脚本**，按菜单选择「安装 / 启动 / 卸载」。

### Windows

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\AtchmoUnlock\AtchmoUnlock.ps1
```

也可以右键 `AtchmoUnlock.ps1` →「使用 PowerShell 运行」。需要系统自带 PowerShell 5.1 或更新版本。

### Linux（Ubuntu + Wine）

```bash
bash AtchmoUnlock/AtchmoUnlock.sh
```

需要先安装 Wine（`sudo apt install -y wine`）。**请通过脚本启动游戏**，脚本会自动设置 Wine 需要的 `WINEDLLOVERRIDES`。如果启动后键盘没有反应，请先用鼠标点一下游戏窗口，让它获得焦点（Wine / 窗口管理器的焦点问题）。

菜单选项：

| 选项 | 作用 |
|---|---|
| `1` | 安装 / 更新：创建或更新 `AtchmoMod\` 副本，原版 `Atchmo\` 不变 |
| `2` | 启动游戏 |
| `3` | 卸载：删除 `AtchmoMod\` 副本（保留原版和存档） |

也支持命令行：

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

安装只会生成 `AtchmoMod\` 副本，~24 GB 的 `StreamingAssets` 通过符号链接 / NTFS junction 共享，不占额外空间。重复安装只更新 Mod 文件。

---

## 游戏内使用

进入大厅后直接点击档案 Live 卡片即可播放。Live 中用键鼠操作：

| 按键 | 作用 |
|---|---|
| `Esc` / `Tab` | 打开 / 关闭 Live 菜单（继续、暂停、切章、自由相机、画质、退出 Live） |
| `F8` | 打开 / 关闭视频 / 画质设置面板 |
| `F9` | 显示 / 隐藏 FPS（默认显示在右下角） |
| `F10` | 显示 / 隐藏底部调试输入框（默认隐藏） |
| `F` | 开关自由相机 |
| `B` | 开关半自由跟随相机（跟随原版镜头，鼠标受限环视，WASD 小范围移动，`R` 复位） |
| `W` `A` `S` `D` / `E` `Q` | 相机移动 / 升降（自由相机和半自由模式下） |
| 鼠标移动 / 滚轮 | 转动视角 / 调整移动速度或环绕距离 |
| `Shift` / 鼠标右键 | 加速 / 减速 |
| `1`–`9` / `0` | 选择 / 取消选择角色（用于 `G` 跳转、`V` 环绕） |
| `G` / `V` | 跳到所选角色正面 / 切换环绕跟随该角色 |
| `R` | 复位自由相机或跟随偏移 |
| `H` | 显示 / 隐藏左上角 HUD 提示 |
| `F5` / `F6` | 快速开关 FSR / 循环超分档位 |

> 开启自由相机、跟随相机或环绕相机时，原版用 `WASD` 等按键切换舞台机位的功能会被自动禁用，避免和 Mod 相机冲突；关闭 Mod 相机后原版机位切换恢复。
>
> 底部调试输入框默认隐藏，需要时按 `F10` 或在 `F8` 面板中打开「底部控制台」。FPS 显示默认开启，可在 `F8` 面板最后两项中切换。

---

## 卸载与存档

在同一个脚本菜单中选择 `3` 卸载，只会删除 `AtchmoMod\` 副本，不会动原版 `Atchmo\`，也不会删除游戏存档和设置。

- 日志：`AtchmoMod\BepInEx\LogOutput.log`
- 设置：`AtchmoMod\BepInEx\config\com.tacitly.atchnomod.cfg`（大多数选项可在游戏内 `F8` 面板修改并自动保存）

---

## 从源码构建

Git 仓库只放源码；编译产物（`dist/`、BepInEx DLL、Release 压缩包）只上传到 **Releases**，不提交到 Git。

需要准备：

- .NET SDK（Linux 或 Windows），`dotnet --version` 可用
- 原版 Atchmo 游戏位于上一级的 `../Atchmo` 文件夹（构建时会读取 `../Atchmo/Atchmo_Data/Managed` 里的 DLL）
- BepInEx 5.4.23.6 x64 解压到 `vendor/bepinex/`

### 1. 准备 BepInEx

从 <https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6> 下载 `BepInEx_win_x64_5.4.23.6.zip`，解压后目录结构应为：

```
vendor/bepinex/
  winhttp.dll
  doorstop_config.ini
  .doorstop_version
  BepInEx/core/...
```

### 2. 构建

在仓库根目录（有 `build.sh` 的目录）执行：

```bash
bash build.sh
```

脚本会编译预加载补丁和运行时插件，并把完整覆盖层组装到 `dist/`：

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

构建后可以直接用 `bash AtchmoUnlock.sh install`（Windows 用 `-File .\AtchmoUnlock.ps1 install`）安装测试本地构建。

### 3. 打包 Release（可选）

把两个脚本、README 和刚构建好的 `dist/` 放进名为 `AtchmoUnlock/` 的文件夹并压缩：

```bash
mkdir -p release/AtchmoUnlock
cp README.md README_CN.md LICENSE LICENSE-LGPL-2.1.txt THIRD_PARTY_NOTICES.md AtchmoUnlock.sh AtchmoUnlock.ps1 release/AtchmoUnlock/
cp -a dist release/AtchmoUnlock/
(cd release && zip -qr ../AtchmoUnlock-v1.1.0.zip AtchmoUnlock)
```

把 `AtchmoUnlock-v1.1.0.zip` 上传到 GitHub Release 附件；不要把 `dist/`、`vendor/bepinex/`、`release/` 或 zip 提交到 Git。

---

## 常见问题

**启动后没有 Mod 效果？**
请确认是通过本脚本的「启动」进入游戏；Linux 下直接运行 `wine Atchmo.exe` 不会加载 BepInEx。

**第一次进大厅很慢？**
Wine 下首次加载可能需要几十秒，请耐心等待。

**画质面板里没有 FSR 4 / 插帧？**
游戏使用 Unity 2022.3 + URP 14，只支持 FSR 1.0，因此本 Mod 提供的是 FSR 1.0 + 渲染比例档位 + 锐化，不包含 FSR 4 和帧生成。

---
## 许可证

本项目使用 **MIT + NO CLAUDE License (MITNC-1.0)**，详见 [LICENSE](LICENSE)。对除 Anthropic, PBC 及其关联方（包括 Claude）以外的所有人和实体采用 MIT 风格的宽松许可。

本项目 Release 包内附带的 BepInEx 5 遵循 LGPL-2.1 许可，详见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 和 [LICENSE-LGPL-2.1.txt](LICENSE-LGPL-2.1.txt)；BepInEx 源码：<https://github.com/BepInEx/BepInEx>（`v5.4.23.6`）。
