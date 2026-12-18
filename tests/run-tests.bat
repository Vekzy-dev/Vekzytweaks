@echo off
setlocal

rem  Headless verification. Compiles the library sources plus the test harness
rem  (Program.cs excluded) and runs every check.

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "ROOT=%~dp0.."
set "OUT=%TEMP%\VekzyTweaksSelfTest.exe"

echo.
echo   building self test
echo.

"%CSC%" /nologo /target:exe /platform:x64 /optimize+ /warn:4 ^
    /out:"%OUT%" ^
    /r:System.dll /r:System.Core.dll /r:System.Management.dll /r:System.ServiceProcess.dll ^
    "%ROOT%\src\Reg.cs" ^
    "%ROOT%\src\Shell.cs" ^
    "%ROOT%\src\Logger.cs" ^
    "%ROOT%\src\State.cs" ^
    "%ROOT%\src\Tweak.cs" ^
    "%ROOT%\src\Engine.cs" ^
    "%ROOT%\src\RestorePoint.cs" ^
    "%ROOT%\src\Memory.cs" ^
    "%ROOT%\src\Cleaner.cs" ^
    "%ROOT%\src\Presets.cs" ^
    "%ROOT%\src\Hardware.cs" ^
    "%ROOT%\src\AiTune.cs" ^
    "%ROOT%\src\Catalog.cs" ^
    "%ROOT%\src\CatalogExtra.cs" ^
    "%ROOT%\src\CatalogDebloat.cs" ^
    "%ROOT%\src\CatalogVekzy.cs" ^
    "%ROOT%\src\CatalogVekzy2.cs" ^
    "%ROOT%\src\CatalogVekzy3.cs" ^
    "%ROOT%\src\CatalogVekzy4.cs" ^
    "%ROOT%\src\CatalogLean.cs" ^
    "%ROOT%\src\UpdateCheck.cs" ^
    "%ROOT%\src\ShareCode.cs" ^
    "%ROOT%\src\Display.cs" ^
    "%ROOT%\src\Baseline.cs" ^
    "%ROOT%\src\Storage.cs" ^
    "%ROOT%\src\Startup.cs" ^
    "%ROOT%\src\ProcessCensus.cs" ^
    "%ROOT%\src\BootTime.cs" ^
    "%ROOT%\src\LeanMode.cs" ^
    "%ROOT%\tests\SelfTest.cs"

if errorlevel 1 (
    echo [x] self test build failed
    exit /b 1
)

echo.
"%OUT%"
set "RC=%ERRORLEVEL%"
del "%OUT%" >nul 2>&1
exit /b %RC%
