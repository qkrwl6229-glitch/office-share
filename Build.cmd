@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0" || exit /b 1
set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%compiler%" (
  echo The Windows .NET Framework 4.x x64 compiler is required.
  exit /b 1
)
if not exist build mkdir build
"%compiler%" /nologo /codepage:65001 /optimize+ /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.Xml.Linq.dll /out:build\OfficeShare.exe src\OfficeShare.cs src\ShareIndex.cs src\IndexDb.cs src\PdfPreview.cs || exit /b 1
"%compiler%" /nologo /codepage:65001 /optimize+ /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /out:build\Setup.exe src\Setup.cs || exit /b 1
"%compiler%" /nologo /codepage:65001 /optimize+ /r:System.Web.Extensions.dll /out:build\Register.exe src\Register.cs || exit /b 1
"%compiler%" /nologo /codepage:65001 /optimize+ /out:build\ClaudeRegistration.exe src\ClaudeRegistration.cs || exit /b 1
"%~dp0build\Setup.exe" --bundle-only
exit /b %errorlevel%
