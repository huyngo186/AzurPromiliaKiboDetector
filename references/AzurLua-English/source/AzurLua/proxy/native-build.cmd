@echo off
call "%APMI_VCVARS%" >nul
if errorlevel 1 exit /b %errorlevel%
cl /nologo /std:c++17 /EHsc /W4 /O2 /MT /LD /utf-8 /DAPMI_XINPUT_API=13 xinput_proxy.cpp /Fo:build\xinput1_3_proxy.obj /link /OUT:build\xinput1_3.dll /IMPLIB:build\xinput1_3.lib user32.lib
if errorlevel 1 exit /b %errorlevel%
cl /nologo /std:c++17 /EHsc /W4 /O2 /MT /LD /utf-8 /DAPMI_XINPUT_API=14 xinput_proxy.cpp /Fo:build\xinput1_4_proxy.obj /link /OUT:build\xinput1_4.dll /IMPLIB:build\xinput1_4.lib user32.lib
if errorlevel 1 exit /b %errorlevel%
cl /nologo /std:c++17 /EHsc /W4 /O2 /MT /utf-8 tests\fixture.cpp /Fo:build\fixture.obj /link /OUT:build\ProxyFixture.exe
if errorlevel 1 exit /b %errorlevel%
cl /nologo /W4 /O2 /MT /LD tests\payload.cpp /Fo:build\payload.obj /link /OUT:build\TestPayload.dll
exit /b %errorlevel%
