using Circuit;

namespace LabDesk;

internal sealed record BalanceOptions(Difficulty Mode, uint Seed, string[] Bots, int Count, Weights? Champion = null)
{
    internal void Validate()
    {
        if (!Enum.IsDefined(Mode)) throw new ArgumentException("Choose a difficulty.");
        if (Count is < 1 or > 500 || (ulong)Seed + (uint)Count - 1 > uint.MaxValue)
            throw new ArgumentException("Use 1–500 seeds without exceeding the maximum seed.");
        Champion?.Validate();
        if (Bots is not { Length: > 0 } || Bots.Length > Observation.Bots.Length + 1 ||
            Bots.Any(b => b == "champion" ? Champion == null : !Observation.Bots.Contains(b)) ||
            Bots.Distinct().Count() != Bots.Length)
            throw new ArgumentException("Choose distinct Lab bots and supply weights for a trained champion.");
    }
}

internal sealed record BalanceFrame(int Completed, int Count, BotStats[] Bots, SplitSeed[] Examples, string[] Findings);
internal sealed record SplitSeed(uint Seed, string[] Winners);
internal sealed record BotStats(string Bot, int Wins, int Gains, int Losses, double Low95, double High95,
    long Peak, uint PeakSeed, double MedianPeak, double MeanScore, double MeanShots,
    int Shots, int Hits, int Dry, int Limited, RoundStats[] Rounds, PartStats[] Parts);
internal sealed record RoundStats(int Reached, int Cleared, int OneShot);
internal sealed record PartStats(string Part, string Name, int Runs, int[] Hits, int[] Active);

internal static class Balance
{
    internal static IEnumerable<BalanceFrame> Stream(BalanceOptions options, CancellationToken token)
    {
        options.Validate();
        var counters = options.Bots.Select(name => new Counter(name, options.Champion)).ToArray();
        var examples = new List<SplitSeed>();
        int stride = (options.Count + 39) / 40;
        for (int i = 0; i < options.Count; i++)
        {
            uint seed = options.Seed + (uint)i;
            var winners = new List<string>();
            bool baseline = false;
            foreach (var counter in counters)
            {
                token.ThrowIfCancellationRequested();
                bool won = counter.Play(seed, options.Mode, token);
                if (counter == counters[0]) baseline = won;
                else if (won && !baseline) counter.Gains++;
                else if (!won && baseline) counter.Losses++;
                if (won) winners.Add(counter.Name);
            }

            // A frame contains only complete matched seeds. Keep example selection
            // stable across runs and bound the response even for a large sweep.
            if (winners.Count > 0 && winners.Count < counters.Length && examples.Count < 12)
                examples.Add(new(seed, winners.ToArray()));
            int completed = i + 1;
            if (completed != 1 && completed != options.Count && completed % stride != 0) continue;
            var rows = counters.Select(c => c.Snapshot()).ToArray();
            yield return new(completed, options.Count, rows, examples.ToArray(), Findings(rows, completed).ToArray());
        }
    }

    private sealed class Counter(string name, Weights? champion)
    {
        internal string Name => name;
        internal int Gains, Losses;
        readonly List<long> peaks = [];
        readonly RoundStats[] rounds = Enumerable.Repeat(new RoundStats(0, 0, 0), Run.Rounds.Length).ToArray();
        readonly Dictionary<Part, Usage> parts = Enum.GetValues<Part>().ToDictionary(p => p, _ => new Usage());
        int wins, shots, hits, dry, limited;
        long total, peak;
        uint peakSeed;

        internal bool Play(uint seed, Difficulty mode, CancellationToken token)
        {
            var study = Observation.CreateStudy(name, champion);
            study.Begin();
            var activeRun = new HashSet<Part>();
            var activeRound = new HashSet<Part>();
            void Measure(Run game, Result shot)
            {
                token.ThrowIfCancellationRequested();
                int index = game.S.Index;
                bool first = game.S.Used == 1;
                if (first) activeRound.Clear();
                bool clear = game.S.Phase is Phase.Shopping or Phase.Won;
                var prior = rounds[index];
                rounds[index] = new(prior.Reached + (first ? 1 : 0), prior.Cleared + (clear ? 1 : 0),
                    prior.OneShot + (clear && first ? 1 : 0));
                shots++;
                hits += shot.Hits;
                dry += shot.Bypasses;
                if (shot.Limited) limited++;
                // Paid activations and free repeats both count. Benched parts,
                // disabled parts and dry passes never produce a Hit event.
                foreach (var e in shot.Events)
                {
                    if (e is not { Kind: ActionKind.Hit, Part: Part part }) continue;
                    var usage = parts[part];
                    usage.Hits[index]++;
                    if (activeRound.Add(part)) usage.Active[index]++;
                    if (activeRun.Add(part)) usage.Runs++;
                }
            }

            var run = Simulation.Play(seed, "bench", false, Measure, study, new Run(seed, mode));
            if (run.Playing || run.Shopping) throw new InvalidOperationException("Incomplete balance trial.");
            if (peaks.Count == 0 || run.S.Best > peak) (peak, peakSeed) = (run.S.Best, seed);
            peaks.Add(run.S.Best);
            total += run.S.Total;
            bool won = run.S.Phase == Phase.Won;
            if (won) wins++;
            return won;
        }

        // The mutable accumulators stay private. A previously emitted frame must
        // still describe that exact prefix after later seeds have been played.
        internal BotStats Snapshot()
        {
            int n = peaks.Count;
            var sorted = peaks.Order().ToArray();
            double median = (sorted[(n - 1) / 2] + sorted[n / 2]) / 2d;
            // Wilson interval for each bot separately, not for paired differences.
            const double z = 1.959963984540054;
            double center = wins + z * z / 2;
            double width = z * Math.Sqrt(wins * (1 - wins / (double)n) + z * z / 4);
            double low = wins == 0 ? 0 : (center - width) / (n + z * z);
            double high = wins == n ? 1 : (center + width) / (n + z * z);
            return new(name, wins, Gains, Losses, low, high, peak, peakSeed, median,
                total / (double)n, shots / (double)n, shots, hits, dry, limited, rounds.ToArray(),
                parts.Select(p => new PartStats(p.Key.ToString(), Catalog.Parts[p.Key].Name, p.Value.Runs,
                    p.Value.Hits.ToArray(), p.Value.Active.ToArray())).ToArray());
        }
    }

    private sealed class Usage
    {
        internal int Runs;
        internal readonly int[] Hits = new int[Run.Rounds.Length], Active = new int[Run.Rounds.Length];
    }

    static IEnumerable<string> Findings(BotStats[] rows, int n)
    {
        if (rows.Length > 1)
        {
            var contrast = rows.Skip(1).MaxBy(b => b.Gains + b.Losses)!;
            yield return contrast.Gains + contrast.Losses == 0
                ? "All bots agreed on win or loss across the sample."
                : $"Comparing {contrast.Bot} with {rows[0].Bot} on the same seeds gave {contrast.Gains} extra wins, {contrast.Losses} extra losses and {n - contrast.Gains - contrast.Losses} matching outcomes.";
        }
        var worst = rows.SelectMany(bot => bot.Rounds.Select((r, i) =>
            (bot.Bot, Number: i + 1, r.Reached, Failed: r.Reached - r.Cleared))).MaxBy(r => r.Failed);
        if (worst.Failed > 0)
            yield return $"{worst.Bot} lost {worst.Failed} of {worst.Reached} attempts in R{worst.Number:00}, the largest loss count for any bot in a single round.";
        else
            yield return "Every run cleared all nine rounds. Compare shots per run or increase difficulty.";

        var parts = rows.SelectMany(b => b.Parts).GroupBy(p => p.Name)
            .Select(group => new { group.Key, Hits = group.Sum(p => p.Hits.Sum()), Runs = group.Sum(p => p.Runs) })
            .OrderByDescending(p => p.Hits).ToArray();
        var top = parts[0];
        yield return $"{top.Key} led activations with {top.Hits} of {rows.Sum(b => b.Hits)} hits in {top.Runs} of {rows.Length * n} runs. Access to parts varies by shop and starting rack.";
        var absent = parts.Where(p => p.Hits == 0).Select(p => p.Key).ToArray();
        if (absent.Length > 0)
            yield return $"No recorded activations for {string.Join(", ", absent)}. Check offers and purchases before changing power.";
        int limited = rows.Sum(b => b.Limited);
        if (limited > 0) yield return $"Simulation safeguards triggered on {limited} of {rows.Sum(r => r.Shots)} shots.";
        yield return FormattableString.Invariant($"One result changes a bot’s win rate by {100d / n:0.##} percentage {(n == 100 ? "point" : "points")}. These rates describe the selected bots and seeds.");
    }
}
