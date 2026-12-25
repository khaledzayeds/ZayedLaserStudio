@echo off
setlocal
echo ============================================
echo  Zayed Laser Studio - COM Register (x64)
echo ============================================

net session >nul 2>&1
if %errorLevel% neq 0 (
    echo [ERROR] Please right-click register.bat and choose "Run as administrator"!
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
if not exist "%DLL%" (
    echo [ERROR] ZayedLaserStudio.dll not found! Build the solution (x64) in Visual Studio first.
    pause
    exit /b 1
)

echo Registering: %DLL%
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe" /codebase "%DLL%"
if %errorLevel% neq 0 (
    echo [ERROR] Registration failed.
    pause
    exit /b 1
)

echo.
echo [SUCCESS] Registered! Restart SolidWorks 2024 SP5.0 and look for the "Zayed Laser" tab.
pause
