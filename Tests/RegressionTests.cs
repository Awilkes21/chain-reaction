using Circuit;

namespace Circuit.Tests;

public class RegressionTests
{
    [Fact]
    public void DiskSaveReplacesOnlyWithSettledState()
    {
        string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            var g = new Run(27);
            Saves.Write(g, file);
            g.Fire(0);
            Saves.Write(g, file);
            Assert.Equal(Saves.Encode(g), Saves.Encode(Saves.Decode(File.ReadAllText(file))));
            Assert.False(File.Exists(file + ".tmp"));
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void CashCannotBeSpentTwiceAndSalesRemoveThePart()
    {
        var g = RunTests.Clear(27);
        var slot = Array.FindIndex(g.S.Rack.Bench, part => part == null);
        var kind = g.S.Stock[0]!.Part;
        Assert.True(g.Buy(0));
        Assert.Equal(kind, g.S.Rack.Bench[slot]!.Kind);
        var afterPurchase = Saves.Encode(g);
        Assert.False(g.Buy(3));
        Assert.Equal(afterPurchase, Saves.Encode(g));
        int cash = g.S.Cash;
        Assert.True(g.Sell(slot));
        Assert.False(g.Sell(slot));
        Assert.Null(g.S.Rack.Bench[slot]);
        Assert.Equal(cash + 1, g.S.Cash);
    }

    [Fact]
    public void RewiringNeverErasesMemory()
    {
        var game = new Run(27);
        game.S.Rack.Bench[2] = new(Part.Delay);
        game.Swap(14, 0);
        game.Fire(2);
        Assert.Equal(9, game.S.Rack.Board[0]!.Memory);
        Assert.True(game.Swap(0, 14));
        Assert.True(game.Swap(14, 2));
        Assert.Equal(9, game.S.Rack.Board[2]!.Memory);
        Assert.Equal(1, game.S.Rack.Board[2]!.Hits);
    }

    [Fact]
    public void FlywheelAndDividendOperateAtShotBoundaries()
    {
        var game = new Run(27);
        game.S.Plans.AddRange([Plan.Flywheel, Plan.Dividend]);
        var r = game.Fire(2);
        Assert.Equal(2, r.Cash);
        Assert.Equal(2, game.S.Cash);
        Assert.Equal(11, game.Energy);
        Assert.Equal(4, game.S.Carry);
        game.Fire(1);
        Assert.True(game.Next());
        Assert.Equal(7, game.Energy);
    }

    [Fact]
    public void FullBoardMonteCarloPreservesOrderingScoreAndLimits()
    {
        var dice = new Circuit.Dice(715);
        var plans = Catalog.Prints.Keys.ToArray();
        for (int i = 0; i < 1000; i++)
        {
            Chip?[] board = new Chip?[Engine.Slots];
            for (int j = 0; j < board.Length; j++)
            {
                var p = (Part)dice.Pick(Catalog.Parts.Count);
                board[j] = new(p, p != Part.Fork && dice.Pick(2) == 1);
            }
            dice.Shuffle(plans);
            var shot = new Shot(board, new(8, Trait.Twin), dice.Pick(2), dice.Pick(25),
                dice.Next(), plans[..dice.Pick(plans.Length + 1)], (TestLoad)dice.Pick(4));
            var result = Engine.Run(shot);
            Assert.Equal(result.Score, result.Events.Sum(e => e.Points));
            Assert.Equal(result.Events.ToArray(), Engine.Run(shot).Events.ToArray());
            Assert.InRange(result.Hits, 0, Engine.MaxHits);
            Assert.InRange(result.Outputs, 1, Engine.MaxSignals);
            Assert.All(result.Events, e => Assert.InRange(e.Energy, 0, Engine.MaxEnergy));
            Assert.All(result.Events.Where(e => e.Kind == ActionKind.Travel),
                e => Assert.Equal((e.From + 2) / 2, e.Slot / 2));
        }
    }
}
