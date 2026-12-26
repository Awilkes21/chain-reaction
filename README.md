# Chain Reaction

Build an instrument that turns numbered cells into production runs. Hit nine quotas in three shots apiece. Send one pulse through a bank of amplifiers, split a wave across two tracks, or fold several copies back into a single high-value output.

![A late-round machine crosses tracks twice to trigger Crossover against the Governor](docs/Board.png)

## Play the browser demo locally

Three short challenges use the same C# scoring engine as the desktop game. With .NET 10 and Node.js 20 or newer, run `cd Web` and `npm run dev` from the checkout. Open [the local demo](http://127.0.0.1:39709/). See [Web/README.md](Web/README.md) for controls, release builds, browser tests and static hosting.

## Play on Windows

**Playtest build 0.1.1-alpha** — Extract the entire Windows ZIP and run **ChainReaction.exe**. Press **T** for a guided practice round, **Enter** to start or continue, or **N** for a different seed or difficulty. **Esc** cancels a selection or opens the main menu. See [the playtest guide](docs/Playtesting.md) and [Windows packaging and recovery](docs/Release.md).

**Optional playtest collection** — With Docker Desktop running, use `Telemetry.cmd up`, then `Telemetry.cmd game` and `Telemetry.cmd lab` from separate terminals. Choose **Playtest Data → Online Sharing → Share New Runs** before starting a new run. In Lab choose **Playtests → Load online**. Both recording modes default to off. See [local setup, privacy and deployment](docs/Telemetry.md).

![Main menu showing the sample circuit and controls for practice and starting a run](docs/MainMenu.png)

### From source

Double-click **Play.cmd** to build and play. **Editor.cmd** opens the project in Godot .NET. Press **F5** to run it there. These scripts look for Godot 4.8 .NET in the original installation at `C:\Godot\Godot_v4.8-stable_mono_win64`. Set `GODOT4` to the full path of the .NET engine executable for another location.

Install the **.NET 10 SDK** and **Godot 4.8 .NET**. Allow NuGet access on the first restore. The Windows scripts prefer a local SDK in `.godot/sdk10` when present and otherwise use the SDK on PATH. Import `project.godot` in the editor, build the C# project and press F5.

With a .NET 10 SDK on PATH the regular commands also work from the repository root.

```powershell
dotnet restore ChainReaction.sln
dotnet build ChainReaction.sln
dotnet test Tests
dotnet run --project Lab -c Release -- runs 1000 1
```

No service or asset download is needed to play after building. The panels, cables, oscilloscope, displays and PCM sounds are generated locally. The game uses system fonts with fallbacks. Windows is the tested platform.

## Choose a difficulty

A fresh install starts on **Standard**. Earlier saves continue on **Classic**. Open **New Run** from the menu and click a setting or use ← / →. **Retry Seed** uses the selected difficulty with the current seed. Choose **New Run** for another seed, or type a number and click **Play Seed**. Starting replaces the autosave. Esc cancels.

| Difficulty | Final quota | Base cash per clear | Best for |
| --- | ---: | --- | --- |
| Classic | 1,800 | $5 throughout | Learning the parts with fixed bosses |
| Standard | 3,000 | $5, then $4 from round five | A regular run with changing bosses |
| Overtime | 5,500 | $5, then $4 from round four | Planning a build past Brownout |
| Redline | 23,500 | $5, then $4 from round four | Testing extreme combinations |

The opening three rounds are shared. Press **F** from the first shot to see all three bosses, their quotas and how to prepare with your current equipment. Standard, Overtime and Redline have 25 possible late boss pairs. Try **seed 32** for Circuit Breaker and Tax Collector. See [boss forecasts and encounter results](docs/Bosses.md) and the [original difficulty study](docs/Difficulty.md).

## A first circuit

Practice Circuit uses its own copy of Standard seed 15. Follow the highlighted controls to clear a round, buy a part and choose a route. Press Esc to skip. Your own run, undo history and playtest log stay intact.

1. Pick a positive cell. Follow the bright cables left to right. Bias adds four, then Gain doubles the result. An empty socket passes the pulse through.
2. Try **Plain 8**. Bias → Gain scores 36 including Focus. Hover Dynamo after Gain for 44, or Fork for 24 on A and 12 on B. Either addition earns the first order. Later, Relay on the new branch turns 12 into 36, for 60 total.
3. Drop the part, then press Space. Fork keeps full value straight ahead and sends half across. Each Jitter displays its roll for the shot. Moves and repeats keep that roll. Overclock can override it on a crossed Jitter. Both tracks contribute to the same quota. Energy refills on every shot. A dry part passes a signal along unchanged. Use **Preview Log** to check timing, costs and bonuses.
4. Try a gold cell when a clear is already secure. Each unused shot pays $1, and satisfying the blue objective on any one shot pays $2 on a clear. Cash carries to the next shop.
5. Check **Boss Forecast** with F before buying. Open **Grid** with G to inspect the routes. After shopping, press Enter to choose a station and Enter again to connect. Combine a Lens with small inputs, move a Dynamo ahead of a Turbine, or place a Bus opposite an empty socket to pull both tracks into one. Finish nine rounds to win.

## Pick a mod kit

In the desktop shop press **K**. A $5 kit puts a part on your bench and installs a rule for the run. Choose at most one of three kits after rounds 1–3. A fresh set of three appears after round 4 and lasts through the round 8 shop. Rerolls leave the kits alone. Selling the part keeps its rule.

Try **seed 4**. Take Resonance, put Even gate after Gain and link equal numbers. The gate sends its result down both tracks. A later Compressor lets a Bus fold the two signals back together. With the same seed, try Inverter instead. Cross Gain into Rectifier to turn a positive 4 into −8 and then 24 before Focus.

See [all eight kits and the paired Lab experiment](docs/ModKits.md). Press K during a round to review installed mods. Watch for their names on the affected parts and in the preview log.

## Plan a route

![Hardwiring Polarizer after Brownout on seed 27, with a single orange exit to Reclaimer](docs/CoreWiring.png)

Read the grid left to right. Green traces record your path. Amber traces lead to the next choices. Click any station to inspect its rule and exits. You can plan from the patch bay, then commit after a clear. Every station is a production round. On rounds four and seven, the selected core switches on immediately and stays installed until the run ends. Each station has two options. **Standard** gives you two blue exits to choose between later. **Hardwire** swaps the rule and commits you to the single orange exit. Click a core name or press **H** to compare. Press Enter to install.

On seed **27** try Polarizer after Brownout. It turns your largest Plain cell Inverse and leads to Reclaimer. A negative lead becomes positive and triples before entering the first socket. [Compare all six core pairs and see the Lab results](docs/CoreWiring.md).

* **Reclaimer** gives two free workshop actions. Spend each on removing a cell or increasing its magnitude by three.
* **Foundry** gives one free part. **Archive** gives one free blueprint, or a part once you own every blueprint. Select a reachable service in the shop grid to see guaranteed options before leaving.
* **Overload** raises round two to 144 (+20%) and later contract quotas by 30%. Clearing it always pays an extra $8.

Each clear pays the base amount for your difficulty, **$2 extra for a one-shot clear** or **$1 extra for two shots**, plus $2 for a completed order. Hover **Clear** for the projected cash breakdown. Hover the energy meter to see which sockets ran dry. The supply counter itemizes the payout. Cash carries forward. Free actions survive rerolls but expire when you connect to the next station.

| Boss | Rule | How to respond |
| --- | --- | --- |
| 03 Brownout | Start two energy short | Finish a shot at zero energy for full power on the next shot. |
| 06 Ratchet | Repeat hits cost one extra. The first working socket heats up for the next shot. | Move the part away from the red socket or budget two extra energy there on the first arrival. |
| 06 Heat Soak | Parts used on an earlier shot cost one extra energy per hit | Heat follows the part. Swap in a spare or open with Charged. |
| 06 Circuit Breaker | The busiest part from round five starts offline. Each shot trips the busiest surviving part for one shot. | Watch the target in round five. Keep a spare or route around it. |
| 06 Backpressure | Each energy spent on parts over 6 costs 10% of this shot, up to 40%. Going over lowers the next limit to 4. | Stay within the limit to reset it. Refunds still count as spend. |
| 06 Phase Shift | Outlets pay 125% and 60%. The bonus moves B → A → B. | Flip the last OUT jack before firing. |
| 09 Governor | Each pulse scores half the excess above 70 | Switch between single and linked inputs, or finish with one output and at least 5 energy for a bypass next shot. |
| 09 Switchback | Open with one output. Then alternate between one and multiple pulses. A miss earns two thirds. | Check the output count in Preview. Merge with Bus, or split with Twin or Fork. |
| 09 Tax Collector | Banks 40% of the first two shots. Change inlets and score to recover the bank. | Switch IN and mirror the chain. Collect before the round ends. |
| 09 Resonance Lock | Open with a non-Plain lead for full credit. Change lead traits for 125%. Plain openers and repeats earn 60%. | Save a second trait. The partner doesn't count. |
| 09 The Inspector | Production stops at 60% of quota until both outlets have scored. | Use two shots or split one. The separate $2 order requires both on one shot. |

Try seed **27**. Clear Reclaimer in round two and trim weak cells. After Brownout, choose Coupler to keep linked shots affordable. That route reaches Overload or another Reclaimer. Later, Crossover lets a crossed Gain create a copy for Relay. Another approach is to build around Thin Film, which rewards single shots with up to four extra energy as the deck shrinks.

## Link cells and shape your deck

Select a lead cell. Right-click a second cell with the same absolute number or the same non-Plain trait. The link adds their magnitudes, keeps the first sign and applies both effects. Traits stack. Mixed traits normally cost 3 energy. Matching traits link free, including two identical Plain values. Each shot normally refills one slot. Using two cells leaves a smaller hand for this round. Coupler makes mixed links free and refills both slots if possible. Its alternate, Latch, keeps the lead cell instead. Return path takes priority if it keeps the partner.

Try **New Run → type 9 → Play Seed**. Select Charged 4 and link Twin 4. You'll get an 8 on each track and meet the parallel bonus condition. Charged supplies the 3 energy for the link. As a second experiment, try linking 7 and −7 with an installed Rectifier. Change the lead to see the effect of polarity.

**Open Draft** compares three offers, their solo scores and the strongest available partner in each lead order. Hover over your deck to preview a change, then click to select a target. The best pair shown uses your current circuit with fresh part memory and installed cores. It ignores the next station's rules and assumes both cells are available. Two offers match unfused cells when stock rolls, provided your deck has any.

**After rounds 1, 3 and 6** the first draft gets a guarantee. Pay $3 to add or replace at full value, or **Splice** for free. To splice, choose an offer and then a cell in your deck with a different trait. Your cell takes the offered trait, losing two magnitude down to a minimum of one, or two if fused. Etches and bonds stay attached. Inverse makes it negative. The resulting cell starts in your next hand. Rerolling refreshes shelf stock and preserves an unused guarantee. It cannot award a second one. Removing the marked cell forfeits the guarantee.

![Seed 9 draft comparing Gold 11 with a free change to Gold 7](docs/Draft.png)

Try **seed 38** for Tap, Fuse and Salvage in the first shop. **Seed 17** offers Bus, Relay and Twin 3. On seed 9 the first shop can turn Plain 9 into Gold 7. Look at the blue outlines on hover. Gold 7 can link with Gold 5, Plain 7 or Inverse −7. Buying Gold 11 instead gives higher solo output and only one partner. Watch **Next** on the board to plan a link or redraw.

**Try a small cell through Tap** to get double Live (+4 on each paid hit). A Fuse burns for ×6 on an ordinary signal, but spends Live to survive at ×2, or ×3 for double Live. A single input of magnitude five or less stays in hand with Flywheel and at least three energy left. Return Path keeps your linked partner when a copy triggers a paid part. Look for KEEP before firing.

Hover a blueprint or **+1 energy** to compare it against the original clearing shot. These replays are independent of subsequent purchases and last until the next deal or reload. The supply counter shows the next order. In round six, produce four outputs or a single pulse worth at least 200 before Focus. Rounds seven and eight inspect your first shot. Meet the order to score in full. Otherwise only the portion above half the quota is halved. Later shots score normally and can still earn the order. In seven, play an Inverse or link different traits. A deck with neither option can keep three energy instead. In eight, spend all your energy.

**Cell Press [C]** gives you one permanent deck edit in every shop, separate from the draft. Trim for free, spend $1 on Jumper to link neighboring numbers, or use Buffer to recover 2E after the first paid hit. Fuse two bare cells for $3 to keep both traits on a single draw. It costs 2E to fire and loses all links. Split for $1 to divide the value and separate the traits.

Shops 1, 3 and 6 each have a different $1 rare cell in the press. **Ghost** starts as a copy, **Surge** repeats the first paid non-Fuse part, and **Drain** triples the input but empties your energy. Try seed 9, add Drain 6 and link it to Twin 4. Both signals start at 30. Put Dynamo before Gain to restore power. See the [Cell Press guide and balance study](docs/CellPress.md).

**Remove** on the supply counter normally costs $2 and leaves the press available. Hover it to check opening odds, lost links, reserve and Thin Film energy. For a specific cell, going from ten to nine cells improves the chance from 50% to about 56%. At the five-cell minimum you always draw the entire deck, leaving no reserve for redraws.

![Reclaimer supply counter with free workshop actions and an itemized payout](docs/Shop.png)

## Watch the machine work

Press **V** to replay the last firing or **H** to watch the best shot so far. Each run keeps up to 27 recordings. Scrub the strip under the machine, loop a favorite chain, or press **C** in replay for a clean capture view. After victory or defeat, click any recorded round on the production chart to watch its highest-scoring shot. See [playback and video capture](docs/Playback.md).

![Replaying the busiest part of a four-output shot with an active Fork and Relay](docs/Replay.png)

## Controls

| Action | Input |
| --- | --- |
| Main menu | Esc or Menu. Enter resumes, T opens practice, N sets up a run, O opens settings, D opens Playtest Data |
| Accessibility | F11 toggles fullscreen. Settings controls volume, motion, shake and game zoom. Move to an edge to pan above 100% |
| Move or swap a part | Drag, or click a part then its destination. Hover to forecast. |
| Return a part | Right-click on its body |
| Change path | Click an OUT jack. Fork feeds both tracks. |
| Starting track | Click IN or press A / B |
| Undo layout edits since firing | Z |
| Select or replace a cell | 1–5 or click, R redraws once per round if the pile has cells |
| Link or unlink | Right-click, click the blue link label or Shift+1–5. Esc clears the link. |
| Inspect draw pile | Click Next or switch views in Tab. The top cell is visible on the board. The pile lists remaining cells in sorted order. |
| Fire or skip playback | Space or Enter |
| Boss forecast | F or click the boss name in the footer during play or shopping |
| Preview / previous shot | P / L. Use wheel or arrows to page through events |
| Replay last / best | V / H |
| Inside replay | Space pauses or resumes. ↑ / ↓ change shots. ← / → step by 0.1 seconds. Home restarts. S changes speed, L loops, C toggles clean view, Esc or Enter exits. |
| Mod kit shop / installed rules | K |
| Cell Press in the shop | C, 1–6 choose an operation, arrows select cells, X changes or swaps the fusion lead, Enter commits |
| Guide / collection | F1 / Tab |
| Speed / audio | S cycles 1×, 2×, fast and instant. M toggles sound |
| Cancel / close | Esc |
| Inspect grid / return | G. Click any station to inspect it |
| Compare core wiring | Click either core name or use H to swap. Left selects Standard and Right selects Hardwire. |
| Leave shop | Route Grid or Enter. Select a lit station with the mouse, ↑ / ↓ or its displayed number, then Connect or Enter |
| Replay a seed | New Run, then Retry Seed or type up to eight digits and click Play Seed |

The active autosave lives at `user://shift-v1.json` (normally `%APPDATA%\Godot\app_userdata\Chain Reaction\shift-v1.json`). The game writes settled actions via a temporary file and offers Continue on launch. The previous valid save is kept as a rolling backup. Firing commits the result before animation. The file name stays the same for older saves. Version 2 preserves existing round-two contracts and assigns stable Jitter identities. Saves without a difficulty field keep the original Classic quotas, payouts and bosses. Saves from before the expanded boss pool keep their original lineup until the run ends. Existing saves already in a shop receive the new draft benefit at the next eligible shop. The desktop save includes the current run's shot recordings. Older saves start recording with the next firing. Undo history, playback position and highlighted cell are session state. Display, sound, speed, zoom, motion and opt-in recording preferences persist locally. Starting a fresh run replaces the save and its recordings.

## Open the graphical Lab

Double-click **Lab.cmd** on Windows with the .NET 10 SDK, or run `dotnet run --project LabDesk -c Release` and open [localhost:4972](http://localhost:4972/). This separate, silent application runs full games on your machine. For a self-contained Windows build run `.\LabDesk\Package.cmd`, extract `dist/Chain-Reaction-Lab-win-x64.zip` and use **Start Lab.cmd**.

![Planner and Reinforced wired differently against Circuit Breaker, with a Gain activation selected](docs/LabBench.png)

Start on **Live bench** and jump to round 6. Select a part to see its first activation, then switch to **Decisions** to see the hand and purchases. **Balance** compares bots on matched seeds and links the results to replays. **Evolution** trains Expert variants, traces their ancestry and lets you test the champion on separate seeds. **Playtests** imports optional desktop recordings and compares completed attempts against bots on matched seeds. The other tabs start small examples on first visit. [See the illustrated Lab guide](docs/LabDesk.md) for the metrics, report downloads and training workflow.

## Run a trained Lab bot

Lab runs complete games on the same C# engine as the desktop game. All three models are included. You only need the .NET 10 SDK to run Lab. Start with this Redline replay to see how the bot ranks purchases, wires its machine and picks a route. After Brownout it chooses Coupler over Flyback.

```powershell
dotnet run --project Lab -c Release -- trace 65000016 reinforced --model Lab/Models/reinforced.json --redline
```

On Windows, `.\Play.cmd lab` accepts the same arguments. For a quick comparison, run all four profiles on the same ten seeds. The last model includes its parent policies.

```powershell
.\Play.cmd lab study 10 37000001 expert evolved contextual reinforced --model Lab/Models/reinforced.json --redline
```

| Profile | What it learns | Paired Redline results |
| --- | --- | --- |
| [Evolved](docs/Evolution.md) | 25 Expert preferences through evolutionary search | 2,380 wins versus Expert’s 2,211 in 2,500 games |
| [Contextual](docs/Contextual.md) | When to change a purchase based on the current machine, deck and route | 4,859 wins versus evolved’s 4,752 in 5,000 games |
| [Reinforced](docs/Reinforcement.md) | Where to go next, using rewards from complete runs | 4,842 wins versus contextual’s 4,838 in 5,000 games |

Each row uses a different block of unseen seeds. Compare the two bots within each row. **Contextual is the recommended benchmark.** The four extra wins for reinforced are too few to establish an advantage. Use it to explore routing decisions. Training is offline and leaves the game’s rules and default bots unchanged.

### Reproduce a benchmark or train your own

```powershell
.\Play.cmd lab evaluate Lab/Models/redline.json 2500
.\Play.cmd lab evaluate-context Lab/Models/contextual.json 5000
.\Play.cmd lab evaluate-rl Lab/Models/reinforced.json 5000 66000001
```

For a smaller training run, start with a new output path for each stage. The linked experiment notes give the full training settings, how to resume and which seeds to reserve for evaluation.

```powershell
.\Play.cmd lab train dist/my-bot.json
.\Play.cmd lab fit dist/my-bot.json dist/my-context.json
.\Play.cmd lab reinforce dist/my-context.json dist/my-routes.json
.\Play.cmd lab evaluate-rl dist/my-routes.json 100 75000001
```

## Verification and experiments

Run `dotnet run --project Lab -c Release -- kits 1000 1 --redline` to compare Expert, the same hardware with the mod rules disabled, active kits and each rule disabled separately. Use `dotnet run --project Lab -c Release -- wiring 600 50001 --kits --redline` to compare route decisions with kits. Use `dotnet run --project Lab -c Release -- workshop 800 190001 --redline` to compare deckbuilding policies. Regular bot profiles retain their original shopping and routing policies. The Godot `--audit` run is silent and uses an isolated game.

These PowerShell commands use the same local SDK selection as Play.cmd.

```powershell
.\Play.cmd test
.\Play.cmd audit
.\Play.cmd lab bosses 500 31001 --standard
.\Play.cmd lab pressure 2500 410001
.\Play.cmd lab isolate 2500 410001 --redline
.\Play.cmd lab study 1000 1 planner expert --overtime
.\Play.cmd lab trace 1 expert --redline
.\Play.cmd lab study 1000 1
.\Play.cmd lab exposure 2500 170001
.\Play.cmd lab trace 27 general
.\Play.cmd lab runs 1000 1
.\Play.cmd lab hands 1000 1
.\Play.cmd lab openings
.\Play.cmd lab forks 1000 1
.\Play.cmd lab forks 5000 60001
.\Play.cmd lab decks 1000 1
.\Play.cmd lab routes 1000 1
.\Play.cmd lab trace 27 lean
.\Play.cmd lab sweep 100000 1
```

The Lab compares the same seeds across all four settings with `pressure`. Use `isolate` to switch off one expert behavior per replay. It defaults to Redline. `study` and `trace` default to Classic for reproducibility. Append `--standard`, `--overtime` or `--redline` to select another setting. The policy `standard` and the difficulty flag `--standard` are independent.

The scene audit simulates inputs on an isolated run and covers both endings. For a rendered audit, use the .NET console executable after building. This writes screenshots under `.godot` and exits. The command must print **Audit passed**.

```powershell
& 'C:\Godot\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe' --path . --audio-driver Dummy -- --audit
```

The standalone projects in [Logic](Logic), [Lab](Lab) and [Tests](Tests) have no Godot dependency. See [game design](docs/Design.md), [rules and extension guide](docs/Engineering.md), [current results and backlog](docs/Difficulty.md), [earlier deck experiments](docs/GameplayPass.md), [study method](docs/Study.md) and [detailed results](docs/StudyResults.md).
