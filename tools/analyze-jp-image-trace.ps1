$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Xml.Linq
$traceXml = if ($args.Count -gt 0) { $args[0] } else { 'tools/traces/jp-image-load-best-effort.xml' }
if (-not (Test-Path -LiteralPath $traceXml)) { throw "Trace XML not found: $traceXml" }

$terms = @('AzurPromiliaJP.exe','xinput1_3.dll','xinput1_4.dll','AzurLuaHost.0.2.2.dll','UnityPlayer.dll','GameAssembly.dll')
$needles = @{}
foreach ($term in $terms) {
    $needles[$term] = [BitConverter]::ToString([Text.Encoding]::Unicode.GetBytes($term)).Replace('-','')
}
$counts = @{}
foreach ($term in $terms) { $counts[$term] = 0 }

$reader = [Xml.XmlReader]::Create((Resolve-Path -LiteralPath $traceXml).Path)
try {
    while ($reader.Read()) {
        if ($reader.NodeType -ne [Xml.XmlNodeType]::Element -or $reader.LocalName -ne 'Event' -or $reader.Depth -ne 1) { continue }
        $event = [System.Xml.Linq.XElement]::ReadFrom($reader)
        $payload = $event.Descendants() | Where-Object { $_.Name.LocalName -eq 'BinaryEventData' } | Select-Object -First 1
        if (-not $payload -or -not $payload.Value) { continue }
        $hex = $payload.Value
        $hits = @()
        foreach ($term in $terms) {
            if ($hex.IndexOf($needles[$term], [StringComparison]::OrdinalIgnoreCase) -ge 0) {
                $hits += $term
                $counts[$term]++
            }
        }
        if ($hits.Count -eq 0) { continue }
        $system = $event.Descendants() | Where-Object { $_.Name.LocalName -eq 'System' } | Select-Object -First 1
        $execution = $system.Descendants() | Where-Object { $_.Name.LocalName -eq 'Execution' } | Select-Object -First 1
        $time = $system.Descendants() | Where-Object { $_.Name.LocalName -eq 'TimeCreated' } | Select-Object -First 1
        $opcode = $system.Descendants() | Where-Object { $_.Name.LocalName -eq 'Opcode' } | Select-Object -First 1
        $guid = $event.Descendants() | Where-Object { $_.Name.LocalName -eq 'EventGuid' } | Select-Object -First 1
        $processId = if ($execution) { $execution.Attribute('ProcessID').Value } else { '?' }
        $tid = if ($execution) { $execution.Attribute('ThreadID').Value } else { '?' }
        $stamp = if ($time) { $time.Attribute('SystemTime').Value } else { '?' }
        $op = if ($opcode) { $opcode.Value } else { '?' }
        $eventGuid = if ($guid) { $guid.Value } else { '?' }
        $bytes = [byte[]]::new([int]($hex.Length / 2))
        for ($i = 0; $i -lt $bytes.Length; $i++) { $bytes[$i] = [Convert]::ToByte($hex.Substring($i * 2, 2), 16) }
        $decoded = [Text.Encoding]::Unicode.GetString($bytes).Replace([char]0, ' ')
        $hints = [regex]::Matches($decoded, '[A-Za-z0-9_.:\\/ -]{4,}') | ForEach-Object { $_.Value.Trim() } | Where-Object { $_ -match '(?i)\\|\.dll|\.exe' } | Select-Object -Unique
        Write-Output ("time={0} pid={1} tid={2} opcode={3} guid={4} payload={5} strings={6}" -f $stamp,$processId,$tid,$op,$eventGuid,($hits -join ','),($hints -join ';'))
    }
} finally { $reader.Dispose() }

Write-Output '--- Matching payload event counts ---'
foreach ($term in $terms) { Write-Output ("{0}: {1}" -f $term,$counts[$term]) }
