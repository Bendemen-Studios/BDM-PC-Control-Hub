@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Backup-Settings.ps1" %*
set "result=%errorlevel%"
pause
exit /b %result%
