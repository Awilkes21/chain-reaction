# Chain Reaction Lab

Watch two bots face the same boss, find the seeds where they disagree, then train a new challenger. Lab runs locally and silently. It leaves your game save and published bots alone.

## Start here

* **Windows ZIP** — Extract the entire folder and double-click **Start Lab.cmd**. The package includes the .NET runtime, browser files and model data. A modern browser is required.
* **Source** — Install the .NET 10 SDK and double-click **Lab.cmd** on Windows. From a terminal in the repository you can also run `dotnet run --project LabDesk -c Release` and open [localhost:4972](http://localhost:4972).
* Keep the terminal open. Ctrl+C stops the server. If port 4972 is already occupied, close the earlier instance before launching another one.

Live bench, Balance and Evolution start small examples on first visit. Playtests waits for a manual import or a request to load online runs. Experiments continue while switching views. The bench pauses animation offscreen. **Stop** retains completed study results. Download anything you want to keep before refreshing or closing the tab.

## Live bench

![Two bots at round six of Standard seed 32](LabBench.png)

1. Start with Planner and Reinforced on Standard seed 32. Jump to **06** to see their machines face Circuit Breaker. Planner leaves most of the lower track empty. Reinforced uses both tracks. Check which modules actually fire.
2. Select a module to pause on its first hit or bypass. Compare base cost, last signal and memory before and after the shot. The inspector summarizes the full shot. The readouts above it follow the current time.
3. Select a trace row to seek to that event. **Decisions** shows the hand, selected feed, net inventory and wiring changes, installed rules and order. Select A or B to change focus.
4. Use Space to pause or resume and left/right arrows to step when focus is outside a control. The slider scrubs within a shot. Playback ranges from 0.5× to 8×. With reduced motion enabled the first shot opens paused. **Auto-run next seed** continues after three seconds at the end of a match.

Both bots run on the same seed and difficulty. Their choices can change later draws and offers. Playback aligns by round and shot. A machine that clears early or loses stays on its last shot while its opponent continues. These are bot replays generated on demand. Lab does not import desktop save files or record human play.

## Balance

![Matched results, per-round component heatmap, survival and replayable examples](LabBalance.png)

Choose profiles and a range of 1–500 consecutive seeds. The first selected bot in display order is the baseline. Each published update includes the same completed seeds for every bot.

* **Won only / Lost only** count opposing results against the baseline on the same seed. The 95% Wilson intervals describe individual win rates. They do not measure uncertainty in the paired difference.
* **Best shot** jumps to that bot's highest-scoring shot in lane A. **Split outcomes** replays the first winning and losing profiles on a seed where the outcomes differed.
* **Active %** counts the share of runs reaching each round that activated the part at least once. **Hits** includes repeats. A dry bypass contributes zero hits. A dash means no runs reached the round. These measurements include the effects of availability, starting hardware and policy preferences.
* **Round survival** counts clears out of all starts. Hover a bar for entrants and one-shot clears.
* **Report .md** exports the comparison, observations, round data, activation counts and example seeds. A tested session champion's weights travel with the report. Treat the findings as leads for experiments. A rarely activated part may be rare in shops or unpopular with the tested bots.

## Evolution

![Training and validation curves, candidate family tree and generation log](LabEvolution.png)

Start with the default six generations on Redline. Every candidate starts from Expert or descends from an earlier selection. The batch leader faces a fixed validation set to challenge the champion. Ranking uses wins first, then quota progress, then unused shots on cleared rounds. Change the graph metric to see why equal win counts can still lead to promotion.

Select a node to inspect its ancestry, fitness and weight changes from Expert. Blue rings identify batch leaders and orange nodes identify the champion. Solid lines show breeding. Dashed lines carry a model forward unchanged. **Follow champion** returns to the latest winner.

**Test vs Expert** takes the latest completed champion into Balance on 32 seeds starting four million after the training seed. This also makes Champion selectable in Live bench. The comparison uses a snapshot of the model at click time. Repeating the same comparison reuses those seeds. Reserve a different untouched range for a final evaluation if you tune from these results.

In the example starting at seed 9, the champion won 8 of 8 validation games. On Redline seeds 4000009–4000040 it won 29 of 32 against Expert's 31 of 32. The champion gained one win and lost three. A small validation set can reward a candidate that fails to improve on new games. These figures describe one version of the bots and rules.

**Checkpoint** downloads the latest completed generation including the next population. To continue, save a copy at `dist/lab-9-g6.json` and run the following from the repository. Resume updates the specified file.

```powershell
dotnet run --project Lab -c Release -- resume dist/lab-9-g6.json 3
```

The interface trains evolutionary weights. The [CLI](../README.md#run-a-trained-lab-bot) also supports learned purchases and route policies, larger jobs and checkpoint resumption.

## Playtests

For [online playtests](Telemetry.md), use `.\Telemetry.cmd lab` with the collector running. **Playtests → Load online** fetches the latest 20 attempts. **Load older** appends the next group. **Refresh latest** replaces the view and shows any new checkpoints. Rematching uses the same loaded sample. Participants are grouped by resettable IDs. Only the C# process receives the reader secret. Run it on a trusted computer and close the process when finished.

For local recordings open **Playtests → Import JSON**. Choose one latest desktop export per tester, up to ten files of 4 MiB each. The local service receives the selected files, validates their format and compares each complete current-build result against the selected bot. Change opponents, filter by difficulty or hide retries. Select an attempt and step between machine snapshots to see the inputs, hits, power, cash and actions. Watch the bot on the same seed in Live bench. See [the playtest guide](Playtesting.md) for the recording workflow and limits.

![A synthetic batch illustrating the matched comparison, activity metrics and machine inspector](Playtests.png)

The screenshot uses simulated fixtures. Each attempt counts separately. Anonymous exports can overlap. A bot can see different offers after making different choices. Results describe this sample of attempts. They cannot establish a human population win rate.

## Build and verify

Run `.\LabDesk\Package.cmd` on Windows to publish a self-contained x64 ZIP under `dist`. The graphical Lab is separate from the [static WebAssembly game demo](../Web/README.md). It needs a local .NET process for simulations. Keep it on loopback.

```powershell
dotnet build ChainReaction.sln -c Release
dotnet test Tests -c Release
dotnet run --project LabDesk -c Release
```

With the server running, use a second terminal in the repository. The browser checks reuse the Web project's Playwright dependency and an installed Chrome. Set `CHANNEL=msedge` to target installed Edge. Add `--capture` to save screenshots under `.godot`.

```powershell
npm ci --prefix Web
node LabDesk/check.mjs
```

The UI uses plain JavaScript and SVG. Node is only needed for these browser checks. The server exposes a catalog and four streamed POST routes in [Program.cs](../LabDesk/Program.cs). Each line is one JSON value. The C# tests under `Tests/Desk*.cs` check bot parity, observations, training lineage, checkpoint compatibility and matched statistics. The browser checks exercise the running server, controls, downloads, replay links, cancellation, playtest imports and page widths.
