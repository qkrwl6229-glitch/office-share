@echo off
setlocal
cd /d "%~dp0" || exit /b 1
if not exist build mkdir build
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /codepage:65001 /optimize+ /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.Xml.Linq.dll /define:FIXTURE /out:build\Fixture.exe src\OfficeShare.cs src\ShareIndex.cs src\IndexDb.cs src\PdfPreview.cs || exit /b 1
node tests\smoke.cjs || exit /b 1
node tests\pdf.cjs || exit /b 1
node tests\index.cjs || exit /b 1
node tests\agentinstall.cjs || exit /b 1
node tests\register.cjs
exit /b %errorlevel%
