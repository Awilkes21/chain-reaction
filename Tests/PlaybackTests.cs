using System.Text.Json.Nodes;
using Works;

namespace Circuit.Tests;

public class PlaybackTests
{
    [Theory]
    [InlineData(TestLoad.Backpressure)]
    [InlineData(TestLoad.Tax)]
    [InlineData(TestLoad.Resonance)]
    [InlineData(TestLoad.Inspector)]
    [InlineData(TestLoad.PhaseShift)]
    [InlineData(TestLoad.Switchback)]
    public void TimelinePreservesOrderAndSignedScoreIncludingRewinds(TestLoad load)
    {
        var board = new Chip?[Engine.Slots];
        for (int i = 0; i < Engine.Columns; i++) board[2 * i] = new(Part.Gain);
        var result = Engine.Run(new(board, new(9, Trait.Plain), Energy: 12, Plans: [Plan.Ground],
            Load: load, Quota: 390, RoundPoints: 205));
        var timeline = new ShotTimeline(result, 12);
        Assert.Equal(result.Events, timeline.Cues.Select(c => c.Event));
        Assert.Equal(result.Energy - 12, timeline.Cues.Sum(c => c.EnergyDelta));
        Assert.Equal(result.Hits, timeline.Cues[^1].Hits);
        Assert.Equal(0, timeline.Counter(0).Value);
        Assert.Equal(result.Score, timeline.Counter(timeline.Settled).Value);
        Assert.Equal(result.Score, timeline.Counter(timeline.Duration).Value);
        Assert.Equal(0, timeline.Cursor(0));
        Assert.Equal(result.Events.Count, timeline.Cursor(timeline.Duration));
        foreach (var c in timeline.Cues.Reverse())
        {
            Assert.True(c.Launch <= c.At);
            Assert.Equal(timeline.Cues.Count(x => x.At <= c.At), timeline.Cursor(c.At));
            if (c.Event.Points != 0)
                Assert.Equal(c.Subtotal - c.Event.Points, timeline.Counter(c.At).Value);
        }
    }

    [Fact]
    public void DenseForksKeepEveryHitWithinAFinitePlaybackWindow()
    {
        var board = Enumerable.Repeat<Chip?>(new(Part.Fork), Engine.Slots).ToArray();
        var result = Engine.Run(new(board, new(7, Trait.Twin), Energy: 24,
            Plans: [Plan.Echo, Plan.Return, Plan.Aftershock, Plan.Ground, Plan.Chorus]));
        var timeline = new ShotTimeline(result, 24);
        Assert.True(result.Outputs > 10);
        Assert.InRange(timeline.Duration, 2, 6);
        Assert.Equal(result.Events.Count, timeline.Cues.Length);
        Assert.True(timeline.Cues.Select(c => c.At).SequenceEqual(timeline.Cues.Select(c => c.At).Order()));
        var hits = timeline.Cues.Where(c => c.Event.Kind == ActionKind.Hit).ToArray();
        Assert.Equal(result.Hits, hits.Select(c => c.At).Distinct().Count());
        foreach (var slot in hits.GroupBy(c => c.Event.Slot))
        {
            Assert.Equal(Enumerable.Range(1, slot.Count()), slot.Select(c => c.LocalHits));
            Assert.Equal(slot.Count(), timeline.Cues[timeline.FinalContact[slot.Key]].LocalHits);
        }
        Assert.Equal(result.Score, timeline.Counter(timeline.Duration).Value);
    }

    static Clip Fire(ShotReel reel, Run run, int lead, int? partner = null)
    {
        var snapshot = Saves.Encode(run);
        return reel.Capture(snapshot, lead, partner, run.Fire(lead, partner));
    }

    [Fact]
    public void ReelIncludesTheActualLinkedHandAndRackAfterTheirLiveCopiesChange()
    {
        var run = Enumerable.Range(1, 100).Select(i => new Run((uint)i))
            .First(g => g.S.Hand.Count(c => c.Value == 4) == 2);
        var reel = new ShotReel();
        int a = run.S.Hand.FindIndex(c => c.Value == 4);
        int b = run.S.Hand.FindLastIndex(c => c.Value == 4);
        var original = Saves.Encode(run);
        var clip = Fire(reel, run, a, b);
        Assert.Equal(original, Saves.Encode(clip.Source));
        if (run.Playing) Assert.True(run.Swap(0, 1));
        while (run.Playing) Fire(reel, run, 0);
        var stored = reel.Encode(run);
        var restored = new ShotReel();
        var live = Saves.Decode(stored);
        Assert.True(restored.Restore(stored, live));
        Assert.Equal(original, Saves.Encode(restored.Clips[0].Source));
        Assert.Equal(clip.Result.Events, restored.Clips[0].Result.Events);
        Assert.Equal(b, restored.Clips[0].Record.Partner);
        Assert.Equal(run.S.Best, restored.Peak!.Result.Score);
        var stat = Assert.Single(restored.History);
        Assert.Equal(run.S.Points, stat.Points);
        Assert.Equal(run.S.Fired, stat.Shots);
        Assert.Equal(run.S.Fired, restored.Clips.Count);
        Assert.Equal(stored, restored.Encode(live));
        Assert.All(restored.Clips, c => Assert.DoesNotContain("Reel", c.Record.Snapshot));
        Assert.Equal(Saves.Encode(run), Saves.Encode(live));
    }

    [Theory]
    [InlineData("Fingerprint")]
    [InlineData("Snapshot")]
    [InlineData("Lead")]
    [InlineData("Partner")]
    public void BrokenOrObsoleteReplaysAreOptional(string field)
    {
        var run = new Run(27);
        var reel = new ShotReel();
        Fire(reel, run, 0);
        Fire(reel, run, 1);
        string expected = Saves.Encode(run);
        var save = JsonNode.Parse(reel.Encode(run))!;
        save["Reel"]![1]![field] = field is "Lead" or "Partner" ? 42 : "incompatible";
        string stored = save.ToJsonString();
        var restored = Saves.Decode(stored);
        Assert.False(reel.Restore(stored, restored));
        Assert.Empty(reel.Clips);
        Assert.Empty(reel.History);
        Assert.Null(reel.Peak);
        Assert.Equal(expected, Saves.Encode(restored));
    }

    [Fact]
    public void CanStartRecordingMidRunFromAnOldSave()
    {
        var run = new Run(27);
        run.Fire(0);
        var reel = new ShotReel();
        Assert.True(reel.Restore(Saves.Encode(run), run));
        Assert.Empty(reel.Clips);
        Fire(reel, run, 0);
        Assert.True(reel.Restore(reel.Encode(run), run));
        Assert.Equal(1, Assert.Single(reel.Clips).Source.S.Fired);
        reel.Clear();
        Assert.Null(reel.Peak);
        Assert.Empty(reel.History);
    }
}
