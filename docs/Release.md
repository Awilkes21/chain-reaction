# Windows playtest build

## Run the game

Extract the entire ZIP into a writable folder, then open **ChainReaction.exe**. Keep the executable, data folder and PCK together. The package includes the engine, .NET runtime and notices. The graphical Lab is a separate tool and can be left out of a player test.

Try **Practice Circuit** with T. F1 opens the guide, M toggles sound and O opens settings from the main menu. Press Esc to return to the menu during a run.

If something goes wrong, open **Playtest Data → Export diagnostics → Open folder**. Review `diagnostics.txt` before sharing it. Include the version shown in-game, the steps you took, the expected result and the actual result. If possible, include a screenshot of the problem. Diagnostics always stay local. Recording to JSON and [sharing new runs](Telemetry.md) are independent opt-ins.

## Save recovery

The editor and packaged desktop game use the same local profile. On Windows the usual folder is `%APPDATA%\Godot\app_userdata\Chain Reaction`. Close the game before copying files, and avoid running two instances against the same profile.

| File | Purpose |
| --- | --- |
| `shift-v1.json` | Most recent settled run, with replay snapshots when available |
| `shift-v1.json.bak` | Previous valid run document after a successful replacement |
| `shift-v1.json.rejected` | Last damaged or incompatible primary replaced by a new save |
| `preferences.json` | Controls, accessibility preferences and recording permission |
| `playtests-v1.json` | Local playtest history, separate from the run and backup |
| `sharing-v1.json` | Online consent, private participant secret and queued uploads. Never share this file. |
| `sharing-stop` | Fallback withdrawal marker if the sharing file could not be replaced |
| `runtime-status.json` | Bounded technical fault journal and clean shutdown marker |
| `exports/diagnostics.txt` | Manually generated diagnostic report |

The game validates both the new save and any existing primary before replacing the file. The first successful save creates a primary. Each subsequent successful replacement of a valid primary keeps that document as the backup. A damaged primary goes to the rejected slot on the next write, preserving the working backup. An inaccessible primary blocks replacement. If access fails, close other instances and check that the profile folder is writable.

Startup tries the primary first and then the backup. Replay incompatibility can drop footage while preserving the run. If neither file validates, preserve a copy of the whole folder before trying an older build or taking a new save. The backup rolls on save events, including edits. It is not a permanent archive of the last completed run.

The diagnostic report includes the game version, OS family, architecture, runtime, display mode, window size, audio driver, autosave status and up to 12 recent faults. The journal records categories and restricted method or type names, omitting free-form error messages, source paths, seeds and run data. An unclean shutdown may indicate a crash, power loss or forced quit. An abrupt native crash may leave only that marker. A failure before the game initializes can prevent the logger from starting.

## Build locally

Use Windows x64, the .NET 10 SDK, Godot 4.8 .NET and its matching Windows release export template. Set `GODOT4` to the Godot .NET executable if it is elsewhere than the default installation in `C:\Godot`. Set `NUGET_PACKAGES` if your runtime packages use a custom location. Existing project-local SDK and template caches under `.godot` take precedence. Allow package restore on the first build.

From the repository root, run the following commands.

```powershell
.\tools\Package.cmd --check
dotnet test Tests -c Release
.\tools\Package.cmd
```

The check verifies the engine path and template availability. The .NET file-based packaging tool shares `ReleaseInfo.Version` with the game. Change it in [Logic/ReleaseInfo.cs](../Logic/ReleaseInfo.cs) when preparing a new release. Use the same Git revision, SDK, engine and export templates to repeat the procedure. ZIP timestamps and generated binaries can vary.

Each build uses a fresh staging folder. The tool exports the Windows preset without opening a window or playing audio, includes the exact engine and runtime notices, compresses the game and runs the gameplay audit on the extracted ZIP. The audit uses the dummy audio driver and disposable recovery fixtures. A failed process, missing recovery or gameplay check, or logged engine error during the audit prevents a replacement. See the printed staging path for the logs of a failed attempt.

For a local collector use `.\tools\Package.cmd --collector http://127.0.0.1:5088`. This creates a separate `-local-win-x64.zip` for the machine running Docker. [Hosted packages](Telemetry.md#host-a-closed-test) take an explicit HTTPS origin. Both run the same silent audit with networking disabled.

The default offline outputs for this version are `dist/ChainReaction-0.1.1-alpha-win-x64.zip`, its `.sha256` checksum and its `.audit.log`. Rebuilding the same version replaces those files after verification. No packaging command publishes an artifact or changes Git. This is an unsigned local build.

## Manual checks before wider distribution

1. Extract on a Windows x64 machine without the SDK or editor. Check first startup, practice, continuing and starting over.
2. Check windowed and fullscreen at 1080p and 1440p with multiple display scales. Verify drag targets, edge panning, focus changes, menu legibility and reduced motion.
3. Check a complete run, restart in a shop and replay an earlier shot. Use a disposable Windows profile for failure injection.
4. Listen to repeated activations, score effects and menu controls at low volume. Confirm mute persists and regular settings survive a restart.
5. Inspect both exports manually. Confirm practice has no playtest records and the data can be analyzed in Lab.

A same-machine package audit does not establish clean-machine compatibility, subjective audio quality, or first-time player comprehension.
