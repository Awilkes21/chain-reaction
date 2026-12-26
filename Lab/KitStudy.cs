using Circuit;

// All arms use Expert's ordinary shopping, routing and tactical search.
// Hardware pays for the same offered kit, then suppresses its passive rule.
internal static class KitStudy
{
    internal enum Arm { Expert, Hardware, Active }
    internal sealed record Sample(Trial Trial, Mod Offered, Mod Bought, Dictionary<Mod, int> Triggers, int Outputs);
    private sealed record Match(Sample Expert, Sample Hardware, Sample Active, Dictionary<Mod, Sample> Without);

    internal static Mod BuyOffered(Run g, IReadOnlyList<Mod> options)
    {
        if (options.Count == 0 || g.S.Cash < Kits.Price || !g.S.Rack.Bench.Contains(null)) return Mod.None;
        // One independent draw per window. A retry never consumes game RNG.
        uint offset = g.S.Index < Kits.SecondBatch ? 0x7fd38425u : 0xdc5836a9u;
        var dice = new Dice(g.S.Seed ^ offset);
        var mod = options[dice.Pick(options.Count)];
        if (!g.Install(mod)) throw new InvalidOperationException(g.Error);
        return mod;
    }

    internal static Sample Play(uint seed, Difficulty difficulty, Arm arm, Mod suppress = Mod.None)
    {
        var game = new Run(seed, difficulty);
        var study = new Study("expert");
        study.Begin();
        Mod offered = Mod.None, bought = Mod.None;
        var triggers = new Dictionary<Mod, int>();
        int outputs = 0;
        bool[] purchased = new bool[2];
        Pilot.Finish(game, Skill.Expert, study, (g, shot) =>
        {
            outputs += shot.Outputs;
            foreach (var e in shot.Events)
                if (e.Kind == ActionKind.Mod) triggers[e.Mod] = triggers.GetValueOrDefault(e.Mod) + 1;

            // The clearing shot has paid out, and Supply.Visit hasn't spent anything yet.
            if (!g.Shopping || arm == Arm.Expert) return;
            int window = g.S.Index < Kits.SecondBatch ? 0 : 1;
            if (purchased[window]) return;
            var options = g.KitOffers;
            foreach (var kit in options) offered |= kit;
            var mod = BuyOffered(g, options);
            if (mod == Mod.None) return;
            bought |= mod;
            purchased[window] = true;
            if (arm == Arm.Hardware || mod == suppress) g.S.Mods &= ~mod;
        });
        return new(Trial.From(game), offered, bought, triggers, outputs);
    }

    public static void Compare(int count, uint start, Difficulty difficulty)
    {
        if (count > 50_000)
        {
            Console.Error.WriteLine("Use up to 50,000 paired seeds.");
            Environment.ExitCode = 2;
            return;
        }
        var runs = new Match[count];
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount) }, i =>
        {
            uint seed = start + (uint)i;
            var active = Play(seed, difficulty, Arm.Active);
            // Remove one rule at a time. Keep its hardware, price and the other rule.
            var without = Kits.All.Keys.Where(m => (active.Bought & m) != 0)
                .ToDictionary(m => m, m => Play(seed, difficulty, Arm.Active, m));
            runs[i] = new(Play(seed, difficulty, Arm.Expert), Play(seed, difficulty, Arm.Hardware), active, without);
        });
        Console.WriteLine($"Expert kits on {difficulty}, seeds {start}+{count}. Random offered ${Kits.Price} kit at the first affordable shop per window.");
        Console.WriteLine("Hardware pays the same price and keeps the part with the rule disabled.");
        static string Summary(IEnumerable<Sample> samples)
        {
            var group = samples.ToArray();
            int shots = group.Sum(x => x.Trial.Shots);
            return $"wins={group.Count(x => x.Trial.Won)}/{group.Length} " +
                $"linked={100d * group.Sum(x => x.Trial.Links) / shots:F1}% outputs/shot={group.Sum(x => x.Outputs) / (double)shots:F2} " +
                $"median peak={group.Select(x => x.Trial.Peak).Order().ElementAt(group.Length / 2)}";
        }
        static string Changes(Match[] pairs, Func<Match, Sample> control)
        {
            int gains = pairs.Count(p => p.Active.Trial.Won && !control(p).Trial.Won);
            int losses = pairs.Count(p => !p.Active.Trial.Won && control(p).Trial.Won);
            return $"gains={gains} losses={losses}";
        }
        Console.WriteLine($"Expert   {Summary(runs.Select(p => p.Expert))}");
        Console.WriteLine($"Hardware {Summary(runs.Select(p => p.Hardware))}");
        Console.WriteLine($"Active   {Summary(runs.Select(p => p.Active))}");
        Console.WriteLine($"Active vs Expert {Changes(runs, p => p.Expert)}. Active vs Hardware {Changes(runs, p => p.Hardware)}.");
        Console.WriteLine($"Active runs offered={runs.Count(p => p.Active.Offered != Mod.None)} bought={runs.Count(p => p.Active.Bought != Mod.None)} " +
            $"triggered={runs.Count(p => p.Active.Triggers.Count != 0)} events={runs.Sum(p => p.Active.Triggers.Values.Sum())} " +
            $"different purchases vs Hardware={runs.Count(p => p.Active.Bought != p.Hardware.Bought)}");
        Console.WriteLine("Per kit, Without disables only that rule. Compare runs buying the same kits. Later decisions can change.");
        foreach (var (mod, kit) in Kits.All)
        {
            var buyers = runs.Where(p => (p.Active.Bought & mod) != 0).ToArray();
            var paired = buyers.Where(p => p.Active.Bought == p.Without[mod].Bought).ToArray();
            int offered = runs.Count(p => (p.Active.Offered & mod) != 0);
            Console.WriteLine($"{kit.Name} ({Catalog.Parts[kit.Part].Name}) offered={offered} bought={buyers.Length} " +
                $"triggered={buyers.Count(p => p.Active.Triggers.ContainsKey(mod))} events={buyers.Sum(p => p.Active.Triggers.GetValueOrDefault(mod))}");
            if (paired.Length == 0) continue;
            Console.WriteLine($"  Active   {Summary(paired.Select(p => p.Active))} {Changes(paired, p => p.Without[mod])}");
            Console.WriteLine($"  Without  {Summary(paired.Select(p => p.Without[mod]))}");
        }
    }
}
