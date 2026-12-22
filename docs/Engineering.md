# Rules and extension guide

## Boundaries

* `Logic/Parts.cs` defines cells, signals, chips, catalog records, stateless effect delegates, prints and the integer random generator. `Logic/Engine.cs` accepts a Shot and returns a new board, typed event list and aggregates. The simulator has no files, wall clock, Godot types or global RNG.
* `Logic/Run.cs` owns editing, history, state transitions, quotas and rewards. Treat the mutable State DTO as read-only outside Run except for test fixtures. `Logic/Shop.cs` owns offer generation, costs and deck generation. `Logic/Saves.cs` validates and encodes snapshots. Keep serialized enum names stable. Migrate or increment the save version if changing the format.
* `Game/Machine.cs` is the Godot scene controller. It queues commands and times the already-computed playback. Partial class files separate panel layout, instrument, patch bay, dialogs, shop, drawing primitives and the scene audit. UI targets are generated from the same geometry as the drawing commands. `Game/Synth.cs` generates short PCM samples and mixes them through a pool of Godot players.
* `Lab/Program.cs` has seeded bot policies and board generation. Tests use xUnit and never require a display, audio driver or engine. Godot's input audit is separate.

## Resolution contract

A board contains 12 sockets, numbered by column, upper then lower. Slot 0 is A1, 1 is B1 and 2 is A2. Inlets use −2 and −1, outlets use 12 and 13. Aggregate bonuses use 14. Shot input and output values are signed 64-bit integers. A deck cell carries its signed value explicitly. Inverse cells use negative values.

1. Seed a queue with the selected cell. Twin inserts a generation-one copy on the other track. Charged adds three energy, Gold pays $2. Travel proceeds exactly one column at a time. A signal always advances even on a bypass.
2. Within each column, A resolves before B. Each socket processes arrivals in insertion order. Cost is checked per arrival. Retrofit discounts Gain. Friction adds one to subsequent paid activations of that socket this shot, including normally free parts. A shortfall does not remove the pulse or spend energy. The physical cross switch still applies.
3. A powered Bus takes all arrivals in a single payment, inherits the first signal's metadata and adds six per additional arrival to the sum. A dry Bus forwards them separately. Other parts pay per arrival. A hit updates memory on the chip, so rearranging parts preserves state. Fuse is removed after one use. Subsequent arrivals see an empty socket.
4. Pay, apply the part, then apply Live on paid hits, Retrofit, Ramp and Return Path. Update counters and stored values. Echo repeats the first eligible effect once for free on its own result. It cannot re-arm itself. Copies made by Fork, Tripwire and Aftershock enter the next column before the original is forwarded. Tripwire and Aftershock are each latched once per shot. The first new arrival increments generation on copying. Bus keeps the first generation it sees.
5. Each outlet pulse contributes its positive value or zero. Polarity converts a negative into twice its magnitude. Limiter counts only half the excess over 70 on each pulse. Exactly one output earns half its score in Focus, or its full score again at five or more unused energy. Chorus counts positive pulses when both lanes score. Ground adds half the resulting subtotal when energy ends at zero. All divisions truncate. Sum `PulseEvent.Points` to reproduce the score. Before and After are event-specific intermediate values, never additional points.
6. Dividend pays on unused energy. Flywheel carries up to four energy to the next firing within this round. A given pile is shuffled from the entire customized deck at the start of the next round. State stored on parts resets then too.

A clear pays $5 plus unused shots and a possible $2 order reward. A shop offers three parts, up to two unowned prints, and a cell. Exhausted print slots become parts. Buying a part sends it to the bench. Sell a spare for $1. Rerolls start at $1 and increase by $1 per use until the next shop. The deck must stay between 5 and 24 cells, base energy between 7 and 11.

## Determinism and limits

A run uses independent seed offsets for round, deck, shop reroll and shot. Jitter is keyed to the shot and column, so previewing repeatedly cannot reroll a result. Lab has a separate seed for AI decisions. Preserve catalog enumeration order when comparing versions. Reproducibility is within a ruleset and the same sequence of actions.

The graph has six forward steps and no backward edges. The simulator limits creation to 32 signals including initial inputs, 96 successful hits and 24 energy. Signal and memory values saturate at ±999,999,999. Current effects stay inside long arithmetic even before clamping. Limit events report saturation or refused work. Copies beyond the budget are dropped. Parts beyond the hit budget conduct unchanged. The original pulse always has a path to an outlet. A skipped animation never truncates a simulation.

## Adding content

* **Part** — Append a contiguous Part member and add one Spec to Catalog.Parts with price, energy, mark, readable rule and `Contact → Effect` delegate. Return the next value, generated energy, memory, optional split, burn or trait conversion. Add display tint and sound mappings if needed. Write an isolated test and a convergence or repeated-hit test. Most parts need no edit to Engine.
* **Cell** — Append a Trait and its description. Update Deck.Valid, starter or shop generation and tint. Implement a launch rule in Engine or an appropriate effect hook. For an inverse-like sign convention update the shop generator and deck transformations too. Exercise negative, copied and merged cases.
* **Blueprint** — Append a Plan and Print. Apply the conditional rule at the relevant engine or run boundary. Record a typed blueprint, copy or bonus event for visible effects. Add an explicit per-shot latch for anything that could trigger itself and test ordering with Echo. The shop excludes owned prints.
* **Round or challenge** — Add a TestLoad with description and one explicit hook in budget, price or scoring, then select it in Run.Rounds. Adjust the displayed round count, progress marks, tutorial, automation and win fixture if changing the number of rounds.
* **Balance** — Edit catalog and round values, rerun the same seeds, compare survival by round and peak percentiles, then inspect specific traces. Add a hand-calculated regression test for each changed rule. A successful bot is evidence of a reachable path. It cannot establish how enjoyable or discoverable that path is.
