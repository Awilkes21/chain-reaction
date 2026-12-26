# Machine replay

Press **V** for the last shot and **H** for the highest score so far. Both work from the board, shop, shot log and end screen. The production chart opens the best firing of any recorded round.

![A completed run with the best shot, nine quotas and per-round shot counts](ShiftSummary.png)

## Following a chain

* Read the lit rail above the machine from left to right. A copy gets a tag between the tracks. Several copies on one cable share a pulse head. Each individual arrival stays in the event log.
* Watch the windows on the parts. Vault latches the input, releases it on its next activation and shows **EMPTY** after discharge. Free repeats can perform both steps in the same shot. A dry contact passes the signal unchanged.
* The power strip below the sockets moves toward a part for consumption and back toward the meter for a refund. The scope shows remaining energy. The lower log shows the most recent events, with full ledger numbers preserved even as travel rows scroll past unseen.
* The counter credits individual outlets, then Focus, prints and final adjustments. A boss or inspection can take points back. The final shot total and the round total above it are separate. Press **L** outside replay for the last shot's complete ledger.

## Controls

| Action in replay | Input |
| --- | --- |
| Play, pause or replay at the end | Space |
| Scrub | Drag the time strip |
| Step 0.1 seconds | Left / Right |
| Previous or next shot | Up / Down |
| Restart this shot | Home |
| Cycle 1×, 2×, 0.5× and 0.25× | S |
| Loop the current clip | L |
| Hide controls for capture | C |
| Mute or restore sound | M |
| Return to the run | Esc or Enter |

Replay speed is independent of normal firing speed. Even a shot fired with **SKIP** is recorded. The reel includes only the current run. New Run and Retry replace it. Saves from before this feature start recording on the next shot. A rules change that invalidates the recorded results discards the incompatible reel while preserving the settled run.

## Capture a movie

From PowerShell in the project root, build the desktop game and use Godot's movie writer. Set `$godot` to your Godot 4.8 .NET executable. Use a fresh destination for each recording. These commands specify the Dummy driver so the game sends sound to the file without playing it through the speakers.

```powershell
$godot = 'C:\Godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe'
dotnet build ChainReaction.csproj -c Debug
& $godot --path . --audio-driver Dummy --fixed-fps 60 --write-movie .godot/best.avi -- --capture-best
```

The window closes after rendering the saved highlight. There must be a compatible recording of the best shot. The capture reads the desktop save without writing game actions.

For a repeatable two-shot sample without any player save, use the audit's Classic seed 27 run. The audit writes `.godot/audit-win.json`. The demo renders its best shot, the final Governor shot and the victory screen. It uses the same event timeline as normal play.

```powershell
& $godot --path . --headless --audio-driver Dummy -- --audit
& $godot --path . --audio-driver Dummy --fixed-fps 60 --write-movie .godot/demo.avi -- --capture-demo
ffmpeg -n -i .godot/demo.avi -c:v libx264 -crf 16 -pix_fmt yuv420p -movflags +faststart -c:a aac -b:a 192k .godot/demo.mp4
```

The optional conversion needs FFmpeg. The sample capture on Windows produced 655 frames at 60 fps with stereo sound. Frame timing, compression and the audio mix can vary across machines. Save the exported movie separately before replacing a run or clearing the Godot cache.
