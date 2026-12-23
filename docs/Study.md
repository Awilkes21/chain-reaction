# Chain Reaction gameplay study

See [difficulty and bots](Difficulty.md) for the new joint searches, `pressure` and `isolate`. The results below describe the earlier policies on Classic.

## Frozen baseline

The starting rules are commit `1e85c7d`. The first study checkpoint `e1c7240` adds measurements without changing the game. To reproduce the baselines on that checkpoint, run the following from the root with .NET 10. Use the same commands on the integrated build for comparison.

```powershell
dotnet run -c Release --project Lab -- study 1000 1
dotnet run -c Release --project Lab -- study 2500 82001 rookie standard deep adaptive
dotnet run -c Release --project Lab -- study 2500 170001 rookie standard deep adaptive
dotnet run -c Release --project Lab -- study 1000 1 take0 pass0 take1 pass1 take2 pass2 take3 pass3 take4 pass4
```

The three stock-ranking policies start with both spares benched, search 18/5, 70/20 or 210/60 random legal edits on first/later shots, then check ordered links. The adaptive policy uses 70/20, values deck matches and machine fit, and redraws a weak spare on a projected shortfall. It sees the same offers, deck and forecasts a player can see. Stock takes affordable offers in display order. Specialist prioritizes Bus, Tap and Fuse. Draft spends the first shop action on a fitted replacement. Cut trims weak cells toward six at $7+ cash. Take and pass force or exclude that first-shop slot on the original roll with the standard search. Aggregate by the actual item across slots. Later shops, hands and board choices may diverge.

| Policy | Round 2 | Brownout | Round 4 | Wins | First-shot quota fraction at Brownout, p10 / median / p90 |
| --- | ---: | ---: | ---: | ---: | ---: |
| rookie | 855 | 630 | 517 | 179 | 0.27/0.44/0.75 |
| standard | 956 | 860 | 823 | 692 | 0.33/0.58/1.09 |
| deep | 983 | 944 | 928 | 876 | 0.38/0.72/1.36 |
| adaptive | 978 | 913 | 865 | 652 | 0.36/0.69/1.89 |
| stock | 814 | 416 | 267 | 1 | 0.24/0.35/1.38 |
| draft | 966 | 890 | 817 | 458 | 0.33/0.60/1.09 |
| specialist | 961 | 856 | 795 | 434 | 0.32/0.68/2.62 |
| cut | 949 | 831 | 759 | 535 | 0.31/0.52/0.90 |

The additional 2,500 seeds 82,001–84,500 yielded 443 rookie, 1,683 standard, 2,220 deep and 1,612 adaptive wins before changes. This block was checked during iteration. A further set, 170,001–172,500, was reserved for checking the integrated rules. Seeds 3, 9 and 27 cover Jitter, linked inputs and a legal win with reloads.

## Reading the output

Clear counts are cumulative. Stage failures use actual entrants as denominator. First and total are p10/median/p90 of shot one or settled score divided by quota. Peak is the same distribution for best shot per run. Played and traits follow Plain, Charged, Twin, Inverse, Gold, Live. Services follow boost, clone, trim, charge, expand. Expand purchases were not counted in the original checkpoint. Drafts count purchased additions and swaps. Free splices are separate. Stage deck counts include each entrant exactly once. Won and lost summarize final decks. Lower compares lead magnitude to the highest magnitude in hand, including pairs. Late counts shots, lower leads, links and board changes in rounds seven through nine. The original reports included mechanical changes at round boundaries. Current counts compare starting track, socket contents, crosses and Jitter identities against the board after the previous shot. Changes to hit counts and stored values alone no longer count. Swapping two identical non-Jitter chips can still go uncounted.

Stock counts offer appearances including rerolls. Buys count transactions. Owners, hit and won count distinct runs buying that type, runs where it subsequently triggered and wins among those owners. Hits can include an earlier copy of the same type. Effects without explicit log events may be undercounted. Groups overlap. Weak means no Gain, Gate, Jitter, Turbine or Echo on first roll. Behind means less than one third of quota on shot one in round two. After at least three shots from round four onward, branch means at least half with multiple outputs, single covers the remainder, and a named trait means at least one such input per three shots. Thin means an ending deck of seven or fewer in that cohort. These definitions describe bot behavior and survivor selection matters.

## Integrated probes

```powershell
dotnet run -c Release --project Lab -- study 2500 170001 simple reader reroll skip draft cut specialist live negative twins charge
dotnet run -c Release --project Lab -- exposure 2500 170001
```

The historical study policies start from the same circuit with the two spares on the bench. The search picks a promising single, samples board edits for it, checks all single inputs and ordered pairs on the resulting board, then fires. These bots optimize the current shot. They do not jointly search layouts and links or plan multi-shot sequences. The random edit count includes attempts on empty positions. All study policies use the default route. The older `runs`, `decks`, `routes` and `forks` policies retain their original shopping behavior and skip free splicing.

* Rookie, standard and deep retain the same ranking table. On milestone drafts they now prefer the offered input with the best combination of face value, machine fit and link count, then splice its trait onto a high-magnitude target with low estimated utility. The heuristic values unsupported Inverse poorly, even when that may close off a future strategy. Simple and skip are the corresponding 18 and 70 attempt controls without splicing. They can still buy a draft and earn a guaranteed draw.
* Reader uses rookie search. It only splices when the solo test shows a gain, choosing the largest gain. If the current shot falls short, it can redraw a spare when the next input could link with the hand or is larger than the discard. It rechecks pairs. This combines two behaviors. Reroll instead spends $1 on a new first shelf if the original has none of the five specified options, after using the free splice.
* Adaptive changes item rankings with collection and deck, considers a paid replacement at $8+ and redraws a weak spare on a shortfall. Live, negative, twins and charge each prioritize their trait, related hardware and prints. From the second shop with $8+ they can replace, copy or charge to pursue this specialization. They use the same redraw check as adaptive. No bot selects a class or receives unique stock.
* Effects count merged groups, double-Live conversions, surviving Fuse activations, burns, actual opportunities to reuse a small lead or a partner in an unfinished round, inspection reductions, rerolls and below-maximum single leads. Participation in a trace need not imply that an effect changed the outcome.

### Paired exposure

Use an even count. Pair each seed in the first half with the corresponding seed in the second half. Each side first plays normally. Before buying anything, record its first five offers and full three-cell draft, including the backing cell offer. Rerun each seed with the partner's first five offers only, its draft only and both. The experiment changes the initial shop in the Lab callback. Cash, initial hand, grid, future random streams and decision policy remain seed-specific. Decisions can diverge immediately and change later stock. If a seed misses Intake, the command stops. Original clears must match `study`. Changed counts include gains and losses against each seed's own original. They depend on the overall success rate. A policy that always loses will show zero sensitivity.

To run the historical version, apply only the exposure change from `ad6610e` to `Lab/Program.cs` on checkpoint `e1c7240` and use rookie, standard and adaptive in its policy loop. The two extra controls require the newer Study class. See [results](StudyResults.md) and [decisions](GameplayPass.md).
