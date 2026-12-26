@echo off
setlocal
cd /d "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
"%fx%\csc.exe" /nologo /optimize+ /codepage:65001 /target:winexe /platform:x64 /out:out\HugoPatcher.exe /win32icon:out\snow.ico /win32manifest:app.manifest ^
 /r:"%fx%\WPF\PresentationFramework.dll" /r:"%fx%\WPF\PresentationCore.dll" /r:"%fx%\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.IO.Compression.dll /r:System.Windows.Forms.dll /r:Microsoft.CSharp.dll ^
 /resource:out\launcher.exe,launcher /resource:out\GameXY.dll,compat /resource:vendor\ddraw.dll,draw /resource:assets\ddraw.ini,settings /resource:assets\guide.txt,guide /resource:vendor\LICENSE.txt,license /resource:assets\files.sha256,files /resource:Window.xaml,window ^
 Installer.cs App.cs || exit /b 1
