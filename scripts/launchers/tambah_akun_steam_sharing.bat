@echo off
setlocal EnableExtensions
chcp 65001 >nul
set "WEB_PROJECT=E:\MyProjectt\steam-sharing"
if not exist "%WEB_PROJECT%\manage_manual_accounts.py" (
 echo Project Steam Sharing tidak ditemukan.
 pause
 exit /b 1
)
pushd "%WEB_PROJECT%"
python manage_manual_accounts.py %*
set "RESULT=%ERRORLEVEL%"
popd
pause
exit /b %RESULT%
