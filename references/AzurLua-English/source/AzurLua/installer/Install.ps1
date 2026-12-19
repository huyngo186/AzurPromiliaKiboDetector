#requires -Version 5.1
param([string]$GameExe,[string]$InstallRoot,[switch]$NoUi,[switch]$NoShortcut,[switch]$NoLaunch)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
$modChanges=New-Object 'System.Collections.Generic.List[object]'
$modBackupRoot=$null
function FullPath([string]$Value){ [IO.Path]::GetFullPath($Value).TrimEnd('\') }
function SafePath([string]$Root,[string]$Relative){
    if([IO.Path]::IsPathRooted($Relative) -or $Relative.Contains(':')){throw 'Invalid package path.'}
    $prefix=(FullPath $Root)+'\';$target=[IO.Path]::GetFullPath((Join-Path $Root $Relative))
    if(-not $target.StartsWith($prefix,[StringComparison]::OrdinalIgnoreCase)){throw 'Package path escapes destination.'}
    return $target
}
function ProxyTarget([string]$Name){
    if($Name -notin @('xinput1_3.dll','xinput1_4.dll')){throw 'Unsupported proxy file.'}
    return Join-Path $modGameDir $Name
}
function NoLinks([string]$Path){
    $walk=$Path
    while($walk){
        if(Test-Path -LiteralPath $walk){if(([IO.File]::GetAttributes($walk) -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw ('Linked install paths are not supported: '+$walk)}}
        $walk=[IO.Path]::GetDirectoryName($walk)
    }
}
function BeforeWrite([string]$Path){
    NoLinks $Path
    $exists=[IO.File]::Exists($Path);$backup=Join-Path $modBackupRoot ('file-'+$modChanges.Count.ToString('D4')+'.bak')
    if(Test-Path -LiteralPath $Path -PathType Container){throw ('A directory blocks an installation file: '+$Path)}
    if($exists){[IO.File]::Copy($Path,$backup,$false)}
    $beforeHash=if($exists){(Get-FileHash -LiteralPath $backup -Algorithm SHA256).Hash.ToLowerInvariant()}else{$null}
    if($exists -and (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ine $beforeHash){throw 'A file changed while it was being backed up.'}
    $modChanges.Add([pscustomobject]@{path=$Path;existed=$exists;backup=$backup;before_sha256=$beforeHash})
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Path)) | Out-Null
}
function WriteText([string]$Path,[string]$Text,[Text.Encoding]$Encoding){BeforeWrite $Path;[IO.File]::WriteAllText($Path,$Text,$Encoding)}
function CopyPayload([string]$Source,[string]$Target){BeforeWrite $Target;[IO.File]::Copy($Source,$Target,$true)}
function CheckGameStopped([string]$Exe){
    $name=[IO.Path]::GetFileNameWithoutExtension($Exe)
    foreach($p in @(Get-Process -Name $name -ErrorAction SilentlyContinue)){
        $path=$null;try{$path=$p.Path}catch{}
        if(-not $path -or [string]::Equals((FullPath $path),$Exe,[StringComparison]::OrdinalIgnoreCase)){throw 'Exit the selected game before installing. Your current game session was not changed.'}
    }
}
function CheckX64([string]$Exe){
    $stream=[IO.File]::OpenRead($Exe);$reader=New-Object IO.BinaryReader($stream)
    try{
        if($stream.Length -lt 64 -or $reader.ReadUInt16() -ne 0x5a4d){throw 'The selected file is not a Windows executable.'}
        $stream.Position=60;$offset=$reader.ReadInt32()
        if($offset -lt 64 -or $offset -gt $stream.Length-6){throw 'Invalid game EXE header.'}
        $stream.Position=$offset
        if($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne 0x8664){throw 'AzurLua requires a Windows x64 game client.'}
    }finally{$reader.Dispose();$stream.Dispose()}
}
function ReadEnabled([string]$Path){
    $values=@{};$section=''
    if(Test-Path -LiteralPath $Path){foreach($raw in [IO.File]::ReadAllLines($Path)){
        $line=$raw.Trim();if($line.StartsWith('[')){$section=$line;continue}
        if($section -eq '[mods]' -and $line -match '^([a-z0-9][a-z0-9._-]{0,95})\s*=\s*([01])\s*$'){$values[$matches[1]]=$matches[2] -eq '1'}
    }}
    return ,$values
}
try {
    if(-not [Environment]::Is64BitProcess){throw 'Run Install.cmd using 64-bit Windows PowerShell.'}
    $modRelease=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'release.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    $modPayload=Join-Path $PSScriptRoot 'payload'
    if(-not [string]::Equals($env:WINDIR,$modRelease.windows_directory,[StringComparison]::OrdinalIgnoreCase)){throw 'This build requires Windows at the Windows directory recorded in release.json.'}
    foreach($file in $modRelease.files){
        $source=SafePath $modPayload $file.path
        if(-not [IO.File]::Exists($source) -or (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $file.sha256){throw ('Package integrity check failed: '+$file.path)}
    }
    if(-not $GameExe){
        if($NoUi){throw 'Pass -GameExe with the game client EXE path.'}
        Add-Type -AssemblyName System.Windows.Forms
        $picker=New-Object Windows.Forms.OpenFileDialog
        $picker.Title='AzurLua - Select AzurPromilia.exe'
        $picker.Filter='AzurPromilia.exe|AzurPromilia.exe|Game executable (*.exe)|*.exe';$picker.FileName='AzurPromilia.exe';$picker.CheckFileExists=$true
        try{if($picker.ShowDialog() -ne [Windows.Forms.DialogResult]::OK){exit 0};$GameExe=$picker.FileName}finally{$picker.Dispose()}
    }
    $GameExe=FullPath $GameExe;$modGameDir=[IO.Path]::GetDirectoryName($GameExe)
    if(-not [IO.File]::Exists($GameExe) -or [IO.Path]::GetExtension($GameExe) -ine '.exe'){throw 'Select an existing game client EXE.'}
    CheckX64 $GameExe
    if(-not [IO.File]::Exists((Join-Path $modGameDir 'GameAssembly.dll'))){throw 'GameAssembly.dll was not found beside this EXE. Select the Unity IL2CPP game client, rather than its launcher.'}
    CheckGameStopped $GameExe
    if(-not $InstallRoot){$InstallRoot=Join-Path ([IO.Path]::GetPathRoot($GameExe)) 'AzurLuaModLoader'}
    $InstallRoot=FullPath $InstallRoot
    if(-not [IO.Path]::GetDirectoryName($InstallRoot) -or $InstallRoot -ieq $modGameDir -or $InstallRoot.StartsWith($modGameDir+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'The runtime directory must be outside the game directory and cannot be a drive root.'}
    NoLinks $InstallRoot;NoLinks $GameExe
    $modSettingsFile=Join-Path $InstallRoot 'settings.json'
    $modSettings=if(Test-Path -LiteralPath $modSettingsFile){Get-Content -LiteralPath $modSettingsFile -Raw -Encoding UTF8 | ConvertFrom-Json}else{$null}
    $modKnownHashes=@{}
    $modCatalog=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'uninstall-catalog.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    foreach($entry in $modCatalog.files){$modKnownHashes[$entry.path.Replace('/','\')]=@($entry.hashes)}
    foreach($entry in $modRelease.files){$key=$entry.path.Replace('/','\');$modKnownHashes[$key]=@($modKnownHashes[$key])+@($entry.sha256)}
    $modAdoptKnown=$false
    if($modSettings -and $modSettings.Game -and $modSettings.RuntimeLibrary -and (FullPath $modSettings.Game) -ieq $GameExe){
        $oldRuntime=SafePath $InstallRoot $modSettings.RuntimeLibrary
        if($modKnownHashes.ContainsKey($modSettings.RuntimeLibrary) -and [IO.File]::Exists($oldRuntime)){
            NoLinks $oldRuntime;$modAdoptKnown=$modKnownHashes[$modSettings.RuntimeLibrary] -contains (Get-FileHash -LiteralPath $oldRuntime -Algorithm SHA256).Hash.ToLowerInvariant()
        }
    }
    $modEnabled=ReadEnabled (Join-Path $InstallRoot 'enabled.ini')
    if($modSettings -and $modSettings.Enabled){foreach($prop in $modSettings.Enabled.psobject.Properties){if(-not $modEnabled.ContainsKey($prop.Name)){$modEnabled[$prop.Name]=[bool]$prop.Value}}}
    $modPrevious=$null
    if(Test-Path -LiteralPath (Join-Path $InstallRoot 'install-manifest.json')){try{$modPrevious=Get-Content -LiteralPath (Join-Path $InstallRoot 'install-manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json}catch{Write-Warning 'Ownership receipt is damaged; looking for a valid installation backup.'}}
    if(-not $modPrevious -and [IO.Directory]::Exists((Join-Path $InstallRoot 'backups'))){
        NoLinks (Join-Path $InstallRoot 'backups')
        foreach($folder in @(Get-ChildItem -LiteralPath (Join-Path $InstallRoot 'backups') -Directory | Sort-Object LastWriteTimeUtc -Descending | Select-Object -First 64)){
            $record=Join-Path $folder.FullName 'rollback.json'
            if(-not [IO.File]::Exists($record)){continue}
            NoLinks $record
            try{$candidate=Get-Content -LiteralPath $record -Raw -Encoding UTF8 | ConvertFrom-Json}catch{continue}
            if($candidate.schema -eq 2 -and $candidate.product -eq 'AzurLua.ModManager' -and (FullPath $candidate.install_root) -ieq $InstallRoot -and (FullPath $candidate.game_exe) -ieq $GameExe){$modPrevious=$candidate;Write-Output 'Recovered ownership history from a valid installation backup.';break}
        }
    }
    if($modPrevious -and $modPrevious.game_exe -and $modPrevious.game_exe -ine $GameExe){throw 'This runtime directory already belongs to another game EXE. Use a separate -InstallRoot.'}
    $modPriorOwnership=@{};$modLegacyOriginals=@{}
    if($modPrevious -and $modPrevious.schema -eq 2){
        if($modPrevious.product -ne 'AzurLua.ModManager' -or (FullPath $modPrevious.install_root) -ine $InstallRoot){throw 'Invalid prior ownership receipt.'}
        foreach($entry in $modPrevious.ownership){$modPriorOwnership[(FullPath $entry.path)]=$entry}
    }elseif($modPrevious){
        # Follow older update receipts to the first original, rather than restoring
        # the previous AzurLua version during uninstall.
        $history=$modPrevious;$historySeen=@{}
        for($depth=0;$history -and $depth -lt 64;$depth++){
            foreach($entry in $history.files){
                $path=FullPath $entry.path
                if($path -ieq (Join-Path $InstallRoot 'install-manifest.json')){continue}
                $original=[pscustomobject]@{existed=[bool]$entry.existed;backup=$null;sha256=$null}
                if($entry.existed){
                    $b=FullPath $entry.backup
                    if(-not $b.StartsWith($InstallRoot+'\backups\',[StringComparison]::OrdinalIgnoreCase)){throw 'Legacy backup path is outside this runtime.'}
                    NoLinks $b
                    if(-not [IO.File]::Exists($b)){throw 'An original legacy backup is missing.'}
                    $original.backup=$b;$original.sha256=(Get-FileHash -LiteralPath $b -Algorithm SHA256).Hash.ToLowerInvariant()
                }
                $modLegacyOriginals[$path]=$original
            }
            $prior=@($history.files | Where-Object {$_.path -ieq (Join-Path $InstallRoot 'install-manifest.json')})
            if($prior.Count -ne 1 -or -not $prior[0].existed){break}
            $b=FullPath $prior[0].backup
            if(-not $b.StartsWith($InstallRoot+'\backups\',[StringComparison]::OrdinalIgnoreCase) -or $historySeen.ContainsKey($b)){throw 'Invalid legacy receipt chain.'}
            NoLinks $b;$historySeen[$b]=$true;$history=Get-Content -LiteralPath $b -Raw -Encoding UTF8 | ConvertFrom-Json
        }
        if($depth -ge 64){throw 'Legacy receipt history is too long.'}
    }
    # Read payload destinations before changing any files.
    foreach($file in $modRelease.files){
        if($file.scope -eq 'runtime'){$target=SafePath $InstallRoot $file.path}
        elseif($file.scope -eq 'proxy'){$target=ProxyTarget $file.path}
        else{throw 'Unsupported release file scope.'}
        NoLinks $target
    }
    # Close this runtime's manager gracefully; never terminate the game or manager.
    foreach($p in @(Get-Process -Name AzurLuaModManager -ErrorAction SilentlyContinue)){
        $managerPath=$null;try{$managerPath=$p.Path}catch{}
        if($managerPath -and (FullPath $managerPath) -ieq (Join-Path $InstallRoot 'AzurLuaModManager.exe')){
            $p.CloseMainWindow() | Out-Null
            if(-not $p.WaitForExit(3000)){throw 'Close the AzurLua manager and its configuration window, then run Install.cmd again.'}
        }
    }
    # Let bounded automatic integration finish before changing/removing its helpers.
    foreach($p in @(Get-Process -Name AzurLuaLauncherSetup -ErrorAction SilentlyContinue)){
        $helperPath=$null;try{$helperPath=$p.Path}catch{}
        if(-not $helperPath -or (FullPath $helperPath) -ieq (Join-Path $InstallRoot 'AzurLuaLauncherSetup.exe')){
            if(-not $p.WaitForExit(5000)){throw 'Close the native launcher integration dialog before updating or uninstalling.'}
        }
    }
    [IO.Directory]::CreateDirectory($InstallRoot) | Out-Null
    $modBackupRoot=Join-Path $InstallRoot ('backups\install-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[guid]::NewGuid().ToString('N').Substring(0,8))
    [IO.Directory]::CreateDirectory($modBackupRoot) | Out-Null
    foreach($file in $modRelease.files){
        $source=SafePath $modPayload $file.path
        $target=if($file.scope -eq 'proxy'){ProxyTarget $file.path}else{SafePath $InstallRoot $file.path}
        CopyPayload $source $target
        if((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -ne $file.sha256){throw ('Installed file verification failed: '+$file.path)}
    }
    $modRuntime=SafePath $InstallRoot $modRelease.runtime_library
    $modLoadEnabled=1
    $oldBootstrap=Join-Path $modGameDir 'azurlua-bootstrap.ini'
    if($modPrevious -and [IO.File]::Exists($oldBootstrap)){
        NoLinks $oldBootstrap
        $loaderSection=$false
        foreach($raw in [IO.File]::ReadAllLines($oldBootstrap)){
            $line=$raw.Trim()
            if($line.StartsWith('[')){$loaderSection=$line -ieq '[Loader]';continue}
            if($loaderSection -and $line -match '^Enabled\s*=\s*([01])\s*$'){$modLoadEnabled=[int]$matches[1]}
        }
    }
    $modBootstrap="[Loader]`r`nEnabled=$modLoadEnabled`r`nGame=$GameExe`r`nLibrary=$modRuntime`r`nLogDirectory=$InstallRoot\logs`r`nDelayMs=0`r`n"
    WriteText (Join-Path $modGameDir 'azurlua-bootstrap.ini') $modBootstrap ([Text.Encoding]::Unicode)
    $modLauncher=if($modSettings -and $modSettings.Launcher){$modSettings.Launcher}else{''}
    # Only inspect the selected game's adjacent install/version directories.
    if(-not $modLauncher){
        $gameParent=Split-Path -Parent $modGameDir
        $launcherCandidates=New-Object 'System.Collections.Generic.List[string]'
        $launcherCandidates.Add((Join-Path $gameParent 'launcher.exe'))
        foreach($folder in @(Get-ChildItem -LiteralPath $gameParent -Directory -ErrorAction SilentlyContinue | Where-Object {($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -eq 0} | Sort-Object Name -Descending | Select-Object -First 64)){$launcherCandidates.Add((Join-Path $folder.FullName 'launcher.exe'))}
        foreach($candidate in $launcherCandidates){
            $resource=Join-Path (Split-Path -Parent $candidate) 'resources\app.asar'
            if([IO.File]::Exists($candidate) -and [IO.File]::Exists($resource)){
                try{NoLinks $candidate;NoLinks $resource;if((Get-FileHash -LiteralPath $resource -Algorithm SHA256).Hash -ieq '064b4527d62e0698003eb009ddaae0a400b07a25c350c1cc453343a31eb46cf5'){$modLauncher=$candidate;break}}catch{Write-Warning 'A launcher candidate could not be verified; left unchanged.'}
            }
        }
    }
    $modNewSettings=[ordered]@{Game=$GameExe;Launcher=$modLauncher;RuntimeLibrary=$modRelease.runtime_library;Enabled=$modEnabled}
    WriteText $modSettingsFile ($modNewSettings | ConvertTo-Json -Depth 8) ([Text.UTF8Encoding]::new($false))
    $modEnabledText="[mods]`r`n";foreach($id in @($modEnabled.Keys | Sort-Object)){$modEnabledText+=$id+'='+[int]$modEnabled[$id]+"`r`n"}
    WriteText (Join-Path $InstallRoot 'enabled.ini') $modEnabledText ([Text.Encoding]::Unicode)
    $modLoaderIni=Join-Path $InstallRoot 'loader.ini'
    if(-not [IO.File]::Exists($modLoaderIni)){WriteText $modLoaderIni "[loader]`r`ngraphics_library=`r`n" ([Text.Encoding]::Unicode)}
    foreach($name in @('mods','config','logs','state')){[IO.Directory]::CreateDirectory((Join-Path $InstallRoot $name)) | Out-Null}
    if(-not $NoShortcut){
        $link=Join-Path ([Environment]::GetFolderPath('Desktop')) 'AzurLua Mod Manager.lnk';BeforeWrite $link
        $shell=New-Object -ComObject WScript.Shell;$shortcut=$shell.CreateShortcut($link)
        $shortcut.TargetPath=Join-Path $InstallRoot 'AzurLuaModManager.exe';$shortcut.WorkingDirectory=$InstallRoot;$shortcut.Description='AzurLua Mod Manager by horizon8964';$shortcut.Save()
    }
    $modReceiptPath=Join-Path $InstallRoot 'install-manifest.json';BeforeWrite $modReceiptPath
    $modOwnership=New-Object 'System.Collections.Generic.List[object]'
    foreach($change in $modChanges){
        if($change.path -ieq $modReceiptPath){continue}
        $originalExisted=$change.existed;$originalBackup=$change.backup;$originalHash=$change.before_sha256
        if($modPriorOwnership.ContainsKey($change.path) -and $change.before_sha256 -eq $modPriorOwnership[$change.path].installed_sha256){
            $old=$modPriorOwnership[$change.path];$originalExisted=[bool]$old.original_existed;$originalBackup=$old.original_backup;$originalHash=$old.original_sha256
        }elseif($modLegacyOriginals.ContainsKey($change.path)){
            $old=$modLegacyOriginals[$change.path];$originalExisted=$old.existed;$originalBackup=$old.backup;$originalHash=$old.sha256
        }
        if($modAdoptKnown -and $originalExisted){
            $key=$null
            if($change.path.StartsWith($InstallRoot+'\',[StringComparison]::OrdinalIgnoreCase)){$key=$change.path.Substring($InstallRoot.Length+1)}
            elseif($change.path -ieq (Join-Path $modGameDir 'xinput1_3.dll')){$key='xinput1_3.dll'}
            elseif($change.path -ieq (Join-Path $modGameDir 'xinput1_4.dll')){$key='xinput1_4.dll'}
            # A verified older AzurLua payload is superseded, not an original
            # third-party file to bring back after uninstalling.
            if($key -and $modKnownHashes.ContainsKey($key) -and $modKnownHashes[$key] -contains $originalHash){$originalExisted=$false;$originalBackup=$null;$originalHash=$null}
        }
        $modOwnership.Add([pscustomobject]@{path=$change.path;installed_sha256=(Get-FileHash -LiteralPath $change.path -Algorithm SHA256).Hash.ToLowerInvariant();original_existed=$originalExisted;original_backup=$(if($originalExisted){$originalBackup}else{$null});original_sha256=$(if($originalExisted){$originalHash}else{$null})})
    }
    # Preserve originals for files no longer shipped by an updated release.
    foreach($old in $modPriorOwnership.Values){if(-not @($modOwnership | Where-Object path -EQ $old.path).Count){$modOwnership.Add($old)}}
    $modInstallId=if($modPrevious -and $modPrevious.install_id){$modPrevious.install_id}else{[guid]::NewGuid().ToString('N')}
    $modReceipt=[ordered]@{schema=2;product='AzurLua.ModManager';install_id=$modInstallId;version=$modRelease.version;author=$modRelease.author;installed=(Get-Date -Format o);game_exe=$GameExe;install_root=$InstallRoot;runtime_library=$modRelease.runtime_library;backup_directory=$modBackupRoot;files=$modChanges.ToArray();ownership=$modOwnership.ToArray()}
    # Include the previous receipt in the rollback inventory.
    [IO.File]::WriteAllText((Join-Path $modBackupRoot 'rollback.json'),($modReceipt | ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
    [IO.File]::WriteAllText($modReceiptPath,($modReceipt | ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
    Write-Output ('Installed AzurLua '+$modRelease.version+' by '+$modRelease.author+' at '+$InstallRoot)
    Write-Output ('Game EXE: '+$GameExe);Write-Output ('Backups: '+$modBackupRoot)
    # Commit loader installation first. Native integration has its own verified backup/receipt.
    if($modLauncher -and [IO.File]::Exists($modLauncher)){
        try{
            $pending=Join-Path $InstallRoot 'launcher\auto-pending.json';NoLinks $pending
            $autoState=[ordered]@{product='AzurLua.AutoLauncher';launcher=$modLauncher}
            if(-not [IO.File]::Exists($pending)){[IO.File]::WriteAllText($pending,($autoState | ConvertTo-Json),[Text.UTF8Encoding]::new($false))}
            $storedAuto=Get-Content -LiteralPath $pending -Raw -Encoding UTF8 | ConvertFrom-Json
            if($storedAuto.product -ne 'AzurLua.AutoLauncher' -or $storedAuto.launcher -ine $modLauncher){throw 'Existing unrelated automatic-integration state was preserved.'}
            $integration=Start-Process -FilePath (Join-Path $InstallRoot 'AzurLuaLauncherSetup.exe') -ArgumentList @('--install',('"'+$InstallRoot+'"'),('"'+$modLauncher+'"')) -WindowStyle Hidden -Wait -PassThru
            if($integration.ExitCode -eq 0){Remove-Item -LiteralPath $pending;Write-Output 'NATIVE_LAUNCHER_CONNECTED'}
            elseif($integration.ExitCode -eq 2){Write-Output 'NATIVE_LAUNCHER_PENDING: manager will retry after the official launcher exits.'}
            else{Write-Warning 'Native launcher integration could not complete; use the manager to review compatibility and retry.'}
        }catch{Write-Warning ('Loader installed; native integration pending: '+$_.Exception.Message)}
    }
    if(-not $NoLaunch){try{Start-Process -FilePath (Join-Path $InstallRoot 'AzurLuaModManager.exe') -WindowStyle Normal}catch{Write-Warning ('Installation completed. Open the manager manually: '+$_.Exception.Message)}}
    if(-not $NoUi){Add-Type -AssemblyName System.Windows.Forms;[Windows.Forms.MessageBox]::Show("AzurLua installation completed.`r`nStart the game normally, enter the open world, then use the manager.`r`n`r`nAuthor: horizon8964",'AzurLua Installer') | Out-Null}
} catch {
    $modFailure=$_.Exception.Message
    for($i=$modChanges.Count-1;$i -ge 0;$i--){
        $entry=$modChanges[$i]
        try{if($entry.existed){[IO.File]::Copy($entry.backup,$entry.path,$true)}elseif([IO.File]::Exists($entry.path)){[IO.File]::Delete($entry.path)}}catch{Write-Warning ('Could not restore '+$entry.path+'; backup: '+$entry.backup)}
    }
    Write-Host ('Installation failed: '+$modFailure) -ForegroundColor Red
    if(-not $NoUi){Add-Type -AssemblyName System.Windows.Forms;[Windows.Forms.MessageBox]::Show($modFailure,'AzurLua Installer') | Out-Null}
    exit 1
}
