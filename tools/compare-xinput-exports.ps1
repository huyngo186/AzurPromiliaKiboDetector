$ErrorActionPreference = 'Stop'

function Read-U16([byte[]]$Bytes, [int]$Offset) { [BitConverter]::ToUInt16($Bytes, $Offset) }
function Read-U32([byte[]]$Bytes, [int]$Offset) { [BitConverter]::ToUInt32($Bytes, $Offset) }

function Get-PeExports([string]$Path) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    $pe = [int](Read-U32 $bytes 0x3c)
    $sectionsCount = Read-U16 $bytes ($pe + 6)
    $optionalSize = Read-U16 $bytes ($pe + 20)
    $optional = $pe + 24
    $magic = Read-U16 $bytes $optional
    if ($magic -eq 0x20b) { $directoryOffset = $optional + 112 }
    elseif ($magic -eq 0x10b) { $directoryOffset = $optional + 96 }
    else { throw "Unknown PE optional-header format: $Path" }
    $exportRva = Read-U32 $bytes $directoryOffset
    if (-not $exportRva) { throw "No PE export table: $Path" }

    $sections = @()
    $sectionTable = $optional + $optionalSize
    for ($i = 0; $i -lt $sectionsCount; $i++) {
        $base = $sectionTable + 40 * $i
        $sections += [pscustomobject]@{
            VirtualSize = Read-U32 $bytes ($base + 8)
            VirtualAddress = Read-U32 $bytes ($base + 12)
            RawSize = Read-U32 $bytes ($base + 16)
            RawPointer = Read-U32 $bytes ($base + 20)
        }
    }
    $rvaToOffset = {
        param([uint32]$Rva)
        foreach ($section in $sections) {
            $extent = [Math]::Max([double]$section.VirtualSize, [double]$section.RawSize)
            if ($Rva -ge $section.VirtualAddress -and $Rva -lt ($section.VirtualAddress + $extent)) {
                return [int]($section.RawPointer + $Rva - $section.VirtualAddress)
            }
        }
        return [int]$Rva
    }
    $export = & $rvaToOffset $exportRva
    $ordinalBase = Read-U32 $bytes ($export + 16)
    $functionCount = Read-U32 $bytes ($export + 20)
    $nameCount = Read-U32 $bytes ($export + 24)
    $functions = & $rvaToOffset (Read-U32 $bytes ($export + 28))
    $names = & $rvaToOffset (Read-U32 $bytes ($export + 32))
    $nameOrdinals = & $rvaToOffset (Read-U32 $bytes ($export + 36))
    $byOrdinal = @{}

    for ($i = 0; $i -lt $functionCount; $i++) {
        $functionRva = Read-U32 $bytes ($functions + 4 * $i)
        if ($functionRva) { $byOrdinal[[int]($ordinalBase + $i)] = [Collections.Generic.List[string]]::new() }
    }
    for ($i = 0; $i -lt $nameCount; $i++) {
        $nameOffset = & $rvaToOffset (Read-U32 $bytes ($names + 4 * $i))
        $end = $nameOffset
        while ($bytes[$end] -ne 0) { $end++ }
        $name = [Text.Encoding]::ASCII.GetString($bytes, $nameOffset, $end - $nameOffset)
        $ordinalIndex = Read-U16 $bytes ($nameOrdinals + 2 * $i)
        $ordinal = [int]($ordinalBase + $ordinalIndex)
        if (-not $byOrdinal.ContainsKey($ordinal)) { $byOrdinal[$ordinal] = [Collections.Generic.List[string]]::new() }
        $byOrdinal[$ordinal].Add($name)
    }
    foreach ($ordinal in ($byOrdinal.Keys | Sort-Object {[int]$_})) {
        $labels = $byOrdinal[$ordinal]
        if ($labels.Count -eq 0) { $labels.Add("#$ordinal") }
        [pscustomobject]@{ Ordinal = [int]$ordinal; Names = ($labels -join '|') }
    }
}

$system = Join-Path $env:WINDIR 'System32'
$files = [ordered]@{
    'Installed game-directory proxy xinput1_4.dll' = 'D:\games\YostarGames\AZUPRO_JP\xinput1_4.dll'
    'Built proxy xinput1_3.dll' = Join-Path $PSScriptRoot '..\references\AzurLua-English\source\AzurLua\proxy\build\xinput1_3.dll'
    'Built proxy xinput1_4.dll' = Join-Path $PSScriptRoot '..\references\AzurLua-English\source\AzurLua\proxy\build\xinput1_4.dll'
    'System XInput 1.4' = Join-Path $system 'xinput1_4.dll'
    'System XInput 1.3' = Join-Path $system 'xinput1_3.dll'
}
$exports = @{}
foreach ($label in $files.Keys) {
    $path = $files[$label]
    if (-not (Test-Path -LiteralPath $path)) { Write-Output "$label : missing ($path)"; continue }
    $entries = @(Get-PeExports $path)
    $exports[$label] = $entries
    Write-Output ("{0}: {1} exports | {2}" -f $label,$entries.Count,$path)
    $entries | ForEach-Object { Write-Output ("  @{0} {1}" -f $_.Ordinal,$_.Names) }
}

foreach ($version in @('1_3','1_4')) {
    $proxyLabel = "Built proxy xinput$version.dll"
    $systemLabel = "System XInput $($version.Replace('_','.'))"
    if ($exports.ContainsKey($proxyLabel) -and $exports.ContainsKey($systemLabel)) {
        $proxyMap = @($exports[$proxyLabel] | ForEach-Object { '{0}:{1}' -f $_.Ordinal,$_.Names })
        $systemMap = @($exports[$systemLabel] | ForEach-Object { '{0}:{1}' -f $_.Ordinal,$_.Names })
        $difference = @(Compare-Object $proxyMap $systemMap)
        Write-Output ("Proxy-vs-XInput$($version.Replace('_','.')) export table identical: {0}" -f ($difference.Count -eq 0))
        if ($difference.Count) { $difference | ForEach-Object { Write-Output ("  {0} {1}" -f $_.SideIndicator,$_.InputObject) } }
    }
}
