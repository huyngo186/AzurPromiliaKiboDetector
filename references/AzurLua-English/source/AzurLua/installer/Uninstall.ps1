#requires -Version 5.1
param([Parameter(Mandatory=$true)][string]$InstallRoot,[Parameter(Mandatory=$true)][string]$CatalogPath,[Parameter(Mandatory=$true)][string]$SelfHash,[switch]$NoUi)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
function FullPath([string]$Path){[IO.Path]::GetFullPath($Path).TrimEnd('\')}
function NoLinks([string]$Path){
    $walk=$Path
    while($walk){if(Test-Path -LiteralPath $walk){if(([IO.File]::GetAttributes($walk) -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw ('Linked uninstall path refused: '+$walk)}};$walk=[IO.Path]::GetDirectoryName($walk)}
}
function InRoot([string]$Root,[string]$Path){(FullPath $Path).StartsWith((FullPath $Root)+'\',[StringComparison]::OrdinalIgnoreCase)}
try{
    $InstallRoot=FullPath $InstallRoot;NoLinks $InstallRoot
    if(-not [IO.Path]::GetDirectoryName($InstallRoot)){throw 'A drive root cannot be uninstalled.'}
    $receiptPath=Join-Path $InstallRoot 'install-manifest.json';NoLinks $receiptPath
    $receipt=Get-Content -LiteralPath $receiptPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if($receipt.schema -ne 2 -or $receipt.product -ne 'AzurLua.ModManager' -or (FullPath $receipt.install_root) -ine $InstallRoot -or $receipt.install_id -notmatch '^[a-f0-9]{32}$'){throw 'A valid AzurLua ownership receipt is required. Update with the latest installer before uninstalling.'}
    $game=FullPath $receipt.game_exe;$gameDir=Split-Path -Parent $game
    if($InstallRoot -ieq $gameDir -or (InRoot $gameDir $InstallRoot)){throw 'Invalid runtime directory in receipt.'}
    foreach($p in @(Get-Process -Name ([IO.Path]::GetFileNameWithoutExtension($game)) -ErrorAction SilentlyContinue)){
        $path=$null;try{$path=$p.Path}catch{}
        if(-not $path -or (FullPath $path) -ieq $game){throw 'Exit the selected game before uninstalling.'}
    }
    foreach($p in @(Get-Process -Name AzurLuaModManager -ErrorAction SilentlyContinue)){
        $path=$null;try{$path=$p.Path}catch{}
        if($path -and (FullPath $path) -ieq (Join-Path $InstallRoot 'AzurLuaModManager.exe')){$p.CloseMainWindow() | Out-Null;if(-not $p.WaitForExit(3000)){throw 'Close the manager configuration window before uninstalling.'}}
    }
    $catalog=Get-Content -LiteralPath $CatalogPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $known=@{};foreach($item in $catalog.files){$known[$item.path.Replace('/','\')]=@($item.hashes)}
    $generated=@('settings.json','enabled.ini','loader.ini','config\trial.party.ini')
    $desktop=Join-Path ([Environment]::GetFolderPath('Desktop')) 'AzurLua Mod Manager.lnk'
    $seen=@{};$plan=New-Object 'System.Collections.Generic.List[object]'
    # Validate the entire receipt before touching even the first file.
    foreach($entry in $receipt.ownership){
        $target=FullPath $entry.path
        if($seen.ContainsKey($target)){throw 'Duplicate path in uninstall receipt.'};$seen[$target]=$true
        NoLinks $target
        if($entry.installed_sha256 -notmatch '^[a-f0-9]{64}$'){throw 'Missing installed SHA256 in ownership receipt.'}
        $allowed=$false
        if(InRoot $InstallRoot $target){
            $relative=$target.Substring($InstallRoot.Length+1)
            if($relative -eq 'Uninstall.exe'){$allowed=$entry.installed_sha256 -eq $SelfHash -or ($known.ContainsKey($relative) -and $known[$relative] -contains $entry.installed_sha256)}
            elseif($known.ContainsKey($relative)){$allowed=$known[$relative] -contains $entry.installed_sha256}
            elseif($generated -contains $relative){$allowed=$true}
        }elseif($target -ieq (Join-Path $gameDir 'xinput1_3.dll')){$allowed=$known['xinput1_3.dll'] -contains $entry.installed_sha256}
        elseif($target -ieq (Join-Path $gameDir 'xinput1_4.dll')){$allowed=$known['xinput1_4.dll'] -contains $entry.installed_sha256}
        elseif($target -ieq (Join-Path $gameDir 'azurlua-bootstrap.ini') -or $target -ieq $desktop){$allowed=$true}
        if(-not $allowed){throw ('Unrecognized ownership path or payload hash: '+$target)}
        $backup=$null;$backupHash=$null
        if($entry.original_existed){
            $backup=FullPath $entry.original_backup;$backupHash=$entry.original_sha256
            if(-not (InRoot (Join-Path $InstallRoot 'backups') $backup) -or [IO.Path]::GetFileName($backup) -notmatch '^file-\d{4}\.bak$' -or $backupHash -notmatch '^[a-f0-9]{64}$'){throw 'Invalid original backup record.'}
            NoLinks $backup
        }
        $plan.Add([pscustomobject]@{path=$target;expected=$entry.installed_sha256;backup=$backup;backup_hash=$backupHash})
    }
    if($plan.Count -eq 0){throw 'The uninstall receipt has no owned files.'}
    # Restore the launcher before removing the bridge it requires. Verify the helper first.
    # Let bounded automatic integration finish before changing/removing its helpers.
    foreach($p in @(Get-Process -Name AzurLuaLauncherSetup -ErrorAction SilentlyContinue)){
        $helperPath=$null;try{$helperPath=$p.Path}catch{}
        if(-not $helperPath -or (FullPath $helperPath) -ieq (Join-Path $InstallRoot 'AzurLuaLauncherSetup.exe')){
            if(-not $p.WaitForExit(5000)){throw 'Close the native launcher integration dialog before updating or uninstalling.'}
        }
    }
    $nativeReceipt=Join-Path $InstallRoot 'launcher\native-install.json'
    if(Test-Path -LiteralPath $nativeReceipt){
        NoLinks $nativeReceipt
        $nativeSetup=Join-Path $InstallRoot 'AzurLuaLauncherSetup.exe'
        $owned=@($plan | Where-Object path -EQ $nativeSetup)
        $nativeRecord=Get-Content -LiteralPath $nativeReceipt -Raw -Encoding UTF8 | ConvertFrom-Json
        $alreadyRestored=$false
        if($nativeRecord.target -and [IO.Path]::GetFileName($nativeRecord.target) -eq 'app.asar'){
            NoLinks $nativeRecord.target
            if([IO.File]::Exists($nativeRecord.target)){$alreadyRestored=(Get-FileHash -LiteralPath $nativeRecord.target -Algorithm SHA256).Hash -ieq '064b4527d62e0698003eb009ddaae0a400b07a25c350c1cc453343a31eb46cf5'}
        }
        if(-not $alreadyRestored){
            if($owned.Count -ne 1 -or -not [IO.File]::Exists($nativeSetup) -or (Get-FileHash -LiteralPath $nativeSetup -Algorithm SHA256).Hash -ine $owned[0].expected){throw 'Native launcher restore helper is missing or changed; integration files preserved.'}
            $nativeProcess=Start-Process -FilePath $nativeSetup -ArgumentList @('--remove',('"'+$InstallRoot+'"')) -WindowStyle Hidden -Wait -PassThru
            if($nativeProcess.ExitCode -ne 0){throw 'Exit the official launcher completely from its tray and retry uninstall. Native integration files were preserved.'}
        }
    }
    Add-Type -Path (Join-Path (Split-Path -Parent $CatalogPath) 'HashFileActions.cs')
    $results=New-Object 'System.Collections.Generic.List[object]';$preserved=0
    # Detach the game entry first. Uninstall.exe is processed last.
    $ordered=@($plan | Sort-Object @{Expression={if($_.path -ieq (Join-Path $gameDir 'xinput1_3.dll') -or $_.path -ieq (Join-Path $gameDir 'xinput1_4.dll')){0}elseif($_.path -ieq (Join-Path $InstallRoot 'Uninstall.exe')){2}else{1}}})
    foreach($item in $ordered){
        if($preserved -gt 0 -and $item.path -ieq (Join-Path $InstallRoot 'Uninstall.exe')){$results.Add([pscustomobject]@{path=$item.path;state='retained_for_retry'});continue}
        try{
            NoLinks $item.path;if($item.backup){NoLinks $item.backup}
            $state=[AzurLuaHashFiles]::Apply($item.path,$item.expected,$item.backup,$item.backup_hash)
            if($state -eq 'modified_preserved' -or $state -eq 'backup_hash_mismatch' -or $state -eq 'directory_preserved'){$preserved++}
            $results.Add([pscustomobject]@{path=$item.path;state=$state})
        }catch{$preserved++;$results.Add([pscustomobject]@{path=$item.path;state='preserved_error';message=$_.Exception.Message})}
    }
    $report=[ordered]@{schema=1;product='AzurLua.ModManager';install_id=$receipt.install_id;date=(Get-Date -Format o);preserved=$preserved;files=$results.ToArray();policy='Only known owned files with matching SHA256 are removed. Modified files, user data, original backups and this report are preserved.'}
    $reportPath=Join-Path $InstallRoot 'uninstall-report.json';NoLinks $reportPath
    if([IO.File]::Exists($reportPath)){
        $ownReport=$false
        try{$oldReport=Get-Content -LiteralPath $reportPath -Raw -Encoding UTF8 | ConvertFrom-Json;$ownReport=$oldReport.product -eq 'AzurLua.ModManager' -and $oldReport.install_id -eq $receipt.install_id}catch{}
        if(-not $ownReport){$reportPath=Join-Path $InstallRoot ('uninstall-report-'+[guid]::NewGuid().ToString('N')+'.json')}
    }
    [IO.File]::WriteAllText($reportPath,($report | ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
    foreach($relative in @('mods\trial.party','mods','runtime','licenses')){
        $dir=Join-Path $InstallRoot $relative
        if([IO.Directory]::Exists($dir)){NoLinks $dir;if(@([IO.Directory]::EnumerateFileSystemEntries($dir)).Count -eq 0){[IO.Directory]::Delete($dir,$false)}}
    }
    if($preserved){Write-Output ('UNINSTALL_PARTIAL: '+$preserved+' modified, locked or unverifiable files preserved. Report: '+$reportPath)}
    else{Write-Output ('UNINSTALL_COMPLETE. Verified original files restored. User data, backups and report retained at '+$InstallRoot)}
}catch{Write-Host ('Uninstall failed: '+$_.Exception.Message) -ForegroundColor Red;exit 1}
