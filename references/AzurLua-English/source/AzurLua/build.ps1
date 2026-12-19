$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$modVsWhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$modVsRoot = & $modVsWhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $modVsRoot) { throw 'Local Visual C++ x64 compiler is required.' }
$env:AZLUA_VCVARS = Join-Path $modVsRoot 'VC\Auxiliary\Build\vcvars64.bat'
New-Item -ItemType Directory -Path build,dist,dist\runtime,dist\mods -Force | Out-Null
Push-Location -LiteralPath $PSScriptRoot
try { & .\proxy\build.ps1 } finally { Pop-Location }
& .\native-build.cmd
if ($LASTEXITCODE -ne 0) { throw 'Native build failed.' }
$modLuaFiles = @(Get-ChildItem -LiteralPath runtime -Recurse -File -Filter '*.lua' | ForEach-Object { $_.FullName })
& .\build\luac.exe -p @modLuaFiles
if ($LASTEXITCODE -ne 0) { throw 'Lua syntax check failed.' }
$modCsc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$modReferences = @('/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
& $modCsc /nologo /utf8output /target:winexe /platform:x64 /optimize+ /out:dist\AzurLuaModManager.exe @modReferences manager\Core.cs manager\Program.cs manager\ManagerShell.cs manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs
if ($LASTEXITCODE -ne 0) { throw 'Manager build failed.' }
& $modCsc /nologo /utf8output /target:exe /platform:x64 /optimize+ /main:AzLua.LauncherBridge /out:dist\AzurLuaLauncherBridge.exe @modReferences manager\Core.cs manager\Program.cs manager\ManagerShell.cs manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs manager\LauncherBridge.cs
if ($LASTEXITCODE -ne 0) { throw 'Launcher bridge build failed.' }
& $modCsc /nologo /utf8output /target:winexe /platform:x64 /optimize+ /main:AzLua.NativeLauncherSetup /out:dist\AzurLuaLauncherSetup.exe @modReferences manager\Core.cs manager\NativeLauncherSetup.cs
if ($LASTEXITCODE -ne 0) { throw 'Native launcher setup build failed.' }
& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:ModUiTests /out:build\ModUiTests.exe @modReferences manager\Core.cs manager\Program.cs manager\ManagerShell.cs manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs tests\ModUiTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Mod configuration UI tests build failed.' }
& .\build\ModUiTests.exe (Join-Path $PSScriptRoot ('build\mod-ui-tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))) (Join-Path $PSScriptRoot 'docs\examples\config.ui.json')
if ($LASTEXITCODE -ne 0) { throw 'Mod configuration UI tests failed.' }
& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:ModCatalogTests /out:build\ModCatalogTests.exe @modReferences manager\Core.cs manager\ModUi.cs manager\ModCatalog.cs manager\ModUpdater.cs tests\ModCatalogTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Catalog tests build failed.' }
& .\build\ModCatalogTests.exe (Join-Path $PSScriptRoot ('build\catalog-tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss')))
if ($LASTEXITCODE -ne 0) { throw 'Catalog tests failed.' }
& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:ModUpdateTests /out:build\ModUpdateTests.exe @modReferences manager\Core.cs manager\ModUi.cs manager\ModCatalog.cs manager\ModUpdater.cs tests\ModUpdateTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Module update tests build failed.' }
& .\build\ModUpdateTests.exe (Join-Path $PSScriptRoot ('build\update-' + (Get-Date -Format 'yyyyMMdd-HHmmss')))
if ($LASTEXITCODE -ne 0) { throw 'Module update tests failed.' }
& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:ManagerShellTests /out:build\ManagerShellTests.exe @modReferences manager\Core.cs manager\Program.cs manager\ManagerShell.cs manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs tests\ManagerShellTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Manager hotkey tests build failed.' }
& .\build\ManagerShellTests.exe (Join-Path $PSScriptRoot ('build\hotkey-' + (Get-Date -Format 'yyyyMMdd-HHmmss')))
if ($LASTEXITCODE -ne 0) { throw 'Manager hotkey tests failed.' }

& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:CatalogUiTests /out:build\CatalogUiTests.exe @modReferences manager\Core.cs manager\ModUi.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs tests\CatalogUiTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Catalog UI tests build failed.' }
& .\build\CatalogUiTests.exe (Join-Path $PSScriptRoot ('build\catalog-ui-tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss')))
if ($LASTEXITCODE -ne 0) { throw 'Catalog UI tests failed.' }


& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:LauncherArgumentsTests /out:build\LauncherArgumentsTests.exe @modReferences manager\Core.cs manager\Program.cs manager\ManagerShell.cs manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs tests\LauncherArgumentsTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Launcher argument tests build failed.' }
& .\build\LauncherArgumentsTests.exe (Join-Path $PSScriptRoot ('build\launcher-args-tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss')))
if ($LASTEXITCODE -ne 0) { throw 'Launcher argument tests failed.' }
& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:LauncherAutoTests /out:build\LauncherAutoTests.exe @modReferences manager\Core.cs manager\Program.cs manager\ManagerShell.cs manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs tests\LauncherAutoTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Launcher auto-integration fixture build failed.' }



& $modCsc /nologo /utf8output /target:exe /platform:x64 /out:build\CoreTests.exe @modReferences manager\Core.cs tests\CoreTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Manager tests build failed.' }
& .\build\CoreTests.exe (Join-Path $PSScriptRoot ('build\manager-tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss')))
if ($LASTEXITCODE -ne 0) { throw 'Manager tests failed.' }
& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:RosterUiTests /out:build\RosterUiTests.exe @modReferences manager\Core.cs manager\Program.cs manager\ManagerShell.cs manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs tests\RosterUiTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Roster UI tests build failed.' }
& .\build\RosterUiTests.exe (Join-Path $PSScriptRoot ('build\roster-ui-tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss')))
if ($LASTEXITCODE -ne 0) { throw 'Roster UI tests failed.' }
& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:BuildUiTests /out:build\BuildUiTests.exe @modReferences manager\Core.cs manager\Program.cs manager\ManagerShell.cs manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs tests\BuildUiTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Build configuration UI tests build failed.' }
& .\build\BuildUiTests.exe (Join-Path $PSScriptRoot ('build\loadout-tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss')))
if ($LASTEXITCODE -ne 0) { throw 'Build configuration UI tests failed.' }
& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:WardrobeUiTests /out:build\WardrobeUiTests.exe @modReferences manager\Core.cs manager\Program.cs manager\ManagerShell.cs manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs tests\WardrobeUiTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Wardrobe UI tests build failed.' }
& .\build\WardrobeUiTests.exe (Join-Path $PSScriptRoot ('build\wardrobe-ui-tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss')))
if ($LASTEXITCODE -ne 0) { throw 'Wardrobe UI tests failed.' }
& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:UidUiTests /out:build\UidUiTests.exe @modReferences manager\Core.cs manager\Program.cs manager\ManagerShell.cs manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs tests\UidUiTests.cs
if ($LASTEXITCODE -ne 0) { throw 'UID UI tests build failed.' }
& .\build\UidUiTests.exe (Join-Path $PSScriptRoot ('build\uid-ui-tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss')))
if ($LASTEXITCODE -ne 0) { throw 'UID UI tests failed.' }
& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:FirstPersonUiTests /out:build\FirstPersonUiTests.exe @modReferences manager\Core.cs manager\Program.cs manager\ManagerShell.cs manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs tests\FirstPersonUiTests.cs
if ($LASTEXITCODE -ne 0) { throw 'First-person UI tests build failed.' }
& .\build\FirstPersonUiTests.exe (Join-Path $PSScriptRoot ('build\firstperson-ui-tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss')))
if ($LASTEXITCODE -ne 0) { throw 'First-person UI tests failed.' }
& $modCsc /nologo /utf8output /target:exe /platform:x64 /main:VehicleUiTests /out:build\VehicleUiTests.exe @modReferences manager\Core.cs manager\Program.cs manager\ManagerShell.cs manager\ModUi.cs manager\ModUiForm.cs manager\ModCatalog.cs manager\ModUpdater.cs manager\CatalogForm.cs tests\VehicleUiTests.cs
if ($LASTEXITCODE -ne 0) { throw 'Vehicle UI tests build failed.' }
& .\build\VehicleUiTests.exe (Join-Path $PSScriptRoot ('build\vehicle-ui-tests-' + (Get-Date -Format 'yyyyMMdd-HHmmss')))
if ($LASTEXITCODE -ne 0) { throw 'Vehicle UI tests failed.' }
python tests\runtime_tests.py
if ($LASTEXITCODE -ne 0) { throw 'Lua runtime tests failed.' }
Copy-Item -LiteralPath runtime\bootstrap.lua -Destination dist\runtime\bootstrap.lua -Force
# Modules are published separately, never copied into the loader distribution.
Copy-Item -LiteralPath README.md,LICENSE -Destination dist -Force
Copy-Item -LiteralPath docs\VALIDATION.md -Destination dist\VALIDATION.md -Force
