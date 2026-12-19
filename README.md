# Azur Promilia Kibo Detector

A small Windows tool that shows Kibo locations reported by the in-game Lua mod, with an optional local map.

## Requirements

- Windows 10 or 11, 64-bit.
- Windows PowerShell 5.1 and .NET Framework 4.x for the AzurLua installer and English manager (normally included with Windows).
- Azur Promilia JP for Windows, installed and launched through its official launcher.
- AzurLua 0.2.20 JP-compatible runtime. Its installer is included at [`dependencies/packages/AzurLua-0.2.20-r1/AzurLua-0.2.20-Setup.exe`](dependencies/packages/AzurLua-0.2.20-r1/AzurLua-0.2.20-Setup.exe); install instructions are in [`dependencies/README.md`](dependencies/README.md). The installed runtime lives in `dependencies/AzurLuaModLoader/` and is kept local because its settings, state, logs, backups, and game paths are machine-specific.
- The `Kibo Detector MVP` Lua mod imported and enabled in AzurLua before starting the game. First release: [`releases/kibo.detector-0.1.0.zip`](releases/kibo.detector-0.1.0.zip).
- Python 3.14 or newer on `PATH` (`python` or the Windows `py` launcher). The detector and map server use only Python's standard library; no `pip` packages are needed.
- A modern browser for the map. The terminal detector does not require a browser.
- Optional map: compatible local game map data under `assets/local/AzurPromiliaData/apc`. This folder is machine-local and excluded from sharing. Each user must obtain their own map data and import it as described in [Map data](#map-data).

## Setup

1. Download or clone this repository to any folder. Its name and drive can differ between PCs.
2. Confirm Python is installed: run `python --version` or `py -3 --version` and check it is 3.14+. If neither command works, install Python 3.14+ from [python.org](https://www.python.org/downloads/windows/) and enable **Add Python to PATH**.
3. Close the game. In PowerShell opened at the repository root, follow the install command in [`dependencies/README.md`](dependencies/README.md). It installs the included AzurLua package for your actual `AzurPromiliaJP.exe` into `dependencies/AzurLuaModLoader/`.
4. Double-click `Run-AzurLuaManager.cmd`. In the English manager, browse to `dependencies/AzurLuaModLoader/`, import `releases/kibo.detector-0.1.0.zip`, enable **Kibo Detector MVP**, and apply module changes.
5. Start Azur Promilia from its official launcher and enter the game world. The mod writes live state to `dependencies/AzurLuaModLoader/state/kibo.detector`.
6. Double-click `Run-KiboDetector.cmd` to confirm live Kibo appear in the terminal. To also open the map, use `Run-KiboAllInOne.cmd`. Map artwork and icons require your own local map assets; without them, the detector still works and the map has no game artwork.

If you install AzurLua elsewhere, copy [`config/paths.example.json`](config/paths.example.json) to `config/paths.json` and update `state_dir`. Set `asset_root` too if your map data is outside the default folder. Paths may be absolute or relative to this repository. `paths.json` is local-only and ignored by Git.

## How it works

The Lua mod reads the game's special-Kibo tip list and writes IDs and X/Y/Z coordinates to local text files. The Python CLI reads those files and reports new or missing Kibo. The optional local web page plots the reported X/Z coordinates on map data and shows Y as elevation. It does not find every Kibo in the world; it only shows Kibo exposed by the game's tip list.

## Map data

Map data is optional and is not included because it is extracted locally from game assets. Place compatible data under `assets/local/AzurPromiliaData/apc`, then generate/update the map bundle using the commands in [Map support](docs/MAP_SUPPORT.md). The map bundle stores references to local image files; the map server resolves them relative to the configured asset folder, so moving or renaming this repository does not require regenerating the bundle.

Without map data, the terminal detector still works. The map page can show markers over a plain background, but will not have the game map artwork or marker icons.

## Project layout

```text
cli/                         Terminal detector
config/                      Shareable defaults and per-PC path settings
dependencies/                Runtime dependency instructions; installed runtime is local-only
docs/                        Map page and project documentation
mod/kibo.detector/           Lua mod source
manager/simple-manager/      Lightweight English AzurLua manager
releases/                    Importable Lua mod packages
tools/                       Map server and maintenance utilities
assets/local/                Per-PC game map data (ignored; do not share)
references/                  Upstream and research material; not needed to run
Run-*.cmd                    Windows entry points
```

## Sharing

Share a GitHub clone/archive or the project files. Keep `assets/local/`, `config/paths.json`, and the installed files under `dependencies/AzurLuaModLoader/` out of the shared copy. Each recipient obtains and installs the JP-compatible AzurLua runtime into that dependency folder, imports and enables the mod for their own game, and supplies their own compatible map data if they want the map artwork. The repository itself can live anywhere and use any folder name.

## Troubleshooting

- **State folder not found:** create `config/paths.json` from the example and set the full path to `state/kibo.detector`. Confirm the game is running with the mod enabled.
- **No live data:** check AzurLua's runtime log and verify `heartbeat.txt` is updating in the state folder.
- **Map has no artwork:** check that map assets exist in the configured asset folder and follow [Map support](docs/MAP_SUPPORT.md).
- **Python not found:** install Python 3.14+ and enable the option to add it to `PATH`, or install the Python launcher.

See [`KIBO_DETECTOR.md`](KIBO_DETECTOR.md) for MVP scope and the docs directory for implementation notes.
