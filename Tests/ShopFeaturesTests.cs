using Circuit;

namespace Circuit.Tests;

public class ShopFeaturesTests
{
    private static Dictionary<string, double> Snapshot(Run game)
    {
        var values = ShopFeatures.Read(game);
        Assert.Equal(ShopFeatures.Names.Length, values.Length);
        Assert.Equal("bias", ShopFeatures.Names[0]);
        Assert.Equal(1d, values[0]);
        Assert.All(values, value => Assert.InRange(value, -1d, 1d));
        return ShopFeatures.Names.Zip(values).ToDictionary(x => x.First, x => x.Second);
    }

    [Fact]
    public void ReadingDoesNotMutateOrInspectRandomStreamsOrDrawOrder()
    {
        var game = RunTests.Clear();
        var save = Saves.Encode(game);
        var expected = ShopFeatures.Read(game);
        Assert.Equal(save, Saves.Encode(game));
        Assert.Equal(expected, ShopFeatures.Read(Saves.Decode(save)));

        game.S.Seed++;
        game.S.Pile.Reverse();
        game.S.Hand.Reverse();
        game.S.Cells.Reverse();
        Assert.Equal(expected, ShopFeatures.Read(game));
    }

    [Fact]
    public void PublicEconomyInventoryAndLinkPotentialChangeTheSnapshot()
    {
        var game = RunTests.Clear();
        var s = game.S;
        var before = Snapshot(game);
        Assert.Equal(1d, before["part.Bias"]);
        Assert.Equal(1d, before["part.Dynamo"]);
        Assert.Equal(0d, before["part.Vault"]);
        Assert.Equal(0d, before["plan.Chorus"]);

        s.Rack.Bench[^1] = new(Part.Vault);
        s.Plans.Add(Plan.Chorus);
        s.Cash = 0;
        s.Credits = 1;
        s.Capacity = Shop.MaxCapacity;
        s.Cells.Add(new(4, Trait.Twin));
        var after = Snapshot(game);

        Assert.Equal(1d, after["part.Vault"]);
        Assert.Equal(1d, after["plan.Chorus"]);
        Assert.True(after["benchRoom"] < before["benchRoom"]);
        Assert.True(after["cash"] < before["cash"]);
        foreach (var name in new[] { "credits", "capacity", "deckSize", "links", "trait.Twin" })
            Assert.True(after[name] > before[name], name);
    }

    [Fact]
    public void OpeningStaysSharedThenRevealsRemainingBossesAndInstalledCores()
    {
        var classic = new Run(1);
        var redline = new Run(1, Difficulty.Redline);
        for (int i = 0; i <= 5; i++)
        {
            foreach (var game in new[] { classic, redline })
            {
                if (i > 0) Assert.True(game.Next(), game.Error);
                game.S.Points = game.Round.Quota - 1;
                game.S.Hand[0] = new(8);
                game.Fire(0);
                Assert.True(game.Shopping);
            }
            var state = Snapshot(redline);
            if (i < 2)
            {
                Assert.Equal(ShopFeatures.Read(classic), ShopFeatures.Read(redline));
                Assert.Equal(1d, state["boss.Sag"]);
            }
            else
            {
                Assert.Equal(0d, state["boss.Sag"]);
                var middle = redline.Grid.At(5, 1)!.Round.Load;
                var last = redline.Grid.At(8, 1)!.Round.Load;
                Assert.Equal(i < 5 ? 1d : 0d, state[$"boss.{middle}"]);
                Assert.Equal(1d, state[$"boss.{last}"]);
            }
            if (i >= 3) Assert.Equal(1d, state[$"core.{redline.Cores}"]);
        }
    }
}
