@echo off
setlocal

rem ---------------------------------------------------------------------------
rem  VekzyTweaks build. Uses the C# compiler that ships with .NET Framework 4.8,
rem  so there's nothing to install - every Windows 10 / 11 PC already has it.
rem ---------------------------------------------------------------------------

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [x] csc.exe not found at %CSC%
    echo     install .NET Framework 4.8, or build on Windows 10 / 11.
    exit /b 1
)

set "ROOT=%~dp0"
set "OUT=%ROOT%VekzyTweaks.exe"

echo.
echo   building VekzyTweaks.exe
echo.

"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ /warn:4 /nowarn:649 ^
    /out:"%OUT%" ^
    /win32manifest:"%ROOT%app.manifest" ^
    /win32icon:"%ROOT%assets\vekzy.ico" ^
    /resource:"%ROOT%assets\vekzy-256.png",VekzyTweaks.logo.png ^
    /r:System.dll ^
    /r:System.Core.dll ^
    /r:System.Drawing.dll ^
    /r:System.Windows.Forms.dll ^
    /r:System.Management.dll ^
    /r:System.ServiceProcess.dll ^
    /r:Microsoft.CSharp.dll ^
    "%ROOT%src\*.cs" "%ROOT%src\Gui\*.cs"

if errorlevel 1 (
    echo.
    echo [x] build failed
    exit /b 1
)

echo.
echo [ok] %OUT%
echo     right-click it and run as administrator.
exit /b 0
