using LabDesk;
using System.Text.Json;

namespace Circuit.Tests;

public class DeskObservationTests
{
    [Theory]
    [InlineData("rookie")]
    [InlineData("standard")]
    [InlineData("deep")]
    [InlineData("adaptive")]
    [InlineData("builder")]
    [InlineData("planner")]
    [InlineData("expert")]
    [InlineData("evolved")]
    [InlineData("contextual")]
    [InlineData("reinforced")]
    public void ObserverShowsActualShotsAndPreservesCliRun(string bot)
    {
        var model = ReinforcedModel.Load(Path.Combine(AppContext.BaseDirectory, "Models", "reinforced.json"));
        var baseline = new Study(bot, reinforced: model);
        baseline.Begin();
        var expected = Simulation.Play(32, "bench", false, study: baseline, game: new Run(32, Difficulty.Standard));
        List<ShotFrame> frames = [];
        var observed = Observation.Play(32, Difficulty.Standard, bot, frames.Add, default);
        Assert.Equal(Saves.Encode(expected), Saves.Encode(observed));
        Assert.Equal(expected.S.Fired, frames.Count);
        Assert.Equal(expected.S.Total, frames.Sum(f => f.Result.Score));
        Assert.Equal(expected.S.Cash, frames[^1].Cash);
        Assert.Equal(expected.S.Phase, frames[^1].Phase);
        for (int i = 0; i < frames.Count; i++)
        {
            var f = frames[i];
            Assert.Equal(bot, f.Bot);
            Assert.Equal(i + 1, f.Number);
            Assert.Equal(f.PointsBefore + f.Result.Score, f.Points);
            Assert.Equal(f.Result.Score, f.Result.Events.Sum(e => e.Points));
            Assert.Equal(f.Result.Hits, f.Result.Events.Count(e => e.Kind == ActionKind.Hit));
            Assert.Equal(baseline.Level.HasValue, f.Probes.HasValue);
            var input = Assert.Single(f.Result.Events, e => e.Kind == ActionKind.Input);
            Assert.Equal(f.Hand[f.Lead], input.Cell);
            Assert.Equal(f.Rack.Track - 2, input.Slot);
            if (f.Partner is int p)
                Assert.Equal(f.Hand[p], Assert.Single(f.Result.Events, e => e.Kind == ActionKind.Link).Cell);
            if (f.Shot == 1)
            {
                Assert.Equal(0, f.PointsBefore);
                Assert.Contains("Route to " + f.Station, f.Decisions);
            }
            else
            {
                Assert.Equal(frames[i - 1].Points, f.PointsBefore);
                Assert.Equal(frames[i - 1].Result.NextBoss, f.BossBefore);
            }
            foreach (var hit in f.Result.Events.Where(e => e.Kind == ActionKind.Hit))
                Assert.Equal(f.Rack.Board[hit.Slot]?.Kind, hit.Part);
        }
    }

    [Fact]
    public void CaptureIsRepeatableAndIndependentOfItsConsumer()
    {
        var a = new List<ShotFrame>();
        var b = new List<ShotFrame>();
        var original = Observation.Play(9, Difficulty.Standard, "expert", a.Add, default);
        Observation.Play(9, Difficulty.Standard, "expert", b.Add, default);
        Assert.Equal(JsonSerializer.Serialize(a), JsonSerializer.Serialize(b));
        Assert.NotNull(a[0].Partner);
        Assert.Contains(a, f => f.Decisions.Any(d => d.StartsWith("Acquire ") || d.StartsWith("Install ")));
        var after = Observation.Play(9, Difficulty.Standard, "expert", frame =>
        {
            Array.Clear(frame.Hand);
            Array.Clear(frame.Rack.Board);
            Array.Clear(frame.Rack.Bench);
            Array.Clear(frame.Result.Board);
            frame.Result.Events.Clear();
        }, default);
        Assert.Equal(Saves.Encode(original), Saves.Encode(after));
    }

    [Fact]
    public void FreshChampionUsesSuppliedWeightsWithoutChangingPublishedProfiles()
    {
        var champion = Weights.Expert with { Gain = 5, Echo = 7, Fork = 21 };
        Assert.DoesNotContain("champion", Observation.Bots);
        Assert.Throws<ArgumentNullException>(() => Observation.CreateStudy("champion"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Observation.CreateStudy("champion", champion with { Fork = 99 }));
        Assert.Null(Observation.CreateStudy("expert", champion).Model);
        Assert.Equal(champion, Observation.CreateStudy("champion", champion).Model);
        var observed = Observation.Play(9, Difficulty.Redline, "champion",
            frame => Assert.Equal("champion", frame.Bot), default, champion);
        var expected = Pilot.Finish(new Run(9, Difficulty.Redline), Skill.Expert, new Study("expert"), weights: champion);
        Assert.Equal(Saves.Encode(expected), Saves.Encode(observed));
    }

    [Fact]
    public void CancellationStopsAtTheFirstDeliveredShotAndUnknownProfilesFail()
    {
        using var stop = new CancellationTokenSource();
        int count = 0;
        Assert.Throws<OperationCanceledException>(() => Observation.Play(1, Difficulty.Redline, "expert", _ =>
        {
            count++;
            stop.Cancel();
        }, stop.Token));
        Assert.Equal(1, count);
        Assert.Throws<ArgumentException>(() => Observation.CreateStudy("mystery"));
    }
}
