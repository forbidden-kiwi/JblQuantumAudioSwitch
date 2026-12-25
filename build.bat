@echo off
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist dist mkdir dist

"%CSC%" /nologo /target:winexe /optimize+ /out:dist\JblQuantumAudioSwitch.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll src\*.cs
if errorlevel 1 exit /b 1

"%CSC%" /nologo /target:exe /optimize+ /out:dist\ProtocolTests.exe tests\ProtocolTests.cs src\JblProtocol.cs src\JblModels.cs
if errorlevel 1 exit /b 1

dist\ProtocolTests.exe
if errorlevel 1 exit /b 1

echo Build succeeded.
endlocal
