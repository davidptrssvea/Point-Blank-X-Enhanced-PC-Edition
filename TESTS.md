# Point Blank X A63 test report

## Build and save integrity

The builder compares 648 SHA-256 values against the A63 manifests. Runtime mismatches block installation. Changed, readable media produce a warning. Missing, empty or inaccessible files stop the build. The Unity 5.1.3f1 player runs the original managed game in a separate PC folder. The source files are left in place. The patch preserves 6,357 methods, separates credit and service error tests from Start, disables the ticket dispenser wait and prevents operator clock changes from reaching the PC.

The C# installer and manual ZIP produce `Assembly-CSharp.dll` with SHA-256 `E687BD7440E8D81C7D4775ACEDD3AAF6BBF0C847CFE24CBE235A75A8B3A12281`. The installed game and desktop helper have no references to the test input module. The upgrade checks hashes of the existing save files and player profile before and after installation.

## Setup diagnostics in v0.3.6

Run `.\installer\BuildSetup.ps1 -Out .\dist -Tests` in a fresh output folder. The test executable runs an off-screen setup form against disposable files. It checks A64 detection, a locked executable, missing and empty files, modified runtime and media files, checks before copying, report refresh, and the copy button using a test clipboard sink. It checks that local paths and raw compiler text stay out of the report. The release executable excludes the test entry points.

To verify a complete A63 copy without installing, use **Check files** or run `Build.cmd --check` from the extracted manual ZIP. The two manifests should contain 35 runtime and 613 media entries.

The test build also creates `SetupSmoke.exe`. Pass the release EXE, an A63 folder, a disposable destination and one of `check`, `fresh` or `update`. It clicks the actual setup buttons off-screen in Portable mode. Use only a disposable setup installation for update tests. Compare the profile, saves, initials, scores, backups and patched assembly before and after the update.

For the PowerShell regression test, run the previous and current file checks in separate processes with the process policy set to `Restricted`. Keep the machine and user policies unchanged. Verify that v0.3.5 stops at 0 of 648, then check all 648 entries, perform a fresh install and upgrade a disposable v0.3.5 installation using v0.3.6. Repeat with a renamed download such as `PointBlankX-Setup (1).exe`. Run both manual ZIP commands in the same restricted environment.

The release verification script checks the ZIP against the source tree, rejects PowerShell scripts and shell dependencies in the player code and checks the installer's embedded ZIP against the public manual download.

## Setup and post-game display

- Two simulated light guns signed separate local records as DAV and ÅKE after a real stage at 1280 × 720 and 2560 × 1080. The latter used the white tracking border. Holding the trigger entered one letter and DEL removed one letter. A tied-score replay associated each name with its own run. The input simulation advances by frame so a stalled screenshot cannot skip a shot.
- A score below the cutoff went straight to the board. SKIP left the corresponding score unnamed. With no input, a qualifying solo run advanced to the board after 25 seconds. The launcher checks read the same initials from disk for stages and totals, including after upload, and rendered two different names tied for second. Tests cover invalid initials, a tie for fifth, sixth place, zero points and independent friends rankings.
- The friend setup installed to a path containing a space. Running the installer again preserved the test profile and save file. The packaged build uses a normal user account and keeps the original game outside the install directory.
- Simulated mouse and gamepad input highlighted overlapping and separate tiles at 1280 × 720. A second run moved the pointer across all four choices at 2560 × 1080. The highlight uses the game's own UI button hit test.
- The dual-player test displayed two top-five lists using simulated events and sample local records. The test skip returned to the title after 2.5 seconds. The 2560 × 1080 solo test returned after 10 seconds, then completed a second round. One earlier timed QA exit stopped responding during a new scene load. The longer repeated test exited normally.
- The .NET ranking tests cover guest slots, device separation, tied scores, cached friends, personal bests and sharing disabled. Player keys are excluded from the temporary game display data. Physical cabinet buttons and light guns still require hands-on testing.

## Display and controls

Gameplay testing used a separate QA build of the actual engine with simulated controls. The short final-screen test advances from a real stage to the final result scene, so those points are test data.

| Configuration | Observation |
| --- | --- |
| 1280 × 720, 120 fps target, light gun setting | A simulated shot selected a normal tile. A separate QA fixture marked the Practice tiles as Insane and waited for the timer to expire. Both selections kept the gold frame and thumbnail colours stable over 120 sampled updates. Both reached a playable stage. |
| 3840 × 2160, 60 fps target, light gun setting | The same Insane timeout fixture kept its selected border and thumbnail visible for all 60 sampled updates and reached stage H07.P. |
| Free Play on, two simulated gamepads | Both players joined at the title without inserting credits. Both recorded final scores. |
| Free Play off, two simulated gamepads | The test inserted six credits. Both players joined and recorded final scores. |
| 1280 × 720, two simulated gamepads | Both players added credits or joined through the controller input path. D10.P produced 1,724 and 956 stage points. The final events held 21,724 and 20,956 and both were classified as gamepad. |
| 3840 × 2160, Borderless | Windows reported a 3840 × 2160 client area matching the monitor with no window decoration. Unity stayed in windowed mode from the title through Game Over. Simulated mouse P1 and gamepad P2 recorded separate final scores of 12,023 and 22,095. |
| 2560 × 1080 | A previous vertical aiming offset in stage selection was corrected. A two-player run completed H12.P, C08.P and B09.P and returned to the title. Eight events were saved. |
| 3440 × 1440 | A two-player run completed three stages and wrote eight events. |
| 3200 × 900 | Two simulated pointer device handles produced 1,718 and 914 points on F14.P. The outermost three pixel rows and columns were white with the border enabled. |
| Windows Raw Input | The QA build located its Unity window and attached the input callback. Tests covered device pairing, short and held triggers, focus release and re-pairing. |

The XInput test called the Windows API and found no physical pads. Synthetic samples checked stick dead zones, precision aiming, both fire controls, credit edges, Start, exit hold and focus loss. Physical pads, dual light guns, mixed driver configurations, exclusive fullscreen and native 5120 × 1440 still need hands-on testing.

### Frame update timing

| Target fps | Stage | Samples | Mean fps | Median ms | 95th percentile ms | Max ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 60 | G13.P | 789 | 60.16 | 16.59 | 17.19 | 59.33 |
| 120 | C06.P | 1,109 | 120.91 | 8.24 | 8.71 | 43.26 |
| 120 | D12.P | 2,419 | 121.43 | 8.23 | 8.95 | 13.20 |

These measurements cover different game stages. They describe engine update intervals. A trigger-to-display comparison needs the same display and stage, a high-speed camera and repeated physical shots. The 120 fps mode remains experimental.

## Score and launcher checks

- The six stage events for D10.P, G03.P and C06.P matched the game's CSV output. A later accuracy adjustment can change a previous stage bonus. The final event therefore uses the game's own total.
- Local tests cover authentication, recovery after restart, duplicate submissions, invalid data, key replacement, revocation, backups, recent activity and separate personal bests per device.
- Two simultaneous local claims for the same invite produced one success. Replacing a pending code invalidated the original. The .NET client exchanged a lower-case code for P2 and accepted an existing P1 key.
- Cloudflare rejected used, expired and cancelled codes. A replacement code disabled the previous key immediately and restored access to the same scores. The host's existing profile could still read the league.
- An isolated test league on Cloudflare received scores from two .NET players. Different devices retained separate bests for the same player, including after lower-scoring attempts. Changed device types on duplicate event IDs were rejected. Chromium tested the English page, player keys, category selection, stage filters, logout and a 390-pixel viewport. Temporary test leagues were removed.
- WPF tests render the home, settings, league and results screens. They check tied ranks, recent activity, local de-duplication, cancelled key edits, Windows profile protection, per-device filters and resolution restoration after leaving Borderless.
- The host launcher read the live player list. An isolated local D1 league exercised the launcher controls for invitations, Unicode player names, renaming, revocation and restoring access. Additional UI tests covered cancellation, the invitation message, unavailable connections and protection for the current P1. Player builds hide the management screen.
- Direct Start launched and waited for the QA game from a different working directory, then returned exit code 0 without writing a profile. That test used a separate mutex, a hidden game window and a simulated Insane timeout. Both shipping entry points returned exit code 2 silently when another launcher was open. The cabinet build has no WPF or host tools.
- Both Arcade editions passed the library, keyboard navigation and upgrade checks. The usual portable No-Artwork installation linked all 12 games, retained the previous 11 entries and their artwork, and generated the correct menu, direct launch and settings commands.

## Repeating tests

Run `.\launcher\BuildLauncher.ps1 -Tests` and `python -m unittest discover -s .\league -v`. For browser tests install Playwright and its Chromium browser, then run `python .\tests\roundtrip.py`. The default uses temporary example data and a loopback server. A folder of simulated JSON events can also be supplied.

Use `.\Build.ps1 -TestBuild` only in a separate working folder with your own A63 source. The QA module simulates input, takes screenshots and can shorten progression for testing. Never submit QA results to a real competition. Coverage has focused on Practice. A physical tournament, full continues and all remaining modes still need validation.
