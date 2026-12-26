@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build-Installer.ps1"
set "result=%errorlevel%"
echo Exit code: %result%
pause
exit /b %result%
