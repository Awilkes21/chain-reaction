# Chain Reaction gameplay study

## Frozen baseline

The starting rules are commit `1e85c7d`. The first study checkpoint adds measurements without changing the game. To reproduce the baselines on that checkpoint, run the following from the root with .NET 10. Use the same commands on the integrated build for comparison.

```powershell
dotnet run -c Release --project Lab -- study 1000 1
dotnet run -c Release --project Lab -- study 2500 82001 rookie standard deep adaptive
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

The additional 2,500 seeds 82,001–84,500 yielded 443 rookie, 1,683 standard, 2,220 deep and 1,612 adaptive wins before changes. Keep these seeds out of tuning. Seeds 3, 9 and 27 cover Jitter, linked inputs and a legal win with reloads.

## Reading the output

Clear counts are cumulative. Stage failures use actual entrants as denominator. First and total are p10/median/p90 of shot one or settled score divided by quota. Peak is the same distribution for best shot per run. Played and traits follow Plain, Charged, Twin, Inverse, Gold, Live. Services follow boost, clone, trim, charge, expand. Stage deck counts include each entrant exactly once. Won and lost summarize final decks. Lower compares lead magnitude to the highest magnitude in hand, including pairs. Late counts shots, lower leads, links and board changes in rounds seven through nine. Changes include mechanical changes at round boundaries.

Stock counts offer appearances including rerolls. Buys count transactions. Owners, hit and won count distinct runs buying that type, runs where it subsequently triggered and wins among those owners. Hits can include an earlier copy of the same type. Effects without explicit log events may be undercounted. Groups overlap. Weak means no Gain, Gate, Jitter, Turbine or Echo on first roll. Behind means less than one third of quota on shot one in round two. After at least three shots from round four onward, branch means at least half with multiple outputs, single covers the remainder, and a named trait means at least one such input per three shots. Thin means an ending deck of seven or fewer in that cohort. These definitions describe bot behavior and survivor selection matters.
