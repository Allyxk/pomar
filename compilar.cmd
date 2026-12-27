@echo off
rem Usa o compilador que ja vem no Windows. Nao instala nada.
rem Resultado: pronto\Pomar.exe e pronto\Instalar-Pomar.exe (o mesmo programa; o nome decide o papel).
setlocal
cd /d "%~dp0"
if "%SAIDA%"=="" set SAIDA=pronto
if not exist "%SAIDA%" mkdir "%SAIDA%"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set REF=/r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\WindowsBase.dll" /r:"%FW%\WPF\UIAutomationTypes.dll" /r:System.Xaml.dll /r:System.Web.Extensions.dll
set IMG=
for %%i in (visao-geral dock barra-superior musica conexoes ajustes menu) do call set IMG=%%IMG%% /resource:imagens\%%i.png,%%i.png
set WRT=/r:"%WINDIR%\System32\WinMetadata\Windows.Networking.winmd" /r:"%WINDIR%\System32\WinMetadata\Windows.Foundation.winmd" /r:"%WINDIR%\System32\WinMetadata\Windows.Media.winmd" /r:"%WINDIR%\System32\WinMetadata\Windows.Devices.winmd" /r:"%WINDIR%\System32\WinMetadata\Windows.Storage.winmd" /r:"%FW%\System.Runtime.InteropServices.WindowsRuntime.dll" /r:"%FW%\System.Runtime.dll" /r:"%FW%\System.Runtime.WindowsRuntime.dll"
"%FW%\csc.exe" /nologo /target:exe /platform:x64 /codepage:65001 /out:"%SAIDA%\Icone.exe" %REF% Native.cs Art.cs Logo.cs Icone.cs || exit /b 1
"%SAIDA%\Icone.exe" "%SAIDA%\icone.ico" || exit /b 1
"%FW%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32manifest:app.manifest /win32icon:"%SAIDA%\icone.ico" /out:"%SAIDA%\Pomar.exe" %REF% %WRT% %IMG% Native.cs Art.cs Logo.cs Bar.cs Status.cs Fone.cs Hid.cs Extras.cs Tray.cs TopBar.cs Config.cs Dock.cs Settings.cs Update.cs Tour.cs Setup.cs Hub.cs || exit /b 1
copy /y "%SAIDA%\Pomar.exe" "%SAIDA%\Instalar-Pomar.exe" >nul
