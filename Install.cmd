@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0" || exit /b 1
chcp 65001 >nul
call "%~dp0Build.cmd"
if errorlevel 1 goto error
"%~dp0build\Setup.exe"
if errorlevel 1 goto error
pause
exit /b 0
:error
echo Setup did not finish.
pause
exit /b 1
