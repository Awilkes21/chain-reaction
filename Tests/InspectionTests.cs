using Circuit;

namespace Circuit.Tests;

public class InspectionTests
{
    [Theory]
    [InlineData(212, 424)]
    [InlineData(213, 425)]
    [InlineData(500, 712)]
    [InlineData(800, 1012)]
    public void InspectionOnlyReducesExcessAndKeepsLedgerExact(int amount, long expected)
    {
        var r = Engine.Run(new(new Chip?[12], new(amount), Inspection: Run.Rounds[6]));
        Assert.Equal(expected, r.Score);
        Assert.Equal(expected, r.Events.Sum(e => e.Points));
        Assert.Equal(amount * 2 > 425, r.Events.Any(e => e.Kind == ActionKind.Inspection));
    }

    [Fact]
    public void EitherInverseOrMixedFeedCanPassWithoutRemovingInverseFromDeck()
    {
        var order = Run.Rounds[6];
        var shot = new Shot(new Chip?[12], new(200), Inspection: order, Cores: Core.Coupler);
        foreach (var cell in new[] { new Cell(-200, Trait.Inverse), new Cell(200, Trait.Gold) })
        {
            var result = Engine.Run(shot with { Partner = cell });
            Assert.Equal(800, result.Score);
            Assert.True(order.Filled(result, shot.Cell, cell));
            Assert.DoesNotContain(result.Events, e => e.Kind == ActionKind.Inspection);
        }
        Assert.Equal(612, Engine.Run(shot with { Partner = new Cell(200) }).Score);
    }

    [Fact]
    public void InspectionUsesTheActualContractAndHonorsAnEmptyEnergyMeter()
    {
        var contract = new Station(7, 1, Site.Overload);
        Assert.True(contract.Inspected);
        var shot = new Shot(new Chip?[12], new(500), Inspection: contract.Round);
        Assert.Equal(890, Engine.Run(shot).Score);
        Assert.Equal(750, Engine.Run(shot with { Energy = 0 }).Score);
        Assert.Equal(800, Engine.Run(shot with { Inspection = Run.Rounds[7] }).Score);
    }

    [Fact]
    public void AfterFirstShotInspectionExpiresEvenThroughReload()
    {
        var g = new Run(27);
        while (g.S.Index < 6)
        {
            g.S.Points = g.Round.Quota - 1;
            g.S.Total += g.S.Points;
            g.S.Hand[0] = new(4);
            g.Fire(0);
            Assert.True(g.Next());
        }
        for (int i = 0; i < 4; i++) g.S.Rack.Board[i * 2] = new(Part.Gain);
        g.S.Capacity = 11;
        g.S.Hand[0] = new(20);
        var before = g.Preview(0);
        Assert.Equal(452, before.Score);
        Assert.Equal(before.Events, g.Fire(0).Events);
        g = Saves.Decode(Saves.Encode(g));
        g.S.Hand[0] = new(20);
        Assert.Equal(480, g.Fire(0).Score);
        Assert.True(g.Shopping);
        Assert.False(g.S.Filled);
    }

    [Fact]
    public void DraftPairChecksBothOrdersAndExcludesTheRemovedSlot()
    {
        var game = RunTests.Clear();
        game.S.Cells = [new(7), new(4), new(3), new(6), new(5)];
        var candidate = new Cell(-7, Trait.Inverse);
        var snapshot = Saves.Encode(game);
        var best = game.BestLink(candidate);
        Assert.Equal(new Cell(7), best!.Value.Lead);
        Assert.Equal(candidate, best.Value.Partner);
        Assert.Null(game.BestLink(candidate, 0));
        Assert.Equal(snapshot, Saves.Encode(game));
        game.S.Rack.Board[0] = new(Part.Rectifier);
        Assert.Equal(candidate, game.BestLink(candidate)!.Value.Lead);

    }

    [Fact]
    public void SoloTestIsPureAndUsesFreshMemoryAndNextJitterOnANormalRoute()
    {
        var g = RunTests.Clear(9);
        g.S.Rack.Board[0] = new(Part.Coil, Hits: 4);
        g.S.Rack.Board[2] = new(Part.Dice, JitterId: 1);
        g.S.JittersIssued = 1;
        var before = Saves.Encode(g);
        var first = g.TestCell(g.S.Draft[0]);
        Assert.Equal(1, first.Board[0]!.Hits);
        Assert.Equal(before, Saves.Encode(g));
        var cell = g.S.Draft[0];
        Assert.True(g.DraftCell(0, 9));
        Assert.True(g.Next());
        Assert.Equal(first.Events, g.Preview(g.S.Hand.IndexOf(cell)).Events);
        Assert.Throws<InvalidOperationException>(() => g.TestCell(cell));
    }
}
