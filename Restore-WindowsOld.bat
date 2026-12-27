@echo off
setlocal DisableDelayedExpansion
if exist "%ProgramW6432%\Restore WindowsOld\Restore.exe" (
    start "" "%ProgramW6432%\Restore WindowsOld\Restore.exe"
    exit /b
)
if exist "%~dp0Restore.exe" (
    start "" "%~dp0Restore.exe"
    exit /b
)
echo Opening the official Restore WindowsOld release. Download Restore.exe or the MSI.
start "" "https://github.com/cyroz1/Restore-WindowsOld/releases/latest"
