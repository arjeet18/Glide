@echo off
setlocal
cd /d "%~dp0"
set "fx=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
for /r "%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\System.Speech" %%F in (System.Speech.dll) do if exist "%%F" set "speech=%%F"
if not exist bin mkdir bin
for /r "%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\System.Runtime" %%F in (System.Runtime.dll) do if exist "%%F" set "runtime=%%F"
for /r "%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\System.Runtime.WindowsRuntime" %%F in (System.Runtime.WindowsRuntime.dll) do if exist "%%F" set "runtime=%runtime%,%%F"
set "refs=/codepage:65001 /lib:%fx%\WPF,%WINDIR%\System32\WinMetadata /r:bin\NAudio.dll,UIAutomationClient.dll,UIAutomationTypes.dll,WindowsBase.dll,System.Web.Extensions.dll,%runtime%,Windows.Foundation.winmd,Windows.Media.winmd,Windows.Graphics.winmd,Windows.Storage.winmd,Windows.Globalization.winmd"
"%fx%\csc.exe" /nologo /optimize+ /target:winexe /platform:x64 %refs% /r:"%speech%" /out:bin\Glide07.exe src\*.cs || exit /b 1
"%fx%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /r:bin\Glide07.exe,bin\NAudio.dll /out:bin\GlidePractice.exe practice\Guide.cs || exit /b 1
if /i "%1"=="test" goto test
echo Built bin\Glide07.exe
exit /b 0
:test
"%fx%\csc.exe" /nologo /target:exe /platform:x64 %refs% /r:"%speech%" /r:bin\Glide07.exe /out:bin\Tests.exe tests\*.cs || exit /b 1
bin\Tests.exe
exit /b %ERRORLEVEL%
