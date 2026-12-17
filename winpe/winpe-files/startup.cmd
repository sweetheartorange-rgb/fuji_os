@echo off
title FujiOS WinPE - Auto Installation
color 0A

echo ==========================================
echo  FujiOS Bare Metal Installer
echo  Fujitsu ARROWS Tab Q506/ME
echo ==========================================
echo.

REM Wait for drives to settle
timeout /t 5 >nul

REM Run partitioning
echo [1/4] Partitioning disk...
powershell -ExecutionPolicy Bypass -File "X:\FujiOS\scripts\partition-disk.ps1"
if errorlevel 1 goto :error

REM Apply Windows
echo [2/4] Applying Windows...
powershell -ExecutionPolicy Bypass -File "X:\FujiOS\scripts\apply-windows.ps1"
if errorlevel 1 goto :error

REM Install FujiOS
echo [3/4] Installing FujiOS...
powershell -ExecutionPolicy Bypass -File "X:\FujiOS\scripts\install-fuji-os.ps1"
if errorlevel 1 goto :error

REM Finalize
echo [4/4] Finalizing...
echo FujiOS installation complete!
echo Rebooting in 10 seconds...
timeout /t 10 >nul
wpeutil reboot
goto :eof

:error
echo.
echo ERROR: Installation failed!
echo Check X:\Windows\Logs\ for details.
echo System will reboot in 30 seconds...
timeout /t 30 >nul
wpeutil reboot