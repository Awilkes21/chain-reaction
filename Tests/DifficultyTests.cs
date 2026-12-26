using Circuit;
using static Circuit.Part;

namespace Circuit.Tests;

public class DifficultyTests
{
    static Run At(int index, Difficulty difficulty = Difficulty.Standard, uint seed = 1)
    {
        var g = new Run(seed, difficulty);
        while (g.S.Index < index)
        {
            var s = g.S;
            s.Points = g.Round.Quota - 1;
            s.Total += s.Points;
            s.Hand[0] = new(8);
            g.Fire(0);
            Assert.True(g.Next(), g.Error);
        }
        return g;
    }

    [Fact]
    public void SeededVariantsDoNotConsumeMapOrShopRandomness()
    {
        var variants = new HashSet<(TestLoad, TestLoad)>();
        for (uint seed = 1; seed <= 250; seed++)
        {
            var a = new PowerGrid(seed);
            var b = new PowerGrid(seed, difficulty: Difficulty.Standard);
            var c = new PowerGrid(seed, difficulty: Difficulty.Redline);
            Assert.Equal(a.Stations.Select(x => (x.Id, x.Site, x.Core)), b.Stations.Select(x => (x.Id, x.Site, x.Core)));
            Assert.Equal(b.Stations.Select(x => x.Round.Load), c.Stations.Select(x => x.Round.Load));
            Assert.Equal(a.Stations.Where(x => x.Index < 3), c.Stations.Where(x => x.Index < 3));
            variants.Add((b.At(5, 1)!.Round.Load, b.At(8, 1)!.Round.Load));
            Assert.Equal(TestLoad.Friction, a.At(5, 1)!.Round.Load);
            Assert.Equal(TestLoad.Limiter, a.At(8, 1)!.Round.Load);
        }
        Assert.Equal(25, variants.Count);
        var classic = At(3, Difficulty.Classic);
        foreach (var difficulty in Enum.GetValues<Difficulty>())
        {
            var g = At(3, difficulty);
            Assert.Equal(classic.S.Cash, g.S.Cash);
            Assert.Equal(classic.S.Hand, g.S.Hand);
            Assert.Equal(classic.S.Pile, g.S.Pile);
            Assert.Equal(classic.ShotSeed, g.ShotSeed);
        }
    }

    [Theory]
    [InlineData(Difficulty.Classic, 5, 5, 1800)]
    [InlineData(Difficulty.Standard, 5, 4, 3000)]
    [InlineData(Difficulty.Overtime, 4, 4, 5500)]
    [InlineData(Difficulty.Redline, 4, 4, 23500)]
    public void ContractsAndIncomeUseTheActualSchedule(Difficulty mode, int pay4, int pay5, int final)
    {
        var g = At(3, mode);
        Assert.Equal(final, g.Grid.At(8, 1)!.Round.Quota);
        Assert.Equal(pay4, g.Reward.Base);
        Assert.Equal(pay5, At(4, mode).Reward.Base);
        foreach (var job in g.Grid.Stations.Where(x => x.Site == Site.Overload))
        {
            Assert.Equal(job.Index == 1 ? 20 : 30, job.Premium);
            Assert.Equal((Schedules.Quota(mode, job.Index) * (100 + job.Premium) + 99) / 100, job.Round.Quota);
        }
        g.S.Points = g.Round.Quota - 1;
        g.S.Hand[0] = new(9);
        int cash = g.S.Cash;
        var forecast = g.ForecastPayout(g.Preview(0), 0);
        var result = g.Fire(0);
        Assert.Equal(pay4, forecast.Base);
        Assert.Equal(2, forecast.Speed);
        Assert.Equal(forecast.Total + cash + result.Cash, g.S.Cash);
        Assert.Equal(forecast, g.Reward);
        Assert.Equal(mode, Saves.Decode(Saves.Encode(g)).S.Difficulty);
    }

    [Fact]
    public void ClassicIsTheFallbackForExistingSavesOnly()
    {
        var old = At(8, Difficulty.Classic);
        var data = System.Text.Json.Nodes.JsonNode.Parse(Saves.Encode(old))!.AsObject();
        data.Remove("Difficulty");
        data.Remove("LastSingleOutput");
        Assert.Equal(1800, Saves.Decode(data.ToJsonString()).Round.Quota);
        data["Difficulty"] = 100;
        Assert.Throws<InvalidDataException>(() => Saves.Decode(data.ToJsonString()));
        old.S.LastSingleOutput = true;
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(old)));
    }

    [Fact]
    public void ThermalSurchargeFollowsChipAndDoesNotStackInsideAShot()
    {
        var board = new Chip?[12];
        board[1] = new(Dynamo, true);
        board[2] = new(Gain);
        var shot = new Shot(board, new(4, Trait.Twin), Load: TestLoad.Thermal);
        var a = Engine.Run(shot);
        Assert.DoesNotContain(a.Events, e => e.Kind == ActionKind.Boss);
        Assert.Equal(2, a.Board[2]!.Hits);
        var moved = (Chip?[])a.Board.Clone();
        (moved[2], moved[8]) = (new(Gain), moved[2]);
        var b = Engine.Run(shot with { Board = moved, Energy = 16 });
        Assert.Equal(2, b.Events.Count(e => e.Kind == ActionKind.Boss && e.Slot == 8 && e.Before == 2 && e.After == 3));
        Assert.DoesNotContain(b.Events, e => e.Kind == ActionKind.Boss && e.Slot == 2);
        Assert.Equal(8, b.Energy);
    }

    [Fact]
    public void AHotBusOnlyPullsWhenTheSurchargeCanBePaid()
    {
        var board = new Chip?[12];
        board[0] = new(Bus, Hits: 1);
        var shot = new Shot(board, new(4, Trait.Twin), Energy: 1, Load: TestLoad.Thermal);
        Assert.Equal(2, Engine.Run(shot).Outputs);
        Assert.Equal(1, Engine.Run(shot with { Cores = Core.Flyback }).Outputs);
        Assert.Equal(1, Engine.Run(shot with { Energy = 2 }).Outputs);
    }

    [Fact]
    public void SwitchbackUsesRealOutputCountAfterBonusesAndPersists()
    {
        var g = At(8);
        Assert.Equal(TestLoad.Switchback, g.Round.Load);
        g.S.Hand[0] = new(9);
        g.S.Hand[1] = new(4, Trait.Twin);
        var mismatch = g.Preview(1);
        var cut = Assert.Single(mismatch.Events, e => e.Kind == ActionKind.Boss);
        Assert.Equal(cut.Before * 2 / 3, mismatch.Score);
        Assert.Equal(mismatch.Score, mismatch.Events.Sum(e => e.Points));
        var preview = g.Preview(0);
        Assert.DoesNotContain(preview.Events, e => e.Kind == ActionKind.Boss);
        Assert.Equal(preview.Events, g.Fire(0).Events);
        g = Saves.Decode(Saves.Encode(g));
        Assert.True(g.S.LastSingleOutput);
        g.S.Hand[0] = new(9);
        var solo = g.Preview(0);
        Assert.Contains(solo.Events, e => e.Kind == ActionKind.Focus);
        Assert.Equal(solo.Events.Single(e => e.Kind == ActionKind.Boss).Before * 2 / 3, solo.Score);
        Assert.DoesNotContain(g.Fire(1).Events, e => e.Kind == ActionKind.Boss);
        Assert.False(g.S.LastSingleOutput);
    }
}
