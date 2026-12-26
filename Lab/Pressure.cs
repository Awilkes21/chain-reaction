using Circuit;

internal static class Pressure
{
    internal static readonly string[] Profiles = ["rookie", "standard", "deep", "adaptive", "builder", "planner", "expert"];
    // Rows are written in seed order, regardless of the worker that finishes first.
    internal readonly record struct RoundData(int Shots, bool Clear, bool Order, long First, int Quota, int Cash,
        TestLoad Boss, bool Adapted, bool Eligible = false);
    internal sealed record Sample(RoundData[] Rounds, bool Win, long Peak);

    internal static Sample Play(uint seed, string profile, Difficulty mode, Weights? champion = null,
        ContextModel? context = null, ReinforcedModel? reinforced = null)
    {
        var game = new Run(seed, mode);
        var study = new Study(profile, champion, context, reinforced);
        study.Begin();
        RoundData[] rows = new RoundData[Run.Rounds.Length];
        // Preserve assignments even for runs eliminated before reaching a boss.
        foreach (var site in game.Grid.Stations.Where(site => site.Site == Site.Boss))
            rows[site.Index] = rows[site.Index] with { Boss = site.Round.Load };
        Result? previous = null;
        var end = Simulation.Play(seed, "bench", false, (g, shot) =>
        {
            var s = g.S;
            var prior = rows[s.Index];
            bool? signal = BossStudy.Response(g.Round.Load, s.Used, s.Used == 1 ? null : previous, shot);
            rows[s.Index] = new(s.Used, g.Shopping || s.Phase == Phase.Won, s.Filled,
                s.Used == 1 ? shot.Score : prior.First, g.Round.Quota, s.Cash, g.Round.Load,
                prior.Adapted || signal == true, prior.Eligible || signal.HasValue);
            previous = shot;
        }, study, game);
        if (end.Playing || end.Shopping || end.S.Fired != rows.Sum(x => x.Shots)) throw new InvalidOperationException("Incomplete trial");
        return new(rows, end.S.Phase == Phase.Won, end.S.Best);
    }

    public static void Compare(int n, uint start, string[] names, Weights? champion = null,
        ContextModel? context = null, ReinforcedModel? reinforced = null)
    {
        context = reinforced?.Parent ?? context;
        if (n > 50_000 || names.Any(k => !Study.Policies.Contains(k) && !Study.Players.Contains(k)) ||
            reinforced == null && names.Contains("reinforced") ||
            context == null && (names.Contains("contextual") || champion == null && names.Contains("evolved")))
        {
            Console.Error.WriteLine("Use up to 50,000 paired seeds with named study profiles.");
            Environment.ExitCode = 2;
            return;
        }
        if (names.Length == 0) names = Profiles;
        foreach (var name in names)
        {
            Sample[]? baseline = null;
            foreach (var mode in Enum.GetValues<Difficulty>())
            {
                var trials = new Sample[n];
                Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(Environment.ProcessorCount, 4) },
                    i => trials[i] = Play(start + (uint)i, name, mode, champion, context, reinforced));
                baseline ??= trials;
                int losses = 0, gains = 0;
                for (int i = 0; i < n; i++)
                {
                    var old = baseline[i];
                    var updated = trials[i];
                    for (int j = 0; j < 3; j++)
                        if (old.Rounds[j] != updated.Rounds[j]) throw new InvalidOperationException($"Changed opening on {start + i}, R{j + 1}");
                    if (old.Win && !updated.Win) losses++;
                    if (!old.Win && updated.Win) gains++;
                }
                int won = trials.Count(x => x.Win);
                var peaks = trials.Select(t => t.Peak).Order().ToArray();
                Console.WriteLine($"{name} {mode} {start}+{n} wins={won} gains={gains} losses={losses} peak={peaks[n / 10]}/{peaks[n / 2]}/{peaks[9 * n / 10]}");
                for (int j = 0; j < Run.Rounds.Length; j++)
                {
                    var entrants = trials.Select(t => t.Rounds[j]).Where(r => r.Shots > 0).ToArray();
                    var first = entrants.Select(r => (double)r.First / r.Quota).Order().ToArray();
                    int m = entrants.Length;
                    string ratios = m == 0 ? "-" : $"{first[m / 10]:0.00}/{first[m / 2]:0.00}/{first[m * 9 / 10]:0.00}";
                    Console.WriteLine($" R{j + 1} n={m} fail={entrants.Count(r => !r.Clear)} one={entrants.Count(r => r.Shots == 1 && r.Clear)} orders={entrants.Count(r => r.Order && r.Clear)} first={ratios} cash={entrants.Where(r => r.Clear).Select(r => r.Cash).DefaultIfEmpty().Average():0.00}");
                    if (j is 2 or 5 or 8)
                        foreach (var group in entrants.GroupBy(r => r.Boss).OrderBy(b => b.Key))
                            Console.WriteLine($" {group.Key} n={group.Count()} fail={group.Count(r => !r.Clear)} one={group.Count(r => r.Shots == 1 && r.Clear)} adapted={group.Count(r => r.Adapted)}/{group.Count(r => r.Eligible)}");
                }
            }
        }
    }
}
