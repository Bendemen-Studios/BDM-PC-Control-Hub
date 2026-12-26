@echo off
set "pkg=%~dp0..\production-driver"
powershell.exe -NoProfile -File "%~dp0install-production.ps1" -Package "%pkg%" -SignTool "%pkg%\signtool.exe" -DevCon "%pkg%\devcon.exe" -Install
pause
