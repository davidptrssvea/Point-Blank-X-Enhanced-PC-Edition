# Point Blank X – Enhanced PC Edition v0.3.6

**Setup now works without PowerShell.** If v0.3.5 showed “Windows blocked the build script”, download **PointBlankX-Setup.exe** below. Leave your Windows security settings as they are.

> [!IMPORTANT]
> **No game files are included.** You need the original **A63** arcade build. These two items must sit side by side in the same extracted folder.
>
> - `PBX100-2-NA-MPR0-A63.exe`
> - `PBX100-2-NA-MPR0-A63_Data/` including all original subfolders
>
> A64 is a different revision. Renaming its files will not make it compatible.

## What's new

- **Check files** reads the 648 original files directly in the installer. It runs without a script, a compiler or a temporary build folder.
- **Install** and **Update** use the same C# file checks, patcher and launcher builder. The manual ZIP also works without PowerShell.
- **View report** and **Copy diagnostic report** still show the failed step, file issues and relevant error codes. Check the report before sharing. Nothing is uploaded automatically.
- Updating an older setup installation moves the original, unmodified build scripts into the local backup. Your profile, saves, initials and scores stay in place.

## Install or update

1. On Windows with .NET Framework 4.8 and 2.5 GB free, run **PointBlankX-Setup.exe**. The installer is unsigned.
2. Select your original A63 folder and choose **Check files**. If the check reports an error, open **View report** for details. Changed runtime files block installation. Changed, readable media produce a warning.
3. Choose a separate writable folder and select **Install**. To update an existing PC Preview setup installation, close the game and launcher, select the existing installation folder and choose **Update**.

For manual setup, extract **PointBlankX-PC-Preview.zip** into a new folder and run **Build.cmd**. For a file check only, use `Build.cmd --check` from Command Prompt.

**SHA256SUMS.txt** contains the checksums for both downloads. In Command Prompt, run `certutil -hashfile PointBlankX-Setup.exe SHA256` to check your download.

This pre-release changes installation only. The patched game assembly matches v0.3.5. Physical gamepads and dual light guns still need hands-on testing.
