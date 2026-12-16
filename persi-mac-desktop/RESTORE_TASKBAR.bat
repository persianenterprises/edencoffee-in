@echo off
title Restore Windows Taskbar (emergency recovery)
echo Persi close chesi Windows taskbar restore chesthunna...
"%LOCALAPPDATA%\Programs\PersiMacDesktop\PersiMacDesktop.exe" --restore-taskbar >nul 2>&1
taskkill /IM PersiMacDesktop.exe /F >nul 2>&1
taskkill /IM PersiMacButtons.exe /F >nul 2>&1
taskkill /IM explorer.exe /F >nul 2>&1
start explorer.exe
echo Taskbar vachindi.
timeout /t 3 >nul
