$ErrorActionPreference = 'Stop'
$modBuildRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\build'))
$modTestRoot = Join-Path $modBuildRoot ('test-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $modTestRoot | Out-Null
$modFixture = Join-Path $modBuildRoot 'ProxyFixture.exe'
$modProxy = Join-Path $modBuildRoot 'xinput1_4.dll'
$modPayload = Join-Path $modBuildRoot 'TestPayload.dll'
foreach ($modCase in @('load','disabled','wrong-target','missing-payload','invalid-payload')) {
    $modCaseRoot = Join-Path $modTestRoot $modCase
    New-Item -ItemType Directory -Path $modCaseRoot | Out-Null
    $modIni = Join-Path $modCaseRoot 'test.ini'
    $modEnabled = if ($modCase -eq 'disabled') { 0 } else { 1 }
    $modGame = if ($modCase -eq 'wrong-target') { Join-Path $env:WINDIR 'System32\notepad.exe' } else { $modFixture }
    $modLibrary = if ($modCase -eq 'missing-payload') { Join-Path $modCaseRoot 'missing.dll' } elseif ($modCase -eq 'invalid-payload') { $modIni } else { $modPayload }
    @"
[Loader]
Enabled=$modEnabled
Game=$modGame
Library=$modLibrary
LogDirectory=$modCaseRoot
DelayMs=0
"@ | Set-Content -LiteralPath $modIni -Encoding Unicode
    $modOutput = & $modFixture $modProxy $modIni $modCaseRoot
    if ($LASTEXITCODE -ne 0) { throw "Fixture failed: $modCase ($LASTEXITCODE) $modOutput" }
    $modText = $modOutput -join "`n"
    $modExpected = switch ($modCase) {
        'load' { 'APMI_DLL_LOADED' }
        'disabled' { 'DISABLED' }
        'wrong-target' { 'TARGET_MISMATCH' }
        'missing-payload' { 'PAYLOAD_MISSING' }
        'invalid-payload' { 'APMI_LOAD_FAILED win32=193' }
    }
    if (-not $modText.Contains($modExpected)) { throw "Unexpected result: $modCase $modText" }
    if ($modCase -ne 'load' -and $modText.Contains('APMI_DLL_LOADED')) { throw 'Unexpected payload load in negative case' }
    Write-Output "PASS $modCase : $modExpected; 15 exports and system controller call verified."
}
$modPortableRoot=Join-Path $modTestRoot 'portable client'
New-Item -ItemType Directory -Path $modPortableRoot | Out-Null
$modPortableExe=Join-Path $modPortableRoot 'International Client.exe'
$modPortableProxy=Join-Path $modPortableRoot 'xinput1_4.dll'
Copy-Item -LiteralPath $modFixture -Destination $modPortableExe
Copy-Item -LiteralPath $modProxy -Destination $modPortableProxy
@"
[Loader]
Enabled=1
Game=$modPortableExe
Library=$modPayload
LogDirectory=$modPortableRoot
DelayMs=0
"@ | Set-Content -LiteralPath (Join-Path $modPortableRoot 'azurlua-bootstrap.ini') -Encoding Unicode
$modOutput=& $modPortableExe $modPortableProxy '-' $modPortableRoot
if($LASTEXITCODE -ne 0 -or -not (($modOutput -join "`n").Contains('APMI_DLL_LOADED'))){throw 'Adjacent bootstrap with a renamed international client failed.'}
Write-Output 'PASS adjacent bootstrap with arbitrary client EXE name and no environment override; 15 exports verified.'
Write-Output "Test evidence: $modTestRoot"
