@echo off
setlocal EnableDelayedExpansion

REM ============================================================
REM  Hay From Everywhere - one-click build script
REM  Run this on the PC that HAS RimWorld installed.
REM
REM  Usage 1: double-click build.bat (auto-detects common Steam paths)
REM  Usage 2: build.bat "D:\Steam\steamapps\common\RimWorld"
REM           (pass the RimWorld install folder manually)
REM
REM  Optional overrides via environment variables:
REM    RIMWORLD_DIR  = RimWorld install folder
REM    HARMONY_DLL   = full path to 0Harmony.dll
REM ============================================================

set "MOD_DIR=%~dp0"
set "RW=%~1"

REM ---------- Step 1: locate RimWorld install folder ----------
if "%RW%"=="" set "RW=%RIMWORLD_DIR%"
if "%RW%"=="" (
    for %%P in (
        "C:\Program Files (x86)\Steam\steamapps\common\RimWorld"
        "D:\Steam\steamapps\common\RimWorld"
        "D:\steam\steamapps\common\RimWorld"
        "D:\SteamLibrary\steamapps\common\RimWorld"
        "E:\Steam\steamapps\common\RimWorld"
        "E:\SteamLibrary\steamapps\common\RimWorld"
        "F:\Steam\steamapps\common\RimWorld"
        "F:\SteamLibrary\steamapps\common\RimWorld"
    ) do (
        if exist "%%~P\RimWorldWin64_Data\Managed\Assembly-CSharp.dll" set "RW=%%~P"
    )
)

if "%RW%"=="" (
    echo [ERROR] Could not find RimWorld automatically.
    echo         Run:  build.bat "D:\path\to\RimWorld"
    echo         or set the RIMWORLD_DIR environment variable first.
    pause
    exit /b 1
)
echo [OK] RimWorld found: %RW%

REM ---------- Step 2: locate the game's Managed folder (DLL references) ----------
set "MANAGED=%RW%\RimWorldWin64_Data\Managed"
if not exist "%MANAGED%\Assembly-CSharp.dll" set "MANAGED=%RW%\RimWorldWin_Data\Managed"
if not exist "%MANAGED%\Assembly-CSharp.dll" (
    echo [ERROR] Assembly-CSharp.dll not found under %RW%
    pause
    exit /b 1
)
echo [OK] Managed folder: %MANAGED%

REM ---------- Step 3: locate 0Harmony.dll ----------
REM  Harmony ships as a Workshop mod: steamapps\workshop\content\294100\2009463077
set "HARMONY=%HARMONY_DLL%"
if "%HARMONY%"=="" (
    for /f "delims=" %%F in ('dir /b /s "%RW%\..\..\workshop\content\294100\2009463077" 2^>nul ^| findstr /i "\\0Harmony.dll"') do (
        set "HARMONY=%%F"
    )
)
REM  Fallback: Harmony manually installed into the local Mods folder
if "%HARMONY%"=="" (
    for /f "delims=" %%F in ('dir /b /s "%RW%\Mods" 2^>nul ^| findstr /i "\\0Harmony.dll"') do (
        set "HARMONY=%%F"
    )
)
if "%HARMONY%"=="" (
    echo [ERROR] 0Harmony.dll not found.
    echo         Subscribe to "Harmony" on Steam Workshop first,
    echo         or set HARMONY_DLL to its full path.
    pause
    exit /b 1
)
echo [OK] Harmony found: %HARMONY%

REM ---------- Step 4: locate the C# compiler that ships with Windows ----------
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] csc.exe not found. Your Windows should have .NET Framework 4.x built in.
    pause
    exit /b 1
)
echo [OK] Compiler: %CSC%

REM ---------- Step 5: compile ----------
if not exist "%MOD_DIR%Assemblies" mkdir "%MOD_DIR%Assemblies"

echo.
echo Compiling...

"%CSC%" /nologo /target:library /platform:anycpu /optimize+ /langversion:7.3 ^
    /out:"%MOD_DIR%Assemblies\HayFE_HayFromEverywhere.dll" ^
    /reference:"%MANAGED%\Assembly-CSharp.dll" ^
    /reference:"%MANAGED%\UnityEngine.CoreModule.dll" ^
    /reference:"%HARMONY%" ^
    "%MOD_DIR%Source\HayFromEverywhere\HayFESettings.cs" ^
    "%MOD_DIR%Source\HayFromEverywhere\HayFEMod.cs" ^
    "%MOD_DIR%Source\HayFromEverywhere\HayFE_HarmonyPatches.cs"

if errorlevel 1 (
    echo.
    echo [ERROR] Compile FAILED. Read the messages above.
    pause
    exit /b 1
)

echo.
echo [SUCCESS] DLL written to:
echo   %MOD_DIR%Assemblies\HayFE_HayFromEverywhere.dll
echo.
echo Now copy the whole mod folder into RimWorld\Mods and enable it in-game.
pause
