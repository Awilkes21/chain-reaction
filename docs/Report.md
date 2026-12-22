# Prototype report and backlog

## What shipped

The playable Windows prototype has three lines of three rounds each, six input traits, 16 parts, 12 blueprints, eight visits to the supply counter, three challenge rules and a run summary. Each run supports a fresh seed, replay and one local autosave. Dragging, two-click placement, reversing a patch, undo, a live test fit, cell forecasts and an event ledger all operate on the same simulator. See the [launch guide](../README.md) and [rules and extension guide](Engineering.md).

The Godot scene draws the instrument directly. It uses generated panels, cables, signal animations, noise texture, a seven-segment score and synthesized sounds. The desktop play area is designed at 1600×900 and defaults to 1280×720. A run starts on the instrument with a working circuit, the quota and a first experiment visible. Guide, preview and full collection are available in play.

## Design choices and what changed

* **Shorter run.** Nine quotas of 65, 120, 150, 235, 340, 470, 660, 900 and 1,150. Three shots each, with early-clear cash and an optional one-shot order. Sag removes two energy in round three. Friction charges extra for repeat arrivals in round six. Limiter compresses individual pulses above 70 in round nine. Shops show the next load.
* **Two tracks, six steps.** Empty sockets connect automatically. Cross switches and Fork make branching and merging possible while keeping routes legible. A limited forward queue plus one-shot retriggers replaces arbitrary feedback cycles. Reconfiguration is free between shots. Memory belongs to the part so moving it never resets a counter. A Fuse is a permanent sacrifice.
* **Forecast before committing.** A shortfall bypasses a part and leaves the route intact. Players can compare exact results, including Jitter, before committing a scarce cell. Hovering a part over a destination temporarily recalculates wires, energy and score. The preview is deterministic, so trying every column can reveal a favorable Jitter roll. Whether this becomes repetitive needs human observation.
* **Progression.** The shop sells parts, passive prints, cells and extra energy capacity. It supports copying, trimming, changing magnitude and converting a cell to Charged. There are no generic part levels or board expansions yet. Layout, new effects and deck changes carry most of the progression.
* **First balance revision.** With quotas of 65, 105 and 125, a fixed Bias → Gain → Fork circuit cleared the first challenge on 194 of 200 seeds. Raising the second and third targets and later curve now leaves a reliable two-round learning window and requires an improvement for the first challenge.
* **Second balance revision.** Removing Fork from a test policy resulted in 2 wins in 300 seeds. A fixed 50% single-output bonus brought it to 128/500. A continuously scaling energy bonus reached 216/500, but was awkward to predict mentally. A 4-energy threshold gave 212/500 and let a starting Bias → Gain tie the Fork path on plain cells. Focus now pays +50% on a lone output and +100% with at least 5 spare energy. That gave 202/500 and lets a player discover why a Dynamo or a Bus may be worth a socket.
* **Interaction revisions.** Render inspection led to separate output and bonus values, an explicit energy-left label, grouped counts for simultaneous hits, stronger scoring feedback, and a hover preview. The input audit caught Enter falling through from the shop to a firing. The handler now stops after the phase change and the audit checks the shot counter.

## Verification

Godot 4.8 .NET built the project through its editor build path on Windows with the workspace .NET 10 SDK. The solution compiled with no warnings or errors. All 55 xUnit cases passed, including a 1,000-board repeatability test, a deliberately saturated copy circuit, a win that reloads before each shot, disk replacement and economic failure paths.

The separate Godot scene audit exercises mouse placement, drag, crossing, undo, preview, help, firing, a shop purchase, keyboard navigation, defeat, restart, seed entry and victory. It runs headlessly and on a rendered viewport without touching the player save. The seed 27 win recorded 5,167 points, 22 shots, 99 part hits and a best shot of 499. Its final round scored 1,436 against 1,150. The exact actions are in [ShiftTests](../Tests/ShiftTests.cs) and [the input audit](../Game/Audit.cs). The bot named general uses a different sequence.

Inspected rendered screens at 1600×900 and 1280×720, including the first bay, firing, loaded board, live test fit, guide, event log, shop and victory. The [board](Board.png) and [shop](Shop.png) images are Godot captures. The rendered audit used dummy audio. No listening session, external player study or manual continuous playthrough was performed.

## Balance sample

Run `.\Play.cmd lab runs 1000 1` to reproduce the following sample. Each bot used the same seeds 1–1,000. Each adaptive bot chooses a promising cell, samples local board changes and chooses the best immediate shot after edits. A policy controls priorities among affordable stock. Fixed makes no purchases. Open buys in stock order without a preference. Solo avoids Fork and copy-related purchases but can still draw Twin. Bots do not represent human skill or use every deck service.

| Policy | Cleared 3 | Cleared 6 | Won | Peak shot p10 / median / p90 |
| --- | ---: | ---: | ---: | ---: |
| Fixed | 0 | 0 | 0 | 52 / 52 / 52 |
| General | 968 | 876 | 806 | 140 / 1,096 / 2,457 |
| Pulse | 970 | 911 | 714 | 360 / 1,056 / 2,592 |
| Swarm | 861 | 620 | 530 | 60 / 651 / 1,944 |
| Power | 881 | 720 | 574 | 60 / 798 / 2,058 |
| Solo | 822 | 699 | 393 | 48 / 709 / 2,016 |
| Open | 831 | 521 | 49 | 72 / 412 / 1,404 |

The 7,000 runs took about 4.2 seconds locally in Release. No shot reached the execution limits. The general policy had 3,798 dry contacts out of 97,785 attempts. The gap between general and open suggests high leverage in purchasing. The final challenge eliminated 210 of the 603 surviving solo bots. Recheck whether players can diversify in the final shop without abandoning a successful single-output machine.

The general policy explicitly skips Bus, Rectifier, Tap and Fuse, so zero use there is a policy artifact. The open policy used all 16 parts. Bus saw 537 hits, Delay 684 and Fuse 830, compared with 16,259 for starter Gain. Counts are confounded by availability, lifespan and survival. Investigate Bus discovery before increasing its numbers.

Run `.\Play.cmd lab sweep 100000 1` to reproduce a separate stress sample of fully populated machines with randomized routing, energy, challenge, traits and prints. The sample took approximately 0.67 seconds locally. Median output was 142 and p99 was 4,596. The largest result was 207,380 at zero-based board 44,473. Its negative input, Rectifier, Turbines, Echo and Fuse warrant specific balance work. These boards need not be attainable in one run. 24,619 had a bypass, the longest trace had 212 events, and no score-sum, energy, hit-count or output-count invariant failed. No random case reached the cap. Targeted tests do force it. No unbounded energy loop was observed. Energy resets each firing except for bounded Flywheel carry.

## Deckbuilding iteration

The initial hand let the highest printed number tie or win in 954 of 1,000 openings. Link two matching cells to trade hand size for a combined input. A three-way draft with optional replacement makes matching values and building around a trait deliberate choices. The input audit also checks a linked shot, sorted draw pile and shop replacement on seed 9. The old seed 27 victory still works.

`.\Play.cmd lab hands 1000 1` evaluates all legal ordered pairs and single inputs on the starting board. At least one link was available in 581 hands. In 405 hands a link beat the best single. Mean best opening output increased from 36.70 to 41.71. These comparisons ignore future hand value and cash.

`.\Play.cmd lab decks 1000 1` repeats the original general policy alongside two variants on the same seeds. All three optimize the layout for a single cell first. Links then tests whether a pair strictly improves the immediate shot. Draft also reserves the second shopping decision for a cell when affordable, favoring compatible partners and replacing poorly connected Plain cells.

| Policy | Wins | Linked shots | Median peak |
| --- | ---: | ---: | ---: |
| General, singles | 806 | 0 of 16,466 | 1,096 |
| Links | 875 | 3,825 of 15,831 | 1,360 |
| Draft and links | 819 | 8,386 of 16,759 | 1,011 |

Free links produced 956 wins for Links. Removing the replacement draw reduced that to 950 and penalized Draft more. Charging 2 energy for mixed traits produced 925. Charging 3 gives a reason to specialize and lets Charged cover the cost exactly. Draft now plays a pair about half the time, but investing in parts first still wins more often. These bots are greedy and do not model planning for a future round or redraw.

## Prioritized backlog

| Priority | Next work | What to check |
| --- | --- | --- |
| P0 | Observe new players without coaching and listen to the mix on actual speakers and headphones | Can they explain the quota, Focus, a dry hit and an OUT switch by the first shop? Can they distinguish a split from a multiplier without looking? |
| P0 | Exercise longer sessions and save recovery on several Windows display scales | Check lost focus during drag, sound overlap, controller-free keyboard access, small text, corrupted saves, high DPI and unusual aspect ratios. |
| P1 | Compare specialist strategies using bots that plan ahead, edit the deck and track ownership | Measure offers, purchases, usage per owned round and win-rate sensitivity. Investigate Limiter, Jitter fishing, Fuse bursts and Dynamo chains. |
| P1 | Improve convergence discovery and trace filtering | Try a Bus order, a compact per-socket breakdown and a toggle to hide travel events. Verify players can reconstruct a large score. |
| P1 | Persist preferences, add volume and reduced motion, remap keys and improve non-mouse editing | Verify independent operation without dragging, and improve screen reader access to custom-drawn controls. |
| P2 | Prepare a Windows export preset and repeatable distribution build | Validate a package on a clean PC, then test Linux and macOS typography and input. |
| P2 | Explore rotating objectives and a tightly bounded delay loop | Keep only if it changes decisions and remains readable within the current signal budget. Defer metaprogression and longer campaigns until then. |

Known prototype limits include a single save slot, no persistent shot history or undo across reload, session-only sound and speed preferences, an immediate $1 spare sale, a fixed two-track board, system-font dependency and mouse-oriented construction. The project runs from source. No packaged executable or cross-platform certification is included.
