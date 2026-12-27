@echo off
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 || (pause & exit /b 1)
powershell -NoProfile -ExecutionPolicy Bypass -File install.ps1
pause
