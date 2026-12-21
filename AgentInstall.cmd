@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0" || exit /b 1
chcp 65001 >nul
if "%~1"=="codex" goto install
if "%~1"=="codex-warm" goto install
if "%~1"=="claude-desktop" goto install
if "%~1"=="claude-code" goto cli
echo Usage: AgentInstall.cmd codex ^| claude-desktop ^| claude-code
exit /b 2
:cli
where.exe claude >nul 2>&1
if errorlevel 1 (
  echo CLAUDE_CLI_MISSING
  exit /b 6
)
:install
rem Full paths: agent shells may set NoDefaultCurrentDirectoryInExePath=1.
call "%~dp0Build.cmd"
if errorlevel 1 exit /b 1
"%~dp0build\Register.exe" "%~1"
if errorlevel 1 exit /b %errorlevel%
if not "%~1"=="claude-code" exit /b 0
"%~dp0build\ClaudeRegistration.exe"
if errorlevel 1 exit /b %errorlevel%
echo REGISTERED claude-code ^| MCP_STDIO_OK ^| SHARE_READ_OK
exit /b 0
