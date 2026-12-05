@echo off
setlocal
title NexaPlay - Steam Sharing Lokal
powershell.exe -NoProfile -File "%~dp0..\..\tools\Run-SteamSharingLocal.ps1" %*
if errorlevel 1 pause
