# Restore-WindowsOld

**[Download Restore-WindowsOld.bat from the latest release](https://github.com/cyroz1/Restore-WindowsOld/releases/latest/download/Restore-WindowsOld.bat)** · [Release notes](https://github.com/cyroz1/Restore-WindowsOld/releases/latest)

Move missing programs, user files, settings and shortcuts from a previous Windows installation into a fresh Windows installation. One batch file contains the entire restore script and launches the latest [UltimateWinUI installer](https://github.com/cyroz1/UltimateWinUI/releases/latest) after a successful transfer.

> [!WARNING]
> **Confirming the selected source starts moving files immediately.** Use a backup. Moving files out of a bootable installation can break it. There is no preview prompt or automatic rollback. Back up important files first. Only restore a trusted installation, since the script can bring back executables and startup shortcuts.

## Run it

1. Locate the previous installation. It must contain a direct `Users` or `Program Files` folder.
2. Download the batch file above. Double-click it and approve the Windows UAC prompt.
3. Choose the installation folder, such as `C:\Windows.old`, `D:\Windows.old`, `E:\Backups\Old PC` or the root of a dedicated backup drive. Choose the parent of `Users`, not the Users folder itself. If you select a drive root, other eligible root items will also move.
4. Check both paths. Choose **Yes** to move files to the running Windows system drive. Cancel the picker or choose **No** to exit without moving files or launching setup.
5. Review the transfer summary and follow the UltimateWinUI setup prompts. Setup requires internet access and x64 or ARM64 Windows.
6. Check your files, shortcuts and applications. Review anything left in the selected folder before deleting it.

> [!CAUTION]
> UltimateWinUI's **Cleanup** feature can delete Windows.old and installed Xbox games. The batch file launches setup and does not run Cleanup.

## Selecting a source and moving across drives

Use a local fixed or removable drive. The picker rejects network drives, links, mounted folder paths and the active system drive root. On the system drive, keep the backup outside Windows, Users, Program Files, Program Files (x86) and ProgramData. The destination is always the current Windows drive.

- **Same drive** uses filesystem moves. The app does not copy and rehash each file.
- **Different drive letters** use a temporary `.restore-*` entry next to each missing destination. The script copies files, compares SHA-256 hashes of the main data streams, and skips nested links and junctions. It renames the staged entry into place only after verification, checks each source file again before deleting it and removes only empty source directories. Allow enough free space for the data being restored.
- **Interrupted transfers** can leave a staging entry or duplicate files. Copy or verification errors before publication leave the source entry intact. A later deletion error can leave some originals behind. Review both paths before cleaning up. Reruns skip destinations that already exist.

## What moves and what stays

The script compares names at the destination. It does not compare timestamps, sizes or file contents. Anything already present when the script runs counts as existing, including software installed after Windows setup.

| Destination | Action |
| --- | --- |
| Missing file | Move the file to the equivalent path. |
| Missing folder | Move the folder as a unit on the same drive. See cross-drive behavior below. |
| Existing file | Leave both versions where they are. |
| Existing ordinary folder | Skip the entire old folder, including unique files inside it. |
| Existing structural folder listed below | Inspect its immediate children and apply the same rules to each. |

For example, if `C:\Program Files\Google` exists, everything under the old Google folder stays in the selected source. If `C:\Program Files\Steam` is missing, the whole Steam folder moves. An existing Documents folder is inspected, but an existing `Documents\Projects` folder is skipped as a unit.

## Restore order and coverage

The script checks **Program Files**, **Program Files (x86)**, **ProgramData** and **Users**, in that order. It then checks other items at the root of the selected installation. Each destination keeps the same relative path on the system drive.

### Profiles and personal files

The script matches folders under Users by name, including Public and Default. A missing profile moves whole, including any registry hive files. Moving a profile does not create a Windows account or associate it with a new username.

Inside an existing profile, the script excludes `NTUSER.*` and checks the contents of these existing folders.

- Desktop, Public Desktop, Documents, Downloads, Music, Pictures and Videos
- Favorites, Links, Contacts, Saved Games, Searches and 3D Objects
- OneDrive, Libraries, AccountPictures and AppData

Missing custom folders and loose files can move too. Desktop shortcuts follow the same name checks as other files.

### AppData and Start menus

The script looks inside `AppData\Local`, `AppData\LocalLow` and `AppData\Roaming`. Existing application folders are skipped, including an existing `Local\Programs` folder.

It also checks the intermediate directories along both Start menu paths, including the Start Menu and Programs directories themselves.

| Scope | Path relative to the system drive |
| --- | --- |
| Per user | `Users\<name>\AppData\Roaming\Microsoft\Windows\Start Menu\Programs` |
| All users | `ProgramData\Microsoft\Windows\Start Menu\Programs` |

Missing shortcuts and folders can move. Existing subfolders under Programs, including Startup, are skipped. A missing Startup folder can move with all its shortcuts.

### Other drive-root items

The final pass can move missing folders such as `C:\Games`, `C:\Tools` and `C:\Projects`, along with eligible loose files. It skips the four locations already processed and these names.

```text
Windows                 Windows.old             Recovery
Boot                    EFI                     System Volume Information
$Recycle.Bin            $Windows.~BT            $Windows.~WS
PerfLogs                Documents and Settings  Config.Msi
bootmgr                 BOOTNXT                 pagefile.sys
hiberfil.sys            swapfile.sys            DumpStack.log.tmp
```

## How the launcher works

The batch file passes its full path to an elevated Windows PowerShell process using an encoded command. PowerShell reads the code after the `:RESTORE_PAYLOAD` marker in the same file and runs it in memory with `-Apply -IncludeRoot`. The launcher waits for the process to exit and pauses before closing.

The embedded PowerShell supports preview, profile mapping, an alternate root and skipping setup. The double-click launcher uses fixed settings and does not forward command-line arguments. Adding a preview switch to the batch filename will **not** prevent moves.

The script checks the base directories, creates missing destination containers as needed and includes hidden entries. It skips links and junctions it encounters directly. On the same drive, links inside a folder moved whole are not individually checked.

## Results and troubleshooting

| Counter | Meaning |
| --- | --- |
| Preview | Proposed moves in the embedded script's preview mode. Normally zero when double-clicked. |
| Moved | Entries transferred successfully. A whole folder counts once. |
| Skipped | Entries left in place because of a collision or link. Explicit exclusions do not count. |
| Failed | Transfer errors, such as access denied or a locked file. |

Individual transfer errors generally allow other entries to continue. A failed transfer prevents setup from launching. Earlier moves remain in place even if a later transfer or setup fails. If you run the batch file again, it checks the current destination and can launch setup again even when zero files move.

Moving program files does not register services, install drivers, migrate registry settings, repair permissions or restore licenses. Some apps may need reinstallation. Old shortcuts can still point to a previous username or drive.

## UltimateWinUI setup

After a successful transfer pass, the script queries GitHub for the latest stable UltimateWinUI release. It requires one matching x64 or ARM64 installer, checks its download URL and compares the downloaded file's SHA-256 hash with the digest published by GitHub. A mismatch stops setup.

The script launches the verified installer, waits for it to finish, reports a nonzero exit code as an error and attempts to remove the temporary installer afterward. A network or installer failure does not undo the migration.
