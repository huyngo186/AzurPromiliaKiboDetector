# Runtime dependency

## Where to get AzurLua

The JP-compatible AzurLua 0.2.20-r1 package is included in this repository:

```text
dependencies/packages/AzurLua-0.2.20-r1/AzurLua-0.2.20-Setup.exe
dependencies/packages/AzurLua-0.2.20-r1/AzurLua-0.2.20-win-x64.zip
```

The Setup EXE is the easiest option. First close the game. Open PowerShell, change to the repository root (for example, `Set-Location 'D:\path\to\AzurPromiliaKiboDetector'`), replace the sample path below with the actual game client EXE (the file with `GameAssembly.dll` beside it), then run:

```powershell
$game = 'D:\path\to\AzurPromiliaJP.exe'
$runtime = Join-Path $PWD 'dependencies\AzurLuaModLoader'
& '.\dependencies\packages\AzurLua-0.2.20-r1\AzurLua-0.2.20-Setup.exe' --game-exe $game --install-root $runtime --no-shortcut --no-launch
```

Do not use the launcher EXE for `$game`. When installation finishes, double-click `Run-AzurLuaManager.cmd`, browse to `dependencies\AzurLuaModLoader`, import `releases/kibo.detector-0.1.0.zip`, enable **Kibo Detector MVP**, and apply module changes. Then start the game through its official launcher.

The installed runtime folder is intentionally ignored by Git. It contains per-PC game paths, settings, state files, logs, and installation backups, so it is not suitable as a shared dependency folder.

When sharing this repository, the included installer package can be shared; do not share the installed runtime folder. Each recipient installs AzurLua for their own game. If they choose another runtime location, set `state_dir` in `config/paths.json` to that install's `state/kibo.detector` folder.
