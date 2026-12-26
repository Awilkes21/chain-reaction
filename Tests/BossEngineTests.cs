using Circuit;
using static Circuit.Part;

namespace Circuit.Tests;

public class BossEngineTests
{
    static Chip?[] Line(params Part[] parts)
    {
        var board = new Chip?[Engine.Slots];
        for (int i = 0; i < parts.Length; i++) board[2 * i] = new(parts[i]);
        return board;
    }

    static PulseEvent Adjustment(Result result)
    {
        var e = Assert.Single(result.Events, e => e.Kind == ActionKind.Boss && e.Slot == Engine.Slots + 2);
        Assert.Equal(result.Score, e.After);
        Assert.Equal(e.After - e.Before, e.Points);
        Assert.Equal(result.Score, result.Events.Sum(x => x.Points));
        return e;
    }

    [Fact]
    public void TrippedCrossedBusCannotPullOrRedirectAndRecoversAfterOneShot()
    {
        var board = Line();
        board[0] = new(Bus, Cross: true, Hits: 3, Tripped: true);
        var shot = new Shot(board, new(5, Trait.Twin), Load: TestLoad.Breaker, ShotIndex: 1);
        var off = Engine.Run(shot);
        Assert.Equal(0, off.Hits);
        Assert.Equal(0, off.Bypasses);
        Assert.Equal(0, off.Spent);
        Assert.Equal(7, off.Energy);
        Assert.Equal(new[] { 12, 13 }, off.Events.Where(e => e.Kind == ActionKind.Output).Select(e => e.Slot));
        Assert.DoesNotContain(off.Events, e => e.Kind is ActionKind.Bypass or ActionKind.Merge);
        var disabled = Assert.Single(off.Events, e => e.Kind == ActionKind.Boss);
        Assert.Equal((0, 5L, 5L), (disabled.Slot, disabled.Before, disabled.After));
        Assert.False(off.Board[0]!.Tripped);
        Assert.True(board[0]!.Tripped);
        Assert.Equal(default(BossState), off.NextBoss);

        var on = Engine.Run(shot with { Board = off.Board, ShotIndex = 2 });
        Assert.Equal(1, on.Hits);
        Assert.Equal(1, on.Outputs);
        Assert.Equal(13, on.Events.Single(e => e.Kind == ActionKind.Output).Slot);
        Assert.True(on.Board[0]!.Tripped);
    }

    [Fact]
    public void BreakerCountsActualHitsThisShotAndExpiresUnvisitedOutages()
    {
        var board = Line(Bias);
        board[0] = new(Bias, Hits: 18);
        board[1] = new(Relay);
        board[4] = new(Gain, Hits: 7, Tripped: true);
        var r = Engine.Run(new(board, new(4, Trait.Twin), Partner: new(4, Trait.Twin), Load: TestLoad.Breaker));
        Assert.False(r.Board[0]!.Tripped);
        Assert.True(r.Board[1]!.Tripped);
        Assert.False(r.Board[4]!.Tripped);
        var trip = Assert.Single(r.Events, e => e.Kind == ActionKind.Boss && e.After == 0);
        Assert.Equal((1, 2L, 0L), (trip.Slot, trip.Before, trip.Points));
        var unused = Engine.Run(new(board, new(5), Track: 1, Load: TestLoad.Breaker));
        Assert.False(unused.Board[4]!.Tripped);
    }

    [Fact]
    public void BreakerSkipsBurnedPartsAndCountsFreeRepeatsBeforeBreakingTies()
    {
        var shot = new Shot(Line(Fuse, Bias, Gain), new(3), Load: TestLoad.Breaker);
        var tied = Engine.Run(shot);
        Assert.Null(tied.Board[0]);
        Assert.True(tied.Board[2]!.Tripped);
        Assert.False(tied.Board[4]!.Tripped);
        var repeated = Engine.Run(shot with { Energy = 3, Mods = Mod.Short });
        Assert.True(repeated.Board[4]!.Tripped);
        Assert.Equal(2, repeated.Events.Single(e => e.Kind == ActionKind.Boss).Before);
        var restored = Engine.Run(shot with { Mods = Mod.Reflow });
        Assert.True(restored.Board[0]!.Tripped);
    }

    [Theory]
    [InlineData(6, 0, 100)]
    [InlineData(7, 0, 90)]
    [InlineData(8, 0, 80)]
    [InlineData(9, 0, 70)]
    [InlineData(10, 0, 60)]
    [InlineData(12, 0, 60)]
    [InlineData(4, 2, 100)]
    [InlineData(5, 2, 90)]
    public void BackpressureUsesTheActiveLimitAndCapsTheLoss(int spent, int pressure, int percent)
    {
        var parts = Enumerable.Repeat(Gain, spent / 2).ToList();
        if (spent % 2 != 0) parts.Add(Bias);
        var board = Line(parts.ToArray());
        var shot = new Shot(board, new(7), Energy: 24, Load: TestLoad.Backpressure,
            ShotIndex: 1, BossState: new(Pressure: pressure));
        var r = Engine.Run(shot);
        Assert.Equal(spent, r.Spent);
        Assert.Equal(Engine.Run(shot with { Load = TestLoad.Normal, BossState = default }).Score * percent / 100, r.Score);
        Assert.Equal(percent == 100 ? 0 : 2, r.NextBoss.Pressure);
        Assert.Equal(TestLoad.Backpressure, Adjustment(r).Boss);
    }

    [Fact]
    public void BackpressureIgnoresLaunchFeesAndRefundsAndResetsAfterAFrugalShot()
    {
        var shot = new Shot(Line(Gain, Gain, Gain, Gain), new(4, Etch: Etch.Buffer), Energy: 8,
            Partner: new(4, Etch: Etch.Ghost), Plans: [Plan.Return, Plan.Echo], Load: TestLoad.Backpressure);
        var over = Engine.Run(shot);
        Assert.Equal(8, over.Spent);
        Assert.Equal(6, over.Energy);
        Assert.Equal(5, over.Hits);
        Assert.Equal(2, over.NextBoss.Pressure);

        var linked = shot with { Board = Line(Gain, Gain), Cell = new(4), Partner = new(4, Trait.Gold),
            BossState = over.NextBoss, ShotIndex = 1 };
        var safe = Engine.Run(linked);
        Assert.Equal(4, safe.Spent);
        Assert.Equal(1, safe.Energy);
        Assert.Equal(0, Adjustment(safe).Points);
        Assert.Equal(default(BossState), safe.NextBoss);
        var fused = Engine.Run(linked with { Cell = new(4, Bond: Trait.Gold), Partner = null });
        Assert.Equal(4, fused.Spent);
        Assert.Equal(2, fused.Energy);
    }

    [Fact]
    public void BackpressureIncludesCompressorAndOverclockButNeverBillsBypassedParts()
    {
        var board = Line(Bus);
        board[2] = new(Part.Dice, Cross: true);
        var shot = new Shot(board, new(4, Trait.Twin), Energy: 8, Mods: Mod.Compressor | Mod.Overclock,
            Load: TestLoad.Backpressure);
        var r = Engine.Run(shot);
        Assert.Equal(8, r.Spent);
        Assert.Equal(0, r.Energy);
        Assert.Equal(168, Adjustment(r).Before);
        Assert.Equal(134, r.Score);
        var dry = Engine.Run(shot with { Energy = 7 });
        Assert.Equal(3, dry.Spent);
        Assert.Equal(1, dry.Bypasses);
        Assert.Equal(0, Adjustment(dry).Points);
    }

    [Theory]
    [InlineData(0, 4, 8)]
    [InlineData(1, 8, 4)]
    [InlineData(2, 4, 8)]
    public void PhaseShiftRoundsPerOutletBeforeFocusAndNeverCountsTheAdjustmentTwice(int index, int a, int b)
    {
        var shot = new Shot(Line(), new(7, Trait.Twin), Load: TestLoad.PhaseShift, ShotIndex: index);
        var both = Engine.Run(shot);
        var events = both.Events.Where(e => e.Kind == ActionKind.Boss).ToArray();
        Assert.Equal(new long[] { a, b }, events.Select(e => e.After));
        Assert.All(events, e => Assert.Equal(0, e.Points));
        Assert.Equal(a + b, both.Score);
        Assert.Equal(both.Score, both.Events.Sum(e => e.Points));
        var crossed = Line();
        crossed[0] = new(Bias, Cross: true);
        var one = Engine.Run(shot with { Board = crossed, Cell = new(3) });
        Assert.Equal(b * 2, one.Score);
    }

    [Fact]
    public void TaxBanksUntilAPositiveSwitchAndNeverMultipliesThePayout()
    {
        var shot = new Shot(Line(), new(50), Load: TestLoad.Tax);
        var a = Engine.Run(shot);
        Assert.Equal(-40, Adjustment(a).Points);
        Assert.Equal(new BossState(Bank: 40, Inlet: 0), a.NextBoss);
        var b = Engine.Run(shot with { Track = 1, Cell = new(25), BossState = a.NextBoss, ShotIndex = 1 });
        Assert.Equal(70, b.Score); // 60% of 50 plus the 40 already banked.
        Assert.Equal(20, Adjustment(b).Points);
        Assert.Equal(new BossState(Bank: 20, Inlet: 1), b.NextBoss);
        var c = Engine.Run(shot with { BossState = b.NextBoss, ShotIndex = 2 });
        Assert.Equal(120, c.Score);
        Assert.Equal(20, Adjustment(c).Points);
        Assert.Equal(new BossState(Inlet: 0), c.NextBoss);
    }

    [Fact]
    public void TaxAccumulatesOnOneInletAndDoesNotPayForAnEmptySwitch()
    {
        var shot = new Shot(Line(), new(50), Load: TestLoad.Tax);
        var a = Engine.Run(shot);
        var same = Engine.Run(shot with { BossState = a.NextBoss, ShotIndex = 1 });
        Assert.Equal(80, same.NextBoss.Bank);
        var final = Engine.Run(shot with { BossState = same.NextBoss, ShotIndex = 2 });
        Assert.Equal(100, final.Score);
        Assert.Equal(80, final.NextBoss.Bank);
        var switched = Engine.Run(shot with { Track = 1, BossState = same.NextBoss, ShotIndex = 2 });
        Assert.Equal(180, switched.Score);

        var empty = shot with { Track = 1, Cell = new(-5, Trait.Inverse) };
        Assert.Equal(new BossState(Inlet: 1), Engine.Run(empty).NextBoss);
        var blocked = Engine.Run(empty with { BossState = a.NextBoss, ShotIndex = 1 });
        Assert.Equal(0, blocked.Score);
        Assert.Equal(a.NextBoss, blocked.NextBoss);
    }

    [Fact]
    public void ResonanceOnlyUsesTheLeadTraitEvenWhenLinkedOrFused()
    {
        var shot = new Shot(Line(), new(10), Partner: new(10, Trait.Gold), Energy: 10, Load: TestLoad.Resonance);
        var opener = Engine.Run(shot);
        Assert.Equal(24, opener.Score);
        Assert.Equal(Trait.Plain, opener.NextBoss.LastTrait);
        var gold = shot with { Cell = new(20, Trait.Gold, Bond: Trait.Plain), Partner = null };
        Assert.Equal(40, Engine.Run(gold).Score);
        var change = Engine.Run(gold with { ShotIndex = 1, BossState = opener.NextBoss });
        Assert.Equal(50, change.Score);
        Assert.Equal(10, Adjustment(change).Points);
        var repeat = Engine.Run(gold with { ShotIndex = 2, BossState = change.NextBoss, Cell = new(20, Trait.Gold) });
        Assert.Equal(24, repeat.Score);
        Assert.Equal(-16, Adjustment(repeat).Points);
    }

    [Fact]
    public void InspectorCapsCumulativePointsAndUnlocksImmediatelyWithoutReturningExcess()
    {
        var shot = new Shot(Line(), new(40), Load: TestLoad.Inspector, Quota: 101);
        var first = Engine.Run(shot);
        Assert.Equal(60, first.Score);
        Assert.Equal(1, first.NextBoss.Tracks);
        Assert.Equal(-20, Adjustment(first).Points);
        var second = Engine.Run(shot with { ShotIndex = 1, RoundPoints = first.Score, BossState = first.NextBoss });
        Assert.Equal(0, second.Score);
        var third = Engine.Run(shot with { Track = 1, ShotIndex = 2, RoundPoints = 60, BossState = second.NextBoss });
        Assert.Equal(80, third.Score);
        Assert.Equal(3, third.NextBoss.Tracks);
        Assert.Equal(0, Adjustment(third).Points);
        var both = Engine.Run(shot with { Cell = new(40, Trait.Twin) });
        Assert.Equal(80, both.Score);
        Assert.Equal(3, both.NextBoss.Tracks);
    }

    [Fact]
    public void InspectorRequiresPositiveOutputsAndCanTrackWithoutAQuota()
    {
        var shot = new Shot(Line(), new(-5, Trait.Inverse), Track: 1, Load: TestLoad.Inspector);
        Assert.Equal(0, Engine.Run(shot).NextBoss.Tracks);
        var r = Engine.Run(shot with { Plans = [Plan.Polarity] });
        Assert.Equal(2, r.NextBoss.Tracks);
        Assert.Equal(20, r.Score);
    }

    [Fact]
    public void MalformedOrMismatchedBossMemoryCannotEnterTheEngine()
    {
        var shot = new Shot(Line(), new(10));
        Assert.Throws<ArgumentException>(() => Engine.Run(shot with { ShotIndex = -1 }));
        Assert.Throws<ArgumentException>(() => Engine.Run(shot with { ShotIndex = Run.Shots }));
        Assert.Throws<ArgumentException>(() => Engine.Run(shot with { RoundPoints = -1 }));
        Assert.Throws<ArgumentException>(() => Engine.Run(shot with { Quota = -1 }));
        (TestLoad, BossState)[] invalid = [
            (TestLoad.Normal, new(Tracks: 1)), (TestLoad.Inspector, new(Tracks: 4)),
            (TestLoad.Resonance, new(LastTrait: (Trait)99)), (TestLoad.Backpressure, new(Pressure: 1)),
            (TestLoad.Tax, new(Bank: 100)), (TestLoad.Tax, new(Inlet: 2)),
            (TestLoad.Tax, new(Bank: -1, Inlet: 0)), (TestLoad.Tax, new(Bank: long.MaxValue, Inlet: 1))
        ];
        foreach (var (load, memory) in invalid)
            Assert.Throws<ArgumentException>(() => Engine.Run(shot with { Load = load, BossState = memory }));
    }
}
