using System.Text.Json;
using LabDesk;

namespace Circuit.Tests;

public class DeskBalanceTests
{
    static readonly BalanceOptions Settings = new(Difficulty.Standard, 217, ["rookie", "expert"], 6);

    [Fact]
    public void MatchedSeedReportAgreesWithCommandLineSamples()
    {
        var frame = Balance.Stream(Settings, default).Last();
        var samples = Settings.Bots.Select(bot => Enumerable.Range(0, Settings.Count)
            .Select(i => Pressure.Play(Settings.Seed + (uint)i, bot, Settings.Mode)).ToArray()).ToArray();
        Assert.Equal(Settings.Count, frame.Completed);
        Assert.Equal(Settings.Count, frame.Count);
        Assert.NotEmpty(frame.Findings);
        for (int b = 0; b < frame.Bots.Length; b++)
        {
            var bot = frame.Bots[b];
            var runs = samples[b];
            Assert.Equal(Settings.Bots[b], bot.Bot);
            Assert.Equal(runs.Count(r => r.Win), bot.Wins);
            Assert.Equal(runs.Zip(samples[0]).Count(pair => pair.First.Win && !pair.Second.Win), bot.Gains);
            Assert.Equal(runs.Zip(samples[0]).Count(pair => !pair.First.Win && pair.Second.Win), bot.Losses);
            Assert.Equal(runs.Max(r => r.Peak), bot.Peak);
            Assert.Equal(bot.Peak, runs[bot.PeakSeed - Settings.Seed].Peak);
            Assert.Equal(runs.OrderBy(r => r.Peak).Skip(2).Take(2).Average(r => r.Peak), bot.MedianPeak);
            Assert.Equal(runs.Sum(r => r.Rounds.Sum(s => s.Shots)), bot.Shots);
            Assert.InRange(bot.Low95, 0, bot.Wins / (double)Settings.Count);
            Assert.InRange(bot.High95, bot.Wins / (double)Settings.Count, 1);
            for (int i = 0; i < Run.Rounds.Length; i++)
            {
                var r = bot.Rounds[i];
                Assert.Equal(runs.Count(s => s.Rounds[i].Shots > 0), r.Reached);
                Assert.Equal(runs.Count(s => s.Rounds[i].Clear), r.Cleared);
                Assert.Equal(runs.Count(s => s.Rounds[i] is { Shots: 1, Clear: true }), r.OneShot);
            }
        }
        var split = samples[0].Zip(samples[1]).Count(p => p.First.Win != p.Second.Win);
        Assert.Equal(split, frame.Examples.Length);
        foreach (var example in frame.Examples)
        {
            string winner = Assert.Single(example.Winners);
            Assert.True(samples[Array.IndexOf(Settings.Bots, winner)][example.Seed - Settings.Seed].Win);
        }
    }

    [Fact]
    public void HeatmapDeduplicatesActivationsAcrossShotsAndRetainsEarlierSnapshots()
    {
        var frames = Balance.Stream(Settings, default).ToArray();
        var first = frames[0];
        Assert.Equal(1, first.Completed);
        foreach (var row in first.Bots)
        {
            Assert.Equal(row.Hits, row.Parts.Sum(p => p.Hits.Sum()));
            Assert.Equal(Enum.GetValues<Part>().Length, row.Parts.Length);
            Assert.Contains(row.Parts, p => p.Hits.Any(h => h > 1));
            foreach (var usage in row.Parts)
            {
                Assert.Equal(usage.Hits.Any(h => h > 0) ? 1 : 0, usage.Runs);
                Assert.Equal(usage.Hits.Select(h => h > 0 ? 1 : 0), usage.Active);
            }
        }
        foreach (var row in frames[^1].Bots)
        {
            Assert.Equal(row.Hits, row.Parts.Sum(p => p.Hits.Sum()));
            foreach (var usage in row.Parts)
                for (int i = 0; i < row.Rounds.Length; i++)
                    Assert.InRange(usage.Active[i], 0, Math.Min(row.Rounds[i].Reached, usage.Hits[i]));
        }
        var repeated = Balance.Stream(Settings, default).Last();
        Assert.Equal(JsonSerializer.Serialize(repeated), JsonSerializer.Serialize(frames[^1]));
    }

    [Fact]
    public void TrainedChampionMatchesCliWeightsAndLeavesExpertAlone()
    {
        var custom = Weights.Expert with { Vault = 27, Gain = 5, Echo = 7, Delay = 26 };
        var options = new BalanceOptions(Difficulty.Redline, 731, ["expert", "champion"], 3, custom);
        var rows = Balance.Stream(options, default).Last().Bots;
        foreach (var row in rows)
        {
            var samples = Enumerable.Range(0, options.Count).Select(i =>
                Pressure.Play(options.Seed + (uint)i, row.Bot == "champion" ? "evolved" : "expert",
                    options.Mode, custom)).ToArray();
            Assert.Equal(samples.Count(r => r.Win), row.Wins);
            Assert.Equal(samples.Max(r => r.Peak), row.Peak);
            Assert.Equal(samples.Sum(r => r.Rounds.Sum(s => s.Shots)), row.Shots);
        }
        Assert.Throws<ArgumentException>(() => (options with { Champion = null }).Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => (options with { Champion = custom with { Gain = 99 } }).Validate());
    }

    [Fact]
    public void CancellingStopsBeforeTheNextMatchedSeed()
    {
        using var stop = new CancellationTokenSource();
        using var stream = Balance.Stream(Settings, stop.Token).GetEnumerator();
        Assert.True(stream.MoveNext());
        stop.Cancel();
        Assert.Throws<OperationCanceledException>(() => stream.MoveNext());
    }

    [Fact]
    public void RejectsInvalidStudiesBeforeAnySimulation()
    {
        (Settings with { Seed = uint.MaxValue, Count = 1, Bots = ["standard"] }).Validate();
        BalanceOptions[] bad =
        [
            Settings with { Mode = (Difficulty)99 },
            Settings with { Bots = [] },
            Settings with { Bots = ["standard", "standard"] },
            Settings with { Bots = ["made-up"] },
            Settings with { Seed = uint.MaxValue, Count = 2 },
            Settings with { Count = 501 },
            Settings with { Count = 0 }
        ];
        foreach (var options in bad)
            Assert.Throws<ArgumentException>(() => Balance.Stream(options, default).First());
    }
}
