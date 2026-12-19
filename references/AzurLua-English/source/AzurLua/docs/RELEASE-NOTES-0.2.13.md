# AzurLua 0.2.13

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

- Loader installer contains no mods. Fresh installation starts with an empty module list and no character configuration.
- EXE manager imports separate Lua mod ZIPs in the disabled state; existing mods and preferences survive upgrades.
- The separate individual mod repositories provides a first-person mod: F7 or custom key, visible body, hidden head/hair/head attachments, corrected neck centering, forward movement follow and downward view.
- Added first-person configuration for FOV, height, horizontal offset and stable camera mode; checks hotkey conflicts with party controls.
- Retains the native world-readiness fix, standalone EXE installation and hash-checked uninstall.
- Source is self-contained, including XInput proxy and vendored dependencies. Added MIT license with author horizon8964.

## Assets

Install `AzurLua-0.2.13-Setup.exe`. Optional mod ZIPs and their source are published only in the separate individual mod repositories: import each desired ZIP in the manager. `AzurLua-0.2.13-source.zip` contains source only. `SHA256SUMS.txt` and `TEST-REPORT.json` accompany the release.

Runtime and gameplay compatibility have been tested on the Chinese client only. International installation paths are accepted; runtime compatibility still needs validation.
