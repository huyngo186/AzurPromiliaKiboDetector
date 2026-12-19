@echo off
setlocal
cd /d "%~dp0"
where python.exe >nul 2>&1
if not errorlevel 1 goto use_python
where py.exe >nul 2>&1
if not errorlevel 1 goto use_py

echo Python 3 was not found. Install Python 3 and enable the PATH option, then try again.
pause
exit /b 9009

:use_python
python.exe "%~dp0tools\map_server.py" --maps "%~dp0docs\mapdata\maps.json"
goto finished

:use_py
py.exe -3 "%~dp0tools\map_server.py" --maps "%~dp0docs\mapdata\maps.json"

:finished
if errorlevel 1 pause
endlocal
