# Boss forecast

Press **F** on the first board or select the boss in the footer. Check the entire schedule before buying a part, thinning the deck or committing to a route. The forecast gives preparation tips for the parts and cells you own. The footer advances to the next boss in the shop immediately after a clear.

![Standard seed 32 showing all three bosses before the first shot](BossForecast.png)

Classic always has Brownout, Ratchet and Governor. Standard, Overtime and Redline share Brownout and draw independently from five bosses in each later stage. The same seed picks the same pair across those three settings. Existing saves keep the earlier lineup. Start a fresh run for these examples.

| Seed | Round 6 | Round 9 | Try this |
| --- | --- | --- | --- |
| 32 | Circuit Breaker | Tax Collector | Keep a spare Gain. Plan an inlet switch before firing. |
| 14 | Backpressure | Resonance Lock | Keep a free part and two distinct lead traits. |
| 62 | Phase Shift | The Inspector | Practice changing OUT. Keep a Twin if you want both stamps in one shot. |
| 1 | Heat Soak | Switchback | Rotate cold parts and keep a way to change the pulse count. |

## Round six

**Circuit Breaker** watches round five. The busiest surviving part starts offline, even if you move it to the bench. A tie goes to the earliest socket in A1, B1, A2, B2 order, then bench order. Preview the target as you play. Selling it promotes the next eligible part. During the fight, the most successful activations on a single shot determine the next outage. Free repeats count. A tripped part passes signals straight through at no cost, ignoring its effect and OUT jack. It recovers after one firing even on the bench. The first design only tripped a part after shot one. Expert cleared 105 of 108 encounters before it could matter. The opening trip gives the player a reason to prepare a round earlier.

**Backpressure** gives a safe limit of 6E spent on parts. Links and ignition are outside the meter. Refunds restore energy without reducing the meter. Each excess unit costs 10% of this shot up to 40%. Exceeding the limit lowers the next safe limit to 4E. Stay within it once to restore 6E. A 9E chain scoring 1,000 gross still earns 700. Compare that with the preview after benching an expensive part.

**Phase Shift** boosts B, then A, then B. Each pulse earns 125% on that outlet and 60% on the other before Focus. Trace the final wire. Often only the last OUT switch needs to change.

## Round nine

**Tax Collector** holds 40% of each of the first two shots, rounded down. Score from the opposite **IN** to recover the whole previous bank. Changing the last OUT alone won't work. At 100 gross per shot, A → B → A pays 60, 100 and 140. A → A → A pays 60, 60 and 100. A zero cannot move or collect a bank. No new tax is taken on shot three. Unclaimed points expire.

**Resonance Lock** reads the primary trait of the lead. A non-Plain opener earns full value. Plain openers earn 60%. After the first shot, changing the trait pays 125%, even when switching to Plain. Repeating pays 60%. Swapping only the partner, bond or etch does nothing.

**The Inspector** needs positive output on each outlet across the round. Until then, cumulative credited points stop at 60% of quota. The shot that completes the pair receives full credit. Earlier clipped points stay lost. A single chain can score on A, then cross to B. A split can finish immediately and also meet the separate $2 order for both outlets on one shot. The regular first-shot inspections in rounds seven and eight are unchanged.

## Testing the decisions

Run from the repository root with the .NET 10 SDK.

```powershell
.\Play.cmd lab bosses 500 31001 --standard
.\Play.cmd lab bosses 1200 810001 --redline
```

Each command pairs the Standard and Expert bots on the same seeds. In 500 Standard runs each, they won 304 and 500. In 1,200 Redline runs each, they won 13 and 1,099. These 3,400 simulated runs measure specific policies on this ruleset. The [earlier calibration](Difficulty.md) used the smaller roster. The published learned models have not been retrained for the expanded pool.

Each row shows **clears / entrants**, **first-shot clears**, and **observed response / eligible rounds**. A response counts at most once per round. For example, a one-shot Tax clear has no opportunity to collect. Breaker counts follow-ups with an outage and excludes the opening trip. The full command also reports entrants against assigned seeds.

| Boss | Response | Standard bot on Standard | Expert on Redline |
| --- | --- | --- | --- |
| Circuit Breaker | Scored without hitting an offline part on a follow-up | 81/95 · 30 · 20/65 | 204/207 · 148 · 29/59 |
| Backpressure | Scored within the current limit | 71/81 · 20 · 30/81 | 239/243 · 168 · 58/243 |
| Phase Shift | Scored on the boosted outlet | 89/98 · 47 · 98/98 | 278/278 · 242 · 278/278 |
| Tax Collector | Recovered a positive bank | 65/71 · 13 · 58/58 | 222/231 · 48 · 163/183 |
| Resonance Lock | Scored after changing lead trait | 70/70 · 23 · 46/47 | 229/235 · 101 · 126/134 |
| The Inspector | Received both stamps | 52/60 · 12 · 59/60 | 245/255 · 52 · 255/255 |

The original Standard bot recovered zero banks in 57 eligible encounters. Giving it a legal mirrored layout to compare in preview brought that to 58 of 58 in the final sweep. The eligible group changed between revisions. These observations cannot establish intent or predict a human win rate.

**Next playtest.** Ask players to predict the opening outage before leaving round five, explain a missed refund and distinguish the Inspector's stamps from the order. Record any purchases made in anticipation. Watch Phase Shift especially. Expert cleared 242 of 278 on the opener. In contrast, only 39 of 147 eligible Expert runs satisfied a Switchback follow-up on Redline. Check whether players actually reroute for these rules before changing quotas or multipliers.
