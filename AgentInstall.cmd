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
call Build.cmd
if errorlevel 1 exit /b 1
build\Register.exe "%~1"
if errorlevel 1 exit /b %errorlevel%
if not "%~1"=="claude-code" exit /b 0
set "server=%LOCALAPPDATA%\OfficeShare\Agent-2.0.0\OfficeShare.exe"
call claude mcp get office-share >nul 2>&1
if not errorlevel 1 goto verify
call claude mcp add --transport stdio --scope user office-share -- "%server%"
if errorlevel 1 exit /b 7
:verify
call claude mcp get office-share | "%SystemRoot%\System32\findstr.exe" /i /l /c:"%server%" >nul
if errorlevel 1 (
  echo CLAUDE_CONFIG_CONFLICT_OR_UNVERIFIED
  exit /b 7
)
echo REGISTERED claude-code ^| MCP_STDIO_OK ^| SHARE_READ_OK
exit /b 0
