@echo off
rem Double-click this file to install the Claude usage widget.
rem It runs install.ps1 with PowerShell. "-ExecutionPolicy Bypass" lets this
rem one script run; it does not change any Windows setting.
setlocal
cd /d "%~dp0"
echo Installing the Claude usage widget...
echo.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" %*
set "RC=%ERRORLEVEL%"
echo.
if "%RC%"=="0" goto ok
echo The installation did NOT finish, exit code %RC%. Read the red text above.
goto end
:ok
echo Installation finished. The widget is on the taskbar now.
:end
if not defined CUW_NOPAUSE pause
exit /b %RC%
