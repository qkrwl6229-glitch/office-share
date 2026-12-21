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
set "server=%LOCALAPPDATA%\OfficeShare\Agent-2.0.0\OfficeShare.exe"
set "previous=%LOCALAPPDATA%\OfficeShare\Agent-1.1.0\OfficeShare.exe"
set "find=%SystemRoot%\System32\findstr.exe"
set "probe=%TEMP%\officeshare-claude-%RANDOM%%RANDOM%.txt"
call claude mcp get office-share >"%probe%" 2>&1
if errorlevel 1 goto add
"%find%" /i /l /c:"%server%" "%probe%" >nul
if not errorlevel 1 goto verify
rem Replace only the plain user-scope Agent-1.1.0 registration. Anything else is a conflict.
"%find%" /i /l /c:"Command: %previous%" "%probe%" >nul
if errorlevel 1 goto verify
"%find%" /i /l /c:"Scope: User config" "%probe%" >nul
if errorlevel 1 goto verify
"%find%" /i /l /c:"Args:" /c:"Environment:" /c:"Agent-1.1.0\OfficeShare.exe." "%probe%" >nul
if not errorlevel 1 goto verify
call claude mcp remove office-share -s user >nul
if errorlevel 1 goto fail
echo CLAUDE_PREVIOUS_REPLACED Agent-1.1.0
:add
call claude mcp add --transport stdio --scope user office-share -- "%server%"
if errorlevel 1 goto fail
:verify
call claude mcp get office-share >"%probe%" 2>&1
"%find%" /i /l /c:"%server%" "%probe%" >nul
if errorlevel 1 (
  del "%probe%" >nul 2>&1
  echo CLAUDE_CONFIG_CONFLICT_OR_UNVERIFIED
  exit /b 7
)
del "%probe%" >nul 2>&1
echo REGISTERED claude-code ^| MCP_STDIO_OK ^| SHARE_READ_OK
exit /b 0
:fail
del "%probe%" >nul 2>&1
exit /b 7
