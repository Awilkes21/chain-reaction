# Difficulty and bot calibration

> Historical study of the original two choices per late boss. New runs use [five choices each](Bosses.md). The published results and fitted policies describe their original rulesets. Repeating these commands on current code can produce different outcomes.

**Classic was too forgiving after round six for bots that know how to shop and edit.** The legacy standard bot won 95.34% of runs that cleared that round. On the new Standard setting it wins 74.06% from the same milestone. Players can see all three boss tests from the first shop and still change a circuit for free. The strongest search routinely beats even Redline. These are results for specific policies. We have no human win-rate estimate.

[Play on Windows](../README.md) · [Engine rules](Engineering.md) · [Earlier deck study](GameplayPass.md) · [Run totals](PressureRuns.csv) · [Round data](PressureRounds.csv)

## What changed in the game

![Difficulty selector in Godot](Difficulty.png)

New installations start on Standard. Earlier saves keep Classic, including any older quota protections. Each save stores the setting. **New Run** lets you choose a difficulty and retry the same seed, type a seed or start fresh. Esc leaves the current run alone.

Every setting opens with quotas of 65, 120 and 165 before contract premiums. Each schedule has three shots per round. The late quotas below are for regular jobs.

| Setting | R4 | R5 | R6 | R7 | R8 | R9 | Base pay |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| Classic | 255 | 390 | 600 | 850 | 1,200 | 1,800 | $5 |
| Standard | 255 | 400 | 670 | 1,100 | 1,750 | 3,000 | $5, then $4 from R5 |
| Overtime | 290 | 530 | 960 | 1,700 | 3,000 | 5,500 | $5, then $4 from R4 |
| Redline | 360 | 760 | 1,800 | 4,200 | 10,200 | 23,500 | $5, then $4 from R4 |

Early finishes still earn $1 for each unused shot. Orders add $2. Overload adds $8 for a quota premium of 20% on round two and 30% later. Prices, part effects, starting energy and deck rules are unchanged. Standard delays the first pay cut until the fifth clear, protecting the shop where a player first sees how the new core fits.

Classic keeps Brownout, Ratchet and Governor. On the other settings Brownout stays fixed. The seed chooses one of two bosses each at rounds six and nine. The same seed gives the same boss pair on all three settings. The boss draws leave grid layout, cores and shop randomness alone. Try seed **1** and open the grid with **G**.

![Grid with Heat Soak and Switchback on seed 1](Variants.png)

* **Heat Soak** makes a part that worked earlier this round cost one extra energy per hit. Heat follows the part through swaps. A fresh part can handle multiple arrivals on its first shot without heating mid-shot. Keep a cool spare or a Charged input for the follow-up. Ratchet instead heats a socket and charges for repeats.
* **Switchback** asks for one outlet pulse on the first shot. What you actually deliver sets the next target. After one, aim for two or more. After several, aim for one. Two pulses on the same track count as two. A miss earns two thirds of the score after bonuses and still sets up the next request. The order to score on both tracks remains optional. A Twin, Bus or Fork can change the output count without changing the number of input cells. Governor responds to the number of input cells or leftover power.

## What changed in the results

The final comparison uses 2,500 previously unused seeds, 410001–412500, reused across all seven policies and four settings. Each cell is wins divided by 2,500, including early defeats. That gives 70,000 simulated runs. No averaging across bots. The Lab rejects any difference in the recorded outcomes through Brownout for a given bot and seed.

| Bot | Classic | Standard | Overtime | Redline |
| --- | ---: | ---: | ---: | ---: |
| rookie | 30.80% | 11.84% | 2.08% | 0.04% |
| standard (legacy) | 79.44% | 58.36% | 24.16% | 0.68% |
| deep | 95.16% | 86.16% | 55.88% | 3.68% |
| adaptive | 80.28% | 60.52% | 28.60% | 2.16% |
| builder | 96.80% | 93.84% | 75.08% | 10.16% |
| planner | 100.00% | 100.00% | 99.48% | 77.36% |
| expert | 100.00% | 99.96% | 99.68% | 90.04% |

The deep bot fell from 86.16% on Standard to 3.68% on Redline. Overtime adds a middle step. The tiny differences among the best bots near 100% are inconclusive. The interesting separation is on Redline, where expert wins 317 more seeds than planner. The two policies share buying and route logic.

### Where runs end

For the legacy standard bot, 2,264 of 2,500 runs cleared Brownout on every setting. Across matched seeds, Standard turned 551 Classic victories into defeats and 24 defeats into victories. Different quotas can change orders, purchases and later hands. The tiers do not guarantee monotonic outcomes per seed.

| Setting | Cleared R6 | Lost R7 | Lost R8 | Lost R9 | Won | Win given R6 clear | R9 one-shot clears / entrants |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Classic | 2083 | 22 | 10 | 65 | 1986 | 95.34% | 808/2051 |
| Standard | 1970 | 64 | 99 | 348 | 1459 | 74.06% | 368/1807 |
| Overtime | 1480 | 155 | 245 | 476 | 604 | 40.81% | 105/1080 |
| Redline | 535 | 237 | 189 | 92 | 17 | 3.18% | 4/109 |

The shift begins in the shops. This bot had $9.64 on average after clearing round five on Classic and $8.64 on Standard. Median first-shot score divided by quota in round eight fell from 1.12 to 0.78. At the last boss it fell from 0.82 to 0.52. The final boss accounts for most late losses on Standard. On Redline the same bot seldom even reaches it.

### Boss pressure

Counts are failures divided by entrants. Boss assignments come from different seeds and can affect earlier decisions. This comparison describes the observed difficulty of each group.

| Policy | Setting | Ratchet | Heat Soak | Governor | Switchback |
| --- | --- | ---: | ---: | ---: | ---: |
| standard | Standard | 80/1125 | 98/1023 | 152/899 | 196/908 |
| deep | Standard | 23/1261 | 26/1148 | 78/1153 | 82/1161 |
| planner | Redline | 9/1305 | 16/1193 | 164/1147 | 199/1150 |
| expert | Redline | 4/1305 | 6/1193 | 80/1211 | 88/1208 |

Switchback is still easier to overpower than to satisfy for many builds. Among 1,208 expert Redline entrants, 339 cleared it on the first shot. Only 201 of the remaining 869 ever matched a follow-up. Against Governor, 932 of the 1,009 who needed a follow-up earned a bypass. Track this difference in player sessions. A win alone cannot show whether a boss changed the plan.

## How the expert wins Redline

The expert made 31,444 shots in 2,500 runs. In rounds seven through nine it linked on 10,037 of 12,165 shots (82.5%) and changed at least one socket, cross or starting track on 11,800 (97.0%). This includes changes between rounds. Most of the time it could not clear the last boss in one shot. Its median first shot dealt 41% of the final quota. Only 541 of 2,419 entrants won immediately.

**Seed 1 illustrates the gap.** The expert opened Switchback with Charged 9 and Charged 11 for 2,601. Vault at A4 held 320. It moved the loaded Vault to A1, crossed the output into the second track and used Charged 4 with Charged 8. The follow-up scored 281,568. A complete trace shows 1,872 search previews on shot one and 727 on shot two. A human can perform this sequence but is unlikely to try as many candidates.

### One restriction per replay

The `isolate` command plays another 20,000 runs on the same 2,500 seeds. Full repeats the expert baseline. Every other row removes one option from its decisions. Gains are baseline losses now won, losses are baseline wins now lost. Peaks include defeated runs. Only the pilot changes. The shop can continue to display a skipped part, and buying a substitute can change the rest of the run.

| Trial | Wins | Win rate | Gains | Losses | Median best shot | p90 best shot |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Full | 2251 | 90.04% | 0 | 0 | 40,792 | 447,514 |
| SkipVault | 1965 | 78.60% | 41 | 327 | 26,193 | 141,773 |
| SkipStorage | 1570 | 62.80% | 32 | 713 | 16,489 | 39,715 |
| SkipFuse | 2196 | 87.84% | 110 | 165 | 37,735 | 382,452 |
| LockWiring | 1263 | 50.52% | 12 | 1000 | 15,558 | 38,740 |
| Singles | 1883 | 75.32% | 97 | 465 | 37,486 | 259,602 |
| NoForecast | 2185 | 87.40% | 78 | 144 | 43,310 | 662,094 |
| NoTemplates | 2196 | 87.84% | 138 | 193 | 36,522 | 307,126 |

* **LockWiring** allows circuit edits before the first shot of each round only. Changing input track, cell, link and redraw remains legal. It costs 988 net wins. This is a severe restriction on a policy that regularly moves loaded stores. A player trained to build a permanent circuit might adapt better. Keep free edits and measure how much work the strongest lines ask of a person.
* **SkipVault** costs 286 net wins. **SkipStorage** also skips Delay and costs 681. **SkipFuse** costs just 55. Vault is strong, especially in the upper tail. The problem extends to moving stored values ahead of multipliers. The two storage effects overlap, so the deltas cannot be added together.
* **Singles** disallows links including in the forecast, costing 368 net wins. It still uses the usual draft, redraw and core preferences, so this tests removing one tool from a link-friendly strategy. The expert used no trims in this sample. Its final decks leaned heavily toward Charged and Twin. Do not generalize this result to thin decks or a specialized Inverse bot.
* **NoForecast** keeps the immediate heuristics for stored value, energy and utility but skips simulating the second shot. It loses 144 wins and gains 78. Planning helps completion even as it reduces peak values. **NoTemplates** removes the constructed layouts but retains local search and deliberate storage moves. Neither comparison equalizes the number of previews. The 138 new victories without templates show that the search can settle too quickly on an initial idea.

These controls measure the effect of a decision restriction on this particular expert. They do not measure the outcome of changing prices or weakening a part for every player. The final controls use the same Lab rules as the main study. Full reproduced its 2,251 victories and the median and p90 best shots.

## How the bots work

The historical policies stay available for continuity. Rookie, standard and deep use 18/5, 70/20 and 210/60 attempted edits on first/later shots. They optimize for a single input before trying pairs on the resulting board. Adaptive uses 70/20 with purchasing and redraw changes. These names identify algorithms, with no implied match to human skill.

* **Builder** tries both inlets and every legal single and ordered pair. It retains a candidate per feed and uses 28 local edits. It can swap with the bench, insert a part, cross tracks and change inlets. It ranks clears by income and Fuse preservation before surplus points.
* **Planner** uses 100 local edit attempts per search, whole circuit candidates, split and reconverge layouts and deliberate placement of stored memory. On a shortfall it compares follow-ups for the two best candidates plus the best immediate score. It samples a hypothetical future Jitter roll.
* **Expert** uses 370 attempts, five candidates plus the best immediate score and three hypothetical rolls when a Jitter is on the board. Both planners simulate the next shot through the engine with the resulting inventory, remaining hand, visible next cell, carry, keep effects and boss state. A Coupler can expose another cell only after firing. They do not look at the hidden second draw or actual next Jitter outcome. The bot replans after firing or redrawing.
* All three new policies rescore purchases as inventory changes, compare cards by value, fit and potential links, and choose cores with an eye to the available exits. A redraw never spends a chosen input. The planners can reroll up to twice and favor Overload after a one-shot clear at 150% of quota or more. Their shopping rules are heuristics. None can see upcoming stock.
* Each candidate uses owned parts and a legal feed. Committing passes through `Run.Edit` and `Run.Fire`. The pilots compare every fired score, energy value, resulting board and ordered event stream with the forecast and sum event points. A discrepancy stops the run. Search limits count attempts, independent of CPU speed. The preview count in a trace includes continuation probes and a repeated search on redraw, excluding the discard heuristic's spare comparisons.

### A test beyond win rate

An early planner won 1,000 of 1,000 Classic runs but missed every possible opening one-shot clear in the score-only test. The independent layout enumeration found an overlooked route for a Twin through a crossed generator. Adding that candidate and a way to reconverge a split fixed the gap.

Try seed **9**. Lead with Charged 4 and link Twin 4, starting on A. Put Dynamo in B1 with its output crossed, Bias in A2, Gain in A3 and Fork in A4. After Dynamo the two arrivals have values 8 and 6. Bias and Gain turn them into 24 and 20. The two half copies add 12 and 10. **66 points** clears Intake and earns the order.

The reference enumerates 7,203 distinct starter layouts after removing empty columns, both inlets, all legal feeds and all 252 five-cell subsets in deck order. It shares the scoring engine but has an independent exhaustive layout search. No redraw, future value or cash appears in this comparison.

| Search | Optimal opening scores | Available clears found | Mean points left behind |
| --- | ---: | ---: | ---: |
| Builder | 88/252 | 0/56 | 8.30 |
| Planner | 252/252 | 56/56 | 0 |
| Expert | 252/252 | 56/56 | 0 |

A powered Fork is strictly ahead on 62 hands, behind on 185 and tied on five. Only a powered Fork can clear Intake in one shot with starter gear. Exhaustive accuracy here says nothing about optimal play once new parts appear. A real bot run can also redraw and favor a profitable clear over a higher score.

## Alternatives tested during tuning

These are development experiments on seeds 1–500 in temporary builds. Each row gives wins out of 500. Compare rows within this table. The final sample above is separate. Only the selected schedules ship.

| Trial | Rookie | Standard bot | Deep | Adaptive |
| --- | ---: | ---: | ---: | ---: |
| Classic | 142 | 412 | 470 | 388 |
| Only $4 base from round four | 109 | 392 | 465 | 365 |
| Only steeper quotas | 37 | 266 | 409 | 264 |
| Only early boss variants | 94 | 344 | 448 | 343 |
| Steeper quotas and early bosses | 16 | 203 | 346 | 213 |
| All three changes | 17 | 162 | 295 | 184 |
| Softer combined trial | 44 | 278 | 412 | 289 |
| Softer trial with edit cost | 39 | 276 | 399 | 270 |
| Softer trial with compression | 20 | 201 | 336 | 202 |
| Selected Standard | 48 | 298 | 412 | 285 |
| Selected Overtime | 5 | 111 | 258 | 135 |

* The steep trial used 275, 475, 800, 1,300, 2,100 and 3,600 after Brownout. Early Switchback paid just one third on a miss. With all three changes the standard bot failed 107 of 152 Switchback entries and 40 of 157 Governor entries.
* The softer combined trial used 255, 420, 680, 1,050, 1,700 and 2,950 with $4 from round four and two thirds credit on a mismatch. Switchback and Governor failures were 42/173 and 34/181. The selected Standard protects the fourth payout, eases the transition to the second boss and shifts more pressure to rounds seven through nine.
* The edit trial spent two energy when more than two sockets changed between shots from round four. This barely changed the standard bot's results and would make a drag harder to evaluate. Compression halved a part's gain when an input of at least 100 grew beyond 1.5× from round four. It hurt the weaker policies and obscured simple part text. Both rules were discarded.
* A separate Redline trial on seeds 73001–73400 yielded 14 deep, 43 builder, 292 planner and 348 expert wins out of 400. That gap prompted Overtime. On Redline players can still choose whether to gamble on an enormous output. No ceiling was added to ordinary scoring.

## Reproduction and checks

Run from the repository root on Windows. Replace `.\Play.cmd lab` with `dotnet run -c Release --project Lab --` on a .NET 10 installation. Avoid rebuilding a running Lab executable in the same directory on Windows.

```powershell
.\Play.cmd test
.\Play.cmd audit
.\Play.cmd lab openings
.\Play.cmd lab pressure 2500 410001
.\Play.cmd lab isolate 2500 410001 --redline
.\Play.cmd lab study 2500 410001 expert --redline
.\Play.cmd lab trace 1 expert --redline
.\Play.cmd lab trace 27 standard --standard
.\Play.cmd lab sweep 100000 1
```

* Use `pressure 50 1 standard expert` for a quick check. The default seven policies use up to four workers. `pressure` compares every mode, with gains and losses against Classic, peak shot p10/median/p90 and one row per round. Entrants are runs with at least one shot. Orders count fulfilled orders on clears. Cash is the mean balance after payout among clears. First is shot-one score divided by actual quota. Boss adaptation counts entrants with any bypass or a matching Switchback follow-up. Internal names Friction, Thermal and Limiter mean Ratchet, Heat Soak and Governor.
* `isolate` compares expert decisions on a single setting, default Redline. Both paired commands accept up to 50,000 seeds. `trace` and `study` default to Classic. Use a final `--standard`, `--overtime`, `--redline` or `--classic`. The legacy bot `standard` is independent of the flag. In a pilot trace a slash means a crossed output, a number in parentheses is memory and each row reads left to right. The earlier `draft` trace remains the historical policy.
* The .NET solution and Godot editor built. All 151 xUnit tests passed, including exact opening scores, hidden reserve order, bounded edits, preview and ledger consistency, actual win and reload from the round-six shop on seed 1 in all three new settings, old saves, boss state and contracts. A repeated parallel comparison matched with elapsed time removed.
* The 100,000-board sweep over loads and layouts recorded zero limits, 36,956 boards with a dry part and a maximum trace of 230 events. Median score was 151, p99 was 5,384 and the maximum was 159,368. These boards have a different distribution from optimized runs.
* Godot's input audit ran through a Classic victory on seed 27 with 8,032 points, 20 shots and 102 hits, plus defeat, retry, shopping, links and draft cases. It exercised difficulty selection and seeded boss previews with isolated fixtures. The menu, map and boss screens were reviewed in rendered captures. Audio used a dummy driver. There has been no human difficulty or audio playtest in this pass.

## Prioritized follow-up

1. **Observe difficulty and edit effort.** Start new players on Standard with no hints. Record whether they discover a legal link, the first loss, the time and number of edits between shots, and whether they voluntarily retry. Separately watch returning players try Overtime. Use matched replays on seed 1 and a fixed-boss Classic comparison after their unassisted run. Separate first attempts from retries. If most losses occur before Brownout, adjust teaching before changing late quotas again.
2. **Test storage scaling.** Compare current rules with one reversible experiment at a time, such as a smaller bonus only on moving a charged store. Measure the effect on both Delay and Vault, low-search first clears, expert p90, and whether a saved second shot still feels worth preparing. Keep a high ceiling for a well-planned burst.
3. **Improve boss responses.** Ask players to predict the next Switchback request after a mismatch. Compare full-credit follow-ups, skipped mechanics and one-shot clears. Test an incentive for switching successfully before increasing the penalty. Check heat legibility after bench swaps.
4. **Broaden bot coverage.** Add an edit budget matched to observed players, a planner specializing in small decks, and a second independent search start for difficult late shots. Revisit cases where the simpler search wins. Keep the opening reference and an unused seed block for regression checks.
5. **Reduce repetitive editing if observed.** Test a one-click recall of a legal layout that preserves the current parts, heat and memory. Do not make a saved layout an extra copy of any resource.
