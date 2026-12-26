using Circuit;
using System.Text.Json.Nodes;

namespace Circuit.Tests;

public class BossRunTests
{
    // Advance through real round transitions without making tests depend on a winning build.
    static Run At(TestLoad load)
    {
        var g = Enumerable.Range(1, 256).Select(i => new Run((uint)i, Difficulty.Standard))
            .First(run => run.Grid.Stations.Any(node => node.Round.Load == load));
        while (g.Round.Load != load)
        {
            g.S.Points = g.Round.Quota - 1;
            g.S.Total += g.S.Points;
            g.S.Hand[0] = new(8);
            g.Fire(0);
            // Avoid Mirror on negative inputs and Warm Start on repeated R6 hits.
            var core = g.NextSites.Where(s => s.Site == Site.Core && s.Core != Core.Mirror)
                .OrderByDescending(s => s.Core is Core.Coupler or Core.ThinFilm).FirstOrDefault();
            Assert.True(g.Next(core?.Lane), g.Error);
        }
        Assert.Equal(default(BossState), g.S.BossState);
        Assert.True(g.S.ExpandedBosses);
        return g;
    }

    static Run EmptyCircuit(TestLoad load)
    {
        var g = At(load);
        Assert.True(g.Swap(0, 14));
        Assert.True(g.Swap(4, 15));
        return g;
    }

    // Check preview purity, replay the same shot from a save, then compare all settled state.
    static Result Shoot(Run g, Cell cell)
    {
        g.S.Hand[0] = cell;
        var before = Saves.Encode(g);
        var preview = g.Preview(0);
        Assert.Equal(before, Saves.Encode(g));
        var resumed = Saves.Decode(before);
        Assert.Equal(g.Round, resumed.Round);
        var shot = g.Fire(0);
        var replay = resumed.Fire(0);
        Assert.Equal(preview.Events, shot.Events);
        Assert.Equal(preview.Board, shot.Board);
        Assert.Equal(preview.NextBoss, shot.NextBoss);
        Assert.Equal(shot.NextBoss, g.S.BossState);
        Assert.Equal(shot.Events.Sum(e => e.Points), shot.Score);
        Assert.Equal(shot.Events, replay.Events);
        Assert.Equal(Saves.Encode(g), Saves.Encode(resumed));
        return shot;
    }

    [Theory]
    [InlineData(1, TestLoad.Thermal, TestLoad.Switchback)]
    [InlineData(3, TestLoad.Thermal, TestLoad.Limiter)]
    [InlineData(8, TestLoad.Friction, TestLoad.Limiter)]
    [InlineData(14, TestLoad.Friction, TestLoad.Switchback)]
    public void MissingRosterFlagRetainsTheOriginalSeededEncounters(int seed, TestLoad middle, TestLoad final)
    {
        var g = new Run((uint)seed, Difficulty.Standard);
        var old = JsonNode.Parse(Saves.Encode(g))!.AsObject();
        old.Remove("ExpandedBosses");
        old.Remove("BossState");
        var restored = Saves.Decode(old.ToJsonString());
        restored = Saves.Decode(Saves.Encode(restored));
        Assert.False(restored.S.ExpandedBosses);
        Assert.Equal(TestLoad.Sag, restored.Grid.At(2, 1)!.Round.Load);
        Assert.Equal(middle, restored.Grid.At(5, 1)!.Round.Load);
        Assert.Equal(final, restored.Grid.At(8, 1)!.Round.Load);
        Assert.Equal(g.Grid.Stations.Select(s => (s.Id, s.Site, s.Core)), restored.Grid.Stations.Select(s => (s.Id, s.Site, s.Core)));
        Assert.Equal(g.S.Hand, restored.S.Hand);
        Assert.Equal(g.S.Pile, restored.S.Pile);
        Assert.Equal(g.Grid.Stations, Saves.Decode(Saves.Encode(g)).Grid.Stations);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BreakerOutageFollowsThePartAndExpiresEvenOnTheBench(bool sitOutOnBench)
    {
        var g = At(TestLoad.Breaker);
        Assert.True(g.S.Rack.Board[0]!.Tripped);
        Assert.True(g.Swap(0, 4));
        Assert.True(g.Swap(4, 14));
        Assert.True(g.Toggle(0));
        var first = Shoot(g, new(10));
        Assert.True(first.Board[0]!.Tripped);
        Assert.True(g.Swap(0, 15));
        g = Saves.Decode(Saves.Encode(g));
        var bench = g.S.Rack.Bench;
        Assert.True(bench[3]!.Tripped);
        var forged = bench.ToArray();
        forged[3] = forged[3]! with { Tripped = false };
        Assert.False(g.Edit(g.S.Rack with { Bench = forged }));
        if (!sitOutOnBench) Assert.True(g.Swap(15, 2));
        var second = Shoot(g, new(10));
        Assert.Equal(0, second.Hits);
        Assert.Equal(12, Assert.Single(second.Events, e => e.Kind == ActionKind.Output).Slot);
        Assert.True(bench[3]!.Tripped);
        if (sitOutOnBench) Assert.True(g.Swap(15, 2));
        Assert.False(g.S.Rack.Board[2]!.Tripped);
        g.S.Total += g.Round.Quota - 1 - g.S.Points;
        g.S.Points = g.Round.Quota - 1;
        var third = Shoot(g, new(10));
        Assert.Equal(1, third.Hits);
        Assert.Equal(13, Assert.Single(third.Events, e => e.Kind == ActionKind.Output).Slot);
        Assert.True(g.Shopping);
        g = Saves.Decode(Saves.Encode(g));
        Assert.True(g.Next());
        Assert.False(g.S.Rack.Board[2]!.Tripped);
    }

    [Fact]
    public void BackpressureTightensAfterOverspendAndReleasesAfterComplying()
    {
        var g = At(TestLoad.Backpressure);
        g.S.Rack.Board[2] = g.S.Rack.Board[6] = new(Part.Gain);
        var first = Shoot(g, new(1));
        Assert.Equal(7, first.Spent);
        Assert.Equal(54, first.Score); // 40 output + 20 Focus, then a 10% reduction.
        Assert.Equal(2, g.S.BossState.Pressure);

        g = Saves.Decode(Saves.Encode(g));
        Assert.True(g.Swap(0, 14)); // 6E would have been safe before the overspend.
        g.S.Hand[0] = new(5);
        Assert.Equal(48, g.Preview(0).Score);
        Assert.True(g.Swap(6, 15));
        var second = Shoot(g, new(5));
        Assert.Equal(4, second.Spent);
        Assert.Equal(30, second.Score);
        Assert.Equal(0, g.S.BossState.Pressure);
        Assert.True(g.Swap(15, 6));
        Assert.Equal(60, Shoot(g, new(5)).Score);
    }

    [Fact]
    public void BackpressurePersistsInTheShopButNotTheFollowingRound()
    {
        var g = At(TestLoad.Backpressure);
        g.S.Rack.Board[2] = g.S.Rack.Board[6] = new(Part.Gain);
        g.S.Points = g.Round.Quota - 1;
        g.S.Total += g.S.Points;
        Shoot(g, new(1));
        g = Saves.Decode(Saves.Encode(g));
        Assert.True(g.Shopping);
        Assert.Equal(2, g.S.BossState.Pressure);
        Assert.True(g.Next());
        Assert.Equal(default(BossState), g.S.BossState);
    }

    [Fact]
    public void PhaseShiftUsesTheSavedShotNumberAndCanBeMetByChangingTrack()
    {
        var g = EmptyCircuit(TestLoad.PhaseShift);
        foreach (int boosted in new[] { 1, 0, 1 })
        {
            g = Saves.Decode(Saves.Encode(g));
            g.S.Hand[0] = new(20);
            Assert.Equal(24, g.Preview(0).Score);
            Assert.True(g.Edit(g.S.Rack with { Track = boosted }));
            Assert.Equal(50, Shoot(g, new(20)).Score);
        }
    }

    [Fact]
    public void TaxCarriesUncollectedPaymentsUntilAPositiveInletSwitch()
    {
        var g = EmptyCircuit(TestLoad.Tax);
        Assert.Equal(12, Shoot(g, new(10)).Score);
        Assert.Equal(new BossState(Bank: 8, Inlet: 0), g.S.BossState);
        Assert.Equal(12, Shoot(g, new(10)).Score);
        Assert.Equal(new BossState(Bank: 16, Inlet: 0), g.S.BossState);
        g = Saves.Decode(Saves.Encode(g));
        Assert.True(g.Edit(g.S.Rack with { Track = 1 }));
        g.S.Hand[0] = new(-10, Trait.Inverse);
        var empty = g.Preview(0);
        Assert.Equal(0, empty.Score);
        Assert.Equal(g.S.BossState, empty.NextBoss);
        Assert.Equal(36, Shoot(g, new(10)).Score);
        Assert.Equal(new BossState(Inlet: 1), g.S.BossState);
        Assert.Equal(60, g.S.Points);
    }

    [Fact]
    public void ResonanceTracksTheActualLeadAcrossReloads()
    {
        var g = EmptyCircuit(TestLoad.Resonance);
        g.S.Hand[0] = new(5);
        g.S.Hand[1] = new(5, Trait.Charged);
        Assert.Equal(12, g.Preview(0, partner: 1).Score);
        Assert.Equal(20, g.Preview(1, partner: 0).Score);
        Assert.Equal(20, Shoot(g, new(10, Trait.Gold)).Score);
        Assert.Equal(Trait.Gold, g.S.BossState.LastTrait);
        g = Saves.Decode(Saves.Encode(g));
        g.S.Hand[0] = new(10, Trait.Gold);
        Assert.Equal(12, g.Preview(0).Score);
        Assert.Equal(25, Shoot(g, new(10)).Score);
        Assert.Equal(Trait.Plain, g.S.BossState.LastTrait);
        Assert.Equal(12, Shoot(g, new(10)).Score);
    }

    [Fact]
    public void InspectorCapsOneLaneThenCreditsTheOtherInFullAcrossShots()
    {
        var g = EmptyCircuit(TestLoad.Inspector);
        // 20 × 6 × 6 × 2 Focus earns 1440. Double the signal first to cross the 1800 cap.
        g.S.Rack.Board[0] = new(Part.Gain);
        g.S.Rack.Board[2] = g.S.Rack.Board[4] = new(Part.Fuse);
        g.S.Rack.Board[1] = g.S.Rack.Board[3] = new(Part.Fuse);
        Assert.Equal(g.Round.Quota * 3 / 5, Shoot(g, new(20)).Score);
        Assert.Equal(1, g.S.BossState.Tracks);
        g = Saves.Decode(Saves.Encode(g));
        Assert.Equal(0, Shoot(g, new(20)).Score);
        Assert.Equal(1, g.S.BossState.Tracks);
        Assert.True(g.Edit(g.S.Rack with { Track = 1 }));
        Assert.Equal(1440, Shoot(g, new(20)).Score);
        Assert.Equal(3, g.S.BossState.Tracks);
        Assert.Equal(Phase.Won, Saves.Decode(Saves.Encode(g)).S.Phase);
    }

    [Fact]
    public void SavesRejectForeignImpossibleAndPrematureBossMemory()
    {
        static void Reject(Run g, params BossState[] invalid)
        {
            var original = g.S.BossState;
            foreach (var state in invalid)
            {
                g.S.BossState = state;
                Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
            }
            g.S.BossState = original;
        }

        var pressure = At(TestLoad.Backpressure);
        Reject(pressure, new BossState(Pressure: 2));
        Shoot(pressure, new(8));
        Reject(pressure, new(Pressure: 1), new(Tracks: 1), new(LastTrait: Trait.Plain), new(Inlet: 0));

        var tax = At(TestLoad.Tax);
        Reject(tax, new BossState(Inlet: 0));
        Shoot(tax, new(8));
        Reject(tax, default, new(Bank: 1), new(Bank: -1, Inlet: 0), new(Bank: long.MaxValue, Inlet: 0), new(Inlet: 2));

        var resonance = At(TestLoad.Resonance);
        Reject(resonance, new BossState(LastTrait: Trait.Gold));
        Shoot(resonance, new(8));
        Reject(resonance, default, new(LastTrait: (Trait)999));

        var inspector = At(TestLoad.Inspector);
        Reject(inspector, new BossState(Tracks: 1));
        Shoot(inspector, new(8));
        Reject(inspector, new BossState(Tracks: 4));
        inspector.S.Points = inspector.Round.Quota * 3 / 5 + 1;
        inspector.S.Total += inspector.S.Points;
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(inspector)));
    }

    [Fact]
    public void BreakerForecastCountsHitsOnTheBenchAndResetsMemoryBeforeDisabling()
    {
        var g = Enumerable.Range(1, 200).Select(i => new Run((uint)i, Difficulty.Standard))
            .First(g => g.Grid.At(5, 1)!.Round.Load == TestLoad.Breaker);
        while (g.S.Index < 5)
        {
            g.S.Points = g.Round.Quota - 1;
            g.S.Total += g.S.Points;
            g.S.Hand[0] = new(9);
            g.Fire(0);
            if (g.S.Index == 4)
            {
                Assert.Equal(5, g.StageBoss.Index);
                Assert.Equal(0, Run.BreakerTarget(g.S.Rack));
                g.S.Rack.Bench[2] = new(Part.Delay, Hits: 4, Memory: 19);
                Assert.Equal(14, Run.BreakerTarget(g.S.Rack));
                g = Saves.Decode(Saves.Encode(g));
            }
            Assert.True(g.Next());
        }
        g = Saves.Decode(Saves.Encode(g));
        Assert.Equal(new Chip(Part.Delay, Tripped: true), g.S.Rack.Bench[2]);
        Shoot(g, new(5));
        Assert.False(g.S.Rack.Bench[2]!.Tripped);
    }

    [Fact]
    public void SavesRejectExtraOrUnworkedTrippedPartsEvenOnTheBench()
    {
        var g = At(TestLoad.Breaker);
        g.S.Rack.Bench[2] = new(Part.Bias, Hits: 1, Tripped: true);
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
        g.S.Rack.Bench[2] = null;
        Shoot(g, new(10));
        var tripped = Array.FindIndex(g.S.Rack.Board, c => c?.Tripped == true);
        Assert.True(g.Swap(tripped, 14));
        g.S.Rack.Bench[3] = new(Part.Gain, Hits: 1, Tripped: true);
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
        g.S.Rack.Bench[3] = null;
        g.S.Rack.Bench[2] = g.S.Rack.Bench[2]! with { Hits = 0 };
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));

        g = At(TestLoad.PhaseShift);
        Shoot(g, new(10));
        g.S.Rack.Board[0] = g.S.Rack.Board[0]! with { Tripped = true };
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
    }
}
