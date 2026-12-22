using Circuit;
using static Circuit.Part;

namespace Circuit.Tests;

public class InteractionTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void BusCollectsBothLanesIntoItsOwnTrack(int lane)
    {
        var board = new Chip?[12];
        board[lane] = new(Bus);
        var shot = new Shot(board, new(4, Trait.Twin));
        var result = Engine.Run(shot);
        Assert.Equal(1, result.Outputs);
        Assert.Equal(28, result.Score);
        Assert.Equal(6, result.Energy);
        var merge = Assert.Single(result.Events, e => e.Kind == ActionKind.Merge);
        Assert.Equal(lane, merge.Slot);
        Assert.Equal(14, merge.After);
        Assert.Equal(2, result.Events.Count(e => e.Kind == ActionKind.Travel && e.Slot == lane));
        Assert.Equal(lane, Assert.Single(result.Events, e => e.Kind == ActionKind.Output).Generation);
        board[lane ^ 1] = new(Bias);
        Assert.Equal(2, Engine.Run(shot).Outputs);
    }

    [Fact]
    public void MovingBusOntoTheCopySideKeepsAPartnerWithoutChangingOutput()
    {
        var board = new Chip?[12];
        board[0] = new(Bus);
        var shot = new Shot(board, new(4, Trait.Twin), Partner: new(4, Trait.Charged), Plans: [Plan.Return]);
        var lead = Engine.Run(shot);
        (board[0], board[1]) = (board[1], board[0]);
        var copy = Engine.Run(shot);
        Assert.Equal(44, lead.Score);
        Assert.Equal(lead.Score, copy.Score);
        Assert.Equal(HeldCell.None, lead.Kept);
        Assert.Equal(HeldCell.Partner, copy.Kept);
        Assert.Equal(lead.Energy + 1, copy.Energy);
    }

    [Fact]
    public void AnUnpoweredBusCannotStealTheOtherLane()
    {
        var board = new Chip?[12];
        board[1] = new(Bus);
        var shot = new Shot(board, new(4, Trait.Twin), Energy: 2, HotSlot: 1, Load: TestLoad.Friction);
        var dry = Engine.Run(shot);
        Assert.Equal(2, dry.Outputs);
        Assert.Equal(2, dry.Energy);
        Assert.Equal(1, dry.Bypasses);
        Assert.Equal(1, Engine.Run(shot with { Cores = Core.Flyback }).Outputs);
        Assert.Equal(1, Engine.Run(shot with { Energy = 3 }).Outputs);
    }

    [Theory]
    [InlineData(5, Trait.Plain, 4)]
    [InlineData(6, Trait.Plain, 2)]
    [InlineData(8, Trait.Live, 4)]
    [InlineData(8, Trait.Charged, 2)]
    public void TapPreparesASignalForPaidHits(int value, Trait trait, int bonus)
    {
        var board = new Chip?[12];
        board[0] = new(Tap);
        board[2] = new(Gain);
        var r = Engine.Run(new(board, new(value, trait)));
        Assert.Contains(r.Events, e => e.Kind == ActionKind.Hit && e.Part == Tap && e.LiveBonus == bonus);
        Assert.Equal(2 * value + bonus, Assert.Single(r.Events, e => e.Kind == ActionKind.Output).Points);
    }

    [Fact]
    public void LiveDischargesAtFuseAndOnlyTheLaterBurnPaysSalvage()
    {
        var board = new Chip?[12];
        board[0] = new(Fuse);
        board[2] = new(Bias);
        var shot = new Shot(board, new(6, Trait.Live), Plans: [Plan.Salvage]);
        var safe = Engine.Run(shot);
        Assert.Equal(0, safe.Cash);
        Assert.Equal(32, safe.Score);
        Assert.NotNull(safe.Board[0]);
        var burn = Engine.Run(shot with { Board = safe.Board, Cell = new(6) });
        Assert.Null(burn.Board[0]);
        Assert.Equal(3, burn.Cash);
        Assert.Equal(80, burn.Score);
        Assert.Single(burn.Events, e => e.Kind == ActionKind.Burn);
    }

    [Fact]
    public void TapDischargeConsumesBothLiveLayersAndNeverRetriggersFuse()
    {
        var board = new Chip?[12];
        board[0] = new(Tap);
        board[2] = board[4] = new(Fuse);
        var shot = Engine.Run(new(board, new(4), Plans: [Plan.Echo, Plan.Salvage]));
        Assert.NotNull(shot.Board[2]);
        Assert.Null(shot.Board[4]);
        Assert.Equal(144, shot.Score);
        Assert.Equal(3, shot.Cash);
    }

    [Fact]
    public void FlywheelReusesSmallSinglesInPlaceWithNoExtraDraw()
    {
        var g = new Run(9);
        g.S.Hand[0] = new(5, Trait.Gold);
        g.S.Plans.Add(Plan.Flywheel);
        var start = Saves.Encode(g);
        var shot = g.Preview(0);
        Assert.Equal(start, Saves.Encode(g));
        Assert.Equal(HeldCell.Lead, shot.Kept);
        var before = g.S.Pile.ToArray();
        Assert.Equal(shot.Events, g.Fire(0).Events);
        g = Saves.Decode(Saves.Encode(g));
        Assert.Equal(new Cell(5, Trait.Gold), g.S.Hand[0]);
        Assert.Equal(before, g.S.Pile);
        Assert.Equal(4, g.S.Carry);
        g.S.Hand[0] = new(6, Trait.Gold);
        Assert.Equal(HeldCell.None, g.Fire(0).Kept);
        Assert.Equal(before[0], g.S.Hand[0]);
        var empty = new Chip?[12];
        Assert.Equal(HeldCell.None, Engine.Run(new(empty, new(5), Energy: 2, Plans: [Plan.Flywheel])).Kept);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void ReturnPathRetainsPartnerWhenACopyPays(int i, int j)
    {
        var g = new Run(7);
        g.S.Plans.Add(Plan.Return);
        g.S.Hand[i] = new(4, Trait.Twin);
        var hold = g.S.Hand[j] = new(4, Trait.Charged);
        Assert.Equal(HeldCell.None, g.Preview(i, partner: j).Kept);
        Assert.True(g.Swap(0, 1));
        var draw = g.S.Pile[0];
        var result = g.Fire(i, j);
        Assert.Equal(HeldCell.Partner, result.Kept);
        Assert.Equal(hold, g.S.Hand[j]);
        Assert.Equal(draw, g.S.Hand[i]);
        Assert.Equal(5, g.S.Hand.Count);
        Assert.Equal(4, g.S.Pile.Count);
        Assert.Single(result.Events, e => e.Kind == ActionKind.Keep);
        Assert.Equal(Saves.Encode(g), Saves.Encode(Saves.Decode(Saves.Encode(g))));
    }
}
