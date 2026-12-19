param([string]$Version='0.2.19',[string]$OutputDirectory)
$ErrorActionPreference='Stop'
$modProject=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if(-not $OutputDirectory){$OutputDirectory=Join-Path $modProject ('release\GitHub-v'+$Version)}
$OutputDirectory=[IO.Path]::GetFullPath($OutputDirectory)
$modArchive=Join-Path $OutputDirectory ('AzurLua-'+$Version+'-win-x64.zip')
$modSetup=Join-Path $OutputDirectory ('AzurLua-'+$Version+'-Setup.exe')
if((Test-Path -LiteralPath $modArchive) -or (Test-Path -LiteralPath $modSetup)){throw 'Release artifacts already exist. Use a new version or a fresh output directory.'}
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
$modStageParent=Join-Path $modProject ('build\release-'+[guid]::NewGuid().ToString('N'))
$modStage=Join-Path $modStageParent ('AzurLua-'+$Version)
$modPayload=Join-Path $modStage 'payload'
[IO.Directory]::CreateDirectory($modPayload) | Out-Null
foreach($name in @('Install.cmd','Install.ps1','Uninstall.ps1','HashFileActions.cs','README.md')){Copy-Item -LiteralPath (Join-Path $modProject ('installer\'+$name)) -Destination (Join-Path $modStage $name)}
$modRuntimeName='AzurLuaHost.0.2.2.dll'
Copy-Item -LiteralPath (Join-Path $modProject 'dist\AzurLuaHost.dll') -Destination (Join-Path $modPayload $modRuntimeName)
foreach($name in @('AzurLuaModManager.exe','README.md','VALIDATION.md','LICENSE')){Copy-Item -LiteralPath (Join-Path $modProject ('dist\'+$name)) -Destination (Join-Path $modPayload $name)}
foreach($name in @('AzurLuaLauncherBridge.exe','AzurLuaLauncherSetup.exe')){Copy-Item -LiteralPath (Join-Path $modProject ('dist\'+$name)) -Destination (Join-Path $modPayload $name)}
[IO.Directory]::CreateDirectory((Join-Path $modPayload 'catalog')) | Out-Null
Copy-Item -LiteralPath (Join-Path $modProject 'catalog\mods.json') -Destination (Join-Path $modPayload 'catalog\mods.json')
[IO.Directory]::CreateDirectory((Join-Path $modPayload 'launcher')) | Out-Null
Copy-Item -LiteralPath (Join-Path $modProject 'launcher\integration.js') -Destination (Join-Path $modPayload 'launcher\integration.js')
[IO.Directory]::CreateDirectory((Join-Path $modPayload 'runtime')) | Out-Null
Copy-Item -LiteralPath (Join-Path $modProject 'runtime\bootstrap.lua') -Destination (Join-Path $modPayload 'runtime\bootstrap.lua')
[IO.Directory]::CreateDirectory((Join-Path $modPayload 'mods')) | Out-Null
# No bundled modules: import standalone module ZIPs in the manager.
[IO.Directory]::CreateDirectory((Join-Path $modPayload 'licenses')) | Out-Null
Copy-Item -LiteralPath (Join-Path $modProject 'vendor\lua\LICENSE') -Destination (Join-Path $modPayload 'licenses\Lua.txt')
Copy-Item -LiteralPath (Join-Path $modProject 'vendor\minhook\LICENSE.txt') -Destination (Join-Path $modPayload 'licenses\MinHook.txt')
Copy-Item -LiteralPath (Join-Path $modProject 'proxy\build\xinput1_3.dll') -Destination (Join-Path $modPayload 'xinput1_3.dll')
Copy-Item -LiteralPath (Join-Path $modProject 'proxy\build\xinput1_4.dll') -Destination (Join-Path $modPayload 'xinput1_4.dll')
$modKnown=@{}
function AddKnown([string]$Name,[string]$Hash){if(-not $modKnown.ContainsKey($Name)){$modKnown[$Name]=New-Object 'System.Collections.Generic.HashSet[string]'};$modKnown[$Name].Add($Hash.ToLowerInvariant()) | Out-Null}
foreach($f in @(Get-ChildItem -LiteralPath $modPayload -Recurse -File)){AddKnown ($f.FullName.Substring($modPayload.Length+1).Replace('\','/')) ((Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash)}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$modHistory=Get-Content -LiteralPath (Join-Path $modProject 'installer\known-files.json') -Raw -Encoding UTF8 | ConvertFrom-Json
foreach($entry in $modHistory.files){foreach($hash in $entry.hashes){AddKnown $entry.path $hash}}
$modCatalog=[ordered]@{schema=1;product='AzurLua.ModManager';files=@($modKnown.Keys | Sort-Object | ForEach-Object {[ordered]@{path=$_;hashes=@($modKnown[$_])}})}
$modCatalogPath=Join-Path $modStage 'uninstall-catalog.json'
[IO.File]::WriteAllText($modCatalogPath,($modCatalog | ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
$modCsc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$modReferences=@('/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
& $modCsc /nologo /utf8output /target:winexe /platform:x64 /optimize+ /define:UNINSTALL_ONLY ('/out:'+(Join-Path $modPayload 'Uninstall.exe')) ('/resource:'+(Join-Path $modStage 'Uninstall.ps1')+',AzurLua.Uninstall.ps1') ('/resource:'+(Join-Path $modStage 'HashFileActions.cs')+',AzurLua.HashFileActions.cs') ('/resource:'+$modCatalogPath+',AzurLua.uninstall-catalog.json') @modReferences (Join-Path $modProject 'installer\Setup.cs')
if($LASTEXITCODE -ne 0){throw 'Installed uninstaller build failed.'}
$modFiles=@(Get-ChildItem -LiteralPath $modPayload -Recurse -File | Sort-Object FullName | ForEach-Object {
    $relative=$_.FullName.Substring($modPayload.Length+1).Replace('\','/')
    [ordered]@{path=$relative;scope=$(if($relative -in @('xinput1_3.dll','xinput1_4.dll')){'proxy'}else{'runtime'});sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()}
})
$modManifest=[ordered]@{schema=1;version=$Version;author='horizon8964';bundled_mods=@();runtime_library=$modRuntimeName;windows_directory=$env:WINDIR;files=$modFiles}
[IO.File]::WriteAllText((Join-Path $modStage 'release.json'),($modManifest | ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
[IO.Directory]::CreateDirectory((Join-Path $modProject 'release')) | Out-Null
Compress-Archive -LiteralPath $modStage -DestinationPath $modArchive -CompressionLevel Optimal -Force
$modCsc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $modCsc /nologo /utf8output /target:winexe /platform:x64 /optimize+ ('/out:'+$modSetup) ('/resource:'+$modArchive+',AzurLua.Release.zip') /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll (Join-Path $modProject 'installer\Setup.cs')
if($LASTEXITCODE -ne 0){throw 'Single EXE installer build failed.'}
Write-Output ('RELEASE_ROOT='+$modStage)
Write-Output ('RELEASE_ZIP='+$modArchive)
Write-Output ('RELEASE_SETUP='+$modSetup)
