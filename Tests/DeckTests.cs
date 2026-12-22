using Circuit;
using System.Text.Json.Nodes;

namespace Circuit.Tests;

public class DeckTests
{
    [Fact]
    public void CompatibilityUsesMagnitudeOrNonPlainTrait()
    {
        Assert.False(new Cell(3).LinksWith(new(7)));
        Assert.False(new Cell(4, Trait.Twin).LinksWith(new(7, Trait.Gold)));
        Assert.True(new Cell(4, Trait.Live).LinksWith(new(7, Trait.Live)));
        Assert.True(new Cell(3).LinksWith(new(3)));
        Assert.True(new Cell(7).LinksWith(new(-7, Trait.Inverse)));
        Assert.Equal(14, new Feed(new(7), new(-7, Trait.Inverse)).Value);
        Assert.Equal(-14, new Feed(new(-7, Trait.Inverse), new(7)).Value);
    }

    [Fact]
    public void InvalidLinksDoNotConsumeAnything()
    {
        var g = new Run(9);
        string before = Saves.Encode(g);
        Assert.Throws<InvalidOperationException>(() => g.Fire(1, 1));
        Assert.Throws<InvalidOperationException>(() => g.Fire(0, 1));
        Assert.Throws<InvalidOperationException>(() => g.Fire(1, 10));
        Assert.Throws<ArgumentException>(() => Engine.Run(new(new Chip?[12], new(3), Partner: new(4))));
        Assert.Equal(before, Saves.Encode(g));
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(4, 1)]
    public void OneDrawForTwoCellsInEitherOrder(int a, int b)
    {
        var g = new Run(9);
        string before = Saves.Encode(g);
        var expected = g.Preview(a, partner: b);
        Assert.Equal(before, Saves.Encode(g));
        var draw = g.S.Pile[0];
        var r = g.Fire(a, b);
        Assert.Equal(expected.Events.ToArray(), r.Events.ToArray());
        Assert.Equal(10, r.Events[0].Energy);
        Assert.Equal(7, r.Events.Single(e => e.Kind == ActionKind.Link).Energy);
        Assert.Equal(4, r.Energy);
        Assert.Equal(8, r.Events.Single(e => e.Kind == ActionKind.Link).After);
        Assert.Equal(2, r.Outputs);
        Assert.Equal(32, r.Score);
        Assert.Equal(1, g.S.Used);
        Assert.Equal(1, g.S.Linked);
        Assert.Equal(4, g.S.Hand.Count);
        Assert.Equal(4, g.S.Pile.Count);
        Assert.Equal(draw, g.S.Hand[a - (b < a ? 1 : 0)]);
        Assert.Equal(10, g.S.Cells.Count);
        Assert.Equal(Saves.Encode(g), Saves.Encode(Saves.Decode(Saves.Encode(g))));
    }

    [Fact]
    public void DuplicateTraitsStackAndConvertersResetThem()
    {
        var board = new Chip?[12];
        board[0] = new(Part.Bias);
        board[2] = new(Part.Rectifier);
        board[4] = new(Part.Bias);
        Result Pair(Trait t) => Engine.Run(new(board, new(3, t), Partner: new(5, t)));
        Assert.Equal(8 + 4 + 4 + 3 + 4 + 4, Pair(Trait.Live).Events.Single(e => e.Kind == ActionKind.Output).Points);
        Assert.Equal(13, Pair(Trait.Charged).Events[0].Energy);
        Assert.Equal(4, Pair(Trait.Gold).Cash);
        Assert.Equal(3, Pair(Trait.Twin).Outputs);
    }

    [Fact]
    public void MatchingTraitsWaiveLinkPriceAndMixedLinkRequiresPower()
    {
        var b = new Chip?[12];
        var r = Engine.Run(new(b, new(7, Trait.Gold), Energy: 0, Partner: new(8, Trait.Gold)));
        Assert.Equal(0, r.Energy);
        Assert.Equal(4, r.Cash);
        Assert.Throws<ArgumentException>(() => Engine.Run(new(b, new(5), Energy: 2, Partner: new(5, Trait.Gold))));
        Assert.Equal(0, Engine.Run(new(b, new(5), Energy: 0, Partner: new(5, Trait.Charged))).Energy);
    }

    [Fact]
    public void PairOrderUsesLeadPolarityAndCountsInverseOrder()
    {
        var g = new Run(27);
        while (g.S.Index < 6)
        {
            g.S.Path.Add(g.Grid.DefaultExit(g.Current).Lane);
            g.S.Index++;
        }
        g.S.Hand[0] = new(7);
        g.S.Hand[1] = new(-7, Trait.Inverse);
        Assert.Equal(0, g.Preview(1, partner: 0).Score);
        var result = g.Fire(0, 1);
        Assert.True(result.Score > 0);
        Assert.True(g.S.Filled);
        Assert.Equal(14, result.Events.Single(e => e.Kind == ActionKind.Link).After);
    }

    [Fact]
    public void MinimumDeckStillHasFuelForThreeShots()
    {
        var g = new Run(27);
        g.S.Hand = Enumerable.Repeat(new Cell(1), 5).ToList();
        g.S.Cells = [.. g.S.Hand];
        g.S.Pile.Clear();
        g.Fire(0, 1);
        g.Fire(2, 1);
        Assert.Single(g.S.Hand);
        g = Saves.Decode(Saves.Encode(g));
        g.Fire(0);
        Assert.Equal(Phase.Lost, g.S.Phase);
        Assert.Empty(g.S.Hand);
    }

    [Fact]
    public void DraftFollowsSeedAndStaysFixedThroughWorkshopAndReload()
    {
        var g = RunTests.Clear(27);
        var stock = g.S.Draft.ToArray();
        Assert.Equal(3, stock.Select(c => c.Trait).Distinct().Count());
        Assert.Equal(stock[0], g.S.Stock[5]!.Cell);
        Assert.All(stock.Skip(1), c => Assert.True(Deck.Links(g.S.Cells, c) > 0));
        Assert.True(g.ServiceCell(Service.Boost, 0));
        var other = Saves.Decode(Saves.Encode(g));
        Assert.Equal(stock, other.S.Draft);
        Assert.True(g.Reroll());
        Assert.True(other.Reroll());
        Assert.Equal(other.S.Draft, g.S.Draft);
        Assert.False(stock.SequenceEqual(g.S.Draft));
    }

    [Fact]
    public void OldShopSaveRetainsItsCellAndGainsAlternatives()
    {
        var g = RunTests.Clear(27);
        var old = JsonNode.Parse(Saves.Encode(g))!.AsObject();
        old.Remove("Draft");
        old.Remove("Linked");
        var restored = Saves.Decode(old.ToJsonString());
        Assert.Equal(g.S.Draft, restored.S.Draft);
        Assert.True(restored.DraftCell(0));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChooseOnlyOneAndChargeOnce(bool trade)
    {
        var g = RunTests.Clear(27);
        var cash = g.S.Cash;
        var choice = g.S.Draft[1];
        Assert.False(g.DraftCell(-1));
        Assert.False(g.DraftCell(1, 100));
        Assert.True(g.DraftCell(1, trade ? 0 : null));
        Assert.False(g.DraftCell(2));
        Assert.False(g.Buy(5));
        Assert.Empty(g.S.Draft);
        Assert.Equal(choice, g.S.Cells[trade ? 0 : 10]);
        Assert.Equal(cash - 3, g.S.Cash);
        Assert.True(g.Next());
        Assert.Equal(trade ? 10 : 11, g.S.Hand.Count + g.S.Pile.Count);
    }

    [Fact]
    public void FullDeckCanSwapButCannotAdd()
    {
        var g = RunTests.Clear(27);
        while (g.S.Cells.Count < Shop.MaxDeck) g.S.Cells.Add(new(1));
        var state = Saves.Encode(g);
        Assert.False(g.DraftCell(2));
        Assert.Equal(state, Saves.Encode(g));
        Assert.True(g.DraftCell(2, 23));
        Assert.Equal(Shop.MaxDeck, g.S.Cells.Count);
    }
}
