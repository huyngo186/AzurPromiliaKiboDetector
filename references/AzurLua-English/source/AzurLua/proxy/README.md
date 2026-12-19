# APMI 的本地 XInput 启动适配

## AzurLua XInput proxy build

The build now generates separate `xinput1_3.dll` and `xinput1_4.dll` proxies. Each proxy forwards the full export table, including ordinal-only entries, to the matching Windows System32 XInput library recorded by the release build. The installer backs up, installs and uninstalls both names independently. This dual-proxy path is based on a JP client image-load trace; the native binaries still require a Visual Studio C++ x64 build and in-game validation before distribution.

针对 `E:\AzurPromilia\AzurPromilia_Game\AzurPromilia.exe`，由本地 Visual C++ x64 编译器构建，全程不下载依赖。

参考本地 `Better-Endfield-3.5.4.zip` 的 `native/loaders/xinput/input_proxy.cpp`：PE 转发系统 XInput 接口，工作线程离开 DllMain 后加载外部运行库。也核对了本地 ZML 的原生 DLL 加载方式。这里加载的是 XXMI/3Dmigoto 图形 DLL，不使用 ZML/APML 的 IL2CPP 插件 ABI，也不移植参考项目的游戏逻辑或保护处理。

## 文件与使用

- 游戏目录只安装本项目的 `xinput1_4.dll`。所有公开和仅序号导出均转发到构建机器实际 Windows System32 中的 XInput1_4。
- 原始压缩包的 `APMI` 文件夹位于 `E:\APMI_Local\APMI`；保留自带 `测试mod`。
- 设置：`E:\APMI_Local\apmi-xinput.ini`。默认只允许准确匹配上述游戏路径的进程加载 APMI，`Enabled=0` 可关闭后续加载。
- 启动 `E:\APMI_Local\启动蓝色星原（APMI）.lnk`，再在官方启动器内开始游戏。代理由游戏加载，不需要独立注入进程。
- F6 开关模型 Mod；F10 重载 APMI 配置。
- 代理日志：`E:\APMI_Local\logs\apmi-xinput-进程号.log`。`PROXY_ENTERED` 只代表代理运行；`APMI_DLL_LOADED` 只代表指定外部 DLL 已被 Windows 成功加载，不能代表图形初始化或 Mod 效果成功。
- APMI 诊断配置只把 `[Logging] input` 和 `unbuffered` 从 0 改为 1，不启用逐图形 API 调用跟踪。若产生 `d3d11_log.txt`，检查其中的初始化或 ini 警告。游戏内效果需实际验证。
- 停用：退出游戏，使用 PowerShell 执行 `E:\APMI_Local\停用APMI.ps1`。脚本校验文件归属后把代理移出游戏目录，有安装前同名代理时恢复原文件。

文件校验仍可能拒绝 XInput 代理。本项目不修改官方二进制、系统 DLL、反作弊、校验逻辑或启动参数。如果校验先拒绝代理，启动适配无法在进程内执行。

## 构建和验证

运行 `build.ps1`，然后运行 `tests\run.ps1`。测试使用独立进程与无行为测试 DLL，核对 15 个转发导出、实际系统手柄查询，以及正确加载、禁用、错误目标、缺失文件、无效 DLL 五种路径。

`install-local.ps1` 对解压的 58 个文件逐一核对 SHA-256，保留中文目录，并记录安装清单；不会覆盖已有外部安装目录。配置文件写为 UTF-16，适配 Windows profile API。

构建通过和独立测试通过均不能替代本机游戏实测。实测结果单独写入 `E:\APMI_Local\validation.json`。
