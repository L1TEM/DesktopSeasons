@echo off
setlocal
set "OUT=%~f1"
set "VSROOT="
if not exist "%OUT%" mkdir "%OUT%"
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -all -prerelease -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do if not defined VSROOT set "VSROOT=%%i"
if not defined VSROOT exit /b 1
call "%VSROOT%\VC\Auxiliary\Build\vcvars64.bat" >nul
if errorlevel 1 exit /b 1
pushd "%~dp0"
fxc /nologo /O3 /D SIMULATE=1 /T cs_5_0 /E Simulate /Fh "%OUT%\Sim.h" Weather.hlsl || exit /b 1
fxc /nologo /O3 /T vs_5_0 /E Sprite /Fh "%OUT%\Vs.h" Weather.hlsl || exit /b 1
fxc /nologo /O3 /T ps_5_0 /E Shade /Fh "%OUT%\Ps.h" Weather.hlsl || exit /b 1
cl /nologo /std:c++17 /EHsc /O2 /MT /W4 /LD /I"%OUT%" /Fo"%OUT%\Weather.obj" Weather.cpp /link /IMPLIB:"%OUT%\Weather.lib" /OUT:"%OUT%\Wseasons.Graphics.dll" d3d11.lib dcomp.lib user32.lib
if errorlevel 1 exit /b 1
popd
