@echo off
setlocal
powershell.exe -NoProfile -File "%~dp0tools\Run-NexaPlayStandard.ps1"
set "NEXAPLAY_EXIT=%ERRORLEVEL%"
if not "%NEXAPLAY_EXIT%"=="0" pause
exit /b %NEXAPLAY_EXIT%
