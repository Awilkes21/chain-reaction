# Chain Reaction gameplay and balance pass

This report describes the deck changes through `02917d4`. See [difficulty and bots](Difficulty.md) for the current default, boss variants, experiments and priorities.

The largest change is in the first shop. A player can now turn an awkward number into a useful partner, see the consequence on the current circuit, and play that cell next round without spending the cash needed for a part. The same choice returns after Brownout and Ratchet. The machinery changes give players reasons to keep small inputs, spend or preserve Live, and decide where two lanes should become one.

There are still nine rounds, 16 parts, 12 blueprints and six traits. Quotas, Fork, starting energy, prices, payout rules, station generation and metaprogression are unchanged. The new opening advantage depends on using the draft. Skilled search can still solve too much of the endgame.

[How to play](../README.md) · [Methods and commands](Study.md) · [Round, offer, deck and outcome tables](StudyResults.md) · [Simulation contract](Engineering.md) · [Previous balance report](Report.md)

## Baseline and interpretation

Started from `1e85c7d`, read the previous balance decisions, simulator, shop, run, scene, tests and bot policies, and captured the unchanged game with additional telemetry in `e1c7240`. The previous 34.1% to 17.9% drop prompted this pass. The latter result reproduced exactly. The older 34.1% came from a different ruleset and was never a win target.

The comparison below shows full-run wins. The main sample uses seeds 1–1,000 throughout iteration. The second block is 82,001–84,500 and was inspected during development. The third block, 170,001–172,500, was reserved for confirmation after settling the gameplay rules. Profiles use the same seeds. They share a local layout search and test ordered links. The updated policies can exercise the new actions. The control rows below separate that behavior from simply launching the new rules.

| Policy | Main before → after | Second block before → after | Confirmation before → after |
| --- | ---: | ---: | ---: |
| Rookie, 18/5 edit attempts | 179 → 283 | 443 → 770 | 485 → 774 |
| Standard, 70/20 | 692 → 814 | 1,683 → 1,974 | 1,713 → 2,017 |
| Deep, 210/60 | 876 → 943 | 2,220 → 2,367 | 2,229 → 2,363 |
| Adaptive, 70/20 plus deck-aware purchases and redraws | 652 → 799 | 1,612 → 1,962 | 1,678 → 2,052 |

All four policies benefited. The 697-win baseline spread between rookie and deep shows how much depends on finding a layout. Even rookie checks every legal pair on the chosen board. It can miss an obvious swap and still see arithmetic a new player would struggle to calculate. The policies optimize the current shot, use the default route and can ignore a future synergy or an order payout. They never evaluate the cost in player time. They measure reachability, sensitivity and opportunity cost. Enjoyment, learnability and deliberate mid-run pivots remain human questions.

### Where difficulty came from

The untouched opening supports several answers. Across 7,203 compressed starter layouts and 252 possible hands, the best working Fork beat the best alternative in 62 hands, lost in 185 and tied in five. It enabled all 56 potential one-shot clears. All 1,000 rookie attempts passed Intake without finding a one-shot clear. There was little evidence for changing the starter or Fork again.

| Round | Rookie failures before | Rookie failures after | Shot one / quota before → after, p10 / median / p90 |
| --- | ---: | ---: | ---: |
| 2 | 145/1,000 (14.5%) | 128/1,000 (12.8%) | 0.33/0.43/0.63 → 0.35/0.43/0.62 |
| 3, Brownout | 225/855 (26.3%) | 195/872 (22.4%) | 0.27/0.44/0.75 → 0.29/0.45/0.76 |
| 4 | 113/630 (17.9%) | 92/677 (13.6%) | 0.28/0.49/0.96 → 0.35/0.60/1.25 |

Brownout still has teeth. A smaller budget tests whether the player can move a Dynamo, link Charged or spend the last unit to restore full power. The lower tail improved modestly. The largest median change is in round four when the second guarantee and first core arrive together. The remaining rookie losses include 86/483 at Ratchet and 60/343 at Governor. Standard lost only 19, 64 and 15 entrants in rounds two through four. The early spike combines scarce opportunities and layout-search weakness.

**Prevention improved. Recovery is unresolved.** In confirmation, 431/2,500 rookie runs previously scored below one third of quota on the first shot of round two. Now 147 did. Of those already behind, 111/431 versus 29/147 beat Brownout, and 32/431 versus 13/147 ultimately won. These are different subgroups. There is no convincing evidence that a bad start is easier to rescue. Reader, a shallow policy that uses solo comparisons and the visible next draw, cut the behind count to 52. It cleared rounds two and three 2,292 and 1,871 times compared with rookie's 2,141 and 1,663. Their win counts were 773 and 774. A clear short-term gain can sacrifice a long-term option.

### How much does the first shop decide?

Three probes answer different questions.

1. **Group by supply.** On the main seeds the 333 first rolls missing Gain, Even Gate, Jitter, Turbine and Echo produced 42 → 77 rookie wins and 206 → 254 standard wins. The other 667 produced 137 → 206 and 486 → 560. Weak starts improved in absolute terms. In confirmation the standard gap actually widened from about 6 to 9 percentage points. This five-item proxy misses other strong combinations.
2. **Force a decision.** Take or exclude each first-shelf slot, one at a time, across the same seeds. Forcing Gain versus skipping it went from +15.8 to +13.2 percentage points of wins, Echo from +15.8 to +9.6 and Turbine from +12.8 to +10.0. Passing Gain still won 155/190 and passing Echo won 143/177. Tap went from −17.4 to +2.4, Bus from −24.2 to −6.2 and Fuse from −4.6 to −7.8. Committing early to unsupported Polarity, Return Path or Salvage still often loses the opportunity to buy productive hardware. This is a test of an immediate purchase under one policy. See [all 28 comparisons](StudyResults.md#intervene-on-a-first-purchase) for exposure counts.
3. **Exchange first shops.** Swap just the parts and blueprints, just the cell draft, or both between paired seeds. The game seed, first round and all other random streams stay fixed. With 2,500 seeds the hardware swap changed Brownout survival in 803 → 733 rookie, 428 → 329 standard and 315 → 234 adaptive runs. It changed ultimate wins in 580 → 765, 814 → 603 and 843 → 613 respectively. Exchanging the whole shop changed 633 → 836 rookie outcomes, 888 → 668 standard and 920 → 646 adaptive. The draft alone changed 243 → 426 rookie outcomes. Reader reduced those 426 to 372. Its whole-shop sensitivity remained high at 847. **Reduced dependence is a partial result.** Shallow search is more sensitive to which deck options appear, and changes in baseline success also affect how often an outcome can flip.

Before the late inspection work, forcing a Lens into a weak shelf changed rookie Brownout clears/wins from 677/277 to 678/275. Spending the existing $1 on a targeted reroll yielded 693/289. Making that reroll free yielded 708/300 but required deciding which shelves deserve compensation. In final confirmation the paid policy cleared Brownout 1,707 times and won 747 versus 1,663 and 774 normally. Kept regular rerolls. A curated fallback would quietly narrow opening strategies.

## Deck experiments

The old standard policy bought 1,183 drafts in 6,668 shops, all additions. Its ranking only saw the initial offer and preferred throughput. Spending the first shop action on fitted replacements improved old Brownout clears from 860 to 890 but cut wins from 692 to 458. Trimming toward six when holding $7+ won 535. Cash pressure made a reasonable early deck commitment compete with building the circuit to exploit it.

The following temporary builds tested timing, guarantee and power separately on the main 1,000 seeds per policy. The free action preceded regular purchases. The prototype generally picked by fit and available links and replaced a low-utility target. Early guarantees matched by value. The integrated version tracks the physical slot, including duplicates. These were design probes outside the playable branch. The last row is the integrated draft checkpoint before part and inspection work.

| Trial | Rookie R2 / R3 / wins | Standard wins | Deep wins |
| --- | ---: | ---: | ---: |
| Old | 855 / 630 / 179 | 692 | 876 |
| Free full replacements every shop | 898 / 803 / 499 | 893 | 970 |
| Free full replacements after 1, 3, 6 | 898 / 719 / 340 | 829 | 952 |
| Same, guaranteed next hand | 962 / 767 / 370 | 849 | 953 |
| Guaranteed additions instead | 965 / 745 / 332 | 806 | 950 |
| Free replacement only after round one | 898 / 719 / 245 | 770 | 938 |
| That replacement guaranteed | 962 / 767 / 272 | 786 | 944 |
| Transfer trait at unchanged magnitude at three milestones | 965 / 767 / 347 | 839 | 960 |
| Transfer trait for two magnitude at three milestones | 874 / 679 / 280 | 816 | 939 |
| Full first pick, then trade two magnitude | 962 / 767 / 349 | 830 | 953 |
| Integrated splice and guarantee, `19cae6e` | 873 / 677 / 272 | 814 | 940 |

Free full replacements every shop left little reason for this bot to budget for a paid draft. Guaranteed full picks also made the choice of a strong opening number unusually safe. Mandatory additions grew the reserve at the expense of consistency. Transferring a trait at no cost kept nearly all the old number's value. The retained version spends two magnitude, minimum one, changes sign for Inverse and requires a different trait. It can create an equal-number link or break an existing pair. The player can instead spend $3 on a full addition or replacement, keep the old cell and skip, or pay to reroll. The first successful draft in shops 1, 3 and 6 is guaranteed in the next opening hand. Trimming that physical slot removes the guarantee. An unused choice survives a reroll and expires on departure.

![A seed 9 comparison of one paid addition, one paid replacement and one free trait transfer](Draft.png)

On seed 9 with the starter layout, Plain 9 scores 39 alone. Gold 11 scores 45 and reaches 60 with Gold 5. Splicing creates Gold 7, scoring 33 solo and up to 54 paired. It links to three cells instead of one, and the saved $3 can fund a different purchase. Hover compares each target, click selects it. The displayed best link checks both orders and excludes the displaced card. It is a reference test with fresh chip state and current cores. A future station, a missing partner or a new core can change the actual result. Next reveals one draw so using the existing once-per-round redraw can be planned.

**Consequences on the main seeds**

* Standard made 2,761 splices and 656 paid picks over 7,194 shops. Draft transactions per visit rose from 0.18 to 0.47 while paid picks fell. The bot usually takes a free splice whenever possible, so this measures opportunities exercised. It cannot establish that players weigh them thoughtfully.
* Compatible pairs in the standard deck at round seven rose from 4.43 to 9.27 on average. Linked shots rose from 3,650/15,370 to 5,602/15,409. Leads below the largest magnitude rose from 39.7% to 48.0%. Even among single inputs, 3,127/9,807 used a smaller cell. Standard winners ended with 9.75 pairs versus 6.73 for losses, with different time to shop.
* The controls skipping splices won 174 rookie and 708 standard on the new rules. In confirmation they won 489 and 1,735 versus 774 and 2,017 with splices. The extra choices account for much of the gain for these policies. Merely patching the engine gives little help to someone who misses the draft.
* Draft-first rose from 458 to 726 wins. Cut rose from 535 to 704, using 4,038 trims. Both still trail standard. A small deck makes specific draws reliable, with less reserve and fewer ways to assemble a mixed pair. The opportunity cost remains real.
* The standard heuristic converted away the only Inverse in every opening shop. It undervalues access to future Rectifier, Mirror and Polarity. A dedicated negative policy won 561. This is both a policy bias and a warning about the apparent value of deleting a negative. The shop warns about losing the last Inverse.

## Distinct jobs for existing parts

Standard's old purchases were 3/1,128 Bus offers, 3/1,184 Tap and 2/2,525 Fuse. Its ranking assigns these parts zero priority unless free. That tells us little about their utility. Adaptive actually buys conditional parts. The specialist intervention goes further and gives all three priority, including awkward offers. The table uses adaptive acquisition and subsequent activation on the main seeds.

| Part | Purchases / offers before → after | Later used / purchasing runs before → after |
| --- | ---: | ---: |
| Bus | 178/1,174 → 197/1,248 | 117/178 → 128/197 |
| Tap | 268/1,209 → 358/1,299 | 219/268 → 299/358 |
| Fuse | 827/2,352 → 1,206/2,383 | 419/423 → 576/586 |

**Bus.** Manually crossing through a preceding socket competed with using that socket for a useful part. Now, when both lanes arrive and the opposite socket is empty, a powered Bus pulls both into one hit. It costs 1E before surcharges, adds six per extra arrival and keeps the first signal on its own track as the source of properties and generation. A dry Bus leaves separate lanes intact. The empty opposite socket is a real space cost. Put Bus on the copy side to keep copy status for Relay or Return Path. In an isolated Twin 4 plus Charged 4 test, either lane produced 44 points. Only the copy side earned an energy refund and retained the partner. Put a part opposite instead to keep both tracks for Chorus. Merging can unlock Focus and save repeated downstream energy. In the specialist trial on old rules, pull alone moved 434 wins to 482. In the final Twin policy there were 3,823 merges. General adaptive utilization stayed near 65%, so finding a useful place for it is still situational.

**Tap.** Previously a free conversion competed with one of six beats of amplification. Now an incoming value 1–5 or an already Live pulse becomes double Live. Larger ordinary values still become single Live. Each paid hit benefits by four or two respectively. Tap before Lens preserves a small number for tripling. Tap after a large multiplier generally loses the stronger conversion. A prototype that discharged Live for 3E produced 453 specialist wins against 444 for double Live alone and 434 originally. It duplicated Dynamo's role and could reward repeated free conversions. In combination with the draft and blueprint changes the discharge version trailed 670 to 675. Kept the small-signal payoff.

**Fuse.** Ordinary inputs still burn it for ×6, leave a wire and can trigger Salvage for $3 and 4E. Single Live discharges to Plain for ×2 without a burn. Double Live does so for ×3. That puts an explicit choice between immediate cash and a repeatable path into the hand. Echo still skips Fuse. The part face previews BURN or the actual protected multiplier. Isolated protection at ×2 and ×3 on old rules won 428 and 440 specialist runs. Combining pull, double Live and ×2 protection won 506. With splices the specialist moved from 584 to 672 when these part changes were enabled. Overlapping effects mattered more than a blanket multiplier.

In the final inspection rules, protecting all Live at ×2, all Live at ×3, or just double Live at ×3 yielded 441/466/476 Live-policy wins, 686/683/699 specialist and 791/795/799 adaptive. These are modest differences, especially after several comparisons. The narrower rule also gives a reason to link two Live inputs or route through Tap. Kept it. The final Live policy produced 1,626 protected hits and 1,766 burns. Both paths occur under the same priorities.

**Blueprints.** Flywheel still carries up to four energy. Finish a single shot using magnitude 1–5 with at least 3E left and that input stays in hand for the round. A competing matching-draw design gave the same 675 specialist wins at that checkpoint but made the next draw harder to predict. Return Path keeps a linked partner when a copy earns a paid-hit rebate. The lead can refill normally. Coupler cannot convert that retained partner into a bonus draw. The Twin policy had 957 opportunities to use the partner again. Adaptive had just 38 opportunities to reuse a small lead. These counters require another shot, and do not guarantee reuse. No persistent duplicates or extra firings were introduced.

### Routes to a win

The following are stress policies on the same 1,000 seeds. Each gives something up to specialize. The ideas are examples to try in the game. No build selection screen or exclusive starting kit exists.

| Preference | Wins | Decision to try |
| --- | ---: | --- |
| Charged | 792 | Link two Charged cells for supply and feed Turbine before other costs. Spend some of that reserve when the order demands zero energy. |
| Twin | 726 | Keep two lanes for Chorus and partner reuse, then consolidate on the copy-side Bus before Relay when energy runs short. |
| Trim toward six | 704 | Raise opening consistency for a key pair, or take Thin Film for efficient singles. Reserve cards for redraws disappear quickly. |
| Bus, Tap, Fuse | 699 | Preserve an early Fuse with Tap. Move Tap off the signal to burn the Fuse when one large shot can clear or fund the next shop. |
| Inverse | 561 | Use a positive lead for a safe link or a negative lead into Rectifier. A negative outlet instead benefits from Polarity. |
| Live | 476 | Compare a small signal through Tap and several paid hits with cashing the double Live into a protected Fuse. |

The specialist produced 329 wins with mostly single outputs and 370 with frequent multi-output shots. Standard still leans heavily toward multiple outputs at 696 of 814 wins. In the original `forks` benchmark, which skips splicing, bench, no Fork, only the starting Fork and prioritizing more Forks won 708, 564, 738 and 603 respectively. This supports leaving Fork alone while investigating what makes a single-output finish worth pursuing. The Live and Inverse specialists remain riskier, especially when their support arrives late.

## Keeping a strong circuit interesting

With the deck and part changes, before inspection the standard bot one-shot roughly 66% and 63% of rounds seven and eight. Deep was near 82% in both. The hypothesis was that the existing order could ask for a different feed or a different use of energy while leaving a spectacular shot possible. Tried three opening-shot rules on a missed order.

| Trial | Standard one-shot R7 / R8 | Rookie one-shot R7 / R8 |
| --- | ---: | ---: |
| No inspection at that checkpoint | 66% / 63% | 28% / 27% |
| Cap at 75% of quota | 14% / 35% | 5% / 13% |
| Credit one quarter of the excess above half quota | 32% / 50% | 8% / 17% |
| Credit half the excess above half quota | 48% / 56% | 16% / 22% |

The hard cap required an extra shot however strong the circuit. The quarter rule disproportionately affected the smaller builds. Kept the half rule. At 1,200 quota a missed order turns 1,400 into 1,000, while 1,800 still clears. Meeting the order or scoring at most 600 avoids the reduction. The preview and trace include the adjustment. Later shots score normally and can still earn the order.

Round seven accepts either Inverse or different traits linked together. Requiring only Inverse when present made cutting it a way to unlock the easier mixed option. If the deck supports neither, keep three energy. Round eight asks for exactly zero. Governor retains the feed-switch and stability rules. These pressures give a player reasons to save an appropriate pair, reroute power, or prioritize immediate overkill.

In the final version standard saw 878 reductions and used links in 1,678 of 4,091 late shots. It still one-shot 408/844 and 471/836 in seven and eight. Deep managed 663/947 and 741/946. Standard lost just ten runs over those two rounds. This mechanic demonstrably changes scoring and one-shot rates relative to the uninspected build. Whether the extra shot prompts a clever change or feels like a tax is unresolved. A changed board can simply reflect chip memory. No claim of deliberate adaptation follows from that metric.

## Verification and reproduction

* The standalone solution and the installed Godot 4.8 .NET editor built successfully. All **126 xUnit cases passed**, up from 94. New coverage includes the physical guarantee with duplicates, rerolls and cuts, save continuation, conversion and burn order, lane pulls and dry behavior, retained cards, legal ordered partners, preview purity, inspection boundaries and event reconciliation.
* The Windows launcher ran tests, the isolated headless input audit, opening enumeration and a small exposure run. Repeated seeded exposure output matched apart from time. The exposure originals matched study progress on the confirmation seeds.
* The scripted Godot scene passed headlessly and in a rendered 1280×720 window using isolated saves. Seed 27 finished at **8,032 points, 20 shots and 102 hits**. The audit also exercised loss and restart, route selection, seed 3 Jitter, seed 9 replacement, splice, marker, save reload, next draw and a constructed two-track junction. Inspected rendered comparisons, hover, marked deck, next input, Bus wiring, kept partner, inspections and score explanations. This was scripted testing with dummy audio. No human playtest or listening test was conducted.
* A sweep of 100,000 seeded boards encountered zero execution limits, 34,336 dry cases and a longest trace of 230 events. Median / p99 / maximum scores were 162 / 5,479 / 181,176. The peak fixture at zero-based index 84,800 in the seed 1 sweep includes multiple Fuses and several prints. A random stress board need not be affordable in a normal run. The peak range warrants monitoring even though the execution safeguards held.
* Local checkpoints separate telemetry (`e1c7240`), draft and draw (`19cae6e`), routing and retention (`9321556`), final part, inspection and pair rules (`5ce3408`), exposure measurement (`ad6610e`) and hover comparisons (`7bce7da`). `a5a0fb8` covers duplicate physical cards and the effect of moving Bus to the copy lane. Temporary variations were run in separate working copies. The tables preserve the comparisons. The shipped game has no experimental switches.

Use **Play.cmd** to play and **Editor.cmd** then F5 to work in Godot. On a fresh machine install .NET 10 and Godot 4.8 .NET as described in the [README](../README.md). Use the [study commands](Study.md) for full reproduction. Existing saves use current shot rules. A shop opened under the previous version gets no retroactive guarantee.

## Human playtest and prioritized backlog

1. **P0 – First-shop comprehension and early losses.** Observe six to eight new players across two runs each. Leave the first run uncoached. Counterbalance seed 9 with seed 1, which opens with Lens, Bias, Vault, Flywheel and Aftershock. Both are playable without a reroll. Before checkout, ask what number they expect, which partners remain and what they expect to draw. Record missed free opportunities, accidental target changes, taking the bigger number despite losing a link and whether they can name an alternative after a round-two miss. If these cases dominate, improve the comparison or recovery information first.
2. **P0 – Experienced-player pressure.** Give returning players seed 27 and a fresh seed. At seven and eight ask them to predict the inspected score and then describe any change they made. Record time, feed switches, reroutes, one-shot clears and extra shots with no changed decision. If they merely refire, replace that inspection with a different tactical constraint. If they routinely ignore it and win, test a harder optional contract before altering universal quotas.
3. **P1 – Test opportunity cost.** Compare a replay with free splicing against a paid full pick on the same first shelf. Track the last Inverse, later interest in Mirror, personal use of the held partner and actual reuse after Flywheel. Test a player-directed alternative to losing the last Inverse if repeated deletion becomes automatic. Compare decisions on a small deck with and without Thin Film.
4. **P1 – Findability of specialist routes.** Try seed 17 for Relay, Bus and Twin 3, seed 18 for Rectifier, Tap and Polarity, seed 38 for Tap, Fuse, Salvage and Live 11, and seed 50 for Tap, Bus, Fuse and Flywheel. These first shelves were checked directly. Let players discover the combinations. Ask players to explain which lane survives, how they would make Fuse burn and what happens to the next card. Track bench time after buying Bus. Verify whether the weak Live middle game is about support, timing or actual throughput.
5. **P2 – Measurement and polish.** Add a policy that values future sign options, jointly searches layout and feed, records retained-cell reuse by identity and evaluates alternate routes. Separate intentional edits from memory changes. Repeat the exposure experiment on independent seeds. Check long translated text, large-number comparisons, high DPI, controller access and real audio. Defer additional parts, currencies and metaprogression until these decisions are understood.
