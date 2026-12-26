# Evolution in Lab

Lab learns by playing complete runs with different preferences. The **evolved** bot loads one trained set of weights and uses Expert's normal board search. The earlier **adaptive** study profile is still the original hand-written strategy. Existing comparisons and the desktop and browser games use their original defaults.

## Try the trained bot

Use .NET 10 from the repository root. No Godot, Python, GPU or external learning service is required. The supplied [Redline checkpoint](../Lab/Models/redline.json) is ready to play.

```powershell
dotnet run --project Lab -c Release -- evaluate Lab/Models/redline.json 2500
dotnet run --project Lab -c Release -- trace 5000007 expert --redline
dotnet run --project Lab -c Release -- trace 5000007 evolved --model Lab/Models/redline.json --redline
dotnet run --project Lab -c Release -- study 250 5000001 expert evolved --model Lab/Models/redline.json --redline
dotnet run --project Lab -c Release -- pressure 25 6000001 expert evolved --model Lab/Models/redline.json
```

* **evaluate** compares a frozen champion and Expert on matched seeds. It defaults to the training difficulty and prints paired gains and losses, including a replay seed for each when available.
* **trace** prints the bot's wiring, cells, shop decisions and route. **study** includes purchase, activation and deck statistics. Both default to Classic. Specify the difficulty at the end.
* **pressure** checks all four settings. Only the evolved entry loads the trained preferences in a mixed comparison. Using evolved requires an explicit `--model` path. Diagnostic commands allow replays of training and validation seeds.

## Train or continue

```powershell
dotnet run --project Lab -c Release -- train dist/my-bot.json
dotnet run --project Lab -c Release -- resume dist/my-bot.json 3
dotnet run --project Lab -c Release -- evaluate dist/my-bot.json 500 7000001
```

| Command | Positional arguments after the command |
| --- | --- |
| train | New JSON path, generations (5), population (8), batch size (32), start seed (1000001), validation size (128) |
| resume | Existing JSON path, additional generations (1) |
| evaluate | Existing JSON path, seed count (250), starting seed (training start + 4,000,000) |

Train defaults to Redline. Train and evaluate accept a final `--classic`, `--standard`, `--overtime` or `--redline`. The population can have 4–128 members, each batch 1–4,096 seeds, validation and evaluation 1–50,000 seeds each. The starting seed must leave room for all three blocks. Training uses at most a million distinct game seeds across all generations.

Training refuses to overwrite a file. Resume replaces the specified checkpoint after each completed generation. Copy a model before resuming if you want to keep the original. Use a single writer per path. Interrupting a run leaves the last completed checkpoint available. Until generation one finishes there may be no checkpoint. The file stores the champion and the next population, independent of elapsed time or thread scheduling. Keep the same code revision for an exact replay. The schema version checks the format, while gameplay and policy changes can still change outcomes.

## How selection works

1. Start with Expert and mutations of its 25 [bounded preferences](../Lab/Weights.cs). These cover component and blueprint purchases, route choices, trimming, cell traits, energy upgrades, storage and shot value. A successful clear always takes priority. Weight changes cannot grant energy, alter quotas, read hidden draws or increase search limits.
2. Play the same batch of full games for every candidate. Next generation gets the next contiguous batch. Rank by wins first, then summed progress, then unused shots on successful rounds. Each clear earns 1,000 progress units and a loss also earns the fraction of its last quota reached, rounded down to thousandths. Excess score earns no progress. This keeps a single enormous shot from deciding the tournament.
3. Compare the batch winner against the current champion on a separate, fixed validation block starting at the original seed + 2,000,000. Promote only on a strict improvement using the same ranking. Batch wins from different generations cover different games and should not be compared as a learning curve.
4. Keep the top quarter (at least two), plus the champion if necessary. Fill the rest with children. Each weight comes from either parent. Mutate a forced position and independently sample additional positions, taking bounded steps of at most one quarter of the range, rounded down. Random draws use the training seed and generation number independently of the game.
5. Save the next population and champion through a temporary sibling file. On resume, recompute the champion's validation performance. Indexed results and stable tie handling make the outcome independent of worker completion order.

The [trainer](../Lab/Evolution.cs) uses up to six parallel workers. For population P, batch B, validation V and G generations, a single uninterrupted training command plays at most G × P × B + (G + 1) × V runs. It skips redundant validation when the batch leader already is champion.

**Reserve a final test.** Validation influences selection. The evaluate command rejects test ranges that overlap the reserved million training seeds or the validation interval. The default evaluation start is constant across resumes. Once you use a report to tune anything, choose another untouched range for the next final test.

## Redline experiment

Reproduce the included checkpoint with a new output path.

```powershell
dotnet run --project Lab -c Release -- train dist/reproduce.json 10 12 64 1000001 256 --redline
dotnet run --project Lab -c Release -- evaluate dist/reproduce.json 2500 5000001 --redline
```

Ten generations produced 7,680 candidate runs on seeds 1,000,001–1,000,640. The champion improved from 228 to 246 wins on the 256 validation seeds starting at 3,000,001. Generations 2, 3, 4, 7 and 10 promoted new champions. A second run split into four generations plus six resumed generations produced the same checkpoint byte for byte.

The final comparison used 2,500 unseen seeds starting at 5,000,001. Rows include every run assigned that boss, even when a bot lost before round nine.

| Final boss | Seeds | Expert wins | Evolved wins | Gains | Losses | Change |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Governor | 1,240 | 1,100 | 1,195 | 121 | 26 | +7.66 pp |
| Switchback | 1,260 | 1,111 | 1,185 | 123 | 49 | +5.87 pp |
| Both | 2,500 | 2,211 (88.44%) | 2,380 (95.20%) | 244 | 75 | +6.76 pp |

A gain means only evolved won. A loss means only Expert won. Both received the same initial seed, with subsequent routes, purchases and plays determined independently. The older [pressure trials](Difficulty.md) used other seeds. Use the Expert baseline from this paired comparison.

**What changed in play?** Turbine's base rank rose from 14 to 22, Delay from 15 to 20, and Gate fell from 16 to 11. The weight on the signal stored in Vault rose from 145 to 258 per unit. A diagnostic study of the first 250 test seeds recorded 316 Turbine purchases versus Expert's 224, 262 Delay purchases versus 169, and 53 Gate purchases versus 252. The median peak shot across all 2,500 test runs was 49,932 versus 40,230. The average final deck size remained 10 for both. Multiple preferences changed together, so this comparison cannot establish the effect of any individual part.

* On **5000007**, evolved bought two Delays and cleared Governor with 25,999 in two shots. Expert reached 13,264 in three.
* On **5000031**, Expert cleared Governor with 40,943 in two shots. Evolved finished 1,147 short at 22,353. Use the trace commands above to inspect both lines.

## Independent replication

Before fitting the [contextual purchase model](Contextual.md), I repeated all ten generations from another starting seed and tested both checkpoints on the same fresh block. The new population promoted its final champion at generation four. It won 246 of 256 validation runs starting at 13,000,001.

```powershell
dotnet run --project Lab -c Release -- train dist/repeat.json 10 12 64 11000001 256 --redline
dotnet run --project Lab -c Release -- evaluate dist/repeat.json 1500 15000001
dotnet run --project Lab -c Release -- evaluate Lab/Models/redline.json 1500 15000001
```

| Policy | Wins | Governor (722) | Switchback (778) | Gains / losses against Expert |
| --- | ---: | ---: | ---: | ---: |
| Expert | 1,331 (88.73%) | 649 | 682 | — |
| New population | 1,377 (91.80%) | 669 | 708 | 101 / 55 |
| Original checkpoint | 1,420 (94.67%) | 694 | 726 | 138 / 49 |

Both training starts improved on Expert against both bosses. Their different gains show how much the choice of training seeds can matter, even with identical validation win counts. The original checkpoint remains the frozen baseline for Phase 2.

## Scope and next experiments

Evolution changes existing preferences during offline training. It cannot invent new actions or learn while a human plays. The results describe this policy family on Redline and give no estimate of a human player's win rate.

Future work includes testing other difficulties on new seed blocks and isolating storage, energy and copy preferences one group at a time. Preserve the frozen Expert control for comparisons. If the rules or weights schema change, retain the old model with the matching revision and rerun selection and validation.
