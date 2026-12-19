# AzurLua Simple Manager

A small, independent Windows UI for managing Lua mods in an existing AzurLua installation. It is a new utility in this project, not a fork or repackaging of AzurLua Mod Manager.

## Features

- Detects the configured modules in an AzurLua `mods` folder.
- Enables/disables modules by updating `settings.json` and `enabled.ini`.
- Imports a root-level `mod.ini` ZIP package into the modules folder.
- Shows runtime and per-module status from `status.json`.
- Opens the mods and logs folders.
- Saves the game and official launcher paths and launches the official launcher.
- English-only interface and messages; no extra dependencies or build step.

## Run

Double-click `Run-AzurLuaSimpleManager.cmd`, or run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\AzurLuaSimpleManager.ps1
```

Click **Browse...** and select the AzurLua installation folder (the folder containing `settings.json` and `mods`). Import a mod ZIP, check the module's Enabled box, and click **Apply Module Changes**. Restart the game for module changes to load.

The utility does not install, replace, patch, or rebuild the AzurLua runtime. It edits only the selected installation's `settings.json`, `enabled.ini`, and `mods` folder when the matching action is used. The runtime remains subject to its own compatibility and behavior.
