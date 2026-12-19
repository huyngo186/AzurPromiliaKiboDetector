$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$modVsWhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$modVsRoot = & $modVsWhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $modVsRoot) { throw 'Local Visual C++ x64 compiler is required.' }
$env:APMI_VCVARS = Join-Path $modVsRoot 'VC\Auxiliary\Build\vcvars64.bat'
New-Item -ItemType Directory -Path build -Force | Out-Null
# Generate matching system forwarders for both XInput versions without an
# external Python dependency. This also handles a Windows directory outside C:\Windows.
function Read-U16([byte[]]$Bytes,[int]$Offset){[BitConverter]::ToUInt16($Bytes,$Offset)}
function Read-U32([byte[]]$Bytes,[int]$Offset){[BitConverter]::ToUInt32($Bytes,$Offset)}
function Get-PeExports([string]$Path){
    $bytes=[IO.File]::ReadAllBytes($Path);$pe=[int](Read-U32 $bytes 0x3c)
    $sectionCount=Read-U16 $bytes ($pe+6);$optionalSize=Read-U16 $bytes ($pe+20);$optional=$pe+24
    $magic=Read-U16 $bytes $optional
    if($magic -eq 0x20b){$directory=$optional+112}elseif($magic -eq 0x10b){$directory=$optional+96}else{throw "Unknown PE format: $Path"}
    $exportRva=Read-U32 $bytes $directory;if(-not $exportRva){throw "Missing export table: $Path"}
    $sections=@();$table=$optional+$optionalSize
    for($i=0;$i -lt $sectionCount;$i++){
        $offset=$table+40*$i
        $sections += [pscustomobject]@{VirtualSize=(Read-U32 $bytes ($offset+8));VirtualAddress=(Read-U32 $bytes ($offset+12));RawSize=(Read-U32 $bytes ($offset+16));RawPointer=(Read-U32 $bytes ($offset+20))}
    }
    $rvaToOffset={param([uint32]$Rva) foreach($section in $sections){$extent=[Math]::Max([double]$section.VirtualSize,[double]$section.RawSize);if($Rva -ge $section.VirtualAddress -and $Rva -lt ($section.VirtualAddress+$extent)){return [int]($section.RawPointer+$Rva-$section.VirtualAddress)}};[int]$Rva}
    $export=& $rvaToOffset $exportRva
    $ordinalBase=Read-U32 $bytes ($export+16);$functionCount=Read-U32 $bytes ($export+20);$nameCount=Read-U32 $bytes ($export+24)
    $functions=& $rvaToOffset (Read-U32 $bytes ($export+28));$names=& $rvaToOffset (Read-U32 $bytes ($export+32));$nameOrdinals=& $rvaToOffset (Read-U32 $bytes ($export+36))
    $byOrdinal=@{}
    for($i=0;$i -lt $functionCount;$i++){if((Read-U32 $bytes ($functions+4*$i)) -ne 0){$byOrdinal[[int]($ordinalBase+$i)]=New-Object 'System.Collections.Generic.List[string]'}}
    for($i=0;$i -lt $nameCount;$i++){
        $nameOffset=& $rvaToOffset (Read-U32 $bytes ($names+4*$i));$end=$nameOffset
        while($bytes[$end] -ne 0){$end++}
        $name=[Text.Encoding]::ASCII.GetString($bytes,$nameOffset,$end-$nameOffset);$ordinal=[int]($ordinalBase+(Read-U16 $bytes ($nameOrdinals+2*$i)))
        if(-not $byOrdinal.ContainsKey($ordinal)){$byOrdinal[$ordinal]=New-Object 'System.Collections.Generic.List[string]'}
        $byOrdinal[$ordinal].Add($name)
    }
    foreach($ordinal in ($byOrdinal.Keys | Sort-Object {[int]$_})){$labels=$byOrdinal[$ordinal];if($labels.Count -eq 0){$labels.Add("#$ordinal")};[pscustomobject]@{Ordinal=[int]$ordinal;Names=($labels -join '|')}}
}
$modSystemDirectory=Join-Path $env:WINDIR 'System32'
foreach($version in @('1_3','1_4')){
    $dllName='XInput'+$version+'.dll';$systemDll=Join-Path $modSystemDirectory $dllName
    $target=Join-Path $modSystemDirectory ('XInput'+$version);$lines=New-Object 'System.Collections.Generic.List[string]'
    $lines.Add("// Generated from the installed Windows $dllName export table.")
    foreach($entry in @(Get-PeExports $systemDll)){
        foreach($name in $entry.Names.Split('|')){
            if($name.StartsWith('#')){$export='/export:APMI_Ordinal'+$entry.Ordinal+'='+$target+'.#'+$entry.Ordinal+',@'+$entry.Ordinal+',NONAME'}
            else{$export='/export:'+$name+'='+$target+'.'+$name+',@'+$entry.Ordinal}
            $lines.Add('#pragma comment(linker, "'+$export.Replace('\','\\')+'")')
        }
    }
    [IO.File]::WriteAllLines((Join-Path $PSScriptRoot ('build\xinput'+$version+'_forwarders.h')),$lines,[Text.Encoding]::ASCII)
}
& .\native-build.cmd
if ($LASTEXITCODE -ne 0) { throw 'Native build failed.' }
