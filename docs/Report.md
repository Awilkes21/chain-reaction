# Chain Reaction prototype report

For v0.1.1-alpha see [optional online sharing](Telemetry.md), the [playtest workflow](Playtesting.md) and [Windows release guide](Release.md). The balance results below are a historical snapshot. See the [current gameplay report](GameplayPass.md) for updated rules, evidence and priorities.

## What shipped

A nine-round Windows prototype built in Godot 4.8 .NET with six input traits, 16 parts, 12 blueprints, six permanent core options, three bosses, eight supply counters, a seeded grid and one local autosave. The game includes input links, a choice of three cells per draft, deck edits, rerolls, drag and click construction, undo, exact shot and placement previews, an event ledger, playback speed settings, victory and defeat summaries, and seed replay.

The scene draws physical panels, cables, electrical pulses, a scope, counters and a switching diagram. PCM audio is synthesized locally. Layout is designed at 1600×900 and defaults to 1280×720. See the [launch and controls guide](../README.md), [design notes](Design.md) and [rules and extension guide](Engineering.md).

## Balance pass

[The original review](BalanceReview.md) identified the guaranteed value of a late Fork as the first problem. This pass changes the new branch and keeps the 2E cost, 7E starting budget, Focus rules, shop prices and base quotas of 65, 120, 165, 255, 390, 600, 850, 1,200 and 1,800.

* **Fork** sends half across, rounding toward zero with a minimum magnitude of one for nonzero pulses. The parent continues at full strength. A Plain 8 through Bias and Gain scores 36. Add Dynamo after Gain for 44, or Fork for 24 + 12. Add Relay to the new branch for 24 + 36. Twin, Mirror, Crossover, Tripwire and Aftershock keep their previous rules.
* **Orders** pay $2 once per cleared round. The opener accepts both tracks scoring or a single output scoring at least 44 including Focus. Ratchet accepts four outputs or a single pulse worth 200 before bonuses. If the deck has no Inverse by round seven, link two different traits, or retain three energy if no mixed link exists. The shop previews the upcoming order.
* **Jitter** shows one die result per owned part per shot. Rewiring, moving a chip, changing the input, Echo and reloading all preserve it. Version 1 saves migrate to version 2 in the existing file. Future shots follow the new rules. An in-progress round-two contract keeps its existing target.
* **Supply counter** offers a Fuse with Salvage if you have none. Check a print or an energy expansion against the original clearing shot. Rerolls and purchases leave that comparison intact until the next deal. Hover a cut to see links lost, reserve, Thin Film and opening odds. The grid shows how each core fits your deck or machine.
* **Money** is still $5 base, $1 per unused shot, $2 per order and $8 per contract. The cash readout includes shot income and the projected clear payout. Hover to see the breakdown. The summary includes total speed pay.
* **Bosses and routes** retain the nine production rounds, permanent core choices and station connections. Round-two Overload rises to 144 instead of 156. Later premiums stay at 30%. Brownout and Ratchet keep their existing rules. Governor also grants a bypass on the next shot for finishing with one output and at least 5E. Switching between single and linked feeds still works.

## Verification

The .NET solution and Godot 4.8 .NET editor built successfully. **94 xUnit cases passed** including branch signs, echo and copy ordering, scoring and payout boundaries, Jitter across movement and reload, legacy contracts, dynamic orders, shot replays, stock guarantees and boss state. [The full-run test](../Tests/ShiftTests.cs) reloads before every shot and compares actual events to the forecast.

The [Godot input audit](../Game/Audit.cs) passed headlessly and in a rendered 1280×720 viewport. It exercises dragging, patching, undo, preview, firing, purchases, keyboard and mouse route selection, locked stations, Reclaimer, defeat, restart, victory, links, draft replacement and Jitter. Seed 27 now uses pairs from round two and adds Relay on the branch after round four. It won in **19 shots and 96 hits with 7,174 points**. Seed 9 checks linking and seed 3 checks the displayed Jitter multiplier after a move and undo.

Inspected the rendered [grid](Grid.png), [shop](Shop.png), [boss board](Board.png), guide, Jitter, speed payment, deck warnings, purchase comparisons, dry sockets and victory. The rendering run used dummy audio. There was no listening test or independent human playtest.

## Balance measurements

### Starter and Fork access

Run `.\Play.cmd lab openings` for an exhaustive comparison of the starter's first shot. With four pieces, 7,203 distinct layouts after compressing empty columns cover every placement and switch setting. The check tries both tracks, every cell and all ordered compatible pairs. It groups shots by whether Fork actually activates. A shot without Fork can still use Twin.

| Best score for each of 252 opening hands | Before | Current |
| --- | ---: | ---: |
| Higher with an active Fork | 252 | 62 |
| Higher without one | 0 | 185 |
| Equal | 0 | 5 |

**56 hands can clear in one shot with Fork, zero without it.** There is still an upside to finding the right branch. The standard bots miss these one-shot openings because they optimize a single cell before considering linked inputs.

Use `.\Play.cmd lab forks 1000 1` and `.\Play.cmd lab forks 5000 60001` for the shipped policies. Both spares begin benched. The same search samples 70 edits for a round's first shot and 20 for each later one, considers legal pairs and follows the default route. Each policy uses the same initial seeds. Later choices can diverge. A win means clearing all nine rounds.

| Policy | Wins on seeds 1–1,000 | Wins on seeds 60,001–65,000 | Fresh win rate | Fresh first-shop cash |
| --- | ---: | ---: | ---: | ---: |
| bench, normal access | 692 | 3,373 | 67.46% | $8.01 |
| noFork, never install or buy | 567 | 2,660 | 53.20% | $7.91 |
| oneFork, starter only | 721 | 3,499 | 69.98% | $8.01 |
| stack, prioritize extra Forks | 599 | 2,933 | 58.66% | $8.01 |

On the development seeds, normal access versus no Fork fell from a 33.8 percentage point advantage to **12.5 points**. The fresh gap was **14.26 points**, close to the provisional 15-point threshold. First-shop cash differed by only $0.10 on the fresh seeds. The starter-only policy still leads by 16.78 points over no Fork. These policies measure how well a specific search and buying strategy uses an opportunity. They are a poor proxy for human win rates.

### Decisions from intermediate trials

Temporary comparisons held the 1,000 development seeds fixed. The following changes are cumulative only where indicated. The original full-strength branch and order rules are available in Git at `5cb0a1e`. The current Lab runs the shipped rules.

| Trial | Normal access wins | No Fork wins |
| --- | ---: | ---: |
| Original | 881 | 543 |
| Half branch only | 646 | 543 |
| Opening and Ratchet order alternatives only | 887 | 622 |
| Half branch and both orders | 713 | 622 |
| Both changes plus stable Jitter | 692 | 578 |
| Shipped rules with route, boss, shop and deck adjustments | 692 | 567 |

* **Ratchet** fell below the 40% trigger for extra starting heat. Under Links, 286 of 801 entrants cleared it in one shot after the Jitter change. The final sample was 280 of 799. Rounds seven and eight finished at 365/759 and 397/752, below the 55% trigger for more late pressure.
* **Governor** initially kept 703/746 Links entrants alive versus 505/643 under a strict single-output policy. The additional bypass raised the latter to 544/643 in isolation. With the final stock rules these figures were 698/743 and 518/612. The final gap is about 9.3 points. The policies arrive with different machines.
* **Overload** on round two cleared 598/1,000 at 156 versus 956/1,000 on a safe route. At 144, 711 cleared in isolation and 710 with final stock. The early risk remains substantial. A different bot that starts with Fork installed appears under Risk below.
* **Search effort** matters. Trying only 18 edits initially and five thereafter won 179/1,000, down from 341 on the previous rules. Trying 210 and 60 won 876. Choosing a higher-paying immediate clear won 790 with the standard search. Monitor the difficulty of early shopping and planning with new players.
* **Purchases** still depend on context. When offered in shop one, forcing Echo versus skipping it won 148 versus 120 of 177 runs. Forcing Salvage won 63 versus 108 of 154. The bot rarely uses Fuse. The offer pairing makes the combo available, but this bot cannot determine whether it is attractive to players. Keep an eye on Echo repeating a ×4 Jitter and the value of extra multipliers.

### Routes and deck choices

Run `.\Play.cmd lab routes 1000 1`. These policies start with Fork installed and can use links. Purchasing, route and core choices vary together.

| Policy | Cleared 3 | Cleared 6 | Won | Median best shot | Mean final deck | Mean speed cash |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Links, default route | 872 | 759 | 698 | 1,603 | 11.20 | $7.84 |
| Lean, cuts toward six and prefers Thin Film | 666 | 422 | 363 | 188 | 6.41 | $4.36 |
| Risk, pursues Overload | 694 | 646 | 629 | 1,942 | 11.02 | $7.72 |
| Paired, drafts and seeks Coupler | 864 | 667 | 536 | 1,031 | 11.44 | $6.29 |
| Wired, prefers Foundry and Crossover | 864 | 788 | 753 | 1,938 | 11.28 | $8.62 |

Delaying paid Lean cuts to shop three or shop five yielded 570 or 602 wins, respectively. Using only free cuts won 614. Under `.\Play.cmd lab decks 1000 1`, General won 495, Links won 698 using 3,798 pairs in 15,295 shots, and Draft won 548 using 7,752 pairs in 15,905 shots. Preserving options matters even for a deck focused on links.

The no-link comparison `.\Play.cmd lab runs 1000 1` yielded 0 fixed, 495 general, 463 pulse, 282 swarm, 402 power, 390 solo and 53 stock-order wins. A 100,000-board stress sweep (`.\Play.cmd lab sweep 100000 1`) reached a median of 175, p99 of 6,480, maximum of 311,044, 33,992 boards with a bypass, a longest trace of 229 events and no safety limits or invariant failures. The maximum used six Fuses on board 75,734. These arbitrary configurations can exceed what a player could acquire. Unit tests also force the safety limits.

## Prioritized backlog

The prototype report above covers the original release. Current desktop [playback and run summaries](Playback.md) include a persistent shot history and movie capture. See [boss encounters](Bosses.md) for the expanded roster and latest bot study.

| Priority | Next work | What to observe |
| --- | --- | --- |
| P0 | Verify the unpacked alpha on a fresh Windows profile | Check startup without the SDK, closing during a shop, Continue, backing up a damaged save and finding exported reports. |
| P0 | Watch first-time players build and route without coaching | Can they predict the speed reward, a dry hit, an OUT switch, a closed branch and a boss response? Do they spot both opening paths and unused credits? Track early losses and deliberate delays for Gold. |
| P0 | Listen to the mix on speakers and headphones and exercise longer sessions on Windows | Check repeated hits, sound overlap, focus loss while dragging, save recovery and different DPI settings. |
| P1 | Validate the [graphical Lab](LabDesk.md) with new viewers | Can they trace a split outcome to an actual action, interpret the heatmap denominator and explain why a validation win may disappear on fresh seeds? |
| P1 | Watch preparation for the [expanded boss roster](Bosses.md) | Can players predict the opening trip, distinguish IN from OUT for a refund and explain the two stamps? Compare purchases with the forecast open. Check how often Phase Shift or Switchback changes the plan before tuning. |
| P1 | Measure each core on matched routes and test directed purchases | Separate Foundry from Crossover. Test Echo with Jitter and supported Salvage builds. Observe whether players cut too early and whether they can recognize a good Overload risk. |
| P1 | Evaluate the replay and score sequence | Can players follow a refund, tell a storage hit from a release, and understand a negative adjustment before checking the log? Check skips, peak volume, sensitivity to shake and readability on dense boards. |
| P1 | Improve trace filtering and convergence discovery | Try a Bus order, per-socket subtotals and hiding travel events. Check whether players can reconstruct large scores. |
| P1 | Evaluate game zoom and reduced motion, then test keyboard-only construction and remapping | Check edge panning, legibility and completing a run without dragging. |
| P2 | Add saved Lab comparisons and checkpoint import | Preserve experiment settings, model identity and rules revision. Warn about reusing test seeds across training decisions. |
| P2 | Check other desktop platforms | Assess Linux and macOS typography, packaging and input. |
| P2 | Try additional station types | Keep variants that encourage new choices within the existing run length. |

Current limits include one active save with a rolling backup, session-only undo, instant spare sales, a fixed two-track board, system fonts and mouse-oriented construction. Replay snapshots and settings persist locally. The game and graphical Lab have separate Windows builds. Clean-machine and cross-platform certification remain open.
