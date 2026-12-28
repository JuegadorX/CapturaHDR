@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -nologo -codepage:65001 -target:winexe -unsafe -optimize -platform:x64 -r:Microsoft.CSharp.dll -r:System.Core.dll -out:"..\CapturaHDR.exe" CapturaHDR.cs
pause
