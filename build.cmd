@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Missing Microsoft .NET Framework C# compiler.
  exit /b 1
)
if not exist "build" mkdir "build"
setlocal EnableDelayedExpansion
set "FLAGS=/nologo /optimize+ /codepage:65001 /warn:4 /platform:anycpu /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /win32manifest:src\app.manifest /resource:src\DeepSeek.mjs,DeepSeek.mjs"
for %%C in (Astra Gemini Claude DeepSeek) do (
  for %%S in (Idle Rest Keys Grip Walk Wall Carry Cheer Pat) do (
    set "FLAGS=!FLAGS! /resource:src\%%C%%S.png,%%C%%S.png"
  )
)
"%CSC%" %FLAGS% /target:winexe /win32icon:src\OpenPet.ico /main:OpenPet.Start /out:build\OpenPet.exe src\*.cs
if errorlevel 1 exit /b 1
echo Built build\OpenPet.exe
if /I not "%~1"=="test" exit /b 0
"%CSC%" %FLAGS% /target:exe /main:OpenPet.Checks /out:build\Checks.exe src\*.cs tests\*.cs
if errorlevel 1 exit /b 1
build\Checks.exe build\OpenPet.exe "build\test-%RANDOM%-%RANDOM%"
exit /b %errorlevel%
