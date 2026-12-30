@echo off
setlocal
cd /d "%~dp0"
set "FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%FX%\csc.exe" (
  echo .NET Framework 4.x x64 compiler not found
  exit /b 1
)
if not exist bin mkdir bin
"%FX%\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ /out:bin\Luma.exe /win32icon:Luma.ico /r:"%FX%\WPF\WindowsBase.dll" /r:"%FX%\WPF\PresentationCore.dll" /r:"%FX%\WPF\PresentationFramework.dll" /r:System.Xaml.dll Luma.cs
if errorlevel 1 exit /b 1
echo Built bin\Luma.exe
