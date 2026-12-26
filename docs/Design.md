# Chain Reaction • field prototype

A run is a shift making pulse equipment at an electronics works. Build a better signal path, choose a cell, throw the switch. Hit the round's meter in three firings. Clear nine rounds across three lines to win. Early finishes pay more. Each third round tests a different vulnerability. Show all three tests on the power grid and preview the next one in the shop.

## What should make the decisions interesting?

* A two-track patch bay reads left to right. Six beats per shot. Gaps conduct, so even a single part works. Move a part to change its timing. Click an output to switch tracks on the next beat. Fork keeps full strength straight ahead and sends half across. A powered second branch can beat a single output with Focus. The opening and Ratchet orders reward either approach. Any socket accepts several arrivals. Bus sums arrivals. Leave its opposite socket empty for a powered pull from both lanes. Fill that socket to keep two routes. Other parts fire once per arrival. Order is column, top then bottom, then arrival order. This makes energy starvation predictable. No free-form cycles.
* Energy refills each firing. A dry part conducts unchanged. A Fuse burns on a regular pulse. Spend Live to keep the part for a later burst, or let it burn for Salvage. Stateful parts remember their own history through moves in the same round. Memories clear before the next. Preview the exact shot, including risk, with no state change. A Jitter shows its multiplier even on the bench and keeps the roll wherever it moves. The choice is where to use it this shot.
* Start with an audible, working input → bias → gain circuit, a fork and a generator in reserve. A five-cell hand refills from a shuffled deck. Choosing a weak cell now can charge a much larger shot. Try a high current solo path, paired lanes, stored value, sign reversal or overloading expendable parts.
* Offer a deck choice before the first difficult quota and after each non-final boss. A splice trades magnitude for a trait. A full card competes with hardware for money. Both can seed the next opening hand. Compare solo and paired output against a common fresh circuit, then use the visible next draw to plan how to spend a partner.
* The [Cell Press](CellPress.md) creates a choice between making a reliable hand and keeping options. Every shop offers one operation. Fusion puts two effects on a single draw but costs energy and closes off links. Splitting can turn a large input into a matched pair or give a small-cell build more fuel. Rare additions and permanent etches change which parts belong at the inlet.
* Preserve a use for 1–5 inputs. Tap on a small signal or any Live signal creates double Live. Fuse cashes it in and survives. Flywheel lets an efficient machine keep a small input across shots. Return Path does the same for a partner when a copy does paid work.
* [Mod kits](ModKits.md) let players pursue two complementary rules for $5 each. Including the necessary hardware gives an immediate way to try a strategy. Three fixed choices per batch let players save up or wait for a useful core. For example, a player might pass up Resonance to burn and recover Fuses with solo inputs, then aim for Thin Film and a smaller deck.
* One recurring design question is whether there is still something worth changing after building a good circuit. Test changing loads, optional incentives, scarce resources, and transformations that change which cells are useful before adding content.

## Why route through a grid?

Each seed wires three sections of an electrical works. The player chooses a service or an Overload contract before each boss. After the first two bosses, install one of three permanent cores. Each core has two circuits. Standard wiring leaves two downstream options. Hardwiring replaces the rule and commits the player to the third job. A player may choose a weaker rule for a particular service, or take a tougher contract to enable a stronger machine. See [Core wiring](CoreWiring.md). Inspect the downstream wires before buying a print or committing to a path.

A thin deck brings reliable opening hands and fewer redraws. Thin Film gives it another use by powering single shots. Coupler rewards keeping a large reserve of matching cells. Mirror makes a negative input a second positive source. Flyback covers one shortfall, Warm Start rewards repeated activations across shots and Crossover lets a single signal act as a copy. The player builds an identity through these choices and the machine they assemble.

The bosses pressure different decisions. Brownout asks how to spend the last energy unit. Ratchet makes the first active socket expensive on the next shot. Governor rewards saving a pair for a feed switch or saving five energy on a single output. In rounds seven and eight a first-shot inspection rewards adapting to the order. Missing it halves the excess above half the quota on that shot. A sufficiently powerful machine can push through. Earlier clears compete with taking one more shot to complete an order or fire a Gold cell.

Compare new prints and energy capacity with the shot that cleared the last quota. This shows when a purchase would have had a direct effect, including the risk of losing Ground by adding power. The workshop shows the cost of cutting a link partner. The grid shows what the current deck can do with each core and previews guaranteed free stock for reachable Foundry or Archive jobs.

## How should the last three rounds feel?

Keep one common opening through Brownout. Classic keeps the original pressure for learning or replay. Standard should still ask a player who cleared round six comfortably to spend the next two shops deliberately. Overtime pushes that decision earlier. Redline tests how far a player can exploit a build. The [paired runs](Difficulty.md) show that optimized bots still find frequent wins even here.

Reveal the whole [boss lineup](Bosses.md) before the first shot. Keep the next test visible while building and shopping. Give each one a preparation choice and a response that uses familiar controls. Before Circuit Breaker, decide which part can sit out. Before Resonance Lock, save distinct lead traits. Phase Shift rewards a last-minute cross. The Inspector lets a single-track build switch outlets across two shots, while a split can earn both stamps immediately. On Heat Soak, a second copy of an inexpensive part can be worth keeping cool until shot two. On Switchback, a saved Twin or a spare Bus can recover full credit. A powerful circuit can accept the discount. Free editing remains a central skill. Test whether players can execute a planned second shot comfortably before charging them for edits.

## Build order

1. Establish the .NET projects and deterministic simulator. Lock down rules with small trace tests.
2. Add a playable headless round, then shops, deck work, contracts, saves and run outcomes.
3. Simulate fixed and adapting players. Use completion rates, output tails, budget failures and concrete traces to revise costs and progression.
4. Build a Godot instrument with a physical patch bay, readable meters and an event-driven performance. Include a quick guide, exact prediction, shot inspection, fast playback and restart.
5. Exercise the real scene, review layouts, retest after iteration, document tradeoffs and prioritize remaining risks.

Success means a new player can fire immediately, make a better circuit by inspection, learn from a bad shot, and try another build after an ending.
