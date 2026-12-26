# Contextual purchases in Lab

Phase 1 learns 25 preferences that stay fixed over a run. Phase 2 learns how much to adjust a part or blueprint's purchase rank given the current deck, hardware, credits, energy capacity, progress and visible bosses. The **contextual** profile runs offline and is opt-in. A normal game never trains or loads this model.

## Run the experiment

Use .NET 10 from the repository root. The [fitted model](../Lab/Models/contextual.json) includes the exact [Phase 1 checkpoint](../Lab/Models/redline.json) used to generate its training examples. Only the fitted file is needed to run the comparison.

```powershell
dotnet run --project Lab -c Release -- evaluate-context Lab/Models/contextual.json 5000 25000001
dotnet run --project Lab -c Release -- study 100 25000001 expert evolved contextual --model Lab/Models/contextual.json --redline
dotnet run --project Lab -c Release -- pressure 25 27000001 evolved contextual --model Lab/Models/contextual.json
dotnet run --project Lab -c Release -- fit Lab/Models/redline.json dist/my-context.json 4096 21000001 1024
```

* **fit** takes a parent checkpoint and a new JSON path, then optional training count (512), first seed (21,000,001) and validation count (128). It inherits difficulty from the parent. Counts range from 1 to 50,000. Use the larger example to reproduce the supplied file. A small demonstration fit can select scale zero, retaining every parent decision. The file is written only after calibration. Rerun an interrupted fit from the start.
* **evaluate-context** accepts an optional count (250), start (training start + 4,000,000) and final difficulty flag (parent difficulty by default). It compares the parent, an independently trained item-only control and the full model. Each gets the same game seeds. A gain means only the contextual bot won, a loss means only the named control won. Boss groups include early losses.
* **trace** and **study** default to Classic. Add `--redline` at the end for the training difficulty. For a mixed comparison that includes contextual, pass its file. Evolved uses the embedded parent and Expert keeps its original settings. For evolved alone, use the [Phase 1 commands](Evolution.md). **pressure** runs all four difficulties.
* Validation starts two million seeds after fitting starts. Evaluation rejects partial overlaps with either fit or validation window, including the parent's reserved million training seeds. The model does not track previously inspected reports. Record your experiments and reserve fresh test seeds after tuning. Diagnostic trace, study and pressure commands allow any seed.

## What is being learned?

[Supply.Visit](../Lab/Supply.cs) still decides whether to buy, draft, upgrade, reroll or stop. It considers one contested hardware or blueprint purchase per visit. Cash purchases compete only when buying both would exceed the available cash. Paid alternatives need a base rank of at least eight. Free offers only compete with other positive-ranked free offers for the same credit. The shopper retains its normal seven steps. Every purchase uses the game's ordinary legality checks.

1. Let the frozen evolved bot finish a training seed. Record shop-entry snapshots, candidate lists and the public state at each decision.
2. For each such shop, sample one other candidate with a separate deterministic random stream. Restore the shop entry, replay to the same choice and verify that offers and features match. Substitute that purchase once. The same evolved bot plays the rest of the game. Later routes, purchases and even survival can change.
3. Subtract the original return from the alternative return. Each win contributes 1, progress measured in rounds contributes 0.05 per round, each speed credit adds 0.04 and each round's score divided by quota adds 0.02 per unit up to twice quota. A failed round earns fractional progress. This gives the model information when both branches win and limits the influence of huge peak shots. All paired examples are retained, including ties.
4. [Fit](../Lab/ContextTrainer.cs) one row per item using ridge regression. A row has 55 coefficients including its intercept. For a choice between A and B, predict the difference as the dot product of row B minus row A with the [public features](../Lab/ShopFeatures.cs). The model can learn opposite preferences for the same offers in two different states. Penalize squared intercepts by 6 and other coefficients by 80. Solve with at most 80 conjugate gradient steps and round coefficients to eight decimal places. The separate item-only model uses just the intercept for each item.
5. For each model, play complete validation games at adjustment scales 0, 16, 48 and 128. Rank by wins, then progress, then speed. Ties retain the smaller scale. At inference add the scaled dot product to the evolved rank, capping the adjustment at ±6. Ties favor the original purchase. A rank gap of 12 or more cannot be reversed, though those comparisons can still inform fitting.

The inference policy receives only candidate offers and public features. Inventory includes the bench. The two variable boss indicators become available after clearing Brownout to preserve the game's shared opening across difficulties. The policy receives no seed, hidden draw order, future stock, future random rolls or rollout results. A trace shows the original and adjusted ranks, the intercept contribution and up to two largest state contributions before clipping.

Parallel workers collect independent games into indexed arrays. Reductions run in seed order. The [model loader](../Lab/ContextModel.cs) checks the parent, schema, feature and action order, coefficient dimensions, bounds and seed ranges. Use matching code and game rules for replay. [Tests](../Tests/ContextTrainerTests.cs) compare serialized files across worker counts, replay each substitution from the start and verify that opposite outcomes can teach a state-dependent preference reversal.

## Redline experiment

The [Phase 1 replication](Evolution.md#independent-replication) used a different population and a separate test block. Both champions beat Expert on that block. Phase 2 used the original champion as its frozen parent.

Training on 4,096 seeds starting at 21,000,001 produced **29,385 paired purchases**, including 26,943 with different returns. Full-run validation started at 23,000,001.

| Adjustment scale | 0 (parent) | 16 | 48 | 128 |
| --- | ---: | ---: | ---: | ---: |
| Item-only wins / 1,024 | 977 | 980 | **984** | 983 |
| Contextual wins / 1,024 | 977 | 980 | 979 | **985** |

### Same prices, different decisions

```powershell
dotnet run --project Lab -c Release -- trace 25000002 contextual --model Lab/Models/contextual.json --redline
dotnet run --project Lab -c Release -- trace 25000009 contextual --model Lab/Models/contextual.json --redline
```

Both runs offer Tap and Gate at $4 each, with starting ranks of 13 and 11. In the first run, after Ratchet, the model ranks Tap at 12.36 and Gate at 9.77. In the second run, before Ratchet, it ranks Tap at 7 and Gate at 17. Both adjustments hit the cap in the second shop. Machine, deck and route vary together. The comparison demonstrates a change of preference, and does not isolate any one feature as the cause. A [regression test](../Tests/ContextProfileTests.cs) loads the published model and replays both decisions.

### Unseen games

The final benchmark ran each policy on the same 5,000 Redline seeds starting at 25,000,001. All policies used the same search budget. The learned adjustments were frozen before this comparison.

| Policy | Wins | Governor (2,598) | Switchback (2,402) | Mean speed credits |
| --- | ---: | ---: | ---: | ---: |
| Evolved | 4,752 (95.04%) | 2,486 | 2,266 | 14.25 |
| Item-only | 4,814 (96.28%) | 2,515 | 2,299 | 14.50 |
| Contextual | **4,859 (97.18%)** | **2,532** | **2,327** | **14.62** |

* Against evolved, contextual gained 190 wins and gave up 83, a net improvement of **2.14 percentage points**. Replay seed 25000017 for a gain and 25000062 for a loss.
* Against item-only, contextual gained 123 wins and gave up 78, a net improvement of **0.90 percentage points**. The comparison supports using state in the ranker. It cannot tell us which individual feature helped.
* Contextual changed 9,576 of 35,622 contested purchases across 4,451 runs. Item-only changed 4,893 of 35,728 across 3,321 runs. Totals differ because earlier choices change later shops.
* Median peak score fell from 49,434 for evolved to 45,841 for contextual. Winning more often did not require bigger peak shots.

### Limits and next experiments

The experiment covers one trained parent, one contextual fit and one test block on Redline. Repeat the whole fit with other parents and fresh seed ranges before treating these numbers as typical. The policies are deterministic. Running the same benchmark twice checks reproducibility and adds no new evidence about generalization.

Training changes a single choice per replay against the parent's continuation. At deployment, several changes can interact across shops and lead to states rare in training. The model sees inventory and deck summaries. It does not learn wiring, route choice, draft timing or shot selection. It cannot update itself while someone plays. Its win rate is a measure of a search bot exercising the simulator, and gives no direct estimate of human difficulty.
