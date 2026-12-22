# Chain Reaction balance review before the Fork changes

> Archived baseline for commit `5cb0a1e`. This review predates the balance pass. See [current rules and results](Report.md) for the implemented changes, verification, fresh seeds and backlog.

**Ruleset 5cb0a1e · Windows · December 22, 2026 · Analysis only**

## Decision

Start with the value of the **first Fork**, the way the first and sixth orders pay out, and Jitter's column roll. Hold the quota curve, energy budget, shop prices, speed bonus and content list steady while testing those changes. The current machine can already sustain multiple strategies. It pays too consistently for copying the biggest number at the end of a chain.

The strongest evidence comes from the starter kit. With perfect placement, every one of the 252 possible opening hands has a higher best first-shot score when Fork is available. The second Fork tells a different story. Buying it ahead of the other first-shop offers cost this bot 4.6 percentage points of wins. Raising the shop price would leave the free starter untouched.

Measured results describe the current build. Proposed numbers are starting points for experiments. No proposed rule has been implemented or simulated as a changed ruleset.

## First experiments, in order

| Priority | Change to test | What would justify keeping it |
| --- | --- | --- |
| P0 | Give the original signal full value and the new Fork branch half magnitude. Keep the cost at 2E. | Several opening hands favor a single line, several favor a split, and routing through a Relay still pays. |
| P0 | Give orders 1 and 6 a single-output way to earn the same $2. Test independently and together with the Fork change. | Each style has a practical path to orders. The first-shop cash gap falls below $0.50 for comparable policies. |
| P0 | Give each owned Jitter a stable roll for the shot, independent of socket. | A move never changes its die. Changing the input or skipping playback never rerolls it. |
| P1 | Improve early offers, cutting decisions and visibility of core requirements. | Players can recognize an unsupported purchase and can build toward Thin Film or Mirror without guessing. |
| P1 | Recheck boss engagement and the cost of early Overload. | More players see Ratchet's response and can plan around Governor. A risky route is viable for a prepared machine. |
| P2 | Retest outliers before touching individual prices or adding content. | Changes survive fresh seeds and observations of people playing. |

### Why try half strength first?

A positive single output of value V earns V plus half of V, rounded down, or 2V with five energy remaining. A final Fork turns that into two full outputs worth 2V before other bonuses. For an ordinary low-energy shot it gains about a third for two energy with no need to build anything on the other track. Even an unpowered downstream part passes the pulse through. A final Fork can also enable Chorus, complete an order or drain enough energy to trigger Ground.

Use **Plain 8** as the first hand check.

| Path | Energy left | Current score | Reason |
| --- | ---: | ---: | --- |
| Bias → Gain | 4 | 36 | 24 plus 12 Focus |
| Bias → Gain → Dynamo | 7 | 44 | 22 plus 22 Focus |
| Bias → Fork → Gain on the original track | 2 | 36 | 24 plus 12 from the other track |
| Bias → Gain → Fork | 2 | 48 | The original 24 and a copy both score |
| Bias → Gain → Fork → Relay on the new branch | 1 | 96 | 24 plus a tripled 24 |

In the proposed trial, 24 would send 24 and 12. That gives 36 with an empty branch, or 60 if Relay triples the 12. The player gets a reason to spend a socket on the branch. Keep the sign, truncate toward zero, preserve a magnitude of one for a nonzero signal and keep zero at zero. Apply this only to each new Fork copy, including a free repeat. Keep full value for Twin, Tripwire, Aftershock, Mirror and Crossover during this experiment. Check repeated forks, Bus, negative signals, the copy log and preview against the same examples.

**Fallback.** If splitting becomes a poor choice even with support, test two-thirds branch value before changing the energy cost. If Tripwire simply replaces every Fork, inspect its free trigger separately. Raising Fork to 3E alone still leaves the starter able to pay 6E for Bias, Gain and Fork. It can even help Ground. Buffing Focus alone also buffs merged Bus outputs, Jitter and Turbine.

### Orders and money

* **Round 1.** Pay once for scoring on both tracks **or** scoring at least 44 with a single output including Focus. Plain 8 through Bias → Gain → Dynamo demonstrates the alternate line. Show both starter examples in the guide. The current tip only recommends the Fork line.
* **Round 6.** Pay once for four outputs **or** a single outlet worth at least 200 before Focus. Compare the two completion rates after the Fork test. A one-output machine currently cannot fill this order.
* **Round 7.** Only 86 of 938 clears in the standard Links runs used an Inverse cell. Choosing the most lucrative finishing shot raised this to 155 of 959. Warn players at the preceding shop when their deck has no eligible cells. Test a second order for those decks, such as firing two different traits together. Show the next order before any cut.
* **Round 9.** The last $2 order and the speed payout affect the summary. There is no remaining shop. Treat a final order as an optional feat and show total speed earnings in the final summary if the economy is retained.
* **Keep $5 base, $1 per unused shot and $2 per order for now.** A Gold cell or Dividend can pay more than saving a shot. That creates a choice if the extra shot risks the clear. It encourages stalling if the clear is guaranteed. Record deliberate delays before changing payouts. For example, holding a winning pair and using Gold first can net another $1.

### Jitter and the price of repeated editing

Among seeds 1–50,000, 9,301 first shops offered Jitter. For the next round's first shot, column one rolled ×4 on 2,347 of those seeds (25.2%). Testing all six columns found at least one ×4 on 7,695 (82.7%). This measures roll availability. Space, energy and signal routing can prevent using the best roll.

The preview is useful. Keep it exact. Give each Jitter a stable acquisition identity and derive the roll from the shot and that identity. Save the identity, preserve it through swaps and bench moves, and display the actual multiplier. Preserve the same result on an Echo repeat in this first test. Check the ×16 tail separately. Reject the change if moving parts stops being interesting for genuine routing reasons.

## Evidence from the current game

### The opening, exhaustively

The ten starting cells have 252 distinct five-cell hands. I evaluated the ten single feeds and six ordered legal pairs on 7,203 placements and orientations of subsets of the four starting parts, from both input tracks. Entirely empty columns were removed because none of these four parts refers to the column number. The search includes crossed jacks and two signals hitting the same part. No shop, redraw or later shot was assumed.

| Best possible first shot | Fork available | Fork benched |
| --- | ---: | ---: |
| Mean across the 252 hands | 63.67 | 47.60 |
| Highest score | 88 | 54 |
| Hands that can clear 65 | 106 (42.1%) | 0 |
| Hands where this option strictly beats the other | 252 | 0 |

150 hands have a legal link. In 122 hands, the best linked first shot strictly beats the best individual cell with optimal routing. Two pairs account for the one-shot clears.

* **Twin 4 and Charged 4** can score 88. Send the opposite track through a crossed Dynamo into the original track before Bias, Gain and Fork. The two arrivals enter Bias at 8 and 6. After Gain they are 24 and 20. Fork duplicates both. The extra energy lets Fork fire twice.
* **7 leading −7** can score 68. Bias → Gain → Dynamo → Fork turns 14 into 18, 36, 34 and two outputs of 34.

The search maximizes the first score. Players may reasonably prefer more cash or a better remaining hand. A greedy bot starting with both spares on the bench found only three one-shot clears per 1,000 openings. This large gap argues for teaching convergence before raising the opening quota.

### How much of the advantage is Fork?

Unless indicated, each row uses the same 1,000 seeds, both spares initially on the bench, legal edits, identical link logic, the same default route and the same shop priorities. The bot optimizes a single cell's placement first, then checks pairs. Counts are cumulative clears. A ban on Fork still allows other sources of copies.

| Policy | Cleared 3 | Cleared 6 | Won | Mean cash entering first shop |
| --- | ---: | ---: | ---: | ---: |
| No Fork, keep it benched | 820 | 652 | 543 | $6.50 |
| Starter Fork only | 967 | 918 | 872 | $7.47 |
| Fork available normally | 970 | 924 | 881 | $7.47 |
| Prioritize buying extra Forks | 963 | 893 | 841 | $7.47 |
| Starter Fork only in round 1 | 817 | 663 | 557 | $7.47 |
| Starter Fork only through round 3 | 967 | 772 | 644 | $7.47 |
| Fork available from round 2 | 953 | 888 | 843 | $6.50 |
| Fork available from round 4 | 801 | 745 | 707 | $6.50 |
| Fork available from round 7 | 801 | 601 | 555 | $6.50 |

Delaying placement until round two preserves much of the advantage. Using only the first round's reward does little on its own. The early and middle production checks matter. In the delayed-placement rows, the bot can still buy parts under its ordinary priorities before the indicated round. The timing comparisons are separate sequences of legal actions. Their deltas cannot be added to decompose causality.

### Sensitivity to how the player searches

| Choices allowed | Fork available | Fork benched |
| --- | ---: | ---: |
| 18 placement attempts on the first shot and 5 thereafter | 34.1% | 11.2% |
| 70 and 20 attempts, the main comparison | 88.1% | 54.3% |
| 210 and 60 attempts | 97.7% | 76.1% |
| 70 and 20, individual cells only | 77.2% | 35.1% |
| 70 and 20, highest-paying feed among immediate clears | 94.0% | 65.6% |

Selling the spare Fork for $1 at the first shop raised the last row's restricted result to 73.3%. A separate single-output policy avoided Twin, split effects and copy purchases and won 50.9%. It reached 74.0% with the sale, better finishing payouts and a Jitter placement search. This is why these numbers are useful for comparing rules and poor estimates of human difficulty. Small choices in search and spending change results substantially.

## Progression and boss pressure

The following sample matches the existing **Links** Lab policy. It starts with Fork installed after Gain. Using that setup raises wins from 881 to 898 per 1,000. The other columns use entrants as the denominator for one-shot clears and successful clears for orders. A dry shot has at least one bypass.

| Round | Entered | Cleared | Cleared on shot 1 | Order paid | Dry shots / shots |
| --- | ---: | ---: | ---: | ---: | ---: |
| 1 | 1,000 | 1,000 | 0% | 98.5% | 371 / 2,000 |
| 2 | 1,000 | 1,000 | 7.1% | 42.8% | 283 / 2,311 |
| 3 Brownout | 1,000 | 987 | 20.1% | 64.9% | 371 / 2,015 |
| 4 | 987 | 975 | 41.5% | 48.2% | 203 / 1,647 |
| 5 | 975 | 964 | 47.1% | 78.9% | 289 / 1,582 |
| 6 Ratchet | 964 | 947 | 50.9% | 44.9% | 566 / 1,547 |
| 7 | 947 | 938 | 61.2% | 9.2% | 377 / 1,373 |
| 8 | 938 | 931 | 64.0% | 64.4% | 446 / 1,326 |
| 9 Governor | 931 | 898 | 35.1% | 64.9% | 677 / 1,704 |

**The middle of a successful run loses pressure.** By round eight, most of these machines clear on their first shot. That squeezes out Coil, Delay, Vault, Flywheel and Warm Start. Less aggressive layout search still struggles. Keep the base curve steady through the first experiments. If rounds seven and eight remain above 55% one-shot clears under the same Links policy, try a tougher optional contract or a second difficulty before raising the ordinary quotas.

* **Brownout.** Full power was restored on 480 of 1,015 follow-up shots. Replaying the same 2,015 chosen shots with ordinary power lowered the total from 238,025 to 237,901, even though 267 shots scored less under the boss. Ending at zero can unlock Ground. Preserve this counterplay and review the preview's explanation of a beneficial shortage.
* **Ratchet.** 491 of 964 entrants cleared in one shot. Of the remaining 583 follow-up shots, 526 actually encountered the hot surcharge. The bot rarely moved clear of the socket. If one-shot clears still exceed 40% after tuning the first Fork, test marking the first working socket from the last shot of round five on entry. Show the mark in the shop, allow free movement and waive it if no socket qualifies. Keep a one-shot win possible.
* **Governor.** Switching was available on 571 of 773 follow-up shots and used on 358. Of 931 entrants, 33 lost. A strict single-output policy lost 111 of 620 entrants. The boss compresses individual pulses before Focus, so spreading the same output across multiple pulses shelters more of it. Compare a raw 200 against two 100s. They become 135 and 170 respectively before bonuses. Leave the first-shot rule intact. Warn in the last shop if the deck has no legal pair. If the matched final-round survival gap still exceeds ten points, try letting one output with five spare energy also earn a bypass on the next shot.

Boss comparisons use the same shot, starting state and wiring with the normal load. The player had selected that shot under the boss's rule. This measures direct effects on chosen shots. It cannot predict how those rounds would play with different decisions.

## Deck, energy and build choices

**Linking is already a strong alternative to more hardware.** Permitting pairs raised the benched-start Fork policy by 10.9 points and the no-Fork policy by 19.2 points. Keep the 3E mixed-trait fee and the single replacement. Charged pays the fee exactly. Twin can add value and generate additional paid work. Live benefits from long paid chains. The lead sign creates a real polarity decision. Gold becomes more valuable once the machine can afford to choose a lower-scoring finisher. Plain needs to stay useful as cheap matching material.

**Cut timing matters.** The lean policy prefers Reclaimer and Thin Film, takes free cuts where possible, and otherwise spends $2 per removal toward six cells while holding at least $7 before the cut. Only the first shop where it may pay for cuts changes below.

| Start paying for cuts | Cleared 4 | Won | Mean final deck |
| --- | ---: | ---: | ---: |
| Shop 1 | 858 | 705 | 6.15 |
| Shop 3 | 920 | 786 | 6.27 |
| Shop 5 | 943 | 852 | 6.37 |
| Free cuts only | 943 | 866 | 7.09 |

The bot cuts the lowest adjusted value, often the only Inverse. This makes Mirror and the seventh order harder to use. Preserve $2 removal and the five-cell floor. Show **matches lost, remaining reserve and core effect** beside the current opening chance. Going from six cells to five takes the opening chance from 83% to 100% but removes the last redraw and yields no more Thin Film energy.

The existing draft-first policy paired 8,495 of 16,299 shots and won 817 runs. Links paired 4,100 of 15,505 and won 898. The draft policy reserves a second purchase for a compatible cell. This tests spending priority. A well-timed replacement can still be excellent. Keep add and replace at $3 for now. Show when boosting a cell breaks a match or moves a 9 beyond Lens's tripling range.

### Cores

These counts record a core effect during an equipped shot under the standard Links policy. Coupler also counts the extra draw when available. The last column is the difference in wins per 100 eligible runs when selecting that core in round four whenever offered, versus the default route on those same seeds. Some default paths already selected the core. The choice also changes the next reachable jobs, so this is a route comparison.

| Core | Effect seen / equipped shots | Round 4 choice Δ | Recommendation |
| --- | ---: | ---: | --- |
| Thin Film | 0 / 2,708 | −2.2 | Show current energy and next threshold. The standard policy never trims. On delayed cuts it fired on 5,855 of 7,281 shots. |
| Mirror | 241 / 2,284 | −2.4 | Display Inverse count and highlight the last one before cutting. Keep the ×2 reflection pending a dedicated negative deck test. |
| Coupler | 742 / 2,259 | +1.1 | Display compatible pairs and how many two-cell refills the pile can supply. |
| Crossover | 1,329 / 2,035 | +0.6 | Preserve the one-conversion rule. Watch Relay and Aftershock as substitutes after changing Fork. |
| Flyback | 1,219 / 2,114 | +3.6 | Show the actual shortfall paid. Check the free hit plus Ground combination before adjusting its limit. |
| Warm Start | 818 / 2,182 | +2.2 | Track how many rounds end before its second shot. Reassess after Ratchet and late clear rates. |

**Energy supply looks uneven by build.** In the same bench-start comparison, a shot had at least one dry contact on 602 of 1,570 Ratchet shots with Fork access, versus 181 of 1,419 without it. A shortage can still leave a valuable pulse intact and trigger Ground. Keep the 7E starting budget, the 5E Focus threshold and dry conduction. Show which paid steps will be skipped and how that affects the score. Keep the $6 / $8 / $10 / $12 capacity ladder in the first experiment.

**The opening capacity purchase is an expensive detour.** Forcing just the first +1E purchase raised round-two clears from 990 to 998, then reduced Brownout clears from 970 to 919 and wins from 881 to 755. Forcing capacity first in every affordable shop dropped wins to 202. Skipping capacity altogether won 881. Those are comparisons with a bot that usually prioritizes parts. Extra power can lift Focus right away but leaves little cash to improve the machine. Show the new capacity alongside the upcoming boss deficit and point out whether the previous shot had any dry parts. Do not infer that power has no value on a machine with a known shortfall.

## Shops, rewards and routes

In the standard Links sample the eight spendable clear payouts generated $38,710 base, $9,632 speed and $8,792 orders across the cohort. Shots in those rounds generated another $2,300, including shots on losing rounds. The default route avoids Overload. Choosing the highest-paying input among immediate clears improved the bench-start win rate from 88.1% to 94.0%. Display the full expected cash gain with the existing speed indicator, keeping shot income distinct from the round payout.

### Station comparison

| Job in round 2 | Cleared that job | Won |
| --- | ---: | ---: |
| Foundry | 990 / 1,000 | 898 |
| Reclaimer, use free boosts | 990 / 1,000 | 847 |
| Overload | 775 / 1,000 | 735 |

* The first Overload raises 120 to 156. The $8 reward arrives after the most dangerous check. Try **144 (+20%) in round two only** if the immediate failure gap stays above 15 percentage points after the earlier experiments. Retain +30% and $8 later until then. Avoid sweetening the reward for the strongest survivors.
* When both the default job and Overload were reachable in round five, default won 595 of 643 runs and Overload 580. In round eight the figures were 602 of 624 versus 596. These are smaller differences. Players who can identify a safe Overload may do considerably better.
* Foundry and Archive provide a choice from visible stock and credits survive rerolls. Keep those rules. A blind first-shop reroll won 849 runs versus 881 normally. Disabling optional rerolls under the existing conservative bot produced 882. A separate policy took one extra reroll when it had at least $6 and the shop lacked Echo, Retrofit, Jitter, Gain and Even Gate. That raised wins from 881 to 896 with Fork and from 543 to 619 without it. Keep the $1 escalating price. Check whether different shopping strategies still chase this same shortlist after tuning.
* A forced opening purchase of a duplicate 9, a +3 boost to 9, converting −7 to Charged, cutting −7 or replacing −7 with the first draft pick won 773, 791, 762, 830 and 827 runs respectively. Each displaced one of three shopping decisions. The early cost is a reason to show tradeoffs before offering universal discounts.

## First-shop audit of every part and blueprint

I used seeds 1–5,000. For each of the three parts and two blueprints actually offered in the first shop, one run bought that item first and the paired run passed that slot. Both then followed the same policy, with a limit of three shopping decisions including the forced buy. A later reroll may offer the item again. This gives **25,000 comparisons across 5,000 seeds**, with 801–984 eligible seeds per item. A negative result includes cash spent, the opportunity cost of an alternative and the bot's ability to recognize a combo. A specialist bot might get a different result from the same offer.

**R3 Δ** measures the change in percentage points clearing Brownout. **Win Δ** measures the change in percentage points winning the run. Positive numbers favor buying. The ± value is a rough 95% paired sampling margin from the seeds where the outcomes differed. It assumes independent seeds, ignores the number of comparisons and excludes uncertainty about how humans play. Treat small differences as inconclusive.

| Part | Offers | R3 Δ | Win Δ | Take / pass wins | Next check |
| --- | ---: | ---: | ---: | ---: | --- |
| Gain | 964 | +3.2 | +4.4 ±2.6 | 880 / 838 | Keep the base cost. Check extra Gains with Retrofit and Echo. |
| Even Gate | 933 | +4.0 | +3.8 ±2.9 | 832 / 797 | Keep the parity payoff. Test guaranteed even values after Gain. |
| Jitter | 922 | +1.2 | +2.8 ±3.0 | 816 / 790 | Keep the roll odds. Remove the incentive to move between columns. |
| Relay | 932 | −0.8 | +1.2 ±2.9 | 829 / 818 | Recheck after the Fork trial. Compare ordinary copies with Crossover. |
| Bias | 956 | +0.3 | +1.0 ±2.8 | 832 / 822 | Keep. Check late scaling through Retrofit. |
| Turbine | 984 | +0.7 | −0.5 ±2.7 | 862 / 867 | Keep the ×4 cap. Watch how often cheap power makes the cap routine. |
| Rectifier | 897 | −0.7 | −1.7 ±3.0 | 763 / 778 | Show the best negative target and both lead orders before purchase. |
| Vault | 959 | −2.3 | −3.8 ±3.1 | 788 / 824 | Check whether a second shot happens often enough to recover its cost. |
| Lens | 903 | +2.9 | −4.3 ±3.1 | 745 / 784 | Preserve the small-cell niche. Flag when boosting a 9 loses the triple. |
| Fork | 925 | −1.4 | −4.6 ±3.0 | 785 / 828 | The shop sells a second copy. Adjust the branch before adjusting the price. |
| Fuse | 981 | −3.0 | −5.8 ±3.0 | 795 / 852 | Test deliberate saving for bosses. The generic bot can burn it early. |
| Delay | 972 | −2.6 | −6.2 ±2.9 | 793 / 853 | Measure second-hit value alongside Vault before changing price. |
| Coil | 891 | +0.1 | −6.2 ±3.2 | 721 / 776 | Check repeat arrivals versus slow growth across shots. |
| Tap | 923 | −2.1 | −8.1 ±3.0 | 742 / 817 | Forecast the number of later paid hits, including dry bypasses. |
| Dynamo | 946 | −6.0 | −10.5 ±3.2 | 714 / 813 | Already in the starter kit. Keep its supply pending the Fork test. |
| Bus | 912 | −6.1 | −14.5 ±3.3 | 667 / 799 | Offer a convergence preview and test after a second routing part is owned. |

| Blueprint | Offers | R3 Δ | Win Δ | Take / pass wins | Next check |
| --- | ---: | ---: | ---: | ---: | --- |
| Echo | 850 | +3.5 | +7.6 ±2.6 | 805 / 740 | Watch free repeats on ×4 effects. Test a price of $6 only if dominance persists. |
| Retrofit | 817 | +2.2 | +4.8 ±2.9 | 748 / 709 | Measure Bias growth separately from Gain’s discount. Test a +10 extra Bias cap if needed. |
| Chorus | 819 | +3.5 | +1.7 ±3.3 | 717 / 703 | Keep its early flat payoff. Check the late contribution per positive pulse. |
| Ramp | 848 | +1.4 | +1.3 ±2.9 | 757 / 746 | Keep. Compare against Warm Start in repeated-hit machines. |
| Tripwire | 802 | −6.5 | −0.6 ±3.3 | 684 / 689 | Show whether the board can reach 36. Check it as an alternative source of copies. |
| Aftershock | 823 | −3.6 | −3.3 ±3.1 | 695 / 722 | Distinguish creating a copy from landing it on a working part. |
| Dividend | 865 | −7.5 | −7.2 ±3.3 | 697 / 759 | Compare money per clear and deliberate extra shots. Keep the 3E trigger for now. |
| Ground | 801 | −2.2 | −8.4 ±3.2 | 640 / 707 | Test zero-energy bypasses and how often a boss penalty enables this bonus. |
| Flywheel | 823 | −2.8 | −9.6 ±3.4 | 639 / 718 | Show potential carry. Evaluate value only on shots with a follow-up. |
| Return Path | 836 | −8.7 | −17.9 ±3.7 | 573 / 723 | Show how many paid copy contacts the last shot made. |
| Polarity | 876 | −8.9 | −18.3 ±3.5 | 599 / 759 | Show available negative cells and whether they can stay negative to the outlet. |
| Salvage | 840 | −8.2 | −22.0 ±3.6 | 546 / 731 | Test offering a Fuse alongside this print when none is owned. |

**Where to intervene.** Start with prerequisites. The basic Links bot rarely buys Fuse, never deliberately assembles a negative deck and cannot plan an elaborate merge. Salvage has no direct effect without burning a Fuse. Bus needs simultaneous arrivals. Return Path needs a paid hit after copying. These are poor blind first purchases under this policy, yet valuable in the right machine. Show the needed condition, highlight existing support and test a complementary offer before buffing or removing them. Track price paid, acquisition round, available partners, first successful effect, usage per owned round and wins conditional on the offer.

**Watch the replacement strategies.** In the standard sample, removing Echo from an otherwise identical replay would have turned 1,935 immediate clears into shortfalls across 6,321 equipped shots. That number includes the loss of a blueprint counted by Retrofit and the layout had been selected with Echo. It cannot isolate Echo's causal strength. Pair tests of Echo with Jitter, Turbine, Gain and Lens are more useful than a broad multiplier reduction. Likewise, an early extra Dynamo can be a poor purchase while the first free Dynamo is essential to a Focus line.

## How to run the next balance pass

1. **Freeze a baseline.** Keep seed sets, bot search budgets and starter inventory fixed. Track $ entering each shop, shots to clear, highest single output, number of actual copies, completed orders, bypasses, boss response opportunities and trigger rate per owned round. Separate an unmodified starter from an intentionally installed Fork.
2. **Run a two-by-two comparison.** Cross full versus half strength on new Fork branches with original versus alternative orders. Use the same 1,000 development seeds per policy and repeat finalists on previously unseen seeds, for example 60,001–65,000. Hold the shop, starter pieces, Focus and quota curve constant. Re-run the exhaustive opener. Report first-Fork and extra-Fork effects separately.
3. **Decide against explicit goals.** Try to bring the 33.8-point bench-start win gap below 15 points without reversing the dominant line. Seek at least 20% of opening hands favoring each style outright, plus meaningful ties. In the main Links comparison, keep ordinary round-two survival at or above 95% and check the lower-search policy for regressions. These are provisional design targets, not guarantees about player win rates.
4. **Test Jitter separately, then together.** Keep outcomes deterministic across preview, undo, move, reload and playback speed. Verify that identical copies and Echo behave as advertised. If the next strongest build replaces Fork as the compulsory choice, identify the interaction before changing more base stats.
5. **Review shops and bosses.** Re-run the offer, timing and route comparisons. Compare cards drafted into a supporting deck with blind drafts. Compare Overload at matched reachable stations. Test one conditional adjustment at a time using the pressure and survival thresholds above.
6. **Observe people playing.** Give new players identical seeds without instructions. Ask why they chose an input, which piece they would move if short on energy, whether an extra shot is worth it, and how they plan to handle the next boss. Record time spent shuffling Jitter, missed free actions, unintentional lost links and whether a run still has an interesting choice after round six. Include experienced players who can intentionally build a combo the bots miss.

### Change boundaries for a future implementation

| Area | Where to look | Regression checks |
| --- | --- | --- |
| Copy value and event order | [Engine](../Logic/Engine.cs), [part definitions](../Logic/Parts.cs) | Preserve the parent, generation, sign and log. Check both lanes, Bus, Echo, Relay, Mirror, Aftershock, dry hits, signal limits and score totals. |
| Order alternatives and rewards | [Run](../Logic/Run.cs), [payouts](../Logic/Dispatch.cs) | Multiple qualifying conditions pay only once. Verify orders, shot cash, speed and contracts through save and reload. |
| Stable Jitter | [parts and randomness](../Logic/Parts.cs), [Run](../Logic/Run.cs), [saves](../Logic/Saves.cs) | Distinguish two owned copies. Keep identity across rearrangement and use a deterministic migration for old saves. |
| Shops and paths | [shop](../Logic/Shop.cs), [grid](../Logic/Grid.cs) | Reproduce stock, preserve free credits on reroll, handle old quotas, and confirm the same legal route on replay. |
| Explanations and verification | [bay](../Game/Bay.cs), [preview](../Game/Scope.cs), [workshop](../Game/ShopView.cs), [Lab](../Lab/Program.cs), [tests](../Tests) | Match displayed numbers to actual results. Review both endings and the scripted seed 27 win. A balance change may require a new legal solution. |

### Method and limits

The current [prototype report](Report.md) describes the existing bots. The standard comparisons use the rules in the standalone .NET library and default non-Overload exits. The bench comparisons start with the two spares undeployed. The search considers random legal part swaps and occasional switches, evaluates the strongest single cell first, then checks ordered legal pairs. It generally maximizes the current shot. It does not plan ahead, routinely redraw, deliberately stall for cash or search all layouts after the opening analysis. Some policies cannot use particular parts efficiently. Conditioning on reaching later rounds also selects for stronger machines.

The additional probes used a temporary analysis runner outside the shipped projects. They called the existing simulator under different player decisions and compared existing legal layouts or isolated shots. They are not new Lab commands. To reproduce the standard reference policies from the project root, use the existing commands below. All 77 tests passed on the unchanged ruleset. No human playtest was conducted for this review.

```powershell
.\Play.cmd test
.\Play.cmd lab runs 1000 1
.\Play.cmd lab decks 1000 1
.\Play.cmd lab routes 1000 1
.\Play.cmd lab trace 27 links
```

These are historical commands for the temporary diagnostic runner and the original ruleset at `5cb0a1e`. That runner was in an ignored cache and is absent from a clean checkout. Running it against newer game logic changes the results. The current [Lab](../Lab/Program.cs) includes permanent `openings` and `forks` comparisons.

```powershell
$review = ".godot/audit-balance/Review.csproj"
dotnet run -c Release --project $review -- opening 1
foreach ($sample in "base","skill","route","window","core","special","cost","first") {
    dotnet run -c Release --project $review --no-build -- $sample 1000
}
dotnet run -c Release --project $review --no-build -- offer 5000
dotnet run -c Release --project $review --no-build -- jitter 50000
```

The first seven numeric fields of each offer row are sample size, Brownout clears after taking and passing, run wins after taking and passing, and wins unique to each choice. The later calculations use the paired outcomes. The diagnostic code is separate from the game's balance and automated test projects.
