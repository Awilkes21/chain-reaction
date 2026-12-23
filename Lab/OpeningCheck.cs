using Circuit;
using static Circuit.Part;
internal static class OpeningCheck
{
    internal sealed record Accuracy(int Optimal, int Clears, long LostPoints);
    // Compute the optimum for each legal feed once. All five-cell subsets then
    // share those results. An unused or unpowered Fork counts as no split.
    internal static Dictionary<Skill, Accuracy> Evaluate(TextWriter? output = null)
    {
        var deck = Deck.Starter();
        var layout = Layout.Starter();
        var parts = layout.Board.Concat(layout.Bench).OfType<Chip>().ToArray();
        var board = new Chip?[Engine.Slots];
        List<(int Mask, Cell Lead, Cell? Partner)> feeds = [];
        for (int i = 0; i < deck.Count; i++)
        {
            feeds.Add((1 << i, deck[i], null));
            for (int j = 0; j < deck.Count; j++)
                if (i != j && deck[i].LinksWith(deck[j]))
                    feeds.Add(((1 << i) | (1 << j), deck[i], deck[j]));
        }
        long[,] best = new long[feeds.Count, 2];
        int layouts = 0;
        void Place(int index, int columns)
        {
            if (index < parts.Length)
            {
                Place(index + 1, columns); // Leave this chip on the bench.
                var chip = parts[index];
                for (int slot = 0; slot < Math.Min(Engine.Slots, parts.Length * 2); slot++)
                {
                    if (board[slot] != null) continue;
                    int occupied = columns | (1 << (slot / 2));
                    board[slot] = chip;
                    Place(index + 1, occupied);
                    if (chip.Kind != Fork)
                    {
                        board[slot] = chip with { Cross = true };
                        Place(index + 1, occupied);
                    }
                    board[slot] = null;
                }
                return;
            }
            // Compress empty columns. Moving every later socket left preserves arrival order.
            if ((columns & (columns + 1)) != 0) return;
            layouts++;
            for (int i = 0; i < feeds.Count; i++)
                for (int lane = 0; lane < 2; lane++)
                {
                    var (_, lead, partner) = feeds[i];
                    var shot = Engine.Run(new(board, lead, Track: lane, Partner: partner));
                    int split = shot.Events.Any(e => e.Kind == ActionKind.Hit && e.Part == Fork) ? 1 : 0;
                    best[i, split] = Math.Max(best[i, split], shot.Score);
                }
        }
        Place(0, 0);
        var quality = Enum.GetValues<Skill>().ToDictionary(x => x, _ => (best: 0, clears: 0, loss: 0L));
        int hands = 0, possibleClears = 0, splitWins = 0, otherWins = 0, splitClears = 0, otherClears = 0;
        for (int mask = 0; mask < (1 << deck.Count); mask++)
        {
            if (System.Numerics.BitOperations.PopCount((uint)mask) != Run.HandSize) continue;
            hands++;
            var legal = Enumerable.Range(0, feeds.Count).Where(i => (feeds[i].Mask & mask) == feeds[i].Mask);
            var other = legal.Max(i => best[i, 0]);
            var split = legal.Max(i => best[i, 1]);
            if (Math.Max(split, other) >= Run.Rounds[0].Quota) possibleClears++;
            if (split > other) splitWins++;
            if (other > split) otherWins++;
            if (split >= Run.Rounds[0].Quota) splitClears++;
            if (other >= Run.Rounds[0].Quota) otherClears++;
            var game = new Run((uint)mask);
            game.S.Hand = deck.Where((_, i) => (mask & (1 << i)) != 0).ToList();
            game.S.Pile = deck.Where((_, i) => (mask & (1 << i)) == 0).ToList();
            foreach (var level in Enum.GetValues<Skill>())
            {
                var shot = Tactics.Choose(game, level, scoreOnly: true);
                long loss = Math.Max(other, split) - shot.Shot.Score;
                if (loss < 0) throw new InvalidOperationException("Opening exceeded enumerated optimum.");
                var q = quality[level];
                quality[level] = (q.best + (loss == 0 ? 1 : 0), q.clears + (shot.Shot.Score >= game.Round.Quota ? 1 : 0), q.loss + loss);
            }
        }
        output?.WriteLine($"{layouts} layouts, {hands} hands. Fork scores higher {splitWins}, lower {otherWins}, tied {hands - splitWins - otherWins}. One-shot clears with Fork {splitClears}, without {otherClears}.");
        foreach (var (level, q) in quality)
            output?.WriteLine($"{level} score-only without redraw: optimal {q.best}/{hands}, clears {q.clears}/{possibleClears}, mean regret {q.loss / (double)hands:0.00}.");

        return quality.ToDictionary(k => k.Key, k => new Accuracy(k.Value.best, k.Value.clears, k.Value.loss));
    }
}
