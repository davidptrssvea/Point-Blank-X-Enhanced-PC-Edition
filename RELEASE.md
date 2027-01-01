# Point Blank X – Enhanced PC Edition v0.3.5

**Setup can now tell you which file stopped the installation.** If v0.3.4 showed “Build failed”, download **PointBlankX-Setup.exe**, select the extracted game folder and choose **Check files**. You can run this check without installing or updating the game.

> [!IMPORTANT]
> **No game files are included.** You need your own original **A63** arcade build. These two items must sit side by side.
>
> - `PBX100-2-NA-MPR0-A63.exe`
> - `PBX100-2-NA-MPR0-A63_Data/` including all original subfolders
>
> A64 is a different revision. Renaming its files will not make it compatible.

## What's new

- **Check files** compares 648 files with the A63 reference using SHA-256. Install and Update run the same check before copying.
- **View report** lists all file issues found in one pass. Setup distinguishes missing, locked, empty, unreadable and modified files. It also reports the build step, relevant compiler codes and PowerShell errors.
- **Copy diagnostic report** copies the report for a support request. It uses relative game filenames and omits absolute paths, player keys and raw console output. Nothing is uploaded automatically.
- A modified runtime file stops installation. A readable, nonempty media file with a different checksum produces a warning. Restore the original media if you see problems.

## Install or update

1. On Windows, run **PointBlankX-Setup.exe** with .NET Framework 4.8, Windows PowerShell 5.1 and 2.5 GB free. The installer is unsigned.
2. Select your original A63 game folder. Choose **Check files** and review any reported errors. Close the game or other apps holding locked files, then run the check again.
3. Choose a separate writable install folder and select **Install**. To update a previous PC Preview setup installation, close the game and launcher, select the existing installation folder and choose **Update**. Setup keeps existing saves, scores, initials and the player profile.

For manual setup, extract **PointBlankX-PC-Preview.zip** into a new folder and run **Build.cmd**. To check files without building, run `.\Build.ps1 -CheckOnly -PickSource` in Windows PowerShell from the extracted mod folder.

**SHA256SUMS.txt** contains the checksums for both downloads. You can verify the installer in PowerShell with `Get-FileHash .\PointBlankX-Setup.exe`.

This pre-release focuses on setup and diagnostics. Gameplay is unchanged. Physical gamepads and dual light guns still need hands-on validation.
