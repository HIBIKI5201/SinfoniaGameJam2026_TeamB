@echo off
setlocal
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "%~dp0CheckPackage.ps1" "%~1"
set "rc=%errorlevel%"
if not "%~2"=="--quiet" pause
exit /b %rc%
