using Circuit;
using static Circuit.Part;

internal enum Skill { Builder, Planner, Expert }
internal readonly record struct Pick(int Lead, int? Partner = null);
internal sealed record Decision(Layout Rack, Pick Input, Result Shot, long Merit, int Probes = 0);

// Every candidate is an ordinary legal feed on a permutation of owned chips.
// The search caps work by attempted edits, never by wall time.
internal static class Tactics
{
    public static IEnumerable<Pick> Inputs(IReadOnlyList<Cell> hand)
    {
        for (int i = 0; i < hand.Count; i++)
        {
            yield return new(i);
            for (int j = 0; j < hand.Count; j++)
                if (i != j && hand[i].LinksWith(hand[j])) yield return new(i, j);
        }
    }

    public static Decision Choose(Run game, Skill skill, bool scoreOnly = false,
        ExpertTrial trial = ExpertTrial.Full, Weights? weights = null)
    {
        var w = weights ?? Weights.Expert;
        var s = game.S;
        var feeds = Inputs(s.Hand).Where(p => trial != ExpertTrial.Singles || p.Partner == null).ToArray();
        bool rewire = trial != ExpertTrial.LockWiring || s.Used == 0;
        var leaders = new Decision?[feeds.Length];
        var random = new Circuit.Dice((uint)(7 + s.Fired * 937 + s.Index * 131 + (s.Vent ? 123 : 0)));
        long need = game.Round.Quota - s.Points;
        int probes = 0;
        Decision? best = null, immediate = null;
        long Rate(Pick input, Result shot)
        {
            if (scoreOnly) return shot.Score;
            // Winning now dominates any forecast. On a clear, collect cash,
            // complete an order and conserve an expendable Fuse before chasing surplus.
            if (shot.Score >= need)
            {
                var pay = game.ForecastPayout(shot, input.Lead, input.Partner);
                long cash = pay.Total + shot.Cash;
                return 1_000_000_000_000L + cash * 10_000_000L -
                    1_000_000L * shot.Events.Count(e => e.Kind == ActionKind.Burn && shot.Board[e.Slot] == null) + Math.Min(shot.Score, 999_999);
            }
            if (s.Used == Run.Shots - 1) return shot.Score * 100;
            long value = 100 * shot.Score;
            if (skill == Skill.Builder) return value;
            foreach (var c in shot.Board)
                if (c is { Kind: Vault or Delay, Memory: > 0 })
                    value += Math.Min(need, c.Memory) * (c.Kind == Vault ? w.VaultMemory : w.DelayMemory);
            if (shot.Kept != HeldCell.None) value += need * 4;
            if (game.Round.Load == TestLoad.Sag && shot.Energy == 0) value += need * w.RestorePower;
            if (s.Plans.Contains(Plan.Flywheel)) value += Math.Min(4, shot.Energy) * need;
            if (!s.Filled && game.Round.Filled(shot, s.Hand[input.Lead], input.Partner is int j ? s.Hand[j] : null)) value += need * 3;
            return value + shot.Cash * need * w.Cash;
        }
        void Probe(Layout layout, int i)
        {
            probes++;
            var pick = feeds[i];
            var r = game.Preview(pick.Lead, layout, pick.Partner);
            var merit = Rate(pick, r);
            if (leaders[i] == null || merit > leaders[i]!.Merit)
            {
                var candidate = new Decision(layout, pick, r, merit);
                leaders[i] = candidate;
                if (best == null || merit > best.Merit) best = candidate;
            }
            if (immediate == null || r.Score > immediate.Shot.Score)
                immediate = new(layout, pick, r, merit);
        }
        void All(Layout rack)
        {
            for (int i = 0; i < feeds.Length; i++) Probe(rack, i);
        }
        All(s.Rack);
        All(s.Rack with { Track = 1 - s.Rack.Track });
        // Try compact chains in addition to local search. These are assembled
        // from inventory, including any hit counts, stored values and die IDs.
        if (rewire && skill != Skill.Builder && trial != ExpertTrial.NoTemplates)
        {
            foreach (var order in Templates(game)) All(order);
        }
        var slots = Enumerable.Range(0, 20).Where(i => s.Rack.At(i) != null).ToArray();
        int iterations = skill switch { Skill.Builder => 28, Skill.Planner => 100, _ => 370 };
        if (rewire && slots.Length != 0)
        {
            bool directional = game.Round.Load is TestLoad.PhaseShift or TestLoad.Tax or TestLoad.Inspector;
            for (int pass = 0; pass < iterations; pass++)
            {
                // Reuse every other scheduled rescan to try the same chain from
                // the other inlet. No extra probes, and no edits under a lock.
                if (pass > 0 && pass % 35 == 0)
                    All(directional && pass % 70 != 0 ? Mirror(best!.Rack) : best!.Rack);
                int i = pass % 4 == 0 ? random.Pick(feeds.Length) :
                    pass % 4 == 1 ? pass / 4 % feeds.Length : Array.IndexOf(feeds, best!.Input);
                var parent = pass % 5 == 0 ? best!.Rack : leaders[i]!.Rack;
                var child = Change(parent, ref random);
                if (pass % 7 == 6) child = Change(child, ref random);
                Probe(child, i);
            }
            // Deliberately test moving a loaded store to the front or empty
            // one to the tail. A bench swap is often missed by random edits.
            if (skill != Skill.Builder)
            {
                var baseRack = best!.Rack;
                foreach (int slot in Enumerable.Range(0, 20))
                {
                    if (baseRack.At(slot) is not { Kind: Vault or Delay } chip) continue;
                    foreach (int lane in new[] { 0, 1 })
                    {
                        var alt = Insert(baseRack, slot, (chip.Memory > 0 ? 0 : 10) + lane);
                        All(alt);
                    }
                }
            }
            All(best!.Rack);
        }
        // Compare actual two-shot output for promising, distinct lines. The
        // continuation uses only the visible reserve card and a fixed sample
        // of possible future Jitter rolls. Always replan once a shot resolves.
        if (!scoreOnly && trial != ExpertTrial.NoForecast && skill != Skill.Builder && s.Used + 1 < Run.Shots && best!.Shot.Score < need)
        {
            var options = leaders.OfType<Decision>().OrderByDescending(x => x.Merit)
                .Take(skill == Skill.Expert ? 5 : 2).Prepend(immediate!).Distinct().ToArray();
            long high = long.MinValue;
            foreach (var option in options)
            {
                long next = Continuation(game, option, skill, trial, ref probes);
                long combined = option.Shot.Score + next;
                long value = Math.Min(need, combined) * 1000 + Math.Min(need, option.Shot.Score) * 60
                    + Math.Min(3 * need, combined) * 4 + option.Shot.Cash * need * 7;
                if (value > high) { high = value; best = option; }
            }
        }
        return best! with { Probes = probes };
    }

    internal static Layout Mirror(Layout rack)
    {
        var board = (Chip?[])rack.Board.Clone();
        for (int i = 0; i < board.Length; i += 2)
            (board[i], board[i + 1]) = (board[i + 1], board[i]);
        return rack with { Board = board, Track = 1 - rack.Track };
    }

    static Layout Change(Layout rack, ref Circuit.Dice random)
    {
        int a = random.Pick(20);
        while (rack.At(a) == null) a = (a + 1) % 20;
        int b = random.Pick(12);
        switch (random.Pick(10))
        {
            case 0 when a < 12 && rack.At(a) is { Kind: not Fork } chip:
                var board = (Chip?[])rack.Board.Clone();
                board[a] = chip with { Cross = !chip.Cross };
                return rack with { Board = board };
            case 1: return rack with { Track = 1 - rack.Track };
            case 2: case 3: return Insert(rack, a, b);
            case 4 when a < 12: return rack.Swap(a, 12 + random.Pick(8));
            default: return rack.Swap(a, b == a ? (b + 2) % 12 : b);
        }
    }

    static Layout Insert(Layout layout, int from, int at)
    {
        int free = -1;
        for (int j = at % 2; j < 12; j += 2)
            if ((j == from || layout.At(j) == null) && (free < 0 || Math.Abs(j - at) < Math.Abs(free - at))) free = j;
        if (free < 0 || free == at) return layout.Swap(from, at);
        var rack = layout.Swap(from, free);
        while (free != at)
        {
            int step = free + Math.Sign(at - free) * 2;
            rack = rack.Swap(free, step);
            free = step;
        }
        return rack;
    }

    static IEnumerable<Layout> Templates(Run g)
    {
        var owned = g.S.Rack.Board.Concat(g.S.Rack.Bench).OfType<Chip>().ToArray();
        for (int style = 0; style < 3; style++)
        {
            // Try the expensive guaranteed multiplier on one template only.
            // Follow its crossed signal with the rest of the chain.
            bool CrossJitter(Chip c) => style == 2 && c.Kind == Part.Dice &&
                (g.S.Mods & Mod.Overclock) != 0 && Catalog.JitterRoll(g.ShotSeed, c.JitterId) < 3;
            // A positive line, a parallel line and a polarity / storage line.
            int Rank(Chip c) => c.Kind switch
            {
                Vault or Delay when c.Memory > 0 => 0,
                Rectifier when style == 2 => 1,
                Lens => 2,
                Tap => 3,
                Bias or Coil => 4,
                Turbine => 5,
                Dynamo when style == 2 => 6,
                Gate or Gain => 7,
                Part.Dice when CrossJitter(c) || Catalog.JitterRoll(g.ShotSeed, c.JitterId) >= 2 => 8,
                Fork when style == 1 => 9,
                Fuse when style == 2 => 10,
                Vault or Delay => 11,
                Dynamo => 12,
                _ => 30
            };
            var parts = owned.OrderBy(Rank).ToList();
            Chip?[] board = new Chip?[12];
            int pos = 0;
            while (pos < 12 && parts.Count > 0 && Rank(parts[0]) < 30)
            {
                bool cross = CrossJitter(parts[0]);
                board[pos] = parts[0] with { Cross = cross };
                parts.RemoveAt(0);
                pos += 2;
                if (cross) pos ^= 1;
            }
            int fork = Array.FindIndex(board, c => c?.Kind == Fork);
            if (style == 1)
            {
                int k = fork < 0 ? 1 : fork + 3;
                foreach (var c in parts.OrderByDescending(c => c.Kind == Relay).ToArray())
                {
                    if (k >= 12) break;
                    board[k] = c with { Cross = false };
                    parts.Remove(c);
                    k += 2;
                }
            }
            // Never drop a part to make room for a template.
            for (int k = 11; k >= 0 && parts.Count > 8; k--)
                if (board[k] == null) { board[k] = parts[0]; parts.RemoveAt(0); }
            var bench = new Chip?[8];
            for (int i = 0; i < parts.Count; i++) bench[i] = parts[i];
            yield return new(board, bench, 0);
            // Feed both lanes into one paid chain. A crossed generator on B
            // supplies repeat costs before Twin's copy joins the main lane.
            if (style == 1)
            {
                var layout = new Layout(board, bench, 0);
                int generator = Enumerable.Range(0, 20).FirstOrDefault(i => layout.At(i)?.Kind == Dynamo, -1);
                if (generator >= 0)
                {
                    layout = layout.Swap(generator, 1);
                    layout.Board[1] = layout.Board[1]! with { Cross = true };
                    // Make room for both arrivals before the first paid part.
                    if (layout.Board[0] != null)
                    {
                        int spare = Enumerable.Range(1, 5).Select(i => i * 2).FirstOrDefault(i => layout.At(i) == null, 10);
                        for (int i = spare; i > 0; i -= 2) layout = layout.Swap(i, i - 2);
                    }
                    if (g.S.Hand.Any(c => c.Trait is Trait.Twin or Trait.Inverse)) yield return layout;
                    // A single can make its own second lane before convergence.
                    int splitter = Array.FindIndex(layout.Board, c => c?.Kind == Fork);
                    if (splitter >= 4 && splitter % 2 == 0)
                    {
                        for (int k = splitter; k > 0; k -= 2) layout = layout.Swap(k, k - 2);
                        layout = layout.Swap(1, 3);
                        yield return layout;
                    }
                }
            }
        }
    }

    static long Continuation(Run g, Decision action, Skill skill, ExpertTrial trial, ref int probes)
    {
        var s = g.S;
        var result = action.Shot;
        var pick = action.Input;
        List<Cell> hand = [];
        for (int i = 0; i < s.Hand.Count; i++)
        {
            if (i == pick.Lead && result.Kept != HeldCell.Lead) continue;
            if (i == pick.Partner && result.Kept != HeldCell.Partner) continue;
            hand.Add(s.Hand[i]);
        }
        if ((result.Kept != HeldCell.Lead || pick.Partner.HasValue) && s.Pile.Count > 0) hand.Add(s.Pile[0]);
        var rack = action.Rack.AfterShot(result);
        var load = g.Round.Load;
        // Project a legal lane swap only when the observed shot points to it.
        // Real play still searches from scratch after firing.
        bool reverse = load switch
        {
            TestLoad.Tax => result.NextBoss.Bank > 0 && result.NextBoss.Inlet == rack.Track,
            TestLoad.Inspector => result.NextBoss.Tracks is 1 or 2,
            TestLoad.PhaseShift => result.Events.Where(e => e.Kind == ActionKind.Output)
                .OrderByDescending(e => e.Points).FirstOrDefault() is { Points: > 0 } output &&
                output.Slot % 2 != s.Used % 2,
            _ => false
        };
        if (reverse && trial != ExpertTrial.LockWiring) rack = Mirror(rack);
        var alternatives = new List<Layout> { rack };
        int loaded = Array.FindIndex(rack.Board, c => c is { Kind: Vault or Delay, Memory: > 0 });
        if (loaded >= 0 && trial != ExpertTrial.LockWiring) alternatives.Add(Insert(rack, loaded, rack.Track));
        int? hot = g.Round.Load == TestLoad.Friction ?
            result.Events.Where(e => e.Kind == ActionKind.Hit).Select(e => (int?)e.Slot).FirstOrDefault() : null;
        int energy = s.Capacity + (s.Plans.Contains(Plan.Flywheel) ? Math.Min(4, result.Energy) : 0)
                   - (g.Round.Load == TestLoad.Sag && result.Energy != 0 ? 2 : 0);
        var plans = s.Plans.ToArray();
        var cores = g.Cores;
        var nextInputs = Inputs(hand).Where(p => trial != ExpertTrial.Singles || p.Partner == null).ToArray();
        int samples = skill == Skill.Expert && rack.Board.Any(c => c?.Kind == Part.Dice) ? 3 : 1;
        long total = 0;
        for (uint sample = 0; sample < samples; sample++)
        {
            long best = 0;
            foreach (var layout in alternatives)
                foreach (var input in nextInputs)
                {
                    bool bypass = load == TestLoad.Limiter && (result.Outputs == 1 && result.Energy >= 5 || pick.Partner.HasValue != input.Partner.HasValue);
                    var next = new Shot(layout.Board, hand[input.Lead], layout.Track, energy, 1234 + sample, plans, load,
                        input.Partner is int i ? hand[i] : null, cores, s.Cells.Count, hot, bypass, NeedMultiple: result.Outputs == 1,
                        Mods: s.Mods, BossState: result.NextBoss, ShotIndex: s.Used + 1,
                        Quota: g.Round.Quota, RoundPoints: s.Points + result.Score);
                    probes++;
                    best = Math.Max(best, Engine.Run(next).Score);
                }
            total += best;
        }
        return total / samples;
    }
}
