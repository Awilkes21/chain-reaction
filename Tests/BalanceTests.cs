using Circuit;
using static Circuit.Part;

namespace Circuit.Tests;

public class BalanceTests
{
    [Theory]
    [InlineData(5, 2, 0)]
    [InlineData(-5, -2, 1)]
    [InlineData(1, 1, 1)]
    [InlineData(-1, -1, 0)]
    [InlineData(0, 0, 1)]
    public void ForkOnlyAttenuatesTheNewBranch(int input, int expected, int lane)
    {
        var board = new Chip?[Engine.Slots];
        board[lane] = new(Fork);
        var shot = Engine.Run(new(board, new(input), Track: lane));
        var copy = Assert.Single(shot.Events, e => e.Kind == ActionKind.Copy);
        Assert.Equal(((long)input, (long)expected, 1), (copy.Before, copy.After, copy.Generation));
        Assert.Contains(shot.Events, e => e.Kind == ActionKind.Output && e.Slot == Engine.Slots + lane &&
            e.Before == input && e.Generation == 0);
        Assert.Contains(shot.Events, e => e.Kind == ActionKind.Output && e.Slot == Engine.Slots + 1 - lane &&
            e.Before == expected && e.Generation == 1);
        Assert.Equal(5, shot.Energy);
    }

    [Fact]
    public void EchoAndLaterForksHalveLocallyWhileBlueprintsCopyInFull()
    {
        var board = new Chip?[Engine.Slots];
        board[0] = board[3] = new(Fork);
        var shot = Engine.Run(new(board, new(38), Energy: 12, Plans: [Plan.Echo, Plan.Tripwire, Plan.Aftershock]));
        var copies = shot.Events.Where(e => e.Kind == ActionKind.Copy).ToArray();
        Assert.Equal([19L, 19, 9, 19, 9], copies.Where(e => e.Plan == null).Select(e => e.After).ToArray());
        Assert.Contains(copies, e => e.Plan == Plan.Tripwire && e.After == 38 && e.Before == 38);
        Assert.Contains(copies, e => e.Plan == Plan.Aftershock && e.After == 19 && e.Before == 19);
        Assert.Contains(copies, e => e.Generation == 2 && e.Before == 19 && e.After == 9);
    }

    [Fact]
    public void StarterHasTwoWaysToEarnIntakeOrderAndRelayMakesTheBranchCount()
    {
        var game = new Run(1);
        game.S.Hand[0] = new(8);
        Assert.Equal(36, game.Preview(0).Score);
        Assert.True(game.Swap(13, 6));
        var focus = game.Preview(0);
        Assert.Equal(44, focus.Score);
        Assert.True(game.Round.Filled(focus, new(8)));
        Assert.False(game.Round.Filled(focus with { Score = 43 }, new(8)));
        Assert.True(game.Undo());
        Assert.True(game.Swap(12, 6));
        var split = game.Preview(0);
        Assert.Equal(36, split.Score);
        Assert.True(game.Round.Filled(split, new(8)));
        game.S.Rack.Board[9] = new(Relay);
        Assert.Equal(60, game.Preview(0).Score);
    }

    [Fact]
    public void RatchetCountsRawPointsForSinglePulseAndAcceptsFourOutputs()
    {
        var order = Run.Rounds[5];
        var board = new Chip?[Engine.Slots];
        Result SinglePulse(int value) => Engine.Run(new(board, new(value), Load: order.Load));
        Assert.False(order.Filled(SinglePulse(199), new(199)));
        Assert.True(order.Filled(SinglePulse(200), new(200)));
        board[0] = board[1] = new(Fork);
        var pair = new Cell(4, Trait.Twin);
        Assert.True(order.Filled(Engine.Run(new(board, pair, Load: order.Load)), pair));
    }

    [Fact]
    public void PredictedRewardMatchesPaymentWithGoldAndPreviouslyFilledOrder()
    {
        var game = new Run(1);
        game.Swap(12, 6);
        game.S.Hand[0] = new(9);
        Assert.Equal(default, game.ForecastPayout(game.Preview(0), 0));
        game.Fire(0);
        Assert.True(game.S.Filled);
        game.S.Hand[0] = new(5, Trait.Gold);
        var preview = game.Preview(0);
        var predicted = game.ForecastPayout(preview, 0);
        Assert.Equal(new Payout(5, 1, 2, 0), predicted);
        game.Fire(0);
        Assert.Equal(predicted.Total + 2, game.S.Cash);
        var saved = Saves.Decode(Saves.Encode(game));
        Assert.Equal(1, saved.SpeedEarnings);
        Assert.Equal(predicted, saved.Reward);
        Assert.True(saved.Next());
        Assert.Equal(1, saved.SpeedEarnings);
    }

    [Fact]
    public void JitterIdentitySurvivesMoveUndoAndSaveAndChangesOnlyOnAcquisition()
    {
        var game = RunTests.Clear();
        game.S.Cash = 10;
        for (int i = 0; i < 2; i++)
        {
            game.S.Stock[i] = new(4, Part: Part.Dice);
            Assert.True(game.Buy(i));
        }
        Assert.Equal(1, game.S.Rack.Bench[0]!.JitterId);
        Assert.Equal(2, game.S.Rack.Bench[2]!.JitterId);
        Assert.True(game.Next());
        Assert.True(game.Swap(12, 2));
        game.S.Hand[0] = new(8);
        uint seed = game.ShotSeed;
        long Multiplier()
        {
            var hit = game.Preview(0).Events.Single(e => e.Kind == ActionKind.Hit && e.Part == Part.Dice);
            return hit.After / hit.Before;
        }
        long roll = Multiplier();
        Assert.Equal(Catalog.JitterMultiplier(Catalog.JitterRoll(seed, 1)), roll);
        Assert.True(game.Swap(2, 4));
        Assert.Equal(roll, Multiplier());
        Assert.True(game.Undo());
        Assert.Equal(roll, Multiplier());
        game = Saves.Decode(Saves.Encode(game));
        Assert.Equal(roll, Multiplier());
        var preview = game.Preview(0);
        Assert.Equal(preview.Events, game.Fire(0).Events);
        Assert.NotEqual(seed, game.ShotSeed);
        game.S.Rack.Bench[2] = new(Part.Dice, JitterId: 1);
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(game)));
    }

    [Fact]
    public void JitterCanRollFourAndEchoRepeatsTheSameMultiplier()
    {
        var board = new Chip?[Engine.Slots];
        board[0] = new(Part.Dice, JitterId: 1);
        var seed = Enumerable.Range(0, 100).Select(i => (uint)i)
            .First(s => Catalog.JitterRoll(s, 1) == 3 && Catalog.JitterRoll(s, 2) != 3);
        var result = Engine.Run(new(board, new(5), Seed: seed, Plans: [Plan.Echo]));
        Assert.Equal([20L, 80], result.Events.Where(e => e.Kind == ActionKind.Hit).Select(e => e.After).ToArray());
    }

    [Fact]
    public void ShopReplaysUseTheOriginalShotAndLeaveTheRunAndRerollsUntouched()
    {
        var g = new Run(27);
        g.S.Hand[0] = new(9);
        g.S.Rack.Board[2] = g.S.Rack.Board[6] = new(Gain);
        g.S.Rack.Board[8] = new(Bias);
        Assert.Null(g.PreviewUpgrade());
        var shot = g.Fire(0);
        Assert.Equal(1, shot.Bypasses);
        Assert.True(g.Shopping);
        var snapshot = Saves.Encode(g);
        var saved = Saves.Decode(snapshot);
        Assert.Null(saved.PreviewUpgrade());
        Assert.Equal(0, g.PreviewUpgrade()!.Bypasses);
        var echo = g.PreviewUpgrade(Plan.Echo)!;
        Assert.True(echo.Score > shot.Score);
        Assert.Equal(snapshot, Saves.Encode(g));
        Assert.True(g.Reroll());
        Assert.True(saved.Reroll());
        Assert.Equal(Saves.Encode(saved), Saves.Encode(g));
        Assert.Equal(echo.Events, g.PreviewUpgrade(Plan.Echo)!.Events);
        Assert.True(g.Next());
        Assert.Null(g.PreviewUpgrade());
    }

    [Fact]
    public void SalvageAlwaysHasAFuseAvailableWithoutRerollingOtherStock()
    {
        int substitutions = 0;
        for (uint seed = 1; seed <= 500; seed++)
        {
            var stock = Shop.Draw(seed, []);
            var original = Shop.Draw(seed, [], hasFuse: true);
            if (stock.Any(o => o?.Plan == Plan.Salvage))
                Assert.Contains(stock, o => o?.Part == Fuse);
            if (stock[2] != original[2])
            {
                substitutions++;
                Assert.Contains(stock, o => o?.Plan == Plan.Salvage);
                Assert.Equal(Fuse, stock[2]!.Part);
                original[2] = stock[2];
            }
            Assert.Equal(original, stock);
            Assert.Equal(3, stock.Take(3).Select(o => o!.Part).Distinct().Count());
            var full = Shop.Draw(seed, Catalog.Prints.Keys.Where(p => p != Plan.Salvage).ToArray());
            Assert.Equal(4, full.Where(o => o?.Part != null).Select(o => o!.Part).Distinct().Count());
        }
        Assert.True(substitutions > 0);
    }
}
