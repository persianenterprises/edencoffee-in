@echo off
title Persi Mac Desktop - Uninstall
set DEST=%LOCALAPPDATA%\Programs\PersiMacDesktop
"%DEST%\PersiMacDesktop.exe" --restore-taskbar >nul 2>&1
taskkill /IM PersiMacDesktop.exe /F >nul 2>&1
taskkill /IM PersiMacButtons.exe /F >nul 2>&1
reg delete "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v PersiMacDesktop /f >nul 2>&1
del "%APPDATA%\Microsoft\Windows\Start Menu\Programs\Persi Mac Desktop.lnk" >nul 2>&1
taskkill /IM explorer.exe /F >nul 2>&1
start explorer.exe
rmdir /s /q "%DEST%"
echo Uninstall ayindi. Windows taskbar restore ayindi. Settings %APPDATA%\PersiMacDesktop lo untayi (delete cheyyali ante manual ga).
pause
