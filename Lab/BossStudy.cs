using Circuit;

internal static class BossStudy
{
    // Null means the mechanic offered no opportunity yet. For example, killing
    // Breaker on the first shot reveals nothing about routing around a trip.
    internal static bool? Response(TestLoad load, int shotNumber, Result? previous, Result shot)
    {
        bool scored = shot.Score > 0;
        bool NoCharge() => scored && !shot.Events.Any(e => e.Kind == ActionKind.Boss);
        return load switch
        {
            TestLoad.Sag => scored && shot.Energy == 0,
            TestLoad.Friction when previous?.Hits > 0 => NoCharge(),
            TestLoad.Thermal when previous != null => NoCharge(),
            TestLoad.Breaker when previous?.Board.Any(c => c?.Tripped == true) == true =>
                scored && !shot.Events.Any(e => e.Kind == ActionKind.Boss && e.Before == e.After),
            TestLoad.Backpressure => scored && shot.NextBoss.Pressure == 0,
            TestLoad.PhaseShift => shot.Events.Any(e => e.Kind == ActionKind.Output &&
                e.Points > 0 && e.Slot % 2 == BossState.BoostedOutlet(shotNumber - 1)),
            TestLoad.Limiter when previous != null =>
                scored && shot.Events.Any(e => e.Kind == ActionKind.Boss && e.Slot < 0),
            TestLoad.Switchback when previous != null => NoCharge(),
            TestLoad.Tax when previous is { NextBoss.Bank: > 0 } =>
                scored && shot.NextBoss.Inlet != previous.NextBoss.Inlet,
            TestLoad.Resonance when previous != null => scored && shot.NextBoss.LastTrait != previous.NextBoss.LastTrait,
            TestLoad.Inspector => shot.NextBoss.Tracks == 3,
            _ => null
        };
    }

    private static string Signal(TestLoad load) => load switch
    {
        TestLoad.Sag => "scored at zero remaining energy",
        TestLoad.Friction => "scored without a hot socket charge after a hit",
        TestLoad.Thermal => "scored without a heat charge after the opener",
        TestLoad.Breaker => "avoided a tripped part on a follow-up shot",
        TestLoad.Backpressure => "scored within the current spend limit",
        TestLoad.PhaseShift => "scored on the boosted outlet",
        TestLoad.Limiter => "scored with the limiter bypassed",
        TestLoad.Switchback => "matched the requested output count after the opener",
        TestLoad.Tax => "collected a positive bank",
        TestLoad.Resonance => "scored with a changed lead trait",
        TestLoad.Inspector => "earned both outlet stamps",
        _ => throw new ArgumentOutOfRangeException(nameof(load))
    };

    internal static string Report(IEnumerable<Pressure.RoundData> rows)
    {
        var data = rows.ToArray();
        int reached = data.Count(r => r.Shots > 0);
        return $"reach={reached}/{data.Length} clear={data.Count(r => r.Clear)}/{reached} " +
            $"one={data.Count(r => r.Clear && r.Shots == 1)}/{reached} " +
            $"adapted={data.Count(r => r.Adapted)}/{data.Count(r => r.Eligible)}";
    }

    public static void Compare(int count, uint start, Difficulty difficulty)
    {
        if (count > 50_000)
        {
            Console.Error.WriteLine("Use up to 50,000 paired seeds.");
            Environment.ExitCode = 2;
            return;
        }
        var pairs = new (Pressure.Sample Standard, Pressure.Sample Expert)[count];
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(4, Environment.ProcessorCount) }, i =>
        {
            uint seed = start + (uint)i;
            pairs[i] = (Pressure.Play(seed, "standard", difficulty), Pressure.Play(seed, "expert", difficulty));
        });
        Console.WriteLine($"Bosses on {difficulty}, seeds {start}+{count}. Standard wins={pairs.Count(p => p.Standard.Win)} Expert wins={pairs.Count(p => p.Expert.Win)}.");
        Console.WriteLine("Reach uses assigned seeds. Clears and one-shot clears use entrants. Adapted counts rounds showing the listed behavior at least once among eligible rounds.");
        foreach (int i in new[] { 2, 5, 8 })
        {
            var rows = pairs.Select(p => (Standard: p.Standard.Rounds[i], Expert: p.Expert.Rounds[i]));
            foreach (var boss in rows.GroupBy(p => p.Standard.Boss).OrderBy(g => g.Key))
            {
                if (boss.Any(p => p.Expert.Boss != boss.Key)) throw new InvalidOperationException("Unmatched boss assignment.");
                Console.WriteLine($"R{i + 1} {boss.Key.Title()} | {Signal(boss.Key)}");
                Console.WriteLine($"  Standard {Report(boss.Select(p => p.Standard))}");
                Console.WriteLine($"  Expert   {Report(boss.Select(p => p.Expert))}");
            }
        }
    }
}
