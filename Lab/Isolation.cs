using Circuit;

// Paired changes to expert decisions only. The grid, item pool and rules stay live.
internal enum ExpertTrial { Full, SkipVault, SkipStorage, SkipFuse, LockWiring, Singles, NoForecast, NoTemplates }

internal static class Isolation
{
    public static void Compare(int n, uint start, Difficulty mode)
    {
        if (n > 50_000)
        {
            Console.Error.WriteLine("Use up to 50,000 paired seeds.");
            Environment.ExitCode = 2;
            return;
        }
        Console.WriteLine($"Expert on {mode}, {n} seeds from {start}. Gains and losses against Full.");
        var original = new bool[n];
        foreach (var trial in Enum.GetValues<ExpertTrial>())
        {
            var outcomes = new (bool Won, long Peak)[n];
            Parallel.For(0, n, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(Environment.ProcessorCount, 4) },
                i =>
                {
                    var g = new Run(start + (uint)i, mode);
                    var study = new Study("expert");
                    study.Begin();
                    Pilot.Finish(g, Skill.Expert, study, trial: trial);
                    outcomes[i] = (g.S.Phase == Phase.Won, g.S.Best);
                });
            int gains = 0, losses = 0;
            for (int i = 0; i < n; i++)
            {
                if (trial == ExpertTrial.Full) original[i] = outcomes[i].Won;
                if (original[i] && !outcomes[i].Won) losses++;
                if (!original[i] && outcomes[i].Won) gains++;
            }
            var peaks = outcomes.Select(o => o.Peak).Order().ToArray();
            Console.WriteLine($"{trial} wins={outcomes.Count(o => o.Won)} gains={gains} losses={losses} median={peaks[n / 2]} p90={peaks[9 * n / 10]}");
        }
    }
}
