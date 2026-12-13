@echo off
rem Builds GimxCockpit.exe with the C# compiler that comes with Windows (.NET Framework 4.x).
rem No Visual Studio needed. Output: build\GimxCockpit.exe
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (echo csc.exe not found - is the .NET Framework 4.x installed? & exit /b 1)
if not exist build mkdir build
"%CSC%" /nologo /target:winexe /platform:x64 /optimize+ ^
  /win32icon:icon\GimxCockpit.ico ^
  /resource:assets\gt7-cars.tsv,GimxCockpit.gt7-cars.tsv ^
  /resource:assets\wheel_ps.png,GimxCockpit.wheel_ps.png ^
  /resource:assets\wheel_plain.png,GimxCockpit.wheel_plain.png ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /r:System.Xml.Linq.dll /r:System.Core.dll ^
  /out:build\GimxCockpit.exe /recurse:src\*.cs
if errorlevel 1 exit /b 1
echo Built build\GimxCockpit.exe
echo Put it next to gimx.exe and the GIMX DLLs (or into your GIMX folder) and run it.
