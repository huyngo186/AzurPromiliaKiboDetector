# Azur Promilia Kibo Detector

A small Windows tool that shows Kibo locations reported by the in-game Lua mod, with an optional local map.

## Portable app for Windows

Share **`dist/KiboDetector-v0.1.0-win64.zip`**. The recipient needs Windows 10/11 x64, the official JP game client and a browser. Python is bundled.

1. Extract the entire ZIP to a permanent, writable folder outside the game. Close the game and run **KiboDetector.exe**.
2. Confirm the detected `AzurPromiliaJP.exe` or select it with **Browse**. Setup reuses the linked AzurLua installation or installs the bundled version under `data/AzurLua`.
3. Select **Complete setup** to download terrain and icons (~106 MiB) from GitHub by default. For offline setup, first choose **Import** or **Keep current / coordinates only**.
4. Start the game through its official launcher. Keep Kibo Detector open and click **Open map** if needed.

**Settings** changes map options. **Repair** restores the bundled detector and backs up replaced files. See [portable instructions](docs/PORTABLE.txt) for details.

## Build a clean ZIP

On a Windows build machine with Python 3.14+ x64, Tk, pip and PowerShell, run `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Build-Release.ps1` in the repository root. The script sets up a separate build environment and packages a fresh folder. Only send the resulting ZIP. Installed files, local artwork, logs, state and per-PC paths can be present in a working checkout.

## Run from source

Use Python 3.14+ x64 and [set up AzurLua](dependencies/README.md). The CLI and web server need only the Python standard library.

| Windows shortcut | Opens |
| --- | --- |
| `Run-KiboAllInOne.cmd` | Terminal detector and browser map |
| `Run-KiboDetector.cmd` | Terminal detector |
| `Run-KiboMap.cmd` | Browser map |
| `Run-AzurLuaManager.cmd` | English mod manager |

For another runtime location, set `KIBO_STATE` to the detector state directory or copy [paths.example.json](config/paths.example.json) to `config/paths.json`. Relative paths start at the repository root. See [map support](docs/MAP_SUPPORT.md) for local artwork.

## How it works

The [Lua module](mod/kibo.detector/main.lua) writes special Kibo HUD tips, scene and player coordinates. The CLI reads the live snapshot. The map remembers markers seen during the day. **Possibly caught** is an estimate based on proximity and tip disappearance. The detector cannot confirm a catch or find a Kibo that never appears in the tip list.

The build packages the module from source, the map viewer, the AzurLua installer and [licenses](dependencies/licenses). Runtime installations and downloaded assets stay local.
