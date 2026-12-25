@echo off
setlocal enabledelayedexpansion
cd /d "%~dp0"

rem ============================================================
rem  Zayed Laser Studio - update, build, register, open.
rem  One double-click: pulls the latest v2 branch, builds it,
rem  registers the add-in and starts SolidWorks.
rem ============================================================

set "BRANCH=v2/foundation-patterns-flatbent-dxf"
set "PROJECT=src\ZayedLaserStudio\ZayedLaserStudio.csproj"
set "LOG=%~dp0update.log"

call :Log "=== start ==="

rem ---- 0) self-elevate once (registration needs admin) ---------
net session >nul 2>&1
if not errorlevel 1 goto :elevated
call :Log "not elevated - relaunching as administrator"
powershell -NoProfile -ExecutionPolicy Bypass -Command "Start-Process -FilePath '%~f0' -Verb RunAs" >nul 2>&1
if errorlevel 1 (
    echo.
    echo [ERROR] Could not get administrator rights.
    echo Right-click update-and-open.bat and choose "Run as administrator".
    call :Log "elevation refused or cancelled"
    pause
    exit /b 1
)
call :Log "handed over to the elevated window"
exit /b 0

:elevated
cd /d "%~dp0"
call :Log "elevated OK"

rem ---- 1) tools present? --------------------------------------
where git >nul 2>&1
if errorlevel 1 (
    echo.
    echo [ERROR] git is not installed or not on PATH.
    call :Log "FAIL: git missing"
    pause
    exit /b 1
)

rem ---- 2) pull the branch -------------------------------------
call :Log "fetch origin"
git fetch origin 2>&1
if errorlevel 1 (
    echo.
    echo [ERROR] git fetch failed - check your connection.
    call :Log "FAIL: git fetch"
    pause
    exit /b 1
)

for /f "delims=" %%b in ('git rev-parse --abbrev-ref HEAD 2^>nul') do set "CURRENT=%%b"
if /i not "!CURRENT!"=="%BRANCH%" (
    call :Log "switching branch from !CURRENT! to %BRANCH%"
    git checkout "%BRANCH%" 2>&1
    if errorlevel 1 (
        echo.
        echo [ERROR] Could not switch to %BRANCH%.
        call :Log "FAIL: git checkout %BRANCH%"
        pause
        exit /b 1
    )
)

for /f "delims=" %%h in ('git rev-parse HEAD 2^>nul') do set "LOCAL=%%h"
for /f "delims=" %%h in ('git rev-parse "origin/%BRANCH%" 2^>nul') do set "REMOTE=%%h"

if /i "!LOCAL!"=="!REMOTE!" (
    echo [1/4] No update - already on the latest commit.
    call :Log "no update (HEAD=!LOCAL!)"
    goto :build
)

echo [1/4] New commits found: !LOCAL! -^> !REMOTE!
call :Log "pulling !LOCAL! to !REMOTE!"
git pull --ff-only origin "%BRANCH%" 2>&1
if errorlevel 1 (
    echo.
    echo [ERROR] git pull --ff-only failed.
    echo Your local copy has changes that conflict with the branch.
    echo Fix it with:  git status   then   git stash   and run this again.
    call :Log "FAIL: git pull --ff-only"
    pause
    exit /b 1
)

:build
rem ---- 3) build with MSBuild from Visual Studio 2022 ----------
echo [2/4] Building Release^|x64 ...
set "MSBUILD="

set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if exist "!VSWHERE!" (
    for /f "usebackq delims=" %%m in (`"!VSWHERE!" -latest -products * -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe 2^>nul`) do if not defined MSBUILD set "MSBUILD=%%m"
)

if not defined MSBUILD (
    for %%e in (Community Professional Enterprise BuildTools) do (
        if not defined MSBUILD if exist "%ProgramFiles%\Microsoft Visual Studio\2022\%%e\MSBuild\Current\Bin\MSBuild.exe" set "MSBUILD=%ProgramFiles%\Microsoft Visual Studio\2022\%%e\MSBuild\Current\Bin\MSBuild.exe"
    )
)

if not defined MSBUILD (
    for %%e in (Community Professional Enterprise BuildTools) do (
        if not defined MSBUILD if exist "%ProgramFiles(x86)%\Microsoft Visual Studio\2022\%%e\MSBuild\Current\Bin\MSBuild.exe" set "MSBUILD=%ProgramFiles(x86)%\Microsoft Visual Studio\2022\%%e\MSBuild\Current\Bin\MSBuild.exe"
    )
)

if not defined MSBUILD (
    echo.
    echo [ERROR] Visual Studio 2022 / MSBuild not found.
    echo Install "Visual Studio 2022" with ".NET desktop development"
    echo and ".NET Framework 4.8 targeting pack", then run this again.
    call :Log "FAIL: MSBuild not found"
    pause
    exit /b 1
)

call :Log "MSBuild: !MSBUILD!"
"!MSBUILD!" "%PROJECT%" /p:Configuration=Release /p:Platform=x64 /m /v:m /nologo
if errorlevel 1 (
    echo.
    echo [ERROR] The build failed. Nothing was registered and SolidWorks was not started.
    echo The errors are above; the full log is in update.log.
    echo The previous build is still registered, so SolidWorks keeps working as it did.
    call :Log "FAIL: build"
    pause
    exit /b 1
)
call :Log "build OK"

rem ---- 4) register -------------------------------------------
echo [3/4] Registering the add-in ...
set "DLL=%~dp0src\ZayedLaserStudio\bin\x64\Release\net48\ZayedLaserStudio.dll"
if not exist "!DLL!" set "DLL=%~dp0src\ZayedLaserStudio\bin\Release\net48\ZayedLaserStudio.dll"

if not exist "!DLL!" (
    echo.
    echo [ERROR] Built DLL not found at the expected path:
    echo   src\ZayedLaserStudio\bin\x64\Release\net48\ZayedLaserStudio.dll
    call :Log "FAIL: DLL not found"
    pause
    exit /b 1
)

set "REGASM=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\RegAsm.exe"
if not exist "!REGASM!" (
    echo.
    echo [ERROR] RegAsm x64 not found: !REGASM!
    call :Log "FAIL: RegAsm missing"
    pause
    exit /b 1
)

"!REGASM!" /codebase "!DLL!"
if errorlevel 1 (
    echo.
    echo [ERROR] Registration failed. Try closing SolidWorks and running this again.
    call :Log "FAIL: RegAsm"
    pause
    exit /b 1
)
call :Log "registered !DLL!"

rem ---- 5) open SolidWorks ------------------------------------
echo [4/4] Starting SolidWorks ...
set "SWEXE="
if exist "%ProgramFiles%\SOLIDWORKS Corp\SOLIDWORKS\SLDWORKS.exe" set "SWEXE=%ProgramFiles%\SOLIDWORKS Corp\SOLIDWORKS\SLDWORKS.exe"
if not defined SWEXE if exist "%ProgramFiles%\SolidWorks Corp\SolidWorks\SLDWORKS.exe" set "SWEXE=%ProgramFiles%\SolidWorks Corp\SolidWorks\SLDWORKS.exe"
if not defined SWEXE if exist "%ProgramFiles(x86)%\SOLIDWORKS Corp\SOLIDWORKS\SLDWORKS.exe" set "SWEXE=%ProgramFiles(x86)%\SOLIDWORKS Corp\SOLIDWORKS\SLDWORKS.exe"

if not defined SWEXE (
    echo.
    echo [WARN] SLDWORKS.exe not found in the default folder.
    echo The add-in is built and registered - open SolidWorks yourself
    echo and look for the "Zayed Laser" tab.
    call :Log "WARN: SLDWORKS.exe not found"
    pause
    exit /b 0
)

start "" "!SWEXE!"
call :Log "started SolidWorks: !SWEXE!"
echo.
echo Done. SolidWorks is opening - look for the "Zayed Laser" tab.
call :Log "=== success ==="
timeout /t 3 >nul
exit /b 0

rem ============================================================
:Log
echo [%DATE% %TIME%] %~1 >>"%LOG%"
exit /b 0
