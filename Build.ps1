$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet run --project Tests -c Release
    if ($LASTEXITCODE) { throw 'Recovery tests failed.' }
    dotnet publish App/Restore.csproj -c Release -o dist
    if ($LASTEXITCODE) { throw 'WinUI publish failed.' }
    wix build Installer.wxs -arch x64 -o dist/Restore-WindowsOld-x64.msi
    if ($LASTEXITCODE) { throw 'Windows Installer build failed.' }
    Get-FileHash -Algorithm SHA256 -LiteralPath dist/Restore.exe,dist/Restore-WindowsOld-x64.msi
} finally {
    Pop-Location
}
