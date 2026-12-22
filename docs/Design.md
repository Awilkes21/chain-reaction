# Chain Reaction • field prototype

A run is a shift making pulse equipment at an electronics works. Build a better signal path, choose a cell, throw the switch. Hit the round's meter in three firings. Clear nine rounds across three lines to win. Early finishes pay more. Each third round tests a different vulnerability. Show the next test in the shop.

## What should make the decisions interesting?

* A two-track patch bay reads left to right. Six beats per shot. Gaps conduct, so even a single part works. Move a part to change its timing. Click an output to switch tracks on the next beat. A fork feeds both, even in the final column. Any socket accepts several arrivals. A bus sums them before processing, other parts fire once per arrival. Order is column, top then bottom, then arrival order. This makes energy starvation predictable. No free-form cycles.
* Energy refills each firing. A dry part conducts unchanged. A spent fuse is gone. Stateful parts remember their own history through moves in the same round. Memories clear before the next. Preview the exact shot, including risk, with no state change. Build pressure through the opportunity cost of each shot, not hidden dice.
* Start with an audible, working input → bias → gain circuit, a fork and a generator in reserve. A five-cell hand refills from a shuffled deck. Choosing a weak cell now can charge a much larger shot. Try a high current solo path, paired lanes, stored value, sign reversal or overloading expendable parts.
* One recurring design question is whether there is still something worth changing after building a good circuit. Test changing loads, optional incentives, scarce resources, and transformations that change which cells are useful before adding content.

## Build order

1. Establish the .NET projects and deterministic simulator. Lock down rules with small trace tests.
2. Add a playable headless round, then shops, deck work, contracts, saves and run outcomes.
3. Simulate fixed and adapting players. Use completion rates, output tails, budget failures and concrete traces to revise costs and progression.
4. Build a Godot instrument with a physical patch bay, readable meters and an event-driven performance. Include a quick guide, exact prediction, shot inspection, fast playback and restart.
5. Exercise the real scene, review layouts, retest after iteration, document tradeoffs and prioritize remaining risks.

Success means a new player can fire immediately, make a better circuit by inspection, learn from a bad shot, and try another build after an ending.
