@echo off
setlocal
title Inventor Engineering MCP - Codex setup
where pwsh.exe >nul 2>nul
if errorlevel 1 (
  echo Install PowerShell 7.5 or later, then run setup again.
  echo https://aka.ms/powershell-release?tag=stable
  goto failed
)
pwsh.exe -NoProfile -File "%~dp0Setup-Codex.ps1"
if errorlevel 1 goto failed
echo.
pause
exit /b 0
:failed
echo.
echo Setup did not finish. See START-HERE.txt for requirements and manual setup.
pause
exit /b 1
