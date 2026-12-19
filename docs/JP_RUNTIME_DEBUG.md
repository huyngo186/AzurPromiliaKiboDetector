# JP Runtime Debug — 2026-12-11

## Result

The JP client does not load AzurLua's current XInput 1.4 proxy. During the captured game launch, Unity loaded `xinput1_3.dll` from Windows System32. The trace contains no `xinput1_4.dll` or `AzurLuaHost.0.2.2.dll` image-load event for the game process. This explains the empty AzurLua log and state directories.

## Evidence

- Bootstrap configuration is enabled and points to `AzurPromiliaJP.exe` and `D:\AzurLuaModLoader\AzurLuaHost.0.2.2.dll`.
- The installed game-directory `xinput1_4.dll` SHA-256 matches the AzurLua install manifest.
- WPR trace: [`jp-image-load.etl`](../tools/traces/jp-image-load.etl). It was converted with `tracerpt` and inspected using [`analyze-jp-image-trace.ps1`](../tools/analyze-jp-image-trace.ps1).
- In the trace, the game's `UnityPlayer.dll` and `GameAssembly.dll` load. The kernel Image event (`{2cb15d1d-5fc1-11d2-abe1-00a0c911f518}`, opcode 10) records `xinput1_3.dll` at `\Device\HarddiskVolume3\Windows\System32\xinput1_3.dll`; there are zero matching load events for `xinput1_4.dll` or `AzurLuaHost.0.2.2.dll`. Microsoft documents opcode 10 as an image load and opcode 2 as an image unload in the [Image ETW class](https://learn.microsoft.com/en-us/windows/win32/etw/image).
- `xinput1_3.dll` has 12 exports, including `XInputGetDSoundAudioDeviceGuids` at ordinal 6. The installed AzurLua `xinput1_4.dll` proxy has 15 exports and lacks ordinal 6, so simply renaming that proxy is not a verified fix. The local read-only comparator is [`compare-xinput-exports.ps1`](../tools/compare-xinput-exports.ps1).
- Direct module enumeration returned `ERROR_ACCESS_DENIED` (Win32 5). No attempt was made to bypass that restriction.

## Initial investigation conclusion

The initial investigation pointed to a separate x64 `xinput1_3.dll` proxy matching the Windows XInput 1.3 exports and forwarders. That change has since been built and installed as described below.

This trace identifies the bootstrap mismatch; it does not establish whether the JP client's IL2CPP API is compatible after the runtime is loaded. AzurLua upstream documents runtime verification on the Chinese client only.

## Local update and live JP verification

- Installed the locally built AzurLua 0.2.20 package to `D:\AzurLuaModLoader` and the adjacent JP game directory.
- Both game-directory proxy files match their installed ownership hashes: `xinput1_3.dll` (`ab806c934a5821c64ebae74080417c5fa4de92d96ab054b10472b7565395df6c`) and `xinput1_4.dll` (`d376bc6f30ec0bb6de6aa4b10b9df5158731f207cc2564de8aeb7390f7d8ba5f`). Their export tables were compared with the corresponding Windows System32 DLLs and match exactly.
- Bootstrap `Enabled=1` and `kibo.detector=1` were preserved. Installer backup: `D:\AzurLuaModLoader\backups\install-20261211-182717-b3688f44`.
- The installer reported that optional native launcher integration is pending. This does not change the adjacent XInput proxy route; the manager may offer to retry launcher integration later.
- Live run verified on 2026-12-11, game PID 28244. The diagnostic could not enumerate loaded modules (`Toolhelp` returned Access Denied), but runtime logs provide direct startup evidence:
  - `apmi-xinput-28244.log`: `PROXY_ENTERED`, `APMI_LOAD_BEGIN`, and `APMI_DLL_LOADED actual=D:\AzurLuaModLoader\AzurLuaHost.0.2.2.dll`.
  - `azlua-28244.log`: `MAIN_TICK_HOOK YooAsset.YooAssetsDriver.Update`, `Hook installed`, `LUA_READY Lua 5.4 modules initialized on Unity main thread`, and `kibo.detector ... STARTED`.
  - `game-api.txt` was written twice, showing the discovery pass is running on the JP client.
- A later user-provided CLI run reported `Game Status: Connected`, two Kibo IDs (`6500266`, `6500371`) and positions (`110.9, 256.7, 927.0`) and (`-61.4, 297.7, 1083.5`). This verifies live target output on the user's JP client. The positions have not yet been plotted against a game map.
- The Lua producer now includes a best-effort `#map=<scene_id>` heartbeat header for map selection. This update has not yet been reimported or verified in a live run.
- The unavailable module list is a Windows access restriction; the proxy and runtime logs independently confirm successful loading, so no further module-enumeration workaround is needed.

## Runtime folder relocation — 2026-12-12

After closing the game manager, the active installation was moved from `D:\AzurLuaModLoader` to `D:\projects\AzurLuaModLoader`, alongside this repository. The game bootstrap `Library` and `LogDirectory` and the active install manifest were updated to the new path. The installation's settings, mods, state, logs, and existing backups moved with it. Before-relocation and pre-write copies of the manifest and bootstrap are kept in `D:\projects\AzurLuaModLoader\backups\relocation-20261212-162549` for rollback.

The previous paths recorded in the evidence above describe the installation before this relocation. A post-move JP launch was observed under PID 17252: `D:\projects\AzurLuaModLoader\logs\azlua-17252.log` reports `LUA_READY` and `kibo.detector ... STARTED`, and the game API discovery pass completed. This confirms the bootstrap and module loader still work from the new folder.
