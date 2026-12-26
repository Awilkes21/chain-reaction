# Reinforcement learning for routes

The opt-in **reinforced** Lab profile learns which destination to visit after shopping. A Crossover core can make Relay better, but taking that lane can also close off an Archive. The trainer rewards the outcome of the whole sequence. A complete run has five route decisions. Forced transitions to bosses are skipped.

[Phase 1](Evolution.md) supplies the frozen search preferences. [Phase 2](Contextual.md) supplies the contextual purchase policy. Neither is updated during this training. A different route changes the available items and later decisions even though the buying and shot algorithms stay fixed. The game, web demo and other Lab bots do not load the new profile by default.

## Run it

Use .NET 10 from the repository root. The [published checkpoint](../Lab/Models/reinforced.json) includes both earlier models.

```powershell
dotnet run --project Lab -c Release -- trace 65000016 reinforced --model Lab/Models/reinforced.json --redline
dotnet run --project Lab -c Release -- study 100 37000001 expert evolved contextual reinforced --model Lab/Models/reinforced.json --redline
dotnet run --project Lab -c Release -- pressure 25 37000001 contextual reinforced --model Lab/Models/reinforced.json
dotnet run --project Lab -c Release -- evaluate-rl Lab/Models/reinforced.json 5000 66000001
```

Trace prints each legal option's starting score, learned adjustment, total and final selection. A mixed comparison uses the checkpoint of the most advanced profile in the command. For contextual alone, pass its own JSON. Trace and study default to Classic. Pressure checks the shared opening across all four settings.

## Train or resume

These two commands reproduce the training schedule of the published file using a fresh path.

```powershell
dotnet run --project Lab -c Release -- reinforce Lab/Models/contextual.json dist/routes.json 2 128 61000001 1500
dotnet run --project Lab -c Release -- resume-rl dist/routes.json 1
```

| Command | Positional arguments |
| --- | --- |
| reinforce | Contextual model, new JSON path, epochs (2), batch size (64), first seed (31,000,001), validation count (256) |
| resume-rl | Existing reinforcement checkpoint, additional epochs (1) |
| evaluate-rl | Reinforcement checkpoint, count (250), first seed (training start + 4,000,000), optional final difficulty flag |

Training inherits the parent's difficulty. Each epoch uses eight batches of 1–512 fresh seeds and plays two episodes per seed. At most 50,000 distinct training seeds are allowed. Validation reuses a fixed block of 1–50,000 seeds starting two million after the training start. Evaluation defaults to the training difficulty and accepts 1–50,000 seeds. It checks all three models' training and validation windows, including reserved space for future training. It cannot detect prior use of arbitrary test blocks. After using a result for tuning, reserve a fresh block.

Training refuses an existing output. Each completed epoch writes a temporary sibling and replaces the checkpoint. Only resume deliberately updates an existing file. Use one writer per path. Resume restores the last optimizer state even if a previous epoch still wins validation. Interrupted work since the last completed epoch is replayed. Keep the code, runtime and rules fixed for reproducibility.

## What the trainer does

1. [Supply.Route](../Lab/Supply.cs) lists the legal exits after purchases. The parent's score is expressed relative to the strongest available exit, divided by 15 for core choices or 6 for services, with a lower bound of −2. This preserves the original winner and allows weaker options to be explored.
2. [RouteChoice](../Lab/RoutePolicy.cs) adds a learned dot product for each of ten destinations. Each has 22 inputs including the intercept, stage, cash, spare shots, capped score surplus, energy capacity, bench room, deck and machine summaries, selected cores, boss flags and reachable services. Variable boss information enters after the common opening. Neither the game seed, future stock, draw order nor random rolls enter the route observations.
3. [RouteTrainer](../Lab/RouteTrainer.cs) converts legal scores into softmax probabilities during training. Two trajectories use the same game seed, frozen batch policy and separate action random streams. Each follows its own sampled path. Each accumulates the gradient of the log probability of its choices, including the effects of all earlier decisions.
4. The final reward is one for a win, plus 0.04 per round of progress including fractional progress on a failed round, plus 0.025 per speed credit. The dense terms distinguish two wins. Raw peak scores have no weight.
5. For returns A and B and summed log-probability gradients gA and gB, the paired REINFORCE estimate is `0.5 × (A − B) × (gA − gB)`. Each trajectory serves as a baseline for the other. Equal returns contribute zero. The full episode receives credit, so any one action can get a noisy signal. No future information is required at inference.
6. Up to six workers play independent games. The trainer reduces results in seed order and performs Adam gradient ascent once per batch. It uses learning rate 0.045, decay factors 0.9 and 0.999, epsilon 1e-8 and a maximum length of 0.65 for each destination's coefficient vector. Each observation has length at most one, with a constant 0.5 intercept. The learned change to a route score stays within ±0.65, so the policy cannot reverse a gap greater than 1.30.
7. Evaluate the deterministic highest-scoring route after each epoch, starting with the unchanged parent at epoch zero. Select by wins, then progress, then speed, retaining the incumbent on exact ties. [ReinforcedModel](../Lab/ReinforcedModel.cs) keeps the best weights separate from the latest weights and both optimizer moments. Inference takes the highest score with stable map-order ties and does no sampling or learning.

## Initial experiment and revision

The first version capped each coefficient individually. Several correlated inputs could add up to a large change. Five epochs on 5,120 seeds starting at 31,000,001 selected epoch one with 785 wins against the parent's 779 on 800 validation seeds starting at 33,000,001. Average choice entropy fell from 0.657 to 0.267. Later training concentrated the action probabilities without improving validation.

On 5,000 separate games starting at 35,000,001 the first policy won 4,835 versus 4,844 for the parent. It changed 4,511 choices, never chose Reclaimer and took Flyback 178 times versus 2,125 for its parent. That result motivated the bound on the **total** adjustment described above. The revised version uses a different checkpoint schema and new seed blocks for fitting, selection and testing. The old block is development evidence.

## Revised Redline experiment

The revised model trained on 3,072 seeds starting at 61,000,001 for 6,144 exploratory games. Validation started at 63,000,001. Mean entropy measures uncertainty in the sampled choices, in natural logarithm units. Smaller values indicate greater concentration on fewer actions.

| Epoch | Pairs with different returns | Sampled decisions | Mean entropy | Validation wins / 1,500 |
| --- | ---: | ---: | ---: | ---: |
| 0 | — | — | — | 1,444 |
| 1 | 673 | 10,217 | 0.763 | 1,438 |
| 2 | 669 | 10,224 | 0.743 | 1,439 |
| 3 | 613 | 10,211 | 0.695 | **1,445** |

Epoch three cleared one additional game on validation. The smaller fall in entropy indicates that the policy kept exploring more alternatives. The two experiments used different seeds, so the effect of changing the bound cannot be isolated from these two runs.

### Replay a learned choice

On Redline seed 65000016, after Brownout, the contextual prior ranks Flyback at 0 and Coupler at −0.200. The learned adjustments are −0.479 and +0.467 respectively. The reinforced agent chooses Coupler and then Reclaimer. The legal path is covered by [ReinforcedProfileTests](../Tests/ReinforcedProfileTests.cs). [RouteTrainerTests](../Tests/RouteTrainerTests.cs) also check the gradient against numerical derivatives, zero effect for tied rewards, seed separation, checkpoint integrity and reproducibility across worker counts.

### Unseen games

The benchmark uses 5,000 separate Redline seeds starting at 66,000,001. The **bias-only** comparison retains the parent's prior scores and each learned destination intercept, zeroing all other learned terms at inference. It measures the effect of removing those terms from this policy. A separately trained intercept-only model could behave differently. All policies keep Phase 2's purchase and tactical algorithms.

| Profile | Wins | Governor (2,520) | Switchback (2,480) | Mean speed credits |
| --- | ---: | ---: | ---: | ---: |
| Contextual | 4,838 (96.76%) | 2,443 | 2,395 | 14.54 |
| Bias-only | 4,840 (96.80%) | 2,444 | 2,396 | 14.54 |
| Reinforced | 4,842 (96.84%) | 2,442 | 2,400 | 14.55 |

The reinforced bot won 19 games the contextual bot lost and lost 15 that contextual won. The net change was **+0.08 percentage points**. Treating the seed pairs as independent, the approximate 95% interval for the mean paired win difference spans −0.15 to +0.31 percentage points. Against bias-only, the full model gained 13 and lost 11. Neither comparison establishes a reliable win-rate improvement. Use contextual as the performance baseline and reinforced as an experimental profile.

The learned policy overrode the parent's local preference at 779 of 24,974 decisions across 763 runs. Counts compare choices to the parent's first choice in the states reached by the reinforced bot. The revised agent took Reclaimer 1,508 times versus 1,475 for the parent. Coupler rose from 3,860 to 4,172, Crossover from 3,336 to 3,643 and Flyback fell from 2,127 to 1,561. Replay 66000509 for a gain and 66000352 for a loss.

### Limits and next experiments

A single terminal reward gives noisy feedback when five choices change. The agent can learn only within the allowed score adjustment. It does not learn new wiring, redraw or shot decisions. It has no online training loop during a human game. One trained policy on Redline provides limited evidence about other seeds or difficulties.

Next, compare rewards from branches taken at the same decision to reduce noise from unrelated choices. Test multiple training starts and larger paired evaluations before promoting any replacement. The small number of flipped outcomes makes raw win percentages especially easy to overinterpret.
