$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
$builder = Join-Path $PSScriptRoot '.venv-portable\Scripts\python.exe'
if (-not (Test-Path -LiteralPath $builder)) {
    if (Get-Command py.exe -ErrorAction SilentlyContinue) {
        & py.exe -3 -m venv .venv-portable
    } else {
        & python.exe -m venv .venv-portable
    }
    if ($LASTEXITCODE) { throw 'Install Python 3.14+ x64 with Tk and pip.' }
}
& $builder -c "import sys, tkinter, struct; sys.exit(int(sys.version_info < (3,14) or struct.calcsize('P') != 8))"
if ($LASTEXITCODE) { throw 'The build environment needs Python 3.14+ x64 with Tk.' }
& $builder -m pip install --disable-pip-version-check 'pyinstaller==6.22.3' 'customtkinter==6.0.0'
if ($LASTEXITCODE) { throw 'Could not install build dependencies.' }
& $builder tools\build_portable.py
if ($LASTEXITCODE) { throw 'Portable build failed.' }
