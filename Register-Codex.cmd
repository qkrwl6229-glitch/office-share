@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0" || exit /b 1
call AgentInstall.cmd codex
set "rc=%errorlevel%"
pause
exit /b %rc%
