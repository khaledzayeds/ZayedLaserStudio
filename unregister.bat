@echo off
setlocal
echo ============================================
echo  Zayed Laser Studio - COM Unregister (x64)
echo ============================================

net session >nul 2>&1
if %errorLevel% neq 0 (
    echo [ERROR] Please right-click unregister.bat and choose "Run as administrator"!
    pause
    exit /b 1
)

set "DLL=%~dp0src\ZayedLaserStudio\bin\x64\Release\net48\ZayedLaserStudio.dll"
if not exist "%DLL%" (
    set "DLL=%~dp0src\ZayedLaserStudio\bin\Release\net48\ZayedLaserStudio.dll"
)
if not exist "%DLL%" (
    set "DLL=%~dp0src\ZayedLaserStudio\bin\x64\Debug\net48\ZayedLaserStudio.dll"
)
if exist "%DLL%" (
    "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe" /u "%DLL%"
)
echo [DONE] Unregistered Zayed Laser Studio.
pause
