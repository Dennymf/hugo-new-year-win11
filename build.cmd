@echo off
setlocal
cd /d "%~dp0"
if not exist out mkdir out
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not defined VSCMD_VER (
  for /f "usebackq tokens=*" %%V in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "vs=%%V"
)
if not defined VSCMD_VER call "%vs%\VC\Auxiliary\Build\vcvars32.bat" || exit /b 1
if /I not "%VSCMD_ARG_TGT_ARCH%"=="x86" exit /b 3
"%fx%\csc.exe" /nologo /out:out\icon.exe /r:System.Drawing.dll Icon.cs || exit /b 1
out\icon.exe || exit /b 1
echo 1 ICON "out\\snow.ico">out\launcher.rc
rc /nologo /fo out\launcher.res out\launcher.rc || exit /b 1
cl /nologo /O2 /MT /utf-8 /EHsc /std:c++17 native\launcher.cpp out\launcher.res user32.lib /Fo:out\launcher.obj /Fe:out\launcher.exe /link /SUBSYSTEM:WINDOWS /Brepro || exit /b 1
cl /nologo /MT /O2 /std:c++17 /EHsc /LD native\GameXY.cpp native\scores.cpp user32.lib /Fo:out\ /Fe:out\GameXY.dll /link /IMPLIB:out\GameXY.lib /Brepro || exit /b 1
call compile.cmd || exit /b 1
