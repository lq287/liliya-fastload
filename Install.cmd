@echo off
setlocal
set "PS1=%~dp0scripts\install.ps1"
if not exist "%PS1%" set "PS1=%~dp0install.ps1"
powershell -NoProfile -ExecutionPolicy Bypass -File "%PS1%" %*
echo.
pause
