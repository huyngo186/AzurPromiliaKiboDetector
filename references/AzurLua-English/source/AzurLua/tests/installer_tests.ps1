param([Parameter(Mandatory=$true)][string]$PackageRoot)
$ErrorActionPreference='Stop'
$modProject=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$modTestRoot=Join-Path $modProject ('build\installer-tests-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $modTestRoot | Out-Null
$modPs=Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
$modCsc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$modFixtureSource=Join-Path $modTestRoot 'BusyClient.cs'
[IO.File]::WriteAllText($modFixtureSource,'class BusyClient { static void Main() { System.Threading.Thread.Sleep(30000); } }')
$modFixture=Join-Path $modTestRoot 'BusyClient.exe'
& $modCsc /nologo /target:winexe /platform:x64 ('/out:'+$modFixture) $modFixtureSource
if($LASTEXITCODE -ne 0){throw 'Installer fixture compilation failed.'}
function Require([bool]$Value,[string]$Message){if(-not $Value){throw $Message}}
function NewClient([string]$Case){
    $dir=Join-Path $modTestRoot ($Case+"\Global Client's path")
    [IO.Directory]::CreateDirectory($dir) | Out-Null
    $exe=Join-Path $dir 'GlobalClient.exe';[IO.File]::Copy($modFixture,$exe)
    [IO.File]::WriteAllText((Join-Path $dir 'GameAssembly.dll'),'fixture')
    return $exe
}
function Install([string]$Exe,[string]$Root,[string]$Package=$PackageRoot){
    $output=& $modPs -NoProfile -ExecutionPolicy Bypass -File (Join-Path $Package 'Install.ps1') -GameExe $Exe -InstallRoot $Root -NoUi -NoShortcut -NoLaunch 2>&1
    return [pscustomobject]@{code=$LASTEXITCODE;text=($output -join "`n")}
}
$modExe=NewClient 'normal';$modGameDir=Split-Path -Parent $modExe;$modRoot=Join-Path $modTestRoot 'runtime'
$modOldProxy=[byte[]](10,20,30,40);[IO.File]::WriteAllBytes((Join-Path $modGameDir 'xinput1_4.dll'),$modOldProxy)
$result=Install $modExe $modRoot;Require ($result.code -eq 0) $result.text
$settings=Get-Content -LiteralPath (Join-Path $modRoot 'settings.json') -Raw -Encoding UTF8 | ConvertFrom-Json
Require ($settings.Game -eq $modExe -and $settings.Launcher -eq '') 'Client path or optional launcher was not configured.'
Require ([IO.File]::ReadAllText((Join-Path $modGameDir 'azurlua-bootstrap.ini')).Contains($modRoot)) 'Adjacent bootstrap does not point to chosen runtime.'
$receipt=Get-Content -LiteralPath (Join-Path $modRoot 'install-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$proxyBackup=@($receipt.files | Where-Object path -eq (Join-Path $modGameDir 'xinput1_4.dll'))[0]
Require ([Convert]::ToBase64String([IO.File]::ReadAllBytes($proxyBackup.backup)) -eq [Convert]::ToBase64String($modOldProxy)) 'Existing XInput proxy was not backed up.'
Require (@(Get-ChildItem -LiteralPath (Join-Path $modRoot 'mods') -Force).Count -eq 0 -and @($settings.Enabled.psobject.Properties).Count -eq 0) 'Fresh install unexpectedly bundled or enabled mods.'
Write-Output 'PASS first install in arbitrary client path, external runtime, adjacent bootstrap and existing proxy backup (Windows PowerShell 5.1)'
$options=Join-Path $modRoot 'config\trial.party.ini';$optionsText="[options]`r`nhero_id=101003`r`nlevel=60`r`nrevision=keep`r`n";[IO.File]::WriteAllText($options,$optionsText,[Text.Encoding]::Unicode)
$loader=Join-Path $modRoot 'loader.ini';[IO.File]::WriteAllText($loader,"[loader]`r`ngraphics_library=C:\Existing\APMI.dll`r`n",[Text.Encoding]::Unicode)
[IO.File]::WriteAllText((Join-Path $modRoot 'enabled.ini'),"[mods]`r`ntrial.party=0`r`ncustom.mod=1`r`n",[Text.Encoding]::Unicode)
$custom=Join-Path $modRoot 'mods\custom.mod\main.lua';[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($custom)) | Out-Null;[IO.File]::WriteAllText($custom,'keep-custom')
$result=Install $modExe $modRoot;Require ($result.code -eq 0) $result.text
Require ([IO.File]::ReadAllText($options) -eq $optionsText) 'Upgrade overwrote character choices.'
Require ([IO.File]::ReadAllText($loader).Contains('C:\Existing\APMI.dll')) 'Upgrade overwrote graphics chain.'
$settings=Get-Content -LiteralPath (Join-Path $modRoot 'settings.json') -Raw -Encoding UTF8 | ConvertFrom-Json
Require (-not $settings.Enabled.'trial.party' -and $settings.Enabled.'custom.mod') 'Upgrade lost enabled states.'
Require ([IO.File]::ReadAllText($custom) -eq 'keep-custom') 'Upgrade altered another mod.'
Write-Output 'PASS upgrade preserves role options, custom mods, enabled states and existing graphics chain'
$busyExe=NewClient 'busy';$busyRoot=Join-Path $modTestRoot 'busy-runtime';$busy=Start-Process -FilePath $busyExe -WindowStyle Hidden -PassThru
try{$result=Install $busyExe $busyRoot;Require ($result.code -ne 0 -and $result.text.Contains('Exit the selected game')) $result.text;Require (-not (Test-Path -LiteralPath $busyRoot)) 'Busy-game rejection mutated runtime files.'}finally{if(-not $busy.HasExited){$busy.Kill();$busy.WaitForExit()}}
Write-Output 'PASS running selected client is rejected before writes'
$badPackage=Join-Path $modTestRoot 'tampered-package';Copy-Item -LiteralPath $PackageRoot -Destination $badPackage -Recurse
[IO.File]::WriteAllText((Join-Path $badPackage 'payload\AzurLuaHost.0.2.2.dll'),'tampered')
$badExe=NewClient 'tampered';$badRoot=Join-Path $modTestRoot 'tampered-runtime';$result=Install $badExe $badRoot $badPackage
Require ($result.code -ne 0 -and $result.text.Contains('integrity')) $result.text;Require (-not (Test-Path -LiteralPath $badRoot)) 'Integrity rejection mutated runtime.'
Write-Output 'PASS tampered payload rejected before writes'
$rollbackExe=NewClient 'rollback';$rollbackRoot=Join-Path $modTestRoot 'rollback-runtime'
[IO.Directory]::CreateDirectory((Join-Path $rollbackRoot 'Uninstall.exe')) | Out-Null
$sentinel=Join-Path $rollbackRoot 'AzurLuaHost.0.2.2.dll';[IO.File]::WriteAllText($sentinel,'previous-host')
$result=Install $rollbackExe $rollbackRoot
Require ($result.code -ne 0 -and $result.text.Contains('directory blocks')) $result.text
Require ([IO.File]::ReadAllText($sentinel) -eq 'previous-host') 'Rollback did not restore overwritten runtime.'
Require (-not [IO.File]::Exists((Join-Path $rollbackRoot 'AzurLuaModManager.exe'))) 'Rollback retained a newly copied manager.'
Require (-not [IO.File]::Exists((Join-Path (Split-Path -Parent $rollbackExe) 'xinput1_4.dll'))) 'Failed install left a game proxy.'
Write-Output 'PASS partial-copy failure rolls back overwritten and newly created files'
Write-Output ('Installer test evidence: '+$modTestRoot)
