# Mod kits

After a clear, open **Mod Kits** with **K**. Spend $5 to install one persistent rule and receive a part. You need a free bench slot. A kit always uses cash, so Foundry and Archive credits remain available. The first three choices last through the third shop. The second three appear in the fourth shop and expire after the eighth. You can skip either batch. Rerolls change ordinary stock only.

![First shop on seed 4, with Resonance, Sideband and Inverter](Kits.png)

Each example on a kit panel shows a signal before outlet bonuses. Blue text describes your current deck or machine. The rule applies to every matching part, including parts bought elsewhere. Press K to revisit installed rules, P to see a forecast and L to inspect the last firing.

| Kit and supplied part | What to try |
| --- | --- |
| **Sideband** · Relay | Feed a Twin or put Relay on a Fork branch. Each shot the first copy that hits a Relay sends its result down both tracks. Try more Relays downstream. |
| **Compressor** · Bus | Keep the opposite socket empty. The first merge with 2E left after payment spends those 2E to double the sum including the merge bonus. Aim for one outlet and check the Focus threshold. |
| **Recall** · Delay | Store a large signal late in the chain. Move the part to the start of B. Once per shot, a Delay or discharging Vault on B also sends its nonzero stored value to A. A Vault adds twice the stored amount on its main path and copies the stored amount once. |
| **Dead short** · Coil | Make a Gain or Coil spend the last energy on activation. It repeats once for free, even if that payment gets refunded. Excludes Fuses. The separate Compressor payment cannot trigger the repeat. |
| **Reflow** · Fuse | Use a single input. The first burned Fuse returns after the shot and still pays Salvage. A link gives up recovery. Live discharges normally without burning the Fuse. |
| **Inverter** · Rectifier | The first powered crossed part flips the sign of its result each shot. Send it to a Rectifier or score a negative output with Polarity. Leave everything straight to avoid a flip. |
| **Resonance** · Even gate | Clone numbers or preserve opposite signs of the same magnitude. Linking equal magnitudes costs zero and makes the first powered Even gate send its result down both tracks. Same-trait links with different numbers get no extra pulse. |
| **Overclock** · Jitter | Check the natural multiplier before patching. A crossed Jitter always applies ×4 and costs 3E extra to activate. A straight Jitter uses its original roll. |

## What changed during testing

An earlier Reflow returned Fuses only on shots two and three. On Standard seeds 1–300 the Expert pilot bought it 84 times and never triggered it. Single-cell recovery made the choice available on the opening shot. On the same seeds it triggered in 82 of 84 runs that bought it. All three main policies cleared all 300 runs, so Standard win rates tell us little about the relative strength of these rules.

## Measuring a rule

```powershell
dotnet run --project Lab -c Release -- kits 300 1 --standard
dotnet run --project Lab -c Release -- kits 1000 1 --redline
```

Lab uses Expert and the same initial seed in each comparison. The kit policies take a uniformly sampled offered kit at the first affordable opportunity in each batch. This deliberately gives less obvious choices a chance to appear. Expert keeps its ordinary policy. Hardware buys the kit at full price with the passive rule disabled. Active gets both. For each purchased kit a further replay disables just that rule, keeping the other rule available. Every arm can adapt its subsequent choices. The per-kit comparison uses runs that bought the same kits. Counts of triggered runs include any activation, including a fee waiver.

Redline seeds 1–1,000 gave **914 Expert wins, 836 Hardware wins and 944 Active wins**. Active gained 71 wins and lost 41 relative to Expert. Active and Hardware bought the same kits on every seed. Median best shot was 40,092 for Expert, 38,980 for Hardware and 42,553 for Active.

| Disabled rule | Triggered / bought in Active | Wins with rule | Wins without rule | Wins gained / lost |
| --- | ---: | ---: | ---: | ---: |
| Sideband | 243 / 243 | 236 | 234 | 8 / 6 |
| Compressor | 274 / 275 | 266 | 247 | 22 / 3 |
| Recall | 193 / 227 | 218 | 211 | 11 / 4 |
| Dead short | 255 / 256 | 239 | 222 | 26 / 9 |
| Reflow | 248 / 256 | 236 | 223 | 24 / 11 |
| Inverter | 252 / 268 | 241 | 233 | 19 / 11 |
| Resonance | 222 / 224 | 211 | 194 | 22 / 5 |
| Overclock | 210 / 251 | 241 | 233 | 12 / 4 |

The strongest evidence of different play is in the actions. Reflow dropped linked shots from 71.9% to 47.8%. Resonance raised them from 67.7% to 73.8%. Sideband raised outputs per shot from 2.67 to 3.17, while Compressor reduced them from 1.94 to 1.54. Each comparison is against the corresponding one-rule replay. Groups overlap and start with different hardware. Avoid ranking the kits by their raw win totals.

## Next checks in priority order

1. Watch new players try seed 4 without coaching. Check whether they find K, wire the supplied part and can predict the second output. Record when players decide to skip a purchase.
2. Test a policy that weighs kit prices against ordinary stock and can wait or skip. Compare against the random purchase policy on fresh seeds. The published learned profiles still use ordinary stock only.
3. Look for dominant pairs and excessive early purchases, especially Compressor with extra copies and Reflow with Salvage. Review wins and losses on the same seeds before adjusting quotas or prices.
