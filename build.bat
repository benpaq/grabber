@echo off
rem Builds Grabber.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
rem GitHub Actions runs this on every push; you can also double-click it to build locally.
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo .NET Framework 4 compiler not found.
    exit /b 1
)
for %%I in ("%CSC%") do set "FW=%%~dpI"

"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:Grabber.exe ^
    /win32icon:src\Grabber.ico /resource:src\Grabber.ico,Grabber.ico ^
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
    /r:"%FW%System.IO.Compression.dll" /r:"%FW%System.IO.Compression.FileSystem.dll" ^
    src\*.cs
if errorlevel 1 (
    echo Build failed.
    if not defined CI pause
    exit /b 1
)
echo Built Grabber.exe
if not defined CI pause
