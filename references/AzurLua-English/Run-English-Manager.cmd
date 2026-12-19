@echo off
setlocal
set "manager=%~dp0dist\AzurLuaModManager-English.exe"
if not exist "%manager%" (
  echo English manager not built. Run build-english.ps1 first.
  pause
  exit /b 1
)
start "" "%manager%" --root "D:\AzurLuaModLoader"
