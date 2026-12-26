# Cell Press

Press **C** at any supply counter. You get one press operation each visit. Unused operations expire when you leave. The normal shelf, paid Remove, station credits and draft remain independent. The press shows cash, reserve, pair count and the opening chance for each unpinned cell. A gold light marks a guaranteed draw.

![Fusion preview with Live 3 leading Inverse −7, showing the resulting positive ten and the loss of a pair](CellPress.png)

Pick a mode with the mouse or **1–6**. Select a deck cell or use the arrow keys. **Enter** commits the purchase. **Esc** backs out. The circuit forecast uses fresh part memory and the installed cores, with no next-station rules. It tests both lead orders for the best available pair, assuming both cells are in hand.

| Operation | Price | Decision |
| --- | --- | --- |
| Trim | Free | Remove a cell. At five cells the entire deck starts in hand and you have no reserve. |
| Jumper | $1 | Etch a cell so it can link to either adjacent magnitude for 1E. A 6 can now take 5, 7 or −7. Ordinary matches retain their normal costs. |
| Buffer | $1 | Etch a cell to recover 2E after the first paid hit. Put an inexpensive part before Turbine to use the refund. |
| Fuse | $3 | Choose two bare cells. The orange lead sets the sign. Click it to change the lead, or **X** to swap with the blue donor. Add magnitudes up to 30. Keep both traits in one draw, pay 2E on launch and give up links. |
| Split | $1 | Divide magnitude in half, rounding the first half up. The first keeps its trait and etch. The second gets the bond or becomes Plain. Splitting a fused 11 always gives 6 and 5, even if it started as 4 and 7. |
| Rare | $1 | Add the displayed rare to the deck. Shops 1, 3 and 6 each offer a different one, fixed by the seed. Rerolls leave it in place. |

A bare cell has no etch or bond. An etch works in either slot of a linked pair. A given etch only triggers once per shot. Cloning copies the whole cell. Boost, Charge, Splice and Polarizer preserve marks. A replacement discards them. A guaranteed draw follows the fused result or the first half of a split.

## Three circuits to try

* **Ghost** starts as a Plain 5 that already counts as a copy. Relay triples it. Aftershock can produce a second copy without a Fork. Ghost itself still gives just one output, so Focus remains possible.
* **Surge** starts as Live 3 and repeats the first powered part that costs energy, excluding Fuse. Move Gain in front of Bias and compare the forecast. Vault can store and release on the same shot.
* **Drain** starts as Plain 6. It can also link to any cell whose magnitude brings the total to 10. The whole signal triples and the energy meter empties. On seed 9 the first press offers Drain. Link it with Twin 4 for two 30s. Start a lane with Dynamo to power later parts, or leave the meter empty for Ground.

## Balance evidence

On Redline seeds 1–150, always buying the original $3 rares produced 99 wins versus 136 without the press. Lowering the price to $1 and giving Drain its extra link raised the rare policy to 119 wins on those same seeds. This comparison combines the two changes. Jumper and Buffer also moved from $2 to $1. We kept the one-use limit to preserve a reason to pass on a rare or a free trim.

The final comparison used a fresh range of 800 paired seeds. Reproduce it with `dotnet run --project Lab -c Release -- workshop 800 190001 --redline`.

| Policy | Wins | Gains / losses vs Expert | Mean final size | Linked shots | Median highest shot |
| --- | ---: | ---: | ---: | ---: | ---: |
| Expert without the press | 727 | — | 10.00 | 72.2% | 43,723 |
| Compact | 630 | 34 / 131 | 5.01 | 34.6% | 40,390 |
| Links | 665 | 38 / 100 | 11.16 | 81.8% | 37,665 |
| Rare | 681 | 42 / 88 | 12.98 | 69.0% | 45,927 |
| Adaptive | 717 | 34 / 44 | 8.68 | 72.3% | 39,355 |

All five use Expert's normal wiring search, shopping and route rules. Compact trims or fuses when possible. Links values expected compatible pairs in the opening hand. Rare takes every affordable rare. These three spend before ordinary shopping, so the Expert shopper can still edit or replace the purchase. Adaptive waits through the first two shops and spends leftover cash after hardware purchases. It compares the strongest shot in possible opening hands on the current board, accounts for guaranteed draws and tries to leave two reserve cells. It used 2,055 of 6,377 presses, including 1,346 free trims. The profiles are experimental and separate from trained checkpoints.

The policies produced different play patterns. Forcing a five-cell deck sacrificed options, while maximizing links gave up spending power. A higher peak also failed to guarantee a better win rate. No press policy beat the control on this sample. The study measures whole policies, including their spending order and later choices. It cannot isolate a cell’s causal effect or establish how hard the game feels to a person.

## Next checks

1. Watch new players try a fusion, reverse it, then explain the sign and energy cost. Check whether they find the separate free trim.
2. Compare the same shop and machine with and without a particular edit. Track draft replacements, power lost to energy costs, and the next boss. Drain triggered only 301 times for Rare, versus 627 Ghost and 973 Surge. Test a policy that specifically rewires around Drain before increasing its multiplier.
3. Try a joint shop policy that values a hardware purchase and a press edit together. Keep the existing Expert and learned checkpoints as controls.
