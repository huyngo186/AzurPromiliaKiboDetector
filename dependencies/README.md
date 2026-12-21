# AzurLua for development

The portable wizard handles installation. For a source checkout, use the bundled AzurLua 0.2.20-r1 installer on Windows x64 with PowerShell 5.1 and .NET Framework 4.x. Close the game and run these commands from the repository root, substituting your game client path.

```powershell
$game = 'D:\path\to\AzurPromiliaJP.exe'
$runtime = Join-Path $PWD 'dependencies\AzurLuaModLoader'
& '.\dependencies\packages\AzurLua-0.2.20-r1\AzurLua-0.2.20-Setup.exe' --game-exe $game --install-root $runtime --no-shortcut --no-launch
New-Item -ItemType Directory -Force -Path .\build | Out-Null
Compress-Archive -Path .\mod\kibo.detector\main.lua,.\mod\kibo.detector\mod.ini -DestinationPath .\build\module.zip -Force
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\manager\simple-manager\AzurLuaSimpleManager.ps1
```

In the manager, select `dependencies/AzurLuaModLoader`, import `build/module.zip` and enable **Kibo Detector MVP**. Apply the changes, then start the game through the official launcher.

The installed runtime contains local paths, logs and backups. Keep it on the machine where it was installed.
