@echo off
setlocal
cd /d "%~dp0"
set "framework=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%framework%\MSBuild.exe" set "framework=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
if /i "%~1"=="test" goto test
"%framework%\MSBuild.exe" Clementia.csproj /nologo /verbosity:minimal /p:UseInstalledFramework=true
exit /b %errorlevel%

:test
if not exist obj mkdir obj
"%framework%\csc.exe" /nologo /out:obj\Preview.exe /r:System.Xaml.dll /r:"%framework%\WPF\WindowsBase.dll" /r:"%framework%\WPF\PresentationCore.dll" ^
  /resource:art\Zelda.png,Clementia.Zelda.png /resource:art\DeepSeek.png,Clementia.DeepSeek.png /resource:art\Administrator.png,Clementia.Administrator.png ^
  /resource:art\Kuro.png,Clementia.Kuro.png /resource:art\Clementia.png,Clementia.Clementia.png src\Cutout.cs ui\Sprites.cs tests\Preview.cs
if errorlevel 1 exit /b 1
obj\Preview.exe
if errorlevel 1 exit /b 1
"%framework%\csc.exe" /nologo /out:obj\Motion.exe src\Physics.cs src\Modes.cs tests\Motion.cs
if errorlevel 1 exit /b 1
obj\Motion.exe
if errorlevel 1 exit /b 1
"%framework%\csc.exe" /nologo /out:obj\Day.exe /resource:lang\zh.tsv,Clementia.zh.tsv /r:"%framework%\WPF\PresentationFramework.dll" /r:"%framework%\WPF\PresentationCore.dll" /r:"%framework%\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Net.Http.dll /r:System.Security.dll /r:System.Web.Extensions.dll src\State.cs src\Modes.cs src\Schedule.cs src\Timer.cs src\Lang.cs ai\*.cs tests\Day.cs
if errorlevel 1 exit /b 1
obj\Day.exe
exit /b %errorlevel%
