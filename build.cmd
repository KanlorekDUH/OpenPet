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
set "FLAGS=/nologo /optimize+ /codepage:65001 /warn:4 /platform:anycpu /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /win32manifest:src\app.manifest /resource:src\AstraIdle.png,AstraIdle.png /resource:src\AstraRest.png,AstraRest.png /resource:src\AstraKeys.png,AstraKeys.png /resource:src\AstraGrip.png,AstraGrip.png /resource:src\AstraWalk.png,AstraWalk.png /resource:src\AstraWall.png,AstraWall.png /resource:src\AstraCarry.png,AstraCarry.png /resource:src\AstraCheer.png,AstraCheer.png /resource:src\GeminiCarry.png,GeminiCarry.png /resource:src\GeminiCheer.png,GeminiCheer.png /resource:src\GeminiGrip.png,GeminiGrip.png /resource:src\GeminiIdle.png,GeminiIdle.png /resource:src\GeminiKeys.png,GeminiKeys.png /resource:src\GeminiRest.png,GeminiRest.png /resource:src\GeminiWalk.png,GeminiWalk.png /resource:src\GeminiWall.png,GeminiWall.png /resource:src\AstraPat.png,AstraPat.png /resource:src\GeminiPat.png,GeminiPat.png"
"%CSC%" %FLAGS% /target:winexe /win32icon:src\OpenPet.ico /main:OpenPet.Start /out:build\OpenPet.exe src\*.cs
if errorlevel 1 exit /b 1
echo Built build\OpenPet.exe
if /I not "%~1"=="test" exit /b 0
"%CSC%" %FLAGS% /target:exe /main:OpenPet.Checks /out:build\Checks.exe src\*.cs tests\*.cs
if errorlevel 1 exit /b 1
build\Checks.exe build\OpenPet.exe "build\test-%RANDOM%-%RANDOM%"
exit /b %errorlevel%
