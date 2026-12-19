$ErrorActionPreference = 'Stop'
$modSource = Join-Path $PSScriptRoot 'source\AzurLua'
$modOutput = Join-Path $PSScriptRoot 'dist'
$modCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $modCompiler)) { throw '64-bit .NET Framework C# compiler was not found.' }
New-Item -ItemType Directory -Path $modOutput -Force | Out-Null
Push-Location -LiteralPath $modSource
try {
    $modReferences = @('/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
    $modSources = @('manager\Core.cs','manager\Program.cs','manager\ManagerShell.cs','manager\ModUi.cs','manager\ModUiForm.cs','manager\ModCatalog.cs','manager\ModUpdater.cs','manager\CatalogForm.cs')
    $modOutputArg = '/out:' + (Join-Path $modOutput 'AzurLuaModManager-English.exe')
    $modArguments = @('/nologo','/utf8output','/target:winexe','/platform:x64','/optimize+',$modOutputArg) + $modReferences + $modSources
    & $modCompiler @modArguments
    if ($LASTEXITCODE -ne 0) { throw "English manager compilation failed with exit code $LASTEXITCODE." }
} finally { Pop-Location }
Write-Output ('Built '+(Join-Path $modOutput 'AzurLuaModManager-English.exe'))
