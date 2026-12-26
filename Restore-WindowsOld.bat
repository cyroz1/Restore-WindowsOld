@echo off
setlocal DisableDelayedExpansion
set "RESTORE_FILE=%~dp0Restore-WindowsOld.ps1"
if not exist "%RESTORE_FILE%" (
    echo Keep Restore-WindowsOld.ps1 beside this launcher.
    pause
    exit /b 1
)
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
"%PS%" -NoProfile -Command "try { $q=[char]34; $argsText='-NoProfile -ExecutionPolicy Bypass -File '+$q+$env:RESTORE_FILE+$q+' -Apply -IncludeRoot'; $p=Start-Process -FilePath $env:PS -Verb RunAs -ArgumentList $argsText -Wait -PassThru -ErrorAction Stop; exit $p.ExitCode } catch { Write-Error $_; exit 1 }"
if errorlevel 1 (
    echo Restore was cancelled or encountered an error.
    pause
    exit /b 1
)
echo Restore completed.
pause
