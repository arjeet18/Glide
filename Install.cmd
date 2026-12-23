@echo off
cd /d "%~dp0"
echo Glide will download the speech and AI packs and compile locally.
powershell.exe -NoProfile -File "%~dp0setup.ps1" -AI
if errorlevel 1 (
  echo Setup failed. See README.md for troubleshooting.
  pause
  exit /b 1
)
start "" "%~dp0bin\Glide07.exe"
