# AzurLua

> [!WARNING]
> **重要免责声明 / IMPORTANT DISCLAIMER**
>
> **本项目仅用于学习、研究与技术交流，为非官方项目。使用风险由使用者自行承担。**
>
> 风险包括但不限于：**账号警告、限制或封禁，游戏崩溃、卡顿或无法启动，进度、配置或文件损坏与丢失，模组冲突、版本不兼容，以及由此产生的其他损失。**
>
> 作者及维护者不保证项目的安全性、稳定性、兼容性或持续可用性；在适用法律允许的最大范围内，**不对上述后果及相关损失承担责任**。使用前请自行了解并遵守适用法律、游戏用户协议及平台规则，备份重要数据。
>
> **Educational and research purposes only. Unofficial project; use at your own risk. No warranty or liability to the fullest extent permitted by applicable law.** See [完整免责声明 / Full disclaimer](DISCLAIMER.md).

**Lua mod loader and EXE manager for Azur Promilia, with an optional online mod catalog.**

Author: **horizon8964** · Version **0.2.19** · Windows x64 · [MIT](LICENSE)

The **AzurLua repository and installer contain no mods**. Mod sources and ZIP releases belong in each mod’s separate repository. Install optional mods separately as ZIP files. The manager remains a standalone Windows EXE and supports enabling, disabling, importing, configuring and safely reloading Lua modules.

## 安装 / Install

1. Exit the game and run `AzurLua-0.2.19-Setup.exe`.
2. Select the actual game client EXE. The picker defaults to **AzurPromilia.exe**; other names are accepted. `GameAssembly.dll` must be beside the selected EXE.
3. Open **AzurLua Mod Manager**. A fresh installation has an empty mod list.
4. Download the desired standalone mod ZIP, click **导入 Lua 模组**, then enable it. Imported mods start disabled.
5. Start the game normally through its official launcher and enter the open world. **打开启动器** opens only the configured launcher.

退出游戏，双击安装包并选择游戏客户端 EXE 即可安装。安装器不内置 mod；在管理器中导入单独下载的 mod ZIP，再勾选启用。升级会保留已有模组、配置和开关，不会清空现有模组目录。

The ZIP distribution is also available: extract `AzurLua-0.2.19-win-x64.zip` and run `Install.cmd`. Installation requires no downloads or development tools.

## Downloads

| Asset | Contents |
| --- | --- |
| `AzurLua-0.2.19-Setup.exe` | Single-file installer: EXE manager, runtime and uninstaller; no mods |
| `AzurLua-0.2.19-win-x64.zip` | The same loader installation files in ZIP form |
| `AzurLua-0.2.19-source.zip` | Buildable loader/manager source and usage documentation; no mod source |
| Each mod’s own repository | Optional mod source and independent ZIP releases |
| `SHA256SUMS.txt` | SHA-256 checksums for release assets |

See [optional mod usage](docs/MODS.md), [validation and compatibility](docs/VALIDATION.md), and [release notes](docs/RELEASE-NOTES-0.2.19.md).

## 在线获取模组 / Online catalog

Click **获取模组** in the native launcher drawer or the EXE manager. Browse **全部／未安装／已安装／可更新**, search names, IDs, tags or authors, open usage instructions, and click **下载** or **更新**. Downloads come from horizon8964's public independent GitHub releases, require no GitHub login, and are checked against the catalog's SHA-256 and module ID/version before import.

Imported downloads start **disabled**. Installed older versions show **更新**. Updates stop the module and its enabled dependents in order, wait for runtime receipts, back up the old files, replace them, and restore switches. Configuration and presets are preserved. Failed file replacement restores the previous files; stop timeouts leave them untouched. Backups remain under `backups/mod-updates`. Exit the game first if its runtime is disconnected. The loader ships only metadata, with no bundled mod scripts. Opening **获取模组** or pressing **刷新** updates the index. Cached/bundled metadata and manual ZIP import remain available offline.

## 管理器窗口快捷键

默认按 **Insert（Ins）** 打开或恢复管理器。可在工具栏或托盘菜单的 **窗口快捷键** 中自定义按键及 Ctrl、Alt、Shift 组合，也可关闭。快捷键冲突时保留原设置，配置会保存到下次启动。

关闭窗口后管理器留在系统托盘；托盘右键可打开窗口、修改快捷键或退出。启动器加载模组面板时会启动后台管理器。托盘退出后快捷键停止，重新打开管理器或启动器后恢复。

唤起的窗口置顶显示。游戏以管理员权限运行时，管理器会请求匹配权限，避免窗口被游戏遮住；Windows 权限提示可取消。

## 模组下载与使用说明 / Mods

按需下载下表中的 **mod ZIP**，在管理器点击 **导入 Lua 模组**，选择 ZIP 后勾选启用。点击“仓库／使用说明”可查看对应模组的安装、配置和操作说明。ZIP 链接指向当前已发布版本，后续更新可在“最新 Release”中查看。

Download a mod ZIP below, import it with **导入 Lua 模组**, and enable it. Each repository README provides its usage instructions; the latest-release links also show future updates.

| 模组 | 仓库与使用说明 | 最新 Release | 当前 ZIP 下载 |
| --- | --- | --- | --- |
| 试用编队（默认 F8） | [仓库／使用说明](https://github.com/horizon8964/AzurLua-TrialParty) | [最新 Release](https://github.com/horizon8964/AzurLua-TrialParty/releases/latest) | [v0.3.4 ZIP](https://github.com/horizon8964/AzurLua-TrialParty/releases/download/v0.3.4/trial.party-0.3.4.zip) |
| 第一人称（默认 F7） | [仓库／使用说明](https://github.com/horizon8964/AzurLua-FirstPerson) | [最新 Release](https://github.com/horizon8964/AzurLua-FirstPerson/releases/latest) | [v0.1.0 ZIP](https://github.com/horizon8964/AzurLua-FirstPerson/releases/download/v0.1.0/camera.firstperson-0.1.0.zip) |
| 角色反虚化 | [仓库／使用说明](https://github.com/horizon8964/AzurLua-NoFade) | [最新 Release](https://github.com/horizon8964/AzurLua-NoFade/releases/latest) | [v0.1.2 ZIP](https://github.com/horizon8964/AzurLua-NoFade/releases/download/v0.1.2/camera.nofade-0.1.2.zip) |
| 本地皮肤装扮 | [仓库／使用说明](https://github.com/horizon8964/AzurLua-Wardrobe) | [最新 Release](https://github.com/horizon8964/AzurLua-Wardrobe/releases/latest) | [v0.1.2 ZIP](https://github.com/horizon8964/AzurLua-Wardrobe/releases/download/v0.1.2/wardrobe.local-0.1.2.zip) |
| UID／玩家名称 | [仓库／使用说明](https://github.com/horizon8964/AzurLua-UID) | [最新 Release](https://github.com/horizon8964/AzurLua-UID/releases/latest) | [v0.2.1 ZIP](https://github.com/horizon8964/AzurLua-UID/releases/download/v0.2.1/uid.display-0.2.1.zip) |
| 载具本地试用（T 下车） | [仓库／使用说明](https://github.com/horizon8964/AzurLua-Vehicles) | [最新 Release](https://github.com/horizon8964/AzurLua-Vehicles/releases/latest) | [v0.1.0 ZIP](https://github.com/horizon8964/AzurLua-Vehicles/releases/download/v0.1.0/vehicle.local-0.1.0.zip) |
| 搭建必定成功（鼠标操作） | [仓库／使用说明](https://github.com/horizon8964/AzurLua-Jenga) | [最新 Release](https://github.com/horizon8964/AzurLua-Jenga/releases/latest) | [v0.1.0 ZIP](https://github.com/horizon8964/AzurLua-Jenga/releases/download/v0.1.0/puzzle.jenga-0.1.0.zip) |
| 宿舍角色与专属内景 | [仓库／使用说明](https://github.com/horizon8964/AzurLua-Dorm) | [最新 Release](https://github.com/horizon8964/AzurLua-Dorm/releases/latest) | [v0.1.4 ZIP](https://github.com/horizon8964/AzurLua-Dorm/releases/download/v0.1.4/dorm.local-0.1.4.zip) |
| 部件显隐（默认 F10） | [仓库／使用说明](https://github.com/horizon8964/AzurLua-PartsHide) | [最新 Release](https://github.com/horizon8964/AzurLua-PartsHide/releases/latest) | [v0.8.4 ZIP](https://github.com/horizon8964/AzurLua-PartsHide/releases/download/v0.8.4/parts.hide-0.8.4.zip) |

载具选择界面需要 AzurLua **0.2.18+**。载具、搭建和皮肤模组分别下载，本体安装包仍不内置任何 mod。

## 原生启动器入口 / Native launcher integration

First installation automatically detects the verified official launcher beside the selected game installation and integrates it. If it is running, the manager keeps a pending request and retries after it fully exits from the system tray. No launcher selection is needed for the supported layout. For custom paths, **接入启动器** remains available as a manual fallback. Open the official launcher again: the mod cube is inside the right end of **启动游戏**, and **加载模组** is below. The original launch and menu actions remain available.

The checkbox controls loading on the **next game start**, preserving individual mod switches and configuration. The drawer supports search, per-mod switches, configuration, ZIP import and runtime status. No floating companion is required.

This adapter supports the verified Chinese launcher 1.0.2.2 resource build. Other launcher versions are rejected without replacement. A verified original ASAR backup is retained. Before uninstalling AzurLua, fully exit the official launcher; uninstall restores its original resources before removing integration helpers. Changed or updated resources are preserved for manual review. See [native integration details](docs/NATIVE-LAUNCHER.md).

## Uninstall

Exit the game, then use **卸载 AzurLua** in the manager or run the installed `Uninstall.exe`. Uninstallation checks recorded paths and SHA-256 values before removing individual files. Original backups are verified before restoration. Changed files, unknown files, other mods, personal data and backups are preserved. Locked files remain available for a later retry; results are written to `uninstall-report.json`.

卸载按文件清单和哈希处理，不整目录删除。修改过的文件、其他 mod 和个人配置会保留；校验失败或文件占用时可关闭相关程序后重试。

## Compatibility

Windows x64, Windows PowerShell 5.1, .NET Framework 4.x, Visual Studio C++ x64 build tools and Python 3 are required. The runtime and optional mods have been tested on the Chinese client. The installer accepts regional EXE names and paths, but international client runtime compatibility has not been independently verified. This source now builds distinct XInput 1.3 and 1.4 forwarders for clients that load either API; the JP build has not yet been compiled or tested in-game. Forwarders target the Windows directory recorded in `release.json`.

## 第三方模组配置接口 / Configuration API

AzurLua 0.2.19+ 自动读取模组自带的 `config.ui.json`，生成开关、数值、文本、选项、快捷键和操作按钮。无需在管理器注册模组 ID，旧模组保持原配置方式。作者文档与示例：[Mod configuration UI](docs/MOD-CONFIG-UI.md)。

## Build from source

Install Visual Studio C++ x64 build tools with a Windows SDK and Python 3. Everything else is included in the source tree; the build does not download dependencies.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\proxy\tests\run.ps1
powershell -ExecutionPolicy Bypass -File .\tools\package-release.ps1 -Version 0.2.19
python .\tools\prepare-github.py --version 0.2.19
```

The first command builds the native runtime, both XInput proxies, manager EXE and regression tests. Packaging uses an explicit loader-only file list; mod sources are kept in the separate individual mod repositories. `prepare-github.py` prepares a loader source archive and one separate source/release tree per mod. It does not upload anything. Existing release files are protected from accidental overwrite.

| Directory | Purpose |
| --- | --- |
| `native/`, `runtime/` | Native host and isolated Lua lifecycle runtime |
| `manager/` | WinForms EXE manager |
| `proxy/` | XInput bootstrap source and tests |
| `installer/` | Installer, SHA-256 ownership and uninstall support |
| Separate Each mod’s own repository | Optional module source and independent ZIP releases |
| `tests/` | Runtime, manager, module and installation regression tests |
| `vendor/` | Lua and MinHook sources and license notices |

See [module authoring](docs/MODULE-API.md) and [publishing](docs/PUBLISHING.md).

## License

Copyright (c) 2026 **horizon8964**. Original project code is licensed under [MIT](LICENSE). Third-party dependencies retain their own licenses: [Lua](vendor/lua/LICENSE), [MinHook](vendor/minhook/LICENSE.txt). No game executables, character models, textures or account data are distributed.
