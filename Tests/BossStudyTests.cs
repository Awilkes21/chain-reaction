using Circuit;

namespace Circuit.Tests;

public class BossStudyTests
{
    [Fact]
    public void UnknownBossesLeaveTheFivePublishedColumnsOff()
    {
        string[] columns = ["boss.Sag", "boss.Friction", "boss.Limiter", "boss.Thermal", "boss.Switchback"];
        Assert.Equal(columns, ShopFeatures.Names.Where(n => n.StartsWith("boss.")));
        var game = Enumerable.Range(1, 100).Select(i => new Run((uint)i, Difficulty.Redline))
            .First(g => g.Grid.At(5, 1)!.Round.Load is TestLoad.Breaker or TestLoad.Backpressure or TestLoad.PhaseShift &&
                        g.Grid.At(8, 1)!.Round.Load is TestLoad.Tax or TestLoad.Resonance or TestLoad.Inspector);
        for (int i = 0; i < 3; i++)
        {
            if (i != 0) Assert.True(game.Next());
            game.S.Points = game.Round.Quota - 1;
            game.S.Hand[0] = new(8);
            game.Fire(0);
        }
        var state = ShopFeatures.Read(game);
        foreach (string name in columns) Assert.Equal(0d, state[Array.IndexOf(ShopFeatures.Names, name)]);
    }

    [Fact]
    public void AssignmentAndEligibilitySurviveEarlyLossesAndOneShotClears()
    {
        var game = new Run(15, Difficulty.Redline);
        foreach (string profile in new[] { "standard", "expert" })
        {
            var sample = Pressure.Play(15, profile, Difficulty.Redline);
            foreach (int i in new[] { 2, 5, 8 })
                Assert.Equal(game.Grid.At(i, 1)!.Round.Load, sample.Rounds[i].Boss);
        }
        Pressure.RoundData missed = new(0, false, false, 0, 0, 0, TestLoad.Tax, false);
        var clear = missed with { Shots = 1, Clear = true };
        var response = clear with { Shots = 2, Eligible = true, Adapted = true };
        Assert.Equal("reach=2/3 clear=2/2 one=1/2 adapted=1/1", BossStudy.Report([missed, clear, response]));
    }

    [Fact]
    public void BreakerCountsAvoidingAnExistingTripAndBackpressureChecksTheReducedLimit()
    {
        var shot = new Shot(Layout.Starter().Board, new(8), Load: TestLoad.Breaker);
        var first = Engine.Run(shot);
        Assert.Null(BossStudy.Response(shot.Load, 1, null, first));
        var second = shot with { Board = first.Board, ShotIndex = 1 };
        Assert.False(BossStudy.Response(shot.Load, 2, first, Engine.Run(second)));
        Assert.True(BossStudy.Response(shot.Load, 2, first, Engine.Run(second with { Track = 1 })));

        var board = new Chip?[Engine.Slots];
        for (int i = 0; i < 8; i += 2) board[i] = new(Part.Gain);
        shot = new Shot(board, new(8), Load: TestLoad.Backpressure, Energy: 10);
        first = Engine.Run(shot);
        Assert.False(BossStudy.Response(shot.Load, 1, null, first));
        board[6] = null; // 6E would be safe on the opening shot.
        second = shot with { BossState = first.NextBoss, ShotIndex = 1 };
        Assert.False(BossStudy.Response(shot.Load, 2, first, Engine.Run(second)));
        board[4] = null;
        Assert.True(BossStudy.Response(shot.Load, 2, first, Engine.Run(second)));
    }

    [Theory]
    [InlineData(TestLoad.Tax)]
    [InlineData(TestLoad.Inspector)]
    [InlineData(TestLoad.PhaseShift)]
    public void MirroringPreservesTheMachineAndChangesTheLaneResponse(TestLoad load)
    {
        var rack = Layout.Starter();
        var mirrored = Tactics.Mirror(rack);
        Assert.Equal(rack.Board, Tactics.Mirror(mirrored).Board);
        Assert.Same(rack.Bench, mirrored.Bench);
        var shot = new Shot(rack.Board, new(8), Load: load, Quota: 500);
        var first = Engine.Run(shot);
        if (load == TestLoad.PhaseShift)
        {
            Assert.False(BossStudy.Response(load, 1, null, first));
            Assert.True(BossStudy.Response(load, 1, null, Engine.Run(shot with { Board = mirrored.Board, Track = mirrored.Track })));
            return;
        }
        var next = shot with { BossState = first.NextBoss, RoundPoints = first.Score, ShotIndex = 1 };
        Assert.False(BossStudy.Response(load, 2, first, Engine.Run(next)));
        Assert.True(BossStudy.Response(load, 2, first, Engine.Run(next with { Board = mirrored.Board, Track = mirrored.Track })));
    }

    [Fact]
    public void StandardLocalSearchCanRecoverATaxBankWithoutChangingTheDeck()
    {
        var g = Enumerable.Range(1, 100).Select(i => new Run((uint)i, Difficulty.Standard))
            .First(g => g.Grid.At(8, 1)!.Round.Load == TestLoad.Tax);
        while (g.S.Index < 8)
        {
            g.S.Points = g.Round.Quota - 1;
            g.S.Total += g.S.Points;
            g.S.Hand[0] = new(9);
            g.Fire(0);
            Assert.True(g.Next());
        }
        var study = new Study("standard");
        study.Begin();
        var shots = new List<Result>();
        Simulation.Play(g.S.Seed, "bench", false, (_, shot) => shots.Add(shot), study, g);
        Assert.True(shots[0].NextBoss.Bank > 0);
        Assert.True(BossStudy.Response(TestLoad.Tax, 2, shots[0], shots[1]));
    }

    [Fact]
    public void ResonanceRequiresAChangedLeadAfterTheOpener()
    {
        var shot = new Shot(Layout.Starter().Board, new(6, Trait.Gold), Load: TestLoad.Resonance);
        var first = Engine.Run(shot);
        Assert.Null(BossStudy.Response(shot.Load, 1, null, first));
        var second = shot with { BossState = first.NextBoss, ShotIndex = 1 };
        Assert.False(BossStudy.Response(shot.Load, 2, first, Engine.Run(second)));
        Assert.True(BossStudy.Response(shot.Load, 2, first, Engine.Run(second with { Cell = new(6) })));
    }
}
