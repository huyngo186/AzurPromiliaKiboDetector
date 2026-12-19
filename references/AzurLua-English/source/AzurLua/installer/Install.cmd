@echo off
setlocal
title AzurLua Installer - horizon8964
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -STA -ExecutionPolicy Bypass -File "%~dp0Install.ps1" %*
if errorlevel 1 (
  echo.
  echo Installation failed. Read the message above, then try again.
  pause
  exit /b 1
)
exit /b 0
