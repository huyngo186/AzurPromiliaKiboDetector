@echo off
setlocal
cd /d "%~dp0"

echo Starting the Kibo map server in a separate window...
start "Kibo Map Server" "%ComSpec%" /k call "%~dp0Run-KiboMap.cmd"

echo Waiting for the map server at http://127.0.0.1:8770 ...
powershell.exe -NoProfile -Command "$until=[DateTime]::UtcNow.AddSeconds(20); $ready=$false; do { $client=New-Object Net.Sockets.TcpClient; try { $client.Connect('127.0.0.1',8770); $ready=$true } catch { $ready=$false } finally { $client.Dispose() }; if(-not $ready){Start-Sleep -Milliseconds 300} } while(-not $ready -and [DateTime]::UtcNow -lt $until); if(-not $ready){exit 1}"
if errorlevel 1 (
  echo Map server did not start. Check the separate Kibo Map Server window for its error.
  pause
  exit /b 1
)

echo Starting the live Kibo detector in this window.
echo The map opens in your browser. Press Ctrl+C here to stop the detector.
echo To stop the map server, focus its window and press Ctrl+C.
echo.
call "%~dp0Run-KiboDetector.cmd"
endlocal
