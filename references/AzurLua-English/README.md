# AzurLua English Manager

This local fork translates the AzurLua Mod Manager UI to English. It is based on the official AzurLua `v0.2.19` source release (SHA-256 verified) and retains the upstream MIT license and attribution.

The fork builds a separate manager executable. It does not replace the installed loader or modify game files. Start it with `Run-English-Manager.cmd`; it connects to the existing `D:\AzurLuaModLoader` installation.

## Build

Run `build-english.ps1` on 64-bit Windows with .NET Framework 4.x installed. The script compiles only the manager and does not run the upstream test suite or rebuild the native loader.

The original source archive and extracted source are under `source\AzurLua`. The upstream version is pinned to 0.2.19. This fork is local to this workspace and has not been published to GitHub.

## Notes

- The English manager opens as a standalone window, without the upstream tray and global hotkey shell.
- It reads and writes the same AzurLua settings, module switches, and runtime status as the installed manager.
- The English UI does not change AzurLua's compatibility with the JP game client. Upstream documents runtime testing on the Chinese client only.
- JP trace follow-up: the source tree now prepares separate XInput 1.3 and 1.4 proxy builds and installer ownership for both. Native binaries and a replacement installer have not been built because this environment has no Visual C++ x64 toolchain; the existing `D:\AzurLuaModLoader` installation and game directory have not been changed by this source update.
