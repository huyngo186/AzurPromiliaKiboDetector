# AzurLua 0.2.19

Author: **horizon8964** · MIT · Windows x64

This package installs the AzurLua native runtime, EXE mod manager and hash-checked uninstaller. **No mods are bundled or enabled.** Download optional Lua mod ZIPs separately and import them in the manager; imported modules start disabled.

The current source packages separate XInput 1.3 and 1.4 proxies. Installation backs up each existing game-directory file; uninstall restores each original only when its installed hash still matches.

## Install / 安装

1. Exit the game. Double-click `AzurLua-0.2.19-Setup.exe`, or extract the ZIP and run `Install.cmd`.
2. Select the actual game client EXE. The default name is `AzurPromilia.exe`; other names are accepted. `GameAssembly.dll` must be beside it.
3. Open **AzurLua Mod Manager**, import a separately downloaded mod ZIP with **导入 Lua 模组**, and enable it.
4. Start through the official launcher normally. **打开启动器** opens only the launcher you selected.

本包不预装 mod。首次安装的模组列表为空，按需单独导入。升级保留已有模组、配置和开关；安装前请退出游戏。运行时安装在游戏所在盘的 `AzurLuaModLoader`，游戏目录仅添加 XInput 启动入口和配置。被覆盖文件先备份，安装失败时尝试还原。

No development tools or downloads are needed to install. Requires 64-bit Windows, Windows PowerShell 5.1 and .NET Framework 4.x. The build's required Windows directory is recorded in `release.json`.

The installer accepts regional EXE names/paths. Runtime and optional mods have been tested on the Chinese client only; international runtime interfaces still need validation. Installation success does not prove runtime compatibility.

## Uninstall / 卸载

Exit the game and run `Uninstall.exe` in the installation directory, or use **卸载 AzurLua** in the manager. Only recognized individual files whose SHA-256 values match the ownership receipt are removed. Original backups are verified before restoration. Modified, unknown or locked files, other mods and personal data are retained. Read `uninstall-report.json`; retry after closing programs holding files.

卸载不会整目录删除。修改过的文件、第三方 mod 和个人数据会保留；备份通过哈希校验后才会恢复。清单丢失或损坏时不会盲删，可重新安装修复有效记录。

```powershell
.\Install.ps1 -GameExe "D:\Games\AzurPromilia\AzurPromilia.exe" -InstallRoot "D:\AzurLuaModLoader" -NoUi -NoLaunch
```

See `payload/README.md` and `payload/VALIDATION.md`. Lua and MinHook license notices are in `payload/licenses`.
