@echo off
rem TV Home setup kit - switches the TV back to its original Home screen.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-TVHome.ps1" -Restore
pause
