# Core wiring

Open **G** to plan a route. The grid shows three core stations in round 4 and three more in round 7. Each station offers two permanent rules. Click either name, or select a station and press **H** to swap the preview. The two rows also accept clicks. Use **Enter** or the orange Install button to commit after clearing the previous boss.

* **Standard** keeps two blue exits. Decide between those jobs after clearing the core round.
* **Hardwire** substitutes a specialized rule and commits you to the single orange exit. Check the next job and its quota before you install. You still shop after clearing the core round. Both paths meet at the boss.

On Standard seed 27, inspect the first core after Brownout. Mirror leads to Overload or Archive. Polarizer converts your largest Plain cell to Inverse and commits you to Reclaimer. With a Plain 9, try the resulting −9 as your lead. It launches at 27. You can spend the two Reclaimer actions on boosting that cell or trimming the deck.

| Standard | Hardwired alternative | When to consider it |
| --- | --- | --- |
| Thin film powers singles in small decks | **Tandem** launches a second pulse on the same track for a single input of magnitude 1–5 | Put a Relay in the shared path, or merge immediately with Bus. Budget energy for the extra arrival. |
| Coupler waives link fees and refills both slots when possible | **Latch** keeps the lead and draws for the partner when possible. Return path takes priority and keeps the partner instead. | Reuse a valuable lead with multiple matches. Resonance covers mixed fees. |
| Mirror sends a positive copy across when either input is Inverse | **Polarizer** makes a negative lead launch at positive ×3. On install it turns the first largest Plain cell Inverse, if any. | Lead with the negative card. Linking two sevens starting at −7 sends 42 into one path. |
| Crossover turns the original into a copy on a powered crossing | **Bridge** also sends half the result straight on the first powered crossing each shot | Route the straight branch into Sideband or reconnect both paths at Compressor. |
| Flyback covers the first energy shortfall | **Exciter** makes the first powered Dynamo each shot supply 6E without reducing the signal | Put Dynamo before Turbine or a crossed Overclock Jitter. |
| Warm start rewards parts used earlier in the round | **Cascade** doubles the second result at the first socket hit twice each shot | Converge two signals early. Echo or Dead short can supply the second hit. |

For reachable Foundry and Archive jobs, the grid lists eligible opening stock that is guaranteed if you leave the shop now. Spending a blueprint credit, buying another print or selling a Fuse can change the forecast. The forecast excludes any slot that depends on whether a Fuse survives the coming round. Rerolling after the clear replaces that stock.

## What Lab measured

```powershell
dotnet run --project Lab -c Release -- wiring 1800 50001 --redline
dotnet run --project Lab -c Release -- wiring 600 50001 --kits --redline
```

The first comparison plays ordinary Expert and a pilot that scores both ways to install each available core. The pilot uses visible deck, inventory, links, prior clear and service options. Existing model checkpoints keep their original six core actions. The optional kit study gives every arm the same seeded purchase policy used by [Lab kits](ModKits.md). This is a hand-written decision rule. No models were retrained.

The second comparison chooses one of the six station positions per seed before playing. If Expert reaches that choice, Lab branches the post-shopping snapshot and forces the same station once with each circuit. The pilots resume ordinary decisions from there. The comparison measures the combined effect of the rule and the subsequent route restriction. A pilot can improve its odds just by being sent to a better job.

On the first 1,200 Redline seeds, a version of Polarizer with no deck edit triggered in only 4 of 187 assigned runs. Adding the visible conversion raised that to 167. Cascade initially doubled a second hit at every socket. All 232 assigned runs won and their median peak was 114,008. Limiting the double to once per shot lowered that peak to 46,812 and produced 225 wins. These seeds informed the design and routing heuristic.

### Separate Redline comparison on seeds 50,001–51,800

Expert won **1,594/1,800**. Adaptive routing won **1,654/1,800**, gaining 123 wins and losing 63. Of the 1,786 runs reaching the assigned station, hardwiring won 1,598 and standard wiring won 1,584. Hardwiring changed 127 losses to wins and 113 wins to losses. This makes a blanket hardwire policy a poor guide to individual routes.

| Station pair | Paired runs | Standard wins | Hardwired wins | Hardwired rule triggered at least once |
| --- | ---: | ---: | ---: | ---: |
| Thin film / Tandem | 296 | 263 | 257 | 241 |
| Coupler / Latch | 336 | 303 | 290 | 290 |
| Mirror / Polarizer | 285 | 246 | 256 | 248 |
| Crossover / Bridge | 273 | 246 | 242 | 273 |
| Flyback / Exciter | 288 | 253 | 255 | 279 |
| Warm start / Cascade | 308 | 273 | 298 | 308 |

With sampled kits on the first 600 of those seeds, Expert won 551 runs and adaptive routing won 568. The two comparisons overlap, so their totals should stay separate. Neither establishes a human win rate or player preference.

### Next checks

1. Watch first-time players compare the next service with the permanent rule. Check whether the locked exit and Polarizer conversion are clear before confirmation.
2. Review Cascade against Warm start and Latch against Coupler. Examine decks that actually support repeated leads and separate rule strength from the rewards of the locked route.
3. Compare a future trained routing policy with the current heuristic on fresh seeds. Measure how often human and bot picks differ, especially for Thin film and Mirror, which the adaptive pilot skipped on the 1,800 seeds without kits.
