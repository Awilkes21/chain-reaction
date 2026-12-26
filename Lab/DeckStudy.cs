using Circuit;

// The only intervention is one optional press decision. Specializations spend first.
// Adaptive uses unspent cash after Expert shops. All keep the same board search.
internal static class DeckStudy
{
    internal enum Policy { Expert, Compact, Links, Rare, Adaptive }
    internal readonly record struct Choice(Press Operation, int Index, int Donor = -1);
    internal sealed record Sample(Trial Trial, int Shops, int RareOffers, int Spent, int FinalPairs,
        int MarkedShots, int FusedShots, int[] Purchases, int[] Triggers);
    private static readonly Press[] Operations = Enum.GetValues<Press>();
    private static readonly Etch[] Etches = Enum.GetValues<Etch>();

    // Exact five-cell hands for typical decks. Bound the large-deck case with
    // a common set of synthetic hands, independent of the run and draw pile.
    private static int[] Hands(int count)
    {
        var masks = new List<int>();
        if (count <= 12)
        {
            for (int mask = 1; mask < 1 << count; mask++)
                if (System.Numerics.BitOperations.PopCount((uint)mask) == Run.HandSize) masks.Add(mask);
        }
        else
        {
            var dice = new Dice(0x35dc018au);
            var deck = Enumerable.Range(0, count).ToArray();
            for (int sample = 0; sample < 512; sample++)
            {
                dice.Shuffle(deck);
                int mask = 0;
                for (int i = 0; i < Run.HandSize; i++) mask |= 1 << deck[i];
                masks.Add(mask);
            }
        }
        return masks.ToArray();
    }

    internal sealed class HandEstimate(Run game)
    {
        private readonly Dictionary<(Feed, int), long> scores = new();
        private readonly Dictionary<int, int[]> hands = new();

        public double Value(IReadOnlyList<Cell> deck, int? primed = null)
        {
            int n = deck.Count;
            if (!hands.TryGetValue(n, out var draws)) hands[n] = draws = Hands(n);
            long Probe(Cell lead, Cell? partner = null)
            {
                var key = (new Feed(lead, partner), n);
                if (!scores.TryGetValue(key, out var score))
                    scores[key] = score = game.TestCell(lead, partner: partner, deckSize: n).Score;
                return score;
            }
            // A link needs both physical cards. Try both lead orders, including
            // polarity and the cost of feeding them through this particular rack.
            var inputs = new List<(int Mask, double Value)>();
            for (int i = 0; i < n; i++)
            {
                inputs.Add((1 << i, Math.Log2(1 + Probe(deck[i]))));
                for (int j = 0; j < i; j++)
                {
                    if (!deck[i].LinksWith(deck[j])) continue;
                    long pair = Math.Max(Probe(deck[i], deck[j]), Probe(deck[j], deck[i]));
                    inputs.Add(((1 << i) | (1 << j), Math.Log2(1 + pair)));
                }
            }
            inputs.Sort((a, b) => b.Value.CompareTo(a.Value));
            double total = 0;
            int handsSeen = 0;
            foreach (int draw in draws)
            {
                if (primed is int pin && (draw & (1 << pin)) == 0) continue;
                handsSeen++;
                foreach (var input in inputs)
                    if ((draw & input.Mask) == input.Mask)
                    {
                        total += input.Value;
                        break;
                    }
            }
            return total / handsSeen;
        }
    }

    // The clearing layout can miss synergies available after rewiring. Credit
    // half a doubling for a rare that fits both the hardware and the link pool.
    private static double RarePotential(Run game, PressPreview change)
    {
        var s = game.S;
        bool Has(Part part) => s.Rack.Board.Any(c => c?.Kind == part) || s.Rack.Bench.Any(c => c?.Kind == part);
        var rare = change.Cells[change.Selected];
        if (Deck.Links(s.Cells, rare) == 0) return 0;
        bool supported = rare.Etch switch
        {
            Etch.Ghost => Has(Part.Relay) || s.Plans.Contains(Plan.Aftershock),
            Etch.Surge => Has(Part.Turbine) || Has(Part.Lens) || Has(Part.Vault),
            Etch.Drain => Has(Part.Dynamo) && (s.Plans.Contains(Plan.Echo) || game.Cores.HasFlag(Core.Flyback)),
            _ => false
        };
        return supported ? 0.5 * Run.HandSize / change.Cells.Count : 0;
    }

    internal static Choice? Choose(Run g, Policy policy)
    {
        if (policy == Policy.Expert || !g.Shopping || g.S.PressUsed) return null;
        if (policy == Policy.Rare)
            return g.PreviewPress(Press.Rare, 0).Allowed ? new Choice(Press.Rare, 0) : null;

        var deck = g.S.Cells;
        if (policy == Policy.Adaptive && g.S.Index < 2) return null;
        var estimate = policy == Policy.Adaptive ? new HandEstimate(g) : null;
        // Probe a cell at most once per resulting deck size. Thin Film makes
        // the same input worth a different amount after a trim or a split.
        var scores = new Dictionary<(Cell, int), long>();
        double Quality(IReadOnlyList<Cell> cards, int? primed = null)
        {
            if (estimate != null) return estimate.Value(cards, primed);
            long peak = 0;
            double total = 0;
            foreach (var cell in cards)
            {
                var key = (cell, cards.Count);
                if (!scores.TryGetValue(key, out long value))
                    scores[key] = value = g.TestCell(cell, deckSize: cards.Count).Score;
                peak = Math.Max(peak, value);
                total += value;
            }
            // Blend reliable single-cell production and upside. Use expected
            // links in a random five-cell hand so bigger decks have no free edge.
            double power = Math.Log2(1 + 0.6 * total / cards.Count + 0.4 * peak);
            double links = Deck.Pairs(cards) * Run.HandSize * (Run.HandSize - 1d) / (cards.Count * (cards.Count - 1));
            return policy == Policy.Links ? links + 0.25 * power : power;
        }

        // Compact intentionally removes a cell whenever legal. Other policies
        // can pass if the estimated gain does not justify giving up shop cash.
        double high = policy == Policy.Compact ? double.NegativeInfinity : Quality(deck, g.S.Primed);
        if (policy == Policy.Adaptive) high += g.S.Index < 5 ? 0.16 : 0.06;
        Choice? best = null;
        void Consider(Press operation, int index, int donor = -1)
        {
            var option = g.PreviewPress(operation, index, donor);
            if (!option.Allowed) return;
            if (policy == Policy.Adaptive && option.Cells.Count < 7 && option.Cells.Count < deck.Count) return;
            double cost = policy == Policy.Adaptive && g.S.Index < 5 ? 0.16 : 0.05;
            double score = Quality(option.Cells, option.Primed) - cost * option.Cost;
            if (operation == Press.Rare) score += RarePotential(g, option);
            if (score <= high) return;
            high = score;
            best = new(operation, index, donor);
        }
        if (policy == Policy.Adaptive) Consider(Press.Rare, 0);
        for (int i = 0; i < deck.Count; i++)
        {
            if (policy != Policy.Links)
            {
                Consider(Press.Trim, i);
                for (int j = 0; j < deck.Count; j++)
                    if (i != j) Consider(Press.Fuse, i, j);
            }
            if (policy != Policy.Compact)
            {
                Consider(Press.Jumper, i);
                Consider(Press.Buffer, i);
                Consider(Press.Split, i);
            }
        }
        return best;
    }

    internal static Sample Play(uint seed, Difficulty difficulty, Policy policy)
    {
        var study = new Study("expert");
        study.Begin();
        int shops = 0, rare = 0, spent = 0, marked = 0, fused = 0;
        int[] purchases = new int[Operations.Length], triggers = new int[Etches.Length];
        var game = Pilot.Finish(new Run(seed, difficulty), Skill.Expert, study, (g, shot) =>
        {
            bool usedMark = false;
            foreach (var e in shot.Events)
            {
                if (e.Kind is ActionKind.Input or ActionKind.Link && e.Cell is Cell c &&
                    (c.Etch != Etch.None || c.Bond.HasValue)) usedMark = true;
                if (e.Kind == ActionKind.Etch) triggers[(int)e.Etch]++;
                if (e.Kind == ActionKind.Fusion) fused++;
            }
            if (usedMark) marked++;
            if (!g.Shopping) return;
            shops++;
            if (g.RareCell != null) rare++;
            if (policy != Policy.Adaptive) Buy(g);
        }, afterShopping: policy == Policy.Adaptive ? Buy : null);
        void Buy(Run g)
        {
            if (Choose(g, policy) is not Choice choice) return;
            int before = g.S.Cash;
            if (!g.ApplyPress(choice.Operation, choice.Index, choice.Donor))
                throw new InvalidOperationException(g.Error);
            spent += before - g.S.Cash;
            purchases[(int)choice.Operation]++;
        }
        return new(Trial.From(game), shops, rare, spent, Deck.Pairs(game.S.Cells), marked, fused, purchases, triggers);
    }

    public static void Compare(int count, uint start, Difficulty difficulty)
    {
        if (count > 50_000)
        {
            Console.Error.WriteLine("Use up to 50,000 paired seeds.");
            Environment.ExitCode = 2;
            return;
        }
        Console.WriteLine($"Workshop on {difficulty}, seeds {start}+{count}. One press per shop. Gains and losses vs Expert.");
        Console.WriteLine("Compact trims or fuses. Links favors compatible hands. Rare takes milestone cells. Adaptive acts after Expert buys supplies.");
        var baseline = new bool[count];
        foreach (var policy in Enum.GetValues<Policy>())
        {
            var runs = new Sample[count];
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount) },
                i => runs[i] = Play(start + (uint)i, difficulty, policy));
            int gains = 0, losses = 0;
            for (int i = 0; i < count; i++)
            {
                bool won = runs[i].Trial.Won;
                if (policy == Policy.Expert) baseline[i] = won;
                if (won && !baseline[i]) gains++;
                if (!won && baseline[i]) losses++;
            }
            int shots = runs.Sum(r => r.Trial.Shots);
            Console.WriteLine($"{policy} wins={runs.Count(r => r.Trial.Won)}/{count} gains={gains} losses={losses} " +
                $"deck={runs.Average(r => r.Trial.DeckSize):F2} pairs={runs.Average(r => r.FinalPairs):F2} " +
                $"linked={100d * runs.Sum(r => r.Trial.Links) / shots:F1}% median peak={runs.Select(r => r.Trial.Peak).Order().ElementAt(count / 2)}");
            Console.WriteLine($"  presses={runs.Sum(r => r.Purchases.Sum())}/{runs.Sum(r => r.Shops)} rare offers={runs.Sum(r => r.RareOffers)} " +
                $"spent/run=${runs.Average(r => r.Spent):F2} " +
                string.Join(" ", Operations.Select(p => $"{p}={runs.Sum(r => r.Purchases[(int)p])}")));
            Console.WriteLine($"  marked shots={runs.Sum(r => r.MarkedShots)}/{shots} fused={runs.Sum(r => r.FusedShots)} triggers " +
                string.Join(" ", Etches.Where(e => e != Etch.None).Select(e => $"{e}={runs.Sum(r => r.Triggers[(int)e])}")));
        }
    }
}
