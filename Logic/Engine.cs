namespace Circuit;

public enum HeldCell { None, Lead, Partner }
public enum ActionKind { Inspection, Keep, Input, Link, Travel, Hit, Merge, Bypass, Copy, Burn, Blueprint, Limit, Output, Focus, Bonus, Core, Boss, Mod, Etch, Fusion }
public readonly record struct PulseEvent(ActionKind Kind, int Slot, long Before, long After, int Energy,
    int From = -1, Part? Part = null, Plan? Plan = null, long Points = 0, int Generation = 0, Cell? Cell = null,
    Core Module = Core.None, TestLoad Boss = TestLoad.Normal, int LiveBonus = 0, int IncomingLive = 0,
    Mod Mod = Mod.None, Etch Etch = Etch.None);

public sealed record Shot(Chip?[] Board, Cell Cell, int Track = 0, int Energy = 7,
    uint Seed = 0, Plan[]? Plans = null, TestLoad Load = TestLoad.Normal, Cell? Partner = null,
    Core Cores = Core.None, int DeckSize = 10, int? HotSlot = null, bool BypassLimiter = false, Round? Inspection = null,
    bool NeedMultiple = false, Mod Mods = Mod.None, BossState BossState = default,
    int ShotIndex = 0, int Quota = 0, long RoundPoints = 0);

public sealed record Result(Chip?[] Board, List<PulseEvent> Events, long Score, int Energy,
    int Cash, int Hits, int Outputs, int Bypasses, bool Limited, HeldCell Kept = HeldCell.None,
    BossState NextBoss = default, int Spent = 0);

public static class Engine
{
    public const int Columns = 6, Slots = Columns * 2, MaxSignals = 32, MaxHits = 96, MaxEnergy = 24;
    public const long Ceiling = 999_999_999;
    private readonly record struct Arrival(Signal Signal, int From);

    public static bool Valid(Chip? chip) => chip is null ||
        (Catalog.Parts.ContainsKey(chip.Kind) && chip.Hits is >= 0 and <= 1000
         && chip.Memory is >= -Ceiling and <= Ceiling && (chip.Kind == Part.Dice ? chip.JitterId >= 0 : chip.JitterId == 0)
         && !(chip.Cross && chip.Kind == Part.Fork));

    public static Result Run(Shot shot)
    {
        var plans = shot.Plans ?? [];
        if (shot.Board.Length != Slots || shot.Board.Any(c => !Valid(c)) ||
            shot.Track is < 0 or > 1 || shot.Energy is < 0 or > MaxEnergy ||
            shot.HotSlot is < 0 or >= Slots || shot.DeckSize is < Circuit.Run.HandSize or > Shop.MaxDeck ||
            !CoreInfo.Valid(shot.Cores) || !Kits.Valid(shot.Mods) ||
            shot.ShotIndex is < 0 or >= Circuit.Run.Shots || shot.Quota < 0 || shot.RoundPoints < 0 ||
            !shot.BossState.Valid(shot.Load) ||
            !Enum.IsDefined(shot.Load) || !Enum.IsDefined(shot.Cell.Trait) || !shot.Cell.ValidMarks ||
            shot.Partner is Cell other && (!Enum.IsDefined(other.Trait) || !other.ValidMarks || !shot.Cell.LinksWith(other)) ||
            plans.Distinct().Count() != plans.Length || plans.Any(p => !Catalog.Prints.ContainsKey(p)))
            throw new ArgumentException("Invalid machine, cell, load, energy, blueprints, cores or mods.");

        bool Installed(Core c) => (shot.Cores & c) != 0;
        bool Has(Plan plan) => plans.Contains(plan);
        var rack = (Chip?[])shot.Board.Clone();
        var log = new List<PulseEvent>(48);
        var cell = shot.Cell;
        var feed = new Feed(cell, shot.Partner);
        var ready = shot.Mods;
        bool Armed(Mod mod) => (ready & mod) != 0;
        bool resonant = Kits.Resonant(feed, shot.Mods);
        (int Slot, Chip Chip)? reflow = null;
        int energy = Math.Min(MaxEnergy, shot.Energy + 3 * feed.Count(Trait.Charged));
        int linkCost = Installed(Core.Coupler) ? 0 : Kits.LinkCost(feed, shot.Mods);
        if (energy < linkCost) throw new ArgumentException("Insufficient starting energy to link.");
        int cash = 2 * feed.Count(Trait.Gold);
        int hits = 0, bypass = 0, outputs = 0, positive = 0, tracks = 0, created = 1, spent = 0;
        bool limited = false, tripped = false, aftershock = false, echoed = false;
        bool buffer = feed.Has(Etch.Buffer), surge = feed.Has(Etch.Surge);
        long score = 0;
        bool flyback = Installed(Core.Flyback);
        bool bridge = Installed(Core.Bridge), exciter = Installed(Core.Exciter), cascade = Installed(Core.Cascade);
        bool returned = false;
        // Read from the incoming board so an extra arrival this shot cannot heat a cold chip.
        bool Warm(int slot) => shot.Load == TestLoad.Thermal && shot.Board[slot]?.Hits > 0;
        bool Hot(int slot) => shot.Load == TestLoad.Friction && slot == shot.HotSlot;
        bool Disabled(Chip? chip) => shot.Load == TestLoad.Breaker && chip?.Tripped == true;

        void MarkLimit(int slot, long before, long after)
        {
            limited = true;
            log.Add(new(ActionKind.Limit, slot, before, after, energy));
        }
        long Bound(long v, int slot)
        {
            var bounded = Math.Clamp(v, -Ceiling, Ceiling);
            if (bounded != v) MarkLimit(slot, v, bounded);
            return bounded;
        }
        void Print(Plan plan, int slot, long before, long after) =>
            log.Add(new(ActionKind.Blueprint, slot, before, after, energy, Plan: plan));

        void Trigger(Core module, int slot, long before, long after, int generation = 0) =>
            log.Add(new(ActionKind.Core, slot, before, after, energy, Generation: generation, Module: module));
        void Activate(Mod mod, int slot, long before, long after, bool consume = true)
        {
            if (consume) ready &= ~mod;
            log.Add(new(ActionKind.Mod, slot, before, after, energy, Mod: mod));
        }
        void Etched(Etch etch, int slot, long before, long after, int generation = 0) =>
            log.Add(new(ActionKind.Etch, slot, before, after, energy, Generation: generation, Etch: etch));
        void Boss(int slot, long before, long after) =>
            log.Add(new(ActionKind.Boss, slot, before, after, energy, Boss: shot.Load));

        List<Arrival>[] queue = [[], []];
        long lead = Bound(cell.Value, -1);
        bool smallSingle = shot.Partner == null && Math.Abs((long)cell.Value) is >= 1 and <= 5;
        var input = new Signal(shot.Partner == null ? lead : Bound(feed.Value, -1), cell.Trait,
            SecondTrait: cell.Bond ?? shot.Partner?.Trait);
        int thin = shot.Partner == null && Installed(Core.ThinFilm) ? Deck.ThinBonus(shot.DeckSize) : 0;
        int baseEnergy = energy;
        energy = Math.Min(MaxEnergy, energy + thin);
        log.Add(new(ActionKind.Input, shot.Track - 2, cell.Value, lead, energy, Cell: cell));
        if (thin > 0) Trigger(Core.ThinFilm, shot.Track - 2, baseEnergy, energy);
        if (cell.Bond != null)
        {
            if (energy < Cell.FusionCost) throw new ArgumentException("Insufficient starting energy for fusion.");
            int beforeIgnition = energy;
            energy -= Cell.FusionCost;
            log.Add(new(ActionKind.Fusion, shot.Track - 2, beforeIgnition, energy, energy, Cell: cell));
        }
        if (shot.Load == TestLoad.Limiter && shot.BypassLimiter) Boss(shot.Track - 2, 70, 0);
        if (shot.Partner is Cell partner)
        {
            if (linkCost != feed.LinkCost)
            {
                if (Installed(Core.Coupler)) Trigger(Core.Coupler, shot.Track - 2, feed.LinkCost, linkCost);
                else Activate(Mod.Resonance, shot.Track - 2, feed.LinkCost, linkCost, consume: false);
            }
            energy -= linkCost;
            if (feed.JumperLink) Etched(Etch.Jumper, shot.Track - 2, energy + linkCost, energy);
            log.Add(new(ActionKind.Link, shot.Track - 2, lead, input.Value, energy, Cell: partner));
        }
        // Resolve polarity once on the combined input, before any launch copies.
        if (Installed(Core.Polarizer) && input.Value < 0)
        {
            long converted = Bound(-3 * input.Value, shot.Track - 2);
            Trigger(Core.Polarizer, shot.Track - 2, input.Value, converted);
            input = input with { Value = converted };
        }
        if (feed.Has(Etch.Drain))
        {
            energy = 0;
            long boosted = Bound(input.Value * 3, shot.Track - 2);
            Etched(Etch.Drain, shot.Track - 2, input.Value, boosted);
            input = input with { Value = boosted };
        }
        // Ghost promotes the main signal. Twin, Mirror and Tandem already launch as copies.
        bool ghost = feed.Has(Etch.Ghost);
        if (ghost) Etched(Etch.Ghost, shot.Track - 2, 0, 1, generation: 1);
        queue[shot.Track].Add(new(ghost ? input.Copy() : input, shot.Track - 2));
        for (int copy = 0; copy < feed.Count(Trait.Twin); copy++)
        {
            queue[1 - shot.Track].Add(new(input.Copy(), -1 - shot.Track));
            created++;
        }

        if (Installed(Core.Mirror) && feed.Count(Trait.Inverse) > 0)
        {
            var reflected = input.Copy() with { Value = Bound(2 * Math.Abs(input.Value), -1 - shot.Track) };
            queue[1 - shot.Track].Add(new(reflected, -1 - shot.Track));
            created++;
            Trigger(Core.Mirror, -1 - shot.Track, input.Value, reflected.Value);
        }
        if (smallSingle && Installed(Core.Tandem))
        {
            var tandem = input.Copy();
            queue[shot.Track].Add(new(tandem, shot.Track - 2));
            created++;
            Trigger(Core.Tandem, shot.Track - 2, input.Value, tandem.Value, tandem.Generation);
        }

        // Only the next column can receive work. Free hits never reschedule themselves.
        for (int col = 0; col <= Columns; col++)
        {
            List<Arrival>[] next = [[], []];
            // A powered Bus can pull the other lane through an empty socket.
            // Keep the Bus lane first so it determines the merged signal's traits.
            if (col < Columns && queue[0].Count > 0 && queue[1].Count > 0 && hits < MaxHits)
            {
                int lane = rack[2 * col]?.Kind == Part.Bus ? 0 : 1;
                int bus = 2 * col + lane;
                if (rack[bus]?.Kind == Part.Bus && !Disabled(rack[bus]) && rack[bus ^ 1] == null &&
                    (flyback || energy >= Catalog.Parts[Part.Bus].Cost + (Hot(bus) ? 2 : Warm(bus) ? 1 : 0)))
                {
                    queue[lane].AddRange(queue[1 - lane]);
                    queue[1 - lane].Clear();
                }
            }
            for (int lane = 0; lane <= 1; lane++)
            {
                int slot = col * 2 + lane, local = 0;
                var arrivals = queue[lane];
                if (arrivals.Count == 0) continue;
                foreach (var a in arrivals)
                    log.Add(new(ActionKind.Travel, slot, a.Signal.Value, a.Signal.Value, energy,
                        a.From, Generation: a.Signal.Generation));

                if (col == Columns)
                {
                    foreach (var a in arrivals)
                    {
                        long v = a.Signal.Value;
                        long points = Math.Max(0, v);
                        if (v < 0 && Has(Plan.Polarity))
                        {
                            points = -v * 2;
                            Print(Plan.Polarity, slot, v, points);
                        }
                        if (shot.Load == TestLoad.Limiter && !shot.BypassLimiter && points > 70)
                        {
                            var reduced = 70 + (points - 70) / 2;
                            Boss(slot, points, reduced);
                            points = reduced;
                        }
                        if (shot.Load == TestLoad.PhaseShift)
                        {
                            long adjusted = lane == BossState.BoostedOutlet(shot.ShotIndex) ? points * 5 / 4 : points * 3 / 5;
                            // Output carries the actual points. This event explains the lane multiplier.
                            log.Add(new(ActionKind.Boss, slot, points, adjusted, energy,
                                Generation: a.Signal.Generation, Boss: shot.Load));
                            points = adjusted;
                        }
                        if (points > 0) { positive++; tracks |= 1 << lane; }
                        outputs++;
                        score += points;
                        log.Add(new(ActionKind.Output, slot, v, points, energy, Points: points,
                            Generation: a.Signal.Generation));
                    }
                    continue;
                }

                for (int i = 0; i < arrivals.Count; i++)
                {
                    var s = arrivals[i].Signal;
                    var chip = rack[slot];
                    if (Disabled(chip))
                    {
                        log.Add(new(ActionKind.Boss, slot, s.Value, s.Value, energy,
                            Part: chip!.Kind, Generation: s.Generation, Boss: shot.Load));
                        next[lane].Add(new(s, slot));
                        continue;
                    }
                    int destination = chip?.Cross == true ? 1 - lane : lane;
                    if (chip != null)
                    {
                        var spec = Catalog.Parts[chip.Kind];
                        bool retrofit = Has(Plan.Legacy);
                        int price = Kits.Cost(chip.Kind, retrofit, chip.Cross, shot.Mods) +
                            (local > 0 && shot.Load == TestLoad.Friction ? 1 : 0);
                        if (Warm(slot)) { Boss(slot, price, price + 1); price++; }
                        if (Hot(slot) && i == 0)
                        {
                            Boss(slot, price, price + 2);
                            price += 2;
                        }
                        if (energy < price && flyback && hits < MaxHits)
                        {
                            flyback = false;
                            int beforeSupply = energy;
                            energy = price;
                            Trigger(Core.Flyback, slot, beforeSupply, energy);
                        }
                        if (energy < price || hits >= MaxHits)
                        {
                            if (hits >= MaxHits && !limited) MarkLimit(slot, hits, hits);
                            bypass++;
                            log.Add(new(ActionKind.Bypass, slot, s.Value, s.Value, energy, Part: chip.Kind));
                        }
                        else
                        {
                            bool merged = spec.Joins && arrivals.Count > 1;
                            if (merged)
                            {
                                long sum = arrivals.Sum(a => a.Signal.Value);
                                s = s with { Value = Bound(sum + 6L * (arrivals.Count - 1), slot) };
                                log.Add(new(ActionKind.Merge, slot, sum, s.Value, energy, Part: chip.Kind));
                                i = arrivals.Count - 1;
                            }
                            energy -= price;
                            spent += price;
                            // Latch exhaustion at payment, before supply or copy refunds.
                            bool shortage = price > 0 && energy == 0 && chip.Kind != Part.Fuse && Armed(Mod.Short);
                            if (merged && energy >= 2 && Armed(Mod.Compressor))
                            {
                                energy -= 2;
                                spent += 2;
                                long doubled = Bound(s.Value * 2, slot);
                                Activate(Mod.Compressor, slot, s.Value, doubled);
                                s = s with { Value = doubled };
                            }
                            bool echo = !echoed && Has(Plan.Echo) && chip.Kind != Part.Fuse;
                            echoed |= echo;
                            bool surgeRepeat = surge && price > 0 && chip.Kind != Part.Fuse;
                            if (surgeRepeat) surge = false;
                            int repeats = (echo ? 1 : 0) + (shortage ? 1 : 0) + (surgeRepeat ? 1 : 0);
                            bool overclock = chip.Kind == Part.Dice && chip.Cross && Armed(Mod.Overclock);
                            for (int pass = 0; pass <= repeats; pass++)
                            {
                                if (hits == MaxHits) { MarkLimit(slot, hits, hits); break; }
                                if (pass == 1 && echo) Print(Plan.Echo, slot, s.Value, s.Value);
                                else if (surgeRepeat && pass == repeats) Etched(Etch.Surge, slot, s.Value, s.Value, s.Generation);
                                else if (pass > 0) Activate(Mod.Short, slot, s.Value, s.Value);
                                // Use the incoming generation and previous memory. Crossover
                                // and the part itself can change both during this hit.
                                bool sideband = chip.Kind == Part.Relay && s.Generation > 0 && Armed(Mod.Sideband);
                                long recall = lane == 1 && Armed(Mod.Recall) &&
                                    (chip.Kind == Part.Delay || chip.Kind == Part.Vault && chip.Hits % 2 == 1)
                                    ? chip.Memory : 0;
                                long before = s.Value;
                                int incomingLive = s.LiveBonus;
                                int roll = overclock ? 3 : chip.Kind == Part.Dice ? Catalog.JitterRoll(shot.Seed, chip.JitterId) : 0;
                                bool excited = exciter && chip.Kind == Part.Dynamo;
                                var fx = excited ? new Effect(before, Supply: 6) : spec.Fire(new Contact(s, chip, energy, roll));
                                if (overclock) Activate(Mod.Overclock, slot, before, fx.Value, consume: false);
                                int beforeSupply = energy;
                                energy = Math.Min(MaxEnergy, energy + fx.Supply);
                                if (excited)
                                {
                                    exciter = false;
                                    Trigger(Core.Exciter, slot, beforeSupply, energy, s.Generation);
                                }
                                long v = fx.Value;
                                // local counts successful hits in this socket this shot, including free repeats.
                                if (local == 1 && cascade)
                                {
                                    cascade = false;
                                    Trigger(Core.Cascade, slot, v, 2 * v, s.Generation);
                                    v *= 2;
                                }
                                if (price > 0 && pass == 0) v += s.LiveBonus;
                                if (Installed(Core.WarmStart) && chip.Hits > local)
                                {
                                    Trigger(Core.WarmStart, slot, v, v + 3);
                                    v += 3;
                                }
                                if (retrofit && chip.Kind == Part.Bias)
                                {
                                    int extra = Catalog.BiasValue(plans.Length) - Catalog.BiasValue(0);
                                    Print(Plan.Legacy, slot, v, v + extra);
                                    v += extra;
                                }
                                if (Has(Plan.Ramp) && hits > 0)
                                {
                                    Print(Plan.Ramp, slot, v, v + hits);
                                    v += hits;
                                }
                                if (Has(Plan.Return) && s.Generation > 0 && price > 0 && pass == 0)
                                {
                                    energy = Math.Min(MaxEnergy, energy + 1);
                                    returned = true;
                                    Print(Plan.Return, slot, energy - 1, energy);
                                }
                                if (Installed(Core.Crossover) && chip.Cross && pass == 0 && s.Generation == 0)
                                {
                                    Trigger(Core.Crossover, slot, v, v + 5);
                                    v += 5;
                                    s = s.Copy();
                                }
                                if (chip.Cross && Armed(Mod.Inverter))
                                {
                                    Activate(Mod.Inverter, slot, v, -v);
                                    v = -v;
                                }
                                hits++;
                                local++;
                                chip = chip with { Hits = chip.Hits + 1, Memory = Bound(fx.Memory, slot) };
                                rack[slot] = fx.Burn ? null : chip;
                                s = s with
                                {
                                    Value = Bound(v, slot),
                                    Trait = fx.Convert ?? s.Trait,
                                    SecondTrait = fx.Convert == null ? s.SecondTrait : fx.Second
                                };
                                log.Add(new(ActionKind.Hit, slot, before, s.Value, energy,
                                    Part: chip.Kind, Generation: s.Generation, LiveBonus: s.LiveBonus, IncomingLive: incomingLive));
                                // The first paid hit sees its actual post-payment supply.
                                // Buffer can fund later hits without preventing Dead Short.
                                if (buffer && price > 0 && pass == 0)
                                {
                                    buffer = false;
                                    int beforeRefund = energy;
                                    energy = Math.Min(MaxEnergy, energy + 2);
                                    Etched(Etch.Buffer, slot, beforeRefund, energy, s.Generation);
                                }
                                if (fx.Burn)
                                {
                                    log.Add(new(ActionKind.Burn, slot, s.Value, s.Value, energy, Part: chip.Kind));
                                    if (shot.Partner == null && Armed(Mod.Reflow) && reflow == null)
                                        reflow = (slot, chip);
                                    if (Has(Plan.Salvage))
                                    {
                                        cash += 3;
                                        energy = Math.Min(MaxEnergy, energy + 4);
                                        Print(Plan.Salvage, slot, 3, 3);
                                    }
                                }

                                void Copy(int target, Plan? plan = null, Mod mod = Mod.None, long? value = null,
                                    Core module = Core.None)
                                {
                                    if (created >= MaxSignals)
                                    {
                                        ready &= ~mod;
                                        MarkLimit(slot, created, created);
                                        return;
                                    }
                                    created++;
                                    var branch = s.Copy() with { Value = value ?? s.Value };
                                    if (mod != Mod.None) Activate(mod, slot, s.Value, branch.Value);
                                    if (module != Core.None) Trigger(module, slot, s.Value, branch.Value, branch.Generation);
                                    next[target].Add(new(branch, slot));
                                    log.Add(new(ActionKind.Copy, slot, s.Value, branch.Value, energy,
                                        Part: chip.Kind, Plan: plan, Generation: branch.Generation, Mod: mod, Module: module));
                                }

                                if (fx.Split) Copy(1 - lane, value: Catalog.ForkValue(s.Value));
                                if (sideband) Copy(1 - destination, mod: Mod.Sideband);
                                if (recall != 0) Copy(0, mod: Mod.Recall, value: recall);
                                if (resonant && chip.Kind == Part.Gate && Armed(Mod.Resonance))
                                    Copy(1 - destination, mod: Mod.Resonance);
                                if (bridge && chip.Cross)
                                {
                                    bridge = false;
                                    Copy(lane, value: Catalog.ForkValue(s.Value), module: Core.Bridge);
                                }
                                if (!tripped && s.Value >= 36 && Has(Plan.Tripwire))
                                {
                                    tripped = true;
                                    Copy(1 - destination, Plan.Tripwire);
                                }
                                if (!aftershock && s.Generation > 0 && Has(Plan.Aftershock))
                                {
                                    aftershock = true;
                                    Copy(destination, Plan.Aftershock);
                                }
                            }
                        }
                    }
                    next[destination].Add(new(s, slot));
                }
            }
            queue = next;
        }

        void Bonus(Plan plan, long value)
        {
            score += value;
            log.Add(new(ActionKind.Bonus, Slots + 2, 0, value, energy, Plan: plan, Points: value));
        }
        if (outputs == 1 && score > 0)
        {
            long extra = energy >= 5 ? score : score / 2;
            log.Add(new(ActionKind.Focus, Slots + 2, score, score + extra, energy, Points: extra));
            score += extra;
        }
        if (Has(Plan.Chorus) && tracks == 3) Bonus(Plan.Chorus, 10 * positive);
        if (Has(Plan.Ground) && energy == 0) Bonus(Plan.Ground, score / 2);
        if (shot.Load == TestLoad.Switchback && (outputs > 1) != shot.NeedMultiple)
        {
            long reduced = score * 2 / 3;
            log.Add(new(ActionKind.Boss, Slots + 2, score, reduced, energy, Points: reduced - score, Boss: shot.Load));
            score = reduced;
        }
        if (Has(Plan.Dividend) && energy >= 3) { cash += 2; Print(Plan.Dividend, Slots + 2, 2, 2); }
        var kept = HeldCell.None;
        bool latched = shot.Partner != null && !returned && Installed(Core.Latch);
        if (returned && shot.Partner != null) kept = HeldCell.Partner;
        else if (latched || Has(Plan.Flywheel) && smallSingle && energy >= 3)
            kept = HeldCell.Lead;
        if (kept != HeldCell.None)
        {
            var held = kept == HeldCell.Lead ? cell : shot.Partner!.Value;
            if (latched) Trigger(Core.Latch, Slots + 2, held.Value, held.Value);
            log.Add(new(ActionKind.Keep, Slots + 2, held.Value, held.Value, energy,
                Plan: latched ? null : kept == HeldCell.Lead ? Plan.Flywheel : Plan.Return, Cell: held,
                Module: latched ? Core.Latch : Core.None));
        }
        // Keep the burned socket empty for every remaining arrival this shot.
        if (reflow is { } restored)
        {
            rack[restored.Slot] = restored.Chip;
            Activate(Mod.Reflow, restored.Slot, 0, 1);
        }
        if (shot.Load == TestLoad.Breaker) Bosses.Trip(shot.Board, rack, energy, log);
        var result = new Result(rack, log, score, energy, cash, hits, outputs, bypass, limited, kept, Spent: spent);
        // Inspect only the opening shot. An order waives the reduction, even
        // when the second input in a pair is the one that qualifies.
        if (shot.Inspection is Round round && score > round.Quota / 2 && !round.Filled(result, cell, shot.Partner))
        {
            long threshold = round.Quota / 2;
            long credited = threshold + (score - threshold) / 2;
            log.Add(new(ActionKind.Inspection, Slots + 2, score, credited, energy, Points: credited - score));
            result = result with { Score = credited };
        }
        return Bosses.Settle(shot, result, tracks);
    }
}
