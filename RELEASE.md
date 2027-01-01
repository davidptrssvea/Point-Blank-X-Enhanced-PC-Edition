# Point Blank X for Windows · PC Preview v0.3.4

Play the A63 arcade version with a mouse, a mouse-compatible light gun or an XInput gamepad. Sign a local high score by shooting your initials and compare results with friends in a private league.

> [!IMPORTANT]
> **No game files are included.** You need your own complete, extracted and unmodified **Point Blank X A63** arcade build. These two items must sit side by side.
>
> - `PBX100-2-NA-MPR0-A63.exe`
> - `PBX100-2-NA-MPR0-A63_Data/` with all original files and subfolders
>
> Keep the entire data folder, including `mainData`, `Managed`, `Mono`, `Plugins`, `Resources`, `Videos`, all levels and every asset and resource file. The EXE alone will not work. Setup verifies the original build and creates a separate PC copy.

## Install

You need Windows, .NET Framework 4.8, Windows PowerShell and 2.5 GB of free space. You can play offline without a league account, DemulShooter, TeknoParrot or BepInEx.

1. Download **PointBlankX-Setup.exe** from Assets. For manual setup, extract **PointBlankX-PC-Preview.zip** and run **Build.cmd** instead.
2. Select your original A63 executable. Install to a separate writable folder outside the game source.
3. Open **PointBlankX.exe**, choose your controls in **Settings** and select **Play**. Free Play is on by default. Press **1** or **Start** to join. Use **2** or the second controller's **Start** button for P2.

For cabinets, set the frontend to **PointBlankX.Direct.exe** with no arguments. Configure the launcher once and close it before starting a session.

## Highlights

- **Arcade initials.** Finish in your category's local top five and shoot one to three letters, then shoot **SAVE**. If both players qualify, P1 goes first. Initials appear in the game and launcher. Private leagues keep each player's league name.
- **Local and private scores.** Compare full games or individual stages. Rankings separate mouse, light gun, gamepad and keyboard. Local play is the default. Join a friend's server with their HTTPS address and one-time code, or run the optional server using **League.cmd**.
- **Two-player controls.** Combine devices or pair two independent pointers. With two guns, select Light gun for each player, then pull P1's trigger first and P2's second on the title screen.
- **Cabinet display.** Choose Borderless, Fullscreen or Windowed. Toggle the crosshairs with **F3** and the tracking border with **F4**. Available mini-games show a yellow outline when targeted.
- **Sveakungen Arcade.** Compatible versions can open the launcher, game settings or Direct Start.

## Updates and checksums

Close the game and launcher. For a previous PC Preview setup installation, select the existing installation folder and choose **Update**. For a manual build, use a fresh folder and back up `PC\Save` and `profile.dat` first. Keep profiles and player keys private.

**SHA256SUMS.txt** contains the checksums of the installer and manual ZIP. Run `Get-FileHash .\PointBlankX-Setup.exe` in PowerShell to check the installer.

## Preview limitations

Physical gamepads and dual light guns still need hands-on validation. The input tests use simulated devices. The player selects the scoring category for mouse-compatible guns. The 120 fps option is experimental. Some fixed artwork and video can retain side bars on ultrawide displays.
