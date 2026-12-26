@echo off
setlocal DisableDelayedExpansion
set "RESTORE_FILE=%~f0"
set "PS=%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe"
"%PS%" -NoProfile -Command "try { $enc=[Text.Encoding]::Unicode; $path=[Convert]::ToBase64String($enc.GetBytes($env:RESTORE_FILE)); $cmd={ try { $file=[Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('PATH64')); $body=([IO.File]::ReadAllText($file) -split '(?m)^:RESTORE_PAYLOAD\r?$',2)[1]; if (!$body) { throw 'Missing restore script' }; & ([scriptblock]::Create($body)) -Apply -IncludeRoot; exit 0 } catch { Write-Error $_; Read-Host 'Press Enter to close'; exit 1 } }.ToString().Replace('PATH64',$path); $encoded=[Convert]::ToBase64String($enc.GetBytes($cmd)); $p=Start-Process -FilePath $env:PS -Verb RunAs -ArgumentList ('-NoProfile -OutputFormat Text -EncodedCommand '+$encoded) -Wait -PassThru -ErrorAction Stop; exit $p.ExitCode } catch { Write-Error $_; exit 1 }"
if errorlevel 1 (
    echo Restore was cancelled or encountered an error.
    pause
    exit /b 1
)
echo Restore completed.
pause
exit /b 0
:RESTORE_PAYLOAD
# Preview by default. Run elevated with -Apply to move on the same volume.
# -ProfileMap @{oldname='newname'} redirects an old profile to an existing profile.
# -IncludeRoot adds custom drive-root items. Review preview first.
[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$Root = "$env:SystemDrive\",
    [hashtable]$ProfileMap = @{},
    [switch]$IncludeRoot, [switch]$SkipInstall,
    [switch]$Apply
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$Root = (Get-Item -LiteralPath $Root -Force).FullName
$old = Join-Path $Root 'Windows.old'
$menu = 'AppData\Roaming\Microsoft\Windows\Start Menu'
$systemMenu = 'ProgramData\Microsoft\Windows\Start Menu'
$counts = @{Preview=0; Moved=0; Skipped=0; Failed=0}
function Get-EntryAttributes($path) {
    try { return [IO.File]::GetAttributes($path) }
    catch [IO.FileNotFoundException], [IO.DirectoryNotFoundException] { return $null }
}
function Test-ContainerPath($path) {
    $attr = Get-EntryAttributes $path
    if ($null -eq $attr) { return $false }
    if (($attr -band 1024) -or !($attr -band 16)) { throw "Unsafe container or link: $path" }
    return $true
}
function Write-Result($status,$source,$dest,$reason) {
    $counts[$status]++
    [pscustomobject]@{Status=$status; Source=$source; Destination=$dest; Reason=$reason}
}
function Invoke-Transfer($source,$dest,$kind) {
    if (!(Test-ContainerPath $source)) { return }
    $exists = Test-ContainerPath $dest
    foreach ($item in ([IO.DirectoryInfo]$source).GetFileSystemInfos()) {
        $name = $item.Name
        $src = $item.FullName
        $dst = Join-Path $dest $name
        try {
            if ($item.Attributes -band 1024) {
                Write-Result Skipped $src $dst 'Link or junction'
                continue
            }
            $folder = [bool]($item.Attributes -band 16)
            if ($kind -eq 'Root' -and $name -in @('Windows','Windows.old','Users','Program Files','Program Files (x86)','ProgramData','Recovery','Boot','EFI','System Volume Information','$Recycle.Bin','$Windows.~BT','$Windows.~WS','PerfLogs','Documents and Settings','Config.Msi','bootmgr','BOOTNXT','pagefile.sys','hiberfil.sys','swapfile.sys','DumpStack.log.tmp')) { continue }
            if ($kind -eq 'Users' -and $folder) {
                if ($ProfileMap.ContainsKey($name)) {
                    $dst = Join-Path $dest $ProfileMap[$name]
                }
                if (Test-ContainerPath $dst) {
                    Invoke-Transfer $src $dst 'Profile'
                    continue
                }
            }
            if ($kind -eq 'Profile' -and $name -like 'NTUSER.*') { continue }
            # Only these structural paths can be traversed at a collision.
            $relative = $src.Substring($old.Length).TrimStart('\')
            $inside = $relative -replace '^Users\\[^\\]+\\',''
            $next = ''
            if ($kind -eq 'Profile' -and $folder -and $name -in @('AppData','Desktop','Documents','Downloads','Music','Pictures','Videos','Favorites','Links','Contacts','Saved Games','Searches','3D Objects','OneDrive','Public Desktop','Libraries','AccountPictures')) { $next = 'Contents' }
            if ($inside -in @('AppData\Local','AppData\LocalLow')) { $next = 'Contents' }
            if ($kind -eq 'Start' -and $name -eq 'Programs') { $next = 'Contents' }
            if ($kind -in 'Profile','Contents','ProgramData') {
                $route = if ($relative -like 'ProgramData\*') { $systemMenu } else { $menu }
                if ($inside -eq $route) { $next = 'Start' }
                elseif ($route.StartsWith(($inside + '\'),[StringComparison]::OrdinalIgnoreCase)) { $next = 'Contents' }
            }
            $attr = Get-EntryAttributes $dst
            if ($null -ne $attr) {
                if ($folder -and $next -and ($attr -band 16) -and !($attr -band 1024)) {
                    Invoke-Transfer $src $dst $next
                } else { Write-Result Skipped $src $dst 'Already exists' }
                continue
            }
            if (!$Apply -or !$PSCmdlet.ShouldProcess($dst,"Move $src to")) {
                Write-Result Preview $src $dst ''
                continue
            }
            if (!$exists) {
                [void][IO.Directory]::CreateDirectory($dest)
                $exists = Test-ContainerPath $dest
            }
            if ($folder) { [IO.Directory]::Move($src,$dst) }
            else { [IO.File]::Move($src,$dst) }
            Write-Result Moved $src $dst ''
        } catch { Write-Result Failed $src $dst $_.Exception.Message }
    }
}
if (!(Test-ContainerPath $Root) -or !(Test-ContainerPath $old)) { throw "Missing $old" }
$users = Join-Path $Root Users
foreach ($key in $ProfileMap.Keys) {
    foreach ($part in @($key,$ProfileMap[$key])) {
        if ($part -isnot [string] -or !$part -or $part -match '[\\/:*?"<>|]|[. ]$') { throw 'Use simple profile folder names.' }
    }
    if (!(Test-ContainerPath $users) -or !(Test-ContainerPath (Join-Path $users $ProfileMap[$key]))) { throw "Missing target profile for $key" }
}
foreach ($name in @('Program Files','Program Files (x86)','ProgramData','Users')) {
    Invoke-Transfer (Join-Path $old $name) (Join-Path $Root $name) $name
}
if ($IncludeRoot) { Invoke-Transfer $old $Root Root }
Write-Host "Preview $($counts.Preview) | Moved $($counts.Moved) | Skipped $($counts.Skipped) | Failed $($counts.Failed)"
if ($counts.Failed) { throw 'Some transfers failed. Review Failed rows.' }

if (!$SkipInstall) {
    if (!$Apply -or $Root.TrimEnd('\') -ne $env:SystemDrive) {
        Write-Host 'UltimateWinUI installation only runs with -Apply on the live system drive.'
        return
    }
    if (!$PSCmdlet.ShouldProcess('UltimateWinUI','Download and launch latest stable installer')) { return }
    $arch = if ($env:PROCESSOR_ARCHITEW6432) { $env:PROCESSOR_ARCHITEW6432 } else { $env:PROCESSOR_ARCHITECTURE }
    if ($arch -eq 'AMD64') { $arch = 'x64' }
    elseif ($arch -eq 'ARM64') { $arch = 'arm64' }
    else { throw "Unsupported architecture: $arch" }
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $release = Invoke-RestMethod 'https://api.github.com/repos/cyroz1/UltimateWinUI/releases/latest'
    $assets = @($release.assets | Where-Object { $_.name -like "UltimateWinUI-$arch-Setup-*.exe" })
    if ($assets.Count -ne 1) { throw 'Expected one matching UltimateWinUI installer.' }
    $asset = $assets[0]
    if ($asset.browser_download_url -notlike 'https://github.com/cyroz1/UltimateWinUI/releases/download/*' -or $asset.digest -notmatch '^sha256:[0-9a-f]{64}$') { throw 'Unexpected download URL or missing SHA256.' }
    $file = Join-Path ([IO.Path]::GetTempPath()) ("UltimateWinUI-" + [guid]::NewGuid() + ".exe")
    try {
        Write-Host "Downloading $($asset.name)"
        $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest -UseBasicParsing -Uri $asset.browser_download_url -OutFile $file
        if ("sha256:$((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash)" -ne $asset.digest) { throw 'Installer hash mismatch.' }
        Write-Warning 'Avoid UltimateWinUI Cleanup. It can delete Windows.old and installed Xbox games.'
        $proc = Start-Process -FilePath $file -Wait -PassThru
        if ($proc.ExitCode -ne 0) { throw "Installer exited with code $($proc.ExitCode)" }
    } finally {
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -Force }
    }
}
