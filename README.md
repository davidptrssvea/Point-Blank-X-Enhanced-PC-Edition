# Point Blank X – Enhanced PC Edition v0.3.6

An unofficial PC mod and launcher for the A63 arcade build of Point Blank X. Play with a mouse, an XInput gamepad or a mouse-compatible light gun. The launcher shows local high scores and can connect to a private league for friends.

**Bring your own complete A63 game folder.** The mod includes no game files. You need Windows, .NET Framework 4.8 and 2.5 GB of free space.

**Saw “Windows blocked the build script” in v0.3.5?** [Download the v0.3.6 installer](https://github.com/davidptrssvea/Point-Blank-X-Enhanced-PC-Edition/releases/download/v0.3.6/PointBlankX-Setup.exe) and choose **Check files**. File checks, installation and updates now run without PowerShell. Leave your Windows security settings as they are.

## Download

Open [Releases → v0.3.6 → Assets](https://github.com/davidptrssvea/Point-Blank-X-Enhanced-PC-Edition/releases/tag/v0.3.6) and choose the installer or the manual ZIP.

| Download | Use it for |
| --- | --- |
| **PointBlankX-Setup.exe** | Guided setup, updates and optional desktop shortcuts. Recommended for most players. |
| **PointBlankX-PC-Preview.zip** | Manual setup with Build.cmd. Extract the whole ZIP first. This option also works without PowerShell. |
| **SHA256SUMS.txt** | Optional download verification. In Command Prompt, run `certutil -hashfile PointBlankX-Setup.exe SHA256` and compare the result with the matching entry. Use the ZIP filename to check the manual package. |

[Required game files](#required-game-files) · [Check files](#check-files-and-troubleshooting) · [Windows setup](#windows-setup) · [Cabinet setup](#direct-start-for-arcade-cabinets) · [Controls](#controls) · [High scores](#high-scores) · [Release notes](RELEASE.md)

![Launcher with the local light gun leaderboard and example initials](preview/local-initials.png)

## Required game files

> [!IMPORTANT]
> **Use arcade build PBX100-2-NA-MPR0-A63.** The EXE alone will not work. Extract the original executable and its entire matching data folder into the same directory.

```text
Point Blank X/
├── PBX100-2-NA-MPR0-A63.exe
└── PBX100-2-NA-MPR0-A63_Data/
    ├── mainData
    ├── Managed/                  (including the original Assembly-CSharp.dll)
    ├── Mono/                     (including mono.dll and its configuration)
    ├── Plugins/
    ├── Resources/
    ├── Videos/
    │   └── InstructionVideos/
    ├── level0 … level230
    ├── resources.assets and resources.resource
    └── sharedassets*.assets and sharedassets*.resource
```

Keep the whole `_Data` folder intact. If your game is in a ZIP or RAR, extract it first. Use unmodified A63 files. Renaming a different revision or selecting a previously patched PC copy will not give you a compatible source.

The builder checks the SHA-256 digests of [35 runtime files](A63.sha256) and [613 level, asset, resource and video files](A63.media.sha256). A complete A63 source has 231 levels, 233 `.assets` files, 51 `.resource` files and 98 AVI videos, including 94 in `Videos/InstructionVideos`. If a check fails, restore the original files from your own copy and retry. Do not mix files from different builds.

The builder supplies its own `Setting.ini` and creates a separate PC copy. You do not need existing saves, DemulShooter, TeknoParrot or BepInEx. Leave the original game directory unchanged.

## Check files and troubleshooting

If setup failed, select the original game folder in **PointBlankX-Setup.exe** and choose **Check files**. The check runs locally without installing the game or changing the source. It scans the same 648 files that **Install** and **Update** verify before copying. The folder label alone only identifies the selected build.

Choose **View report** to see every issue found in the scan. Use **Copy diagnostic report** to copy the results to the clipboard. Review the report before sharing. The report includes the setup version, Windows and .NET versions, build step, file counts and relevant error codes. It uses relative game filenames and omits absolute paths, raw console output and player credentials. Nothing is uploaded automatically.

| Finding | What to do |
| --- | --- |
| A64 detected | Use an original A63 build. Renaming the EXE or data folder does not convert it. |
| MISSING or EMPTY | Extract the listed file again from your complete A63 copy. Keep the directory structure intact. |
| LOCKED | Close the game or the app holding the file open, then run the check again. |
| DENIED, LINK, LONG_PATH or UNREADABLE | Use a shorter local path and fully extracted files. Check folder permissions and avoid symbolic links or junctions. |
| HASH_MISMATCH | Restore the original A63 runtime file. Check for a different revision or a previously patched copy. The report shows the first 12 characters of each checksum. |
| MEDIA_CHANGED | A readable media file differs from the reference. This is a warning. Restore the original if you encounter problems. |
| Windows blocked the build script | Check the version in the top-right corner. Open v0.3.6 and select the original files again. Earlier versions rely on PowerShell. |
| Build failed after verification | Check the reported step and the compiler or Windows error code. Use a writable local folder and check your .NET Framework 4.8 installation. Share the diagnostic report if the error persists. |

![Windows Setup with Check files, View report and Copy diagnostic report](preview/setup.png)

## Windows Setup

Run **PointBlankX-Setup.exe**. The installer builds a separate PC copy using the A63 files above.

1. Choose **Browse** to locate the original game executable or drag it into **Original game files**.
2. Select a separate writable folder under **Install location**. Keep the original game outside this folder.
3. Choose a desktop shortcut, a **Direct Start shortcut** for a cabinet or **Portable** to skip shortcuts. Choose **Install**. Setup verifies the original files and builds the PC version locally.
4. Open **PointBlankX.exe**. Choose your controls in **Settings**, then select **Play**. With Free Play enabled, press **1** or your gamepad's **Start** button on the title screen.

For an update, close the game and launcher. Run the same setup edition with the original A63 source and the existing setup folder. Choose **Update**. The installer backs up replaced program files under `Backups` and keeps the profile, saves and scores. For older manual installations use the ZIP upgrade instructions below.

## Manual ZIP installation

1. On Windows with .NET Framework 4.8, extract the **mod ZIP** into a separate writable folder with at least 2.5 GB free.
2. Run **Build.cmd** from the mod folder. In the file picker, select **PBX100-2-NA-MPR0-A63.exe** from your original game folder. You can also drop the original game folder onto Build.cmd. The builder preserves any existing `PC` folder.
3. Open **PointBlankX.exe**. In **Settings**, choose a display mode and the controls for each player. Save your settings and choose **Play**.
4. **Free Play is on by default.** On the title screen, press **1** for P1, **2** for P2 or **Start** on the assigned gamepad. To use credits, turn off **Settings → Free Play** and insert three credits per player with **0** or **X** on a gamepad.

To upgrade, close the game and build in a fresh folder. Keep your original folder until you have verified the new copy. Back up `PC\Save` and `profile.dat` and transfer them to the new folder on the same Windows account. The profile includes private player keys protected by Windows. Never share your profile, save folders or league database.

## Direct Start for arcade cabinets

Set the frontend executable to **PointBlankX.Direct.exe** in the mod folder. Leave arguments empty. This Windows executable runs the game without a launcher window or command prompt. It waits for the game to close, then exits so the frontend can resume. Press **Esc** or hold **Back + Start** on a gamepad to quit.

Open **PointBlankX.exe** to configure your display, controls, Free Play and league sharing. Save and close it before starting a cabinet session. Both launch paths share one profile and the same saves. With no saved profile, Direct Start uses Borderless, Free Play, a mouse for P1 and keyboard for P2. Scores stay local unless sharing is enabled.

Frontends that already use **PointBlankX.exe** can pass `--direct-play` or `--no-launcher`. Use `--menu` to force the launcher. In Sveakungen Arcade, keep **PointBlankX.exe** as the game path and select **Direct Start**. If the game does not open, check `DirectStart.log` beside the executable and close any other running Point Blank X session.

## Controls

| Action | Mouse, light gun or keyboard | XInput gamepad |
| --- | --- | --- |
| Add one credit when Free Play is off | 0 on the number row | X |
| Join | 1 for P1, 2 for P2 | Start on the assigned controller |
| Aim | Pointer or P2 arrow keys | Either stick |
| Fine aim | Move the pointer slowly | Hold LT while aiming |
| Fire or select | Left click, trigger or P2 Space | RT or A |
| Exit | Esc | Hold Back and Start for 1.2 seconds |

**F3** toggles the crosshairs. **F4** toggles the white border. At the title screen, **Backspace** opens the operator menu. Use the arrow keys and Enter inside that menu. In the launcher, **F5** refreshes scores and **F11** toggles the window size.

### Two players

Choose controls independently for P1 and P2. The first active XInput controller goes to the first player set to Gamepad. If both players use gamepads, connect them in player order. If both use pointers, the game enables Raw Input. Pull P1's trigger first and P2's second on the title screen. Press **F6** to pair them again. Windows must expose the pointers as separate mouse devices. When only one player uses a pointer, the game uses the Windows cursor.

For a light gun that emulates a mouse, select **Light gun** and calibrate it using the manufacturer's software. Enable the white border if your gun needs it. Windows cannot reliably tell a gun from a mouse, so the selected input determines the scoring category. Recoil, cabinet lighting and other hardware outputs are outside this preview.

### Display and latency

- **Windowed** and **Fullscreen** use the selected resolution. **Borderless** fills the monitor at its desktop resolution and keeps your previous selection for when you switch back. The optional white border is a separate light gun setting.
- Available mini-games get a yellow border as either player aims at them. A confirmed tile gets a steady gold outline and stays visible through the countdown, including the Insane artwork and flames.
- **Low latency** requests a maximum render queue of one frame. Unity VSync is disabled. The driver and display affect the result, and tearing is possible.
- **60 fps** is the default. **120 fps** is experimental. Switch back to 60 if timing, animation or input feels wrong.
- The mod adapts menus, crosshairs and HUD elements to ultrawide displays. Some fixed artwork and video can retain side bars. See the [test report](TESTS.md) for coverage and limitations.

## High scores

**Local** shows results from this PC, including offline play. No account or internet connection is required. To compete with friends, open **Private League** and enter your host's HTTPS server address. The default loopback address is for hosting on your own PC. Paste the 10-character invite from your host into **P1 Code or Key** and choose **Connect**. A code works once and expires in 24 hours. The launcher saves the player key for your Windows account. Existing player keys still work.

Check the names and enable score sharing to submit new results. Add a different member from the same league for P2 or leave P2 blank for a local guest. Previously offline scores stay local. For the website, choose **Copy P1 key**, then **Open web leaderboard** and paste the key. Keep it private.

**Friends** shows each player's best result in the selected category. Mouse, Gamepad, Light gun and Keyboard have separate rankings. **Earlier scores** appears only if you have results from before device tracking. Choose the game mode, Solo or Duo, continues and either a full game or an individual stage. Equal scores share a rank. The game's final score includes remaining lives and may differ from the sum of the stage scores. Let the game finish before quitting to record a final score.

### After Game Over

Earn a positive full-game score in the local top five to enter your initials. Ties for fifth count. Each category has its own cutoff based on controls, mode, player count and continues. If both players qualify, P1 goes first. Use your own light gun, mouse, gamepad or keyboard controls, including in Direct Start.

Shoot one to three letters, then shoot **SAVE** or press your Start button. Use **DEL** to erase the last letter. **SKIP** or 25 seconds without input leaves the score under P1 or P2. You can also type letters and use Backspace and Enter. Older records keep their original labels.

Initials appear on this PC for the entire run and its stages. The files in `PC\Save\Initials` stay local, even when sharing is enabled. Friends still see your league name.

![A light gun aiming at V on the initials screen after a local high score](preview/initials.png)

The game shows up to five full-game scores for ten seconds after Game Over, including in Direct Start. Press Start or shoot to return early. A held button must be released first. The current result stays visible even outside the top five. In a two-player game each slot has its own panel. Rankings use matching controls, mode, player count and continue status.

With sharing enabled, a connected player sees friends' bests with the current run included if it improves their best. The final score can appear before the upload finishes. Local guests and offline players see local scores. If a league request fails, previously downloaded league results may be shown with a **Cached** label. With sharing off the display uses only this PC. Player keys stay in the launcher.

**Recent** lists the latest 30 league results across devices, including attempts below a personal best. A counter shows unread results from friends. The launcher refreshes on startup, after play and every 90 seconds while active. The web leaderboard refreshes every 30 seconds while visible.

If the connection drops, the launcher keeps pending files on this PC and the last downloaded leaderboard in the protected profile. It tries to send queued results during play and on exit. Use **Sync now** with sharing enabled to retry. Queues belong to one server, league and member. Replacing a key for that member preserves their queue. **Forget keys** clears the saved connection and cached league scores. Sign out of the web page separately.

This is a friendly competition. The server checks keys, categories and duplicate submissions. Players control their own devices and score files.

## Sveakungen Arcade

In a version of Sveakungen Arcade that includes Point Blank X, choose **Lightgun Shooters → Point Blank X → Game Settings → Locate game**. Select `PointBlankX.exe` beside the built PC folder. **Start** opens the launcher and scores. **Direct Start** uses saved settings and returns to Arcade when the game closes. **Open game settings** opens the controls and display page. The game supports Arcade's custom artwork folder and the No-Artwork setting.

## Hosting a league

If a friend hosts your league, ask them for a one-time invite code and the server address. Send each invite privately. The public launcher lets you join a league and play. Hosts manage the included server through **League.cmd**.

The general PC Preview package includes an optional self-hosted server. Install Python 3.10 or later and run `python -m pip install -r league\requirements.txt`. Run **League.cmd** and choose **1** to create your league, **2** to invite each friend, then **3** to serve it on `http://127.0.0.1:8787`. Keep the console open while serving. Reopen the menu to replace a lost key with **4**, revoke access with **5** or create a verified backup with **6**.

For remote play, put the local server behind an HTTPS reverse proxy. The [Caddy example](league/Caddyfile.example) expects the proxy and server to run on the same host. Replace the example hostname and point your DNS at that host. Keep Python on loopback. Use the same HTTPS origin on every PC. The web service has no administration routes.

The local database is `league\private\scores.sqlite3`. Stop the server and keep a copy of the entire private folder before restoring a backup. Restoring a snapshot also restores membership and key validity as of that snapshot.

## Build notes

From the extracted manual ZIP, run `Build.cmd --check` in Command Prompt to check your original files without installing. To build directly, run `Build.cmd "D:\Games\PointBlankX-A63"` with your own game folder. Build.cmd compiles a local C# builder using .NET Framework 4.8. The patcher uses Mono.Cecil 0.10.4. Keep its [license](tools/Mono.Cecil-LICENSE.txt) with the included `tools\Mono.Cecil.dll`.

**For maintainers only.** The source repository uses PowerShell for release packaging and development tests. These scripts are excluded from both player downloads. To package a source checkout, run `.\installer\BuildSetup.ps1 -Out .\dist` in a fresh output folder, then `.\installer\VerifyRelease.ps1 -Out .\dist` to check the embedded ZIP and generate SHA256SUMS.txt. Packaging does not require the game. Installing and playing require the original A63 files.

Logs are in `PC\Player.log`. Back up that file before restarting to report an issue. Game saves are in `PC\Save\Main` and `PC\Save\Backup`. Score events are stored in `PC\Save\Scores`. Never include player keys, private database files or your entire game installation in a public issue.
