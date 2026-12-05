@echo off
setlocal
title NexaPlay - Steam Sharing VPS
powershell.exe -NoProfile -File "%~dp0..\..\tools\Run-SteamSharingVps.ps1" %*
if errorlevel 1 pause
