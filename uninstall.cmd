@echo off
rem Double-click this file to remove the Claude usage widget from this computer.
rem It runs uninstall.ps1 with PowerShell. "-ExecutionPolicy Bypass" lets this
rem one script run; it does not change any Windows setting.
setlocal
cd /d "%~dp0"
echo This removes the Claude usage widget: the program, its log, its settings
echo and the hook in your Claude Code settings. Claude Code itself stays.
echo.
echo Press any key to remove it, or close this window to cancel.
if not defined CUW_NOPAUSE pause >nul
echo.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0uninstall.ps1" %*
set "RC=%ERRORLEVEL%"
echo.
if not "%RC%"=="0" echo Removing did NOT finish, exit code %RC%. Read the text above.
if not defined CUW_NOPAUSE pause
exit /b %RC%
