using Circuit;

internal static class WiringStudy
{
    internal sealed record Branch(Trial Trial, Core Core, Site? Service, int ActiveShots, int Shots);
    internal sealed record Match(Trial Expert, Trial Adaptive, Core Picks, Core Offered, Station Target,
        Branch? Ordinary, Branch? Wired);

    // Select one of the six station positions before playing. Never substitute
    // an earlier station if the bot fails before its assigned choice.
    internal static Match Play(uint seed, Difficulty difficulty, bool kits = false)
    {
        void VisitKits(Run g, Result _)
        {
            if (kits && g.Shopping) KitStudy.BuyOffered(g, g.KitOffers);
        }
        var game = new Run(seed, difficulty);
        int slot = new Dice(seed ^ 0x53b97de1u).Pick(6);
        var target = game.Grid.At(slot < 3 ? 3 : 6, slot % 3)!;
        string? snapshot = null;
        Core offered = Core.None;
        (Station, bool) Observe(Run g, Station preferred)
        {
            foreach (var exit in g.NextSites) offered |= exit.Core;
            if (preferred.Index == target.Index) snapshot = Saves.Encode(g);
            return (preferred, false);
        }
        Pilot.Finish(game, Skill.Expert, Expert(), VisitKits, wiring: Observe);
        var adaptive = Pilot.Finish(new Run(seed, difficulty), Skill.Expert, Expert(), VisitKits, wiring: Choose);

        // Both branches start immediately after the same Expert shopping visit.
        // The later service and all subsequent decisions use ordinary Expert.
        Branch? Continue(bool hardwire)
        {
            if (snapshot == null) return null;
            var branch = Saves.Decode(snapshot);
            if (!branch.Next(target.Lane, hardwire)) throw new InvalidOperationException(branch.Error);
            var core = branch.CoreAt(branch.Current);
            int active = 0, shots = 0;
            Pilot.Finish(branch, Skill.Expert, Expert(), (g, shot) =>
            {
                VisitKits(g, shot);
                shots++;
                if (shot.Events.Any(e => e.Kind == ActionKind.Core && e.Module == core)) active++;
            });
            int next = target.Index + 1;
            Site? service = branch.S.Path.Count > next ? branch.Grid.At(next, branch.S.Path[next])!.Site : null;
            return new(Trial.From(branch), core, service, active, shots);
        }
        return new(Trial.From(game), Trial.From(adaptive), adaptive.Cores, offered, target, Continue(false), Continue(true));
    }

    private static Study Expert()
    {
        var study = new Study("expert");
        study.Begin();
        return study;
    }

    // Score both configurations of every offered station. Only the public deck,
    // inventory, map and just-completed round enter this exploratory heuristic.
    internal static (Station Target, bool Hardwire) Choose(Run g, Station preferred)
    {
        var s = g.S;
        var parts = s.Rack.Board.Concat(s.Rack.Bench).OfType<Chip>().Select(c => c.Kind).ToHashSet();
        int small = s.Cells.Count(c => Math.Abs(c.Value) <= 5);
        int inverse = s.Cells.Count(c => c.Trait == Trait.Inverse);
        int pairs = Deck.Pairs(s.Cells);
        // Latch benefits most when one strong lead has several partners.
        int partners = s.Cells.Select((c, i) => Math.Abs(c.Value) >= 7 ? Deck.Links(s.Cells, c, i) : 0).Max();
        bool copies = parts.Contains(Part.Relay) || s.Plans.Contains(Plan.Aftershock);
        bool stacked = s.Plans.Contains(Plan.Echo) || g.Cores.HasFlag(Core.Tandem);
        int Fit(Core core) => core switch
        {
            Core.ThinFilm => 4 * Deck.ThinBonus(s.Cells.Count),
            Core.Tandem => Math.Min(9, 3 * small) + (small > 0 && copies ? 3 : 0),
            Core.Coupler => Math.Min(14, 4 + pairs),
            Core.Latch => Math.Min(15, pairs + 2 * partners) - (s.Plans.Contains(Plan.Return) ? 5 : 0),
            Core.Mirror => Math.Min(15, inverse * 7),
            Core.Polarizer => Math.Min(16, (inverse + (g.PolarizerTarget >= 0 ? 1 : 0)) * 5 +
                s.Cells.Where(c => c.Trait is Trait.Inverse or Trait.Plain).Select(c => Math.Abs(c.Value)).DefaultIfEmpty().Max()),
            Core.Crossover => parts.Contains(Part.Relay) ? 15 : 10,
            Core.Bridge => 8 + (copies ? 4 : 0) + (parts.Contains(Part.Bus) ? 3 : 0),
            Core.Flyback => s.Capacity < 9 ? 12 : 9,
            Core.Exciter => !parts.Contains(Part.Dynamo) ? 0 : parts.Contains(Part.Turbine) ? 16 : 11,
            Core.WarmStart => s.Used > 1 && !stacked ? 12 : 9,
            Core.Cascade => stacked ? 16 : s.Cells.Any(c => c.Trait == Trait.Twin) ? 14 : 6,
            _ => throw new ArgumentOutOfRangeException(nameof(core))
        };
        int KitFit(Core core) => core switch
        {
            Core.Latch when s.Mods.HasFlag(Mod.Resonance) && pairs > 0 => 3,
            Core.Bridge when s.Mods.HasFlag(Mod.Compressor) || s.Mods.HasFlag(Mod.Sideband) => 3,
            Core.Tandem when small > 0 && s.Mods.HasFlag(Mod.Sideband) => 3,
            Core.ThinFilm when s.Mods.HasFlag(Mod.Reflow) => 2,
            Core.Exciter when s.Mods.HasFlag(Mod.Overclock) && parts.Contains(Part.Dynamo) => 2,
            Core.Cascade when s.Mods.HasFlag(Mod.Short) => 2,
            _ => 0
        };
        int ServiceValue(Station exit) => exit.Site switch
        {
            Site.Archive => 10,
            Site.Reclaimer => s.Cells.Count > 10 || g.Cores.HasFlag(Core.ThinFilm) ? 11 : 7,
            Site.Overload => s.Used == 1 && s.Points * 2 >= 3 * g.Round.Quota ? 13 : 0,
            _ => throw new ArgumentOutOfRangeException(nameof(exit))
        };
        var choices = from station in g.NextSites
                      from hardwire in new[] { false, true }
                      let core = hardwire ? station.Core.Alternate() : station.Core
                      let score = 3 * (Fit(core) + KitFit(core)) + g.Grid.Exits(station, hardwire).Max(ServiceValue)
                      orderby score descending, station == preferred && !hardwire descending
                      select (station, hardwire);
        return choices.First();
    }

    public static void Compare(int count, uint start, Difficulty difficulty, bool kits = false)
    {
        if (count > 50_000)
        {
            Console.Error.WriteLine("Use up to 50,000 paired seeds.");
            Environment.ExitCode = 2;
            return;
        }
        var rows = new Match[count];
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount) },
            i => rows[i] = Play(start + (uint)i, difficulty, kits));

        static string Summary(IEnumerable<Trial> samples)
        {
            var runs = samples.ToArray();
            return $"wins={runs.Count(t => t.Won)}/{runs.Length} linked={100d * runs.Sum(t => t.Links) / runs.Sum(t => t.Shots):F1}% " +
                $"median peak={runs.Select(t => t.Peak).Order().ElementAt(runs.Length / 2)}";
        }
        static string Changes(IEnumerable<(Trial Before, Trial After)> pairs)
        {
            int gains = 0, losses = 0;
            foreach (var (before, after) in pairs)
            {
                if (!before.Won && after.Won) gains++;
                if (before.Won && !after.Won) losses++;
            }
            return $"gains={gains} losses={losses}";
        }
        static string Detail(Branch[] runs)
        {
            var routes = runs.GroupBy(r => r.Service).OrderBy(g => g.Key)
                .Select(g => $"{g.Key?.ToString() ?? "unreached"}={g.Count()}");
            return $"{Summary(runs.Select(r => r.Trial))} triggered={runs.Count(r => r.ActiveShots > 0)}/{runs.Length} " +
                $"active shots={100d * runs.Sum(r => r.ActiveShots) / runs.Sum(r => r.Shots):F1}% {string.Join(" ", routes)}";
        }
        Console.WriteLine($"Core wiring on {difficulty}, seeds {start}+{count}. Full-run link rates and peaks.");
        if (kits) Console.WriteLine("All runs sample offered kits under the same purchase policy as Lab kits.");
        Console.WriteLine($"Expert   {Summary(rows.Select(p => p.Expert))}");
        Console.WriteLine($"Adaptive {Summary(rows.Select(p => p.Adaptive))} vs Expert {Changes(rows.Select(p => (p.Expert, p.Adaptive)))}");
        Console.WriteLine("Adaptive picks " + string.Join(" ", Enum.GetValues<Core>().Where(c => c != Core.None)
            .Select(c => $"{c}={rows.Count(p => (p.Picks & c) != 0)}")));
        var reached = rows.Where(p => p.Wired != null).ToArray();
        Console.WriteLine($"Assigned one random station per seed. Reached {reached.Length}/{count}. Hardwiring changes both rule and service.");
        if (reached.Length > 0)
        {
            Console.WriteLine($"Ordinary {Summary(reached.Select(p => p.Ordinary!.Trial))}");
            Console.WriteLine($"Wired    {Summary(reached.Select(p => p.Wired!.Trial))} " +
                $"vs ordinary {Changes(reached.Select(p => (p.Ordinary!.Trial, p.Wired!.Trial)))} " +
                $"vs Expert {Changes(reached.Select(p => (p.Expert, p.Wired!.Trial)))}");
        }
        Console.WriteLine("Offers count Expert runs reaching that core. Active shots count triggers from installation onward, once per shot.");
        foreach (var core in Enum.GetValues<Core>().Where(c => (c & CoreInfo.Standard) != 0))
        {
            var pairs = reached.Where(p => p.Target.Core == core).ToArray();
            Console.WriteLine($"{core} / {core.Alternate()} offered={rows.Count(p => (p.Offered & core) != 0)} " +
                $"paired={pairs.Length} R4={pairs.Count(p => p.Target.Index == 3)} R7={pairs.Count(p => p.Target.Index == 6)}");
            if (pairs.Length == 0) continue;
            Console.WriteLine($"  Ordinary {Detail(pairs.Select(p => p.Ordinary!).ToArray())}");
            Console.WriteLine($"  Wired    {Detail(pairs.Select(p => p.Wired!).ToArray())}");
            Console.WriteLine($"  vs ordinary {Changes(pairs.Select(p => (p.Ordinary!.Trial, p.Wired!.Trial)))} " +
                $"vs Expert {Changes(pairs.Select(p => (p.Expert, p.Wired!.Trial)))}");
        }
    }
}
