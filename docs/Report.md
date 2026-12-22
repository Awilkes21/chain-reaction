# Chain Reaction prototype report

## What shipped

A nine-round Windows prototype built in Godot 4.8 .NET with six input traits, 16 parts, 12 blueprints, six permanent core options, three bosses, eight supply counters, a seeded grid and one local autosave. The game includes input links, a choice of three cells per draft, deck edits, rerolls, drag and click construction, undo, exact shot and placement previews, an event ledger, playback speed settings, victory and defeat summaries, and seed replay.

The scene draws physical panels, cables, electrical pulses, a scope, counters and a switching diagram. PCM audio is synthesized locally. Layout is designed at 1600×900 and defaults to 1280×720. See the [launch and controls guide](../README.md), [design notes](Design.md) and [rules and extension guide](Engineering.md).

## Design changes

* **Grid Dispatch** keeps the short run. Each station is a production quota, so choosing a path adds no empty travel rounds. Three job columns offer services or an Overload contract. Two core junctions grant a permanent ability and close one downstream route. The layout is visible before spending. Sales, service credits and early-clear rewards are separate.
* **Boss counterplay** changes from shot to shot. Drain energy against Brownout, move a hot socket's part against Ratchet, or alternate singles and pairs against Governor. The old rules only imposed static penalties. The status line and preview now reflect the previous shot. Repeat arrivals still cost extra on Ratchet, and the Governor's limit still applies to the first shot.
* **Player builds** emerge from the selected cores, cells, hardware and prints. Thinning improves opening odds while cutting into the reserve needed for linked shots. The Reclaimer gives two free cuts or boosts. A lean deck can earn extra energy through Thin Film. Coupler, Mirror, Crossover, Flyback and Warm Start reward pairs, negative cells, copies, energy shortfalls and repeated use respectively.
* **Two tracks, six columns** keep a chain readable. Empty sockets conduct and OUT jacks cross tracks. A forward queue with bounded retriggers replaces arbitrary feedback cycles. Editing stays free. Memories follow parts for one round. Fuse burns permanently. A solo output earns +50% Focus or +100% with at least five energy left. Earlier experiments showed this gives single-output machines a reason to compete with splits.
* **Early clears** already paid $1 per unused shot. The preview now shows the speed bonus and the shop separates it from $5 base, $2 orders and $8 Overload rewards. I increased the contract from the initial $5 trial because a safe Reclaimer can supply $6 in boosts.
* **Quotas** are 65, 120, 165, 255, 390, 600, 850, 1,200 and 1,800 before contracts. The new free actions and cores made the previous targets too easy for the search bots. The old seed 27 demonstration failed at 1,142 of 1,200 in round eight. Using linked inputs in the last two rounds and crossing both Gain parts in the finale restored the win. Old saves keep their existing round's target.

## Verification

The solution compiled with no warnings or errors. Godot's headless editor built the C# project. All 77 xUnit cases passed. They cover transformations, queue order, converging signals, limits, invalid layouts, replay, disk persistence, grid reachability and disconnected moves, shop failures, legacy saves, one to three shot payouts, every core and all three bosses. A full legal win reloads before each shot.

The Godot audit ran headlessly and with a real rendered 1280×720 viewport on Windows. It checks placement, preview, crossing, undo, help, firing, purchases, grid inspection and selection by keyboard and mouse, a locked boss, two free Reclaimer actions, loss, restart, seeded victory, linked inputs, draw pile and draft replacement. See [the input audit](../Game/Audit.cs) and [the reload test](../Tests/ShiftTests.cs). The seed 27 win took **23 shots and 106 part hits for 6,781 points**. This scripted route differs from Lab's search policies.

Inspected the rendered [grid](Grid.png), [shop](Shop.png), [boss board](Board.png), speed bonus, Ratchet warning and operator guide. Reduced the width of station labels to keep them clear of the sockets. The rendered audit used dummy audio. No listening test, independent human study or continuous manual playthrough was performed.

## Balance samples

Use `.\Play.cmd lab routes 1000 1` to repeat five policies on seeds 1 through 1,000. Each policy samples machine edits for an immediately promising single cell, then tests whether an ordered pair would score more. Free offers count in purchase choices. Route priorities change both available services and core combinations. Each row measures a complete policy, so the table cannot isolate one core's causal effect.

| Policy | Cleared 3 | Cleared 6 | Won | Median best shot | Mean final deck | Mean speed cash |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Links, default route | 987 | 947 | 898 | 2,268 | 11.39 | $10.72 |
| Lean, cuts toward six and prefers Thin Film | 959 | 764 | 705 | 1,722 | 6.15 | $7.69 |
| Risk, pursues Overload | 830 | 814 | 811 | 2,952 | 11.14 | $10.28 |
| Paired, drafts and seeks Coupler | 984 | 912 | 833 | 1,621 | 12.03 | $9.39 |
| Wired, prefers Foundry and Crossover | 988 | 958 | 936 | 2,676 | 11.42 | $11.49 |

The first Wired trial with the old quotas won all 100 seeds. After adjusting quotas, letting every cross add five and convert copies again produced 948 wins in 1,000. Limiting that effect to the original signal's first working cross reduced this to 936 and lowered the 90th percentile peak from 7,524 to 6,745. Wired remains strong. Risk lost 160 runs at the first contract. Lean lost 101 in round four. Its bot spends on cuts before part purchases, so test delaying those purchases before buffing Thin Film. The five policy runs took about 4.8 seconds locally.

`.\Play.cmd lab runs 1000 1` tests the default path without input linking. Adaptive policies change purchasing preferences. Fixed buys nothing. Open buys in stock order. Solo avoids buying copy effects and Fork but can still draw Twin.

| Policy | Cleared 3 | Cleared 6 | Won | Best shot p10 / median / p90 |
| --- | ---: | ---: | ---: | ---: |
| Fixed | 0 | 0 | 0 | 52 / 52 / 52 |
| General | 978 | 898 | 814 | 436 / 1,824 / 4,209 |
| Pulse | 982 | 887 | 698 | 397 / 1,620 / 4,287 |
| Swarm | 919 | 710 | 643 | 96 / 1,469 / 4,132 |
| Power | 924 | 767 | 628 | 100 / 1,417 / 3,641 |
| Solo | 811 | 639 | 359 | 52 / 946 / 3,174 |
| Open | 903 | 429 | 81 | 124 / 550 / 1,959 |

With `.\Play.cmd lab decks 1000 1`, General won 814, Links won 898 with 4,100 pairs in 15,505 shots, and Draft won 817 with 8,495 pairs in 16,299 shots. The draft bot reserves its second purchase for a compatible cell when affordable. Mixed traits still cost 3 energy without Coupler. This lets Charged cover the link exactly.

`.\Play.cmd lab sweep 100000 1` tested full boards with randomized parts, routing, plans, energy, cores, linked inputs and boss conditions. These arbitrary machines can exceed what a legal run could acquire. Median output was 192, p99 was 6,966 and the maximum was 311,044 on board 75,734, which had six Fuses. There were 34,046 boards with a bypass, a longest trace of 214 events, no invariant failures and no limits reached. Dedicated tests deliberately saturate the safety limits. This sweep took about 0.66 seconds locally.

## Prioritized backlog

| Priority | Next work | What to observe |
| --- | --- | --- |
| P0 | Watch first-time players build and route without coaching | Can they predict the speed reward, a dry hit, an OUT switch, a closed branch and a boss response? Do they spot unused credits? |
| P0 | Listen to the mix on speakers and headphones and exercise longer sessions on Windows | Check repeated hits, sound overlap, focus loss while dragging, save recovery and different DPI settings. |
| P1 | Compare delayed thinning with immediate cuts and measure each core on matched routes | Separate Foundry effects from Crossover. Investigate early Overload losses, late solo losses and repeated Jitter preview fishing. |
| P1 | Improve trace filtering and convergence discovery | Try a Bus order, per-socket subtotals and hiding travel events. Check whether players can reconstruct large scores. |
| P1 | Save preferences, add volume, reduced motion, remapping and keyboard construction | Verify operation without dragging and improve access to the custom-drawn controls. |
| P2 | Prepare Windows export and a clean-machine test | Verify the distribution and check Linux and macOS typography and inputs. |
| P2 | Try alternate boss lineups and additional station types | Keep variants that encourage new choices within the existing run length. |

Known limits include one local save, transient shot history and undo, session-only speed and sound settings, instant spare sales, a fixed two-track board, system fonts and mouse-oriented construction. The project runs from source. There is no packaged executable or cross-platform certification.
