# Restore WindowsOld

**[Install for Windows x64](https://github.com/cyroz1/Restore-WindowsOld/releases/latest/download/Restore-WindowsOld-x64.msi)** · [Portable EXE](https://github.com/cyroz1/Restore-WindowsOld/releases/latest/download/Restore.exe) · [Release notes](https://github.com/cyroz1/Restore-WindowsOld/releases/latest)

Restore WindowsOld is a native WinUI 3 app for recovering missing files from a previous Windows installation. It keeps the source intact and never replaces an existing destination file. The installer adds a Start menu shortcut and an entry in Windows Settings under Installed apps. The portable download includes the same application.

> [!IMPORTANT]
> Use only a trusted backup. Old installations can contain executable files, extensions and shortcuts. The app requests administrator access at launch. Builds are unsigned. Check the SHA-256 digest on the release page before running a download.

## Recover files

1. Open **Restore WindowsOld** from Start, or launch **Restore.exe**. Approve the Windows administrator prompt.
2. On **Recovery**, choose a folder such as `C:\Windows.old`, `D:\Windows.old`, `E:\Backups\Old PC` or the root of a dedicated previous installation drive. The selected folder must directly contain Users or Program Files. Selecting an entire drive includes other eligible items at its root.
3. Check the destination and available space. The destination is the current Windows system drive. Use **Settings** to change options for this session.
4. Select **Scan files**. Review the estimated size, errors and planned destinations in **Activity logs**. Scanning writes a log and does not copy your files.
5. Select **Recover missing files**. The app shows the current path, progress, copied bytes, existing items and errors. Cancel stops between operations. You can scan again to pick up missing items.
6. Open **Recovered files** and inspect the **Review** folder. Check for errors before retiring the original drive.

## What happens to each item

| Situation | Action |
| --- | --- |
| Missing file | Copy to a temporary file beside the destination, compare SHA-256 hashes of the main data streams and rename into place without replacement. |
| Existing file, including a different version | Leave the destination untouched. The old version remains on the source drive. |
| Existing folder | By default, look for missing files inside. Enable **Skip existing folders** to skip existing application and personal subfolders as a unit. |
| Missing profile on this PC | Copy under Review to avoid exposing a new profile directory or associating it with the wrong Windows account. |
| Access denied | Log the error. Optional backup mode can retry eligible items into a separate review directory. |
| Links, junctions, legacy staging directories | Skip and log them. |
| Cloud-only file | Use the original cloud provider to obtain its contents. A placeholder alone does not contain the data. |

The app checks Program Files, Program Files (x86), ProgramData, Users and other eligible top-level items. It recognizes Public and Default, personal folders, AppData Local, LocalLow and Roaming, and both Start menu paths. Even with folder skipping enabled, it looks inside these shared containers.

The Windows folder, boot and recovery directories, system volume information, recycle bin, paging files and setup remnants are excluded. Selected Windows-managed data, package directories, profile registry hives, Codex state and Startup entries go to Review. Check the plan for exact paths.

### Settings

- **Skip existing folders** preserves the earlier folder-level behavior. Leave it off to fill gaps such as missing screenshots in an existing Pictures folder.
- **Retry protected items** uses Windows Robocopy backup mode for eligible access errors, with no replacement of existing files. Output goes under `Review\Protected`. These operations report Robocopy status separately and do not have individual SHA-256 checks. Backup copies may need additional free space. Windows can still deny access.
- **Install UltimateWinUI** downloads the latest stable [UltimateWinUI](https://github.com/cyroz1/UltimateWinUI/releases/latest) installer for the system architecture after a successful pass. The app checks the GitHub release URL and SHA-256 digest before launching setup. This optional step needs internet access.

> [!WARNING]
> UltimateWinUI Cleanup can delete Windows.old and installed Xbox games. Do not use it until your files are safe.

## Logs and recovery after interruption

Logs are local and contain full paths. Keep them private. The app writes to the profile running the elevated process.

| Location | Contents |
| --- | --- |
| `%LOCALAPPDATA%\Restore-WindowsOld\Logs` | Scan plans, verified file hashes, skipped paths, cancellation and errors |
| `%LOCALAPPDATA%\Restore-WindowsOld\Review` | Items kept outside live locations |

Search logs for `PLAN`, `EXISTS`, `VERIFIED`, `BACKUP` and `ERROR`. A hard interruption may leave a `.recover-*.tmp` file. Its name is deterministic for that destination. A retry reports the conflict instead of accumulating extra copies. Check the corresponding STAGE entry and preserve the source before moving any incomplete file aside.

Version 1 used whole-folder `.restore-<GUID>` staging copies. Do not bulk-delete them. Verify their contents against an independent copy first, including alternate streams. Version 2 does not create those folders or remove old ones automatically. The repository batch file is a compatibility launcher that opens an installed or adjacent copy of the app, or links to the release page.

Moving data between Windows installations cannot recreate accounts, register services, transfer every permission, restore licenses or decrypt data tied to the old account. Reinstall applications and drivers as needed.

## Build and test

Use an x64 Windows machine with .NET 8 SDK and WiX 5.0.2 on PATH. The build uses a self-contained Windows App SDK deployment.

```powershell
dotnet tool install --global wix --version 5.0.2
.\Build.ps1
```

Run `dotnet run --project Tests` to test the copy engine in temporary directories. Build outputs are in `dist`. Remove the installed app through **Settings → Apps → Installed apps**. Keep or remove your recovery logs and reviewed files separately.
