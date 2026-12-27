@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
if errorlevel 1 (echo Build failed & pause & exit /b 1)
echo App built in publish\BDM PC Control Hub.exe
pause
