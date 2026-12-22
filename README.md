# Chain Reaction

Build an instrument that turns numbered cells into production runs. Hit nine quotas in three shots apiece. Send one pulse through a bank of amplifiers, split a wave across two tracks, or fold several copies back into a single high-value output.

![A late-round patch bay with a single primary track and two branches](docs/Board.png)

## Play on Windows

Double-click **Play.cmd** to build and play. **Editor.cmd** opens the project in Godot .NET. Press **F5** to run it there. These scripts look for Godot 4.8 .NET in the original installation at `C:\Godot\Godot_v4.8-stable_mono_win64`. Set `GODOT4` to the full path of the .NET engine executable for another location.

The working copy used for development has a private .NET 10 SDK under `.godot/sdk10`. The scripts prefer that SDK. It is ignored by Git and will be lost if you delete the Godot cache. The machine's system SDK 9 cannot build the Godot 4.8 assemblies. On a clean checkout, install the **.NET 10 SDK** and **Godot 4.8 .NET**. Allow NuGet access on the first restore. Import `project.godot` in the editor, build the C# project and press F5.

With a .NET 10 SDK on PATH the regular commands also work from the repository root.

```powershell
dotnet restore ChainReaction.sln
dotnet build ChainReaction.sln
dotnet test Tests
dotnet run --project Lab -c Release -- runs 1000 1
```

No service or asset download is needed to play after building. The panels, cables, oscilloscope, displays and PCM sounds are generated locally. The game uses system fonts with fallbacks. Windows is the tested platform.

## A first circuit

1. Pick a positive cell. Follow the bright cables left to right. Bias adds four, then Gain doubles the result. An empty socket passes the pulse through.
2. Hold the blue Fork over the upper track to the right of Gain. Compare **Test Fit** with the original preview. A single output earns Focus. Two outputs trade that bonus for a second score and more ways to use the other track.
3. Drop the part, then press Space. Both tracks contribute to the same quota. Energy refills on every shot. A dry part passes a signal along unchanged. Use **Preview Log** to check timing, costs and bonuses.
4. Try a gold cell when a clear is already secure. Each unused shot pays $1, and satisfying the blue objective on any one shot pays $2 on a clear. Cash carries to the next shop.
5. Read the next challenge before buying. Combine a Lens with small inputs, move a Dynamo ahead of a Turbine, or switch a lower output into an upper Bus to merge arrivals. Finish nine rounds to win.

## Link cells and shape your deck

Select a lead cell. Right-click a second cell with the same absolute number or the same non-Plain trait. The link adds their magnitudes, keeps the first sign and applies both effects. Traits stack. Mixed traits cost 3 energy. Matching traits link free, including two identical Plain values. Each shot refills one slot if possible. Using two cells leaves a smaller hand for this round.

Try **New Run → type 9 → Play Seed**. Select Charged 4 and link Twin 4. You'll get an 8 on each track and meet the parallel bonus condition. Charged supplies the 3 energy for the link. As a second experiment, try linking 7 and −7 with an installed Rectifier. Change the lead to see the effect of polarity.

**Open Draft** previews three cells for free in the shop. Two offers are chosen to match your deck when stock rolls. Pay $3 to add one cell or trade an existing cell for it. Check the blue outlines for compatible partners. A shop reroll refreshes all offers, including this draft. Changing your deck does not reroll the cards.

![Supply counter with part, blueprint and cell offers](docs/Shop.png)

## Controls

| Action | Input |
| --- | --- |
| Move or swap a part | Drag, or click a part then its destination. Hover to forecast. |
| Return a part | Right-click on its body |
| Change path | Click an OUT jack. Fork feeds both tracks. |
| Starting track | Click IN or press A / B |
| Undo layout edits since firing | Z |
| Select or replace a cell | 1–5 or click, R redraws once per round if the pile has cells |
| Link or unlink | Right-click, click the blue link label or Shift+1–5. Esc clears the link. |
| Inspect draw pile | Click Pile or switch views in Tab. Cards are sorted to hide draw order. |
| Fire or skip playback | Space or Enter |
| Preview / previous shot | P / L. Use wheel or arrows to page through events |
| Guide / collection | F1 / Tab |
| Speed / audio | S cycles 1×, 2×, fast and instant. M toggles sound |
| Cancel / close | Esc |
| Leave shop | Next Round or Enter |
| Replay a seed | New Run, then Retry Seed or type up to eight digits and click Play Seed |

The single autosave lives at `user://shift-v1.json` (normally `%APPDATA%\Godot\app_userdata\Chain Reaction\shift-v1.json`). The game writes settled actions via a temporary file and resumes on launch. Firing commits the result before animation. The last trace, undo history, highlighted cell and presentation preferences are session state. Starting a fresh run replaces the save.

## Verification and experiments

These PowerShell commands use the same local SDK selection as Play.cmd.

```powershell
.\Play.cmd test
.\Play.cmd audit
.\Play.cmd lab trace 27 general
.\Play.cmd lab runs 1000 1
.\Play.cmd lab hands 1000 1
.\Play.cmd lab decks 1000 1
.\Play.cmd lab sweep 100000 1
```

The scene audit simulates inputs on an isolated run and covers both endings. For a rendered audit, use the .NET console executable after building. This writes screenshots under `.godot` and exits. The command must print **Audit passed**.

```powershell
& 'C:\Godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe' --path . --audio-driver Dummy -- --audit
```

The standalone projects in [Logic](Logic), [Lab](Lab) and [Tests](Tests) have no Godot dependency. See [game design](docs/Design.md), [rules and extension guide](docs/Engineering.md) and [results and prioritized backlog](docs/Report.md).
