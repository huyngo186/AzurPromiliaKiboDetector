@echo off
call "%AZLUA_VCVARS%" >nul
if errorlevel 1 exit /b %errorlevel%
if not exist build\lua mkdir build\lua
if not exist build\minhook mkdir build\minhook
for %%f in (vendor\lua\*.c) do if /I not "%%~nf"=="lua" if /I not "%%~nf"=="luac" cl /nologo /O2 /MT /TC /c "%%f" /Fo:build\lua\%%~nf.obj >nul
if errorlevel 1 exit /b %errorlevel%
for %%f in (vendor\minhook\src\buffer.c vendor\minhook\src\hook.c vendor\minhook\src\trampoline.c vendor\minhook\src\hde\hde64.c) do cl /nologo /O2 /MT /TC /c "%%f" /Fo:build\minhook\%%~nf.obj >nul
if errorlevel 1 exit /b %errorlevel%
lib /nologo /OUT:build\azlua_deps.lib build\lua\*.obj build\minhook\*.obj
if errorlevel 1 exit /b %errorlevel%
cl /nologo /std:c++20 /EHsc /W4 /O2 /MT /utf-8 /Ivendor\lua /Ivendor\minhook\include /Inative /LD native\host.cpp native\vm.cpp native\game.cpp build\azlua_deps.lib /Fo:build\ /link /OUT:dist\AzurLuaHost.dll /IMPLIB:build\AzurLuaHost.lib user32.lib
if errorlevel 1 exit /b %errorlevel%
cl /nologo /std:c++20 /EHsc /W4 /O2 /MT /utf-8 /Ivendor\lua /Inative tests\vm_fixture.cpp native\vm.cpp native\game.cpp build\azlua_deps.lib /Fo:build\ /link /OUT:build\VMFixture.exe user32.lib
if errorlevel 1 exit /b %errorlevel%
cl /nologo /O2 /MT /Ivendor\lua vendor\lua\luac.c build\azlua_deps.lib /Fo:build\luac.obj /link /OUT:build\luac.exe
exit /b %errorlevel%
