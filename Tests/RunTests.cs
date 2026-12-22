using Circuit;

namespace Circuit.Tests;

public class RunTests
{
    public static Run Clear(uint seed = 1)
    {
        var game = new Run(seed);
        Assert.True(game.Swap(12, 6));
        while (game.Playing)
            game.Fire(Enumerable.Range(0, game.S.Hand.Count).MaxBy(i => game.Preview(i).Score));
        Assert.True(game.Shopping);
        return game;
    }

    [Fact]
    public void PreviewDoesNotAdvanceDrawOrSeed()
    {
        var game = new Run(7);
        var json = Saves.Encode(game);
        var forecast = game.Preview(2);
        Assert.Equal(json, Saves.Encode(game));
        Assert.Equal(forecast.Events.ToArray(), game.Fire(2).Events.ToArray());
        var again = Saves.Decode(json);
        again.Fire(2);
        Assert.Equal(Saves.Encode(game), Saves.Encode(again));
    }

    [Fact]
    public void NoFreePartsAndUndoStopsAtFire()
    {
        var game = new Run(0);
        var original = Saves.Encode(game);
        var board = (Chip?[])game.S.Rack.Board.Clone();
        board[8] = new(Part.Gain);
        Assert.False(game.Edit(game.S.Rack with { Board = board }));
        Assert.False(game.Swap(11, 10));
        Assert.False(game.Toggle(1));
        Assert.True(game.Swap(0, 4));
        Assert.True(game.Toggle(4));
        Assert.True(game.Undo());
        Assert.True(game.Undo());
        Assert.Equal(original, Saves.Encode(game));
        Assert.True(game.Swap(0, 2));
        game.Fire(0);
        Assert.False(game.Undo());
    }

    [Fact]
    public void ShopPersistsAndPurchasesAreAtomic()
    {
        var game = Clear();
        var price = game.S.Stock[3]!.Price;
        var money = game.S.Cash;
        Assert.True(game.Buy(3));
        Assert.False(game.Buy(3));
        Assert.Equal(money - price, game.S.Cash);
        Assert.Single(game.S.Plans);
        Assert.False(game.Swap(0, 2));
        var restored = Saves.Decode(Saves.Encode(game));
        Assert.True(restored.Reroll());
        Assert.DoesNotContain(restored.S.Stock, o => o?.Plan == game.S.Plans[0]);
        Assert.True(restored.Next());
        Assert.Equal(1, restored.S.Index);
        Assert.Equal(0, restored.S.Points);
        Assert.Equal(0, restored.S.Rack.Board[0]!.Hits);
        Assert.Equal(5, restored.S.Hand.Count);
        Assert.False(restored.Buy(0));
    }

    [Theory]
    [InlineData(Service.Clone)]
    [InlineData(Service.Boost)]
    [InlineData(Service.Charge)]
    [InlineData(Service.Trim)]
    [InlineData(Service.Expand)]
    public void DeckWork(Service action)
    {
        var g = Clear();
        var before = g.S.Cash;
        Assert.True(g.ServiceCell(action, 9));
        Assert.Equal(before - Shop.Cost(action, 7), g.S.Cash);
        g.Next();
        Assert.Equal(g.S.Cells.Count, g.S.Pile.Count + g.S.Hand.Count);
        Assert.Equal(action == Service.Expand ? 8 : 7, g.Energy);
        if (action == Service.Charge) Assert.Equal(new Cell(7, Trait.Charged), g.S.Cells[9]);
        if (action == Service.Boost) Assert.Equal(-10, g.S.Cells[9].Value);
    }

    [Fact]
    public void LowOutputEndsShift()
    {
        var game = new Run(20);
        Assert.True(game.Discard(0));
        Assert.False(game.Discard(0));
        Assert.True(game.Edit(game.S.Rack with { Track = 1 }));
        for (int i = 0; i < 3; i++) game.Fire(0);
        Assert.Equal(Phase.Lost, game.S.Phase);
        Assert.Throws<InvalidOperationException>(() => game.Fire(0));
        Assert.False(game.Next());
    }

    [Fact]
    public void SaveRejectsTampering()
    {
        var game = new Run(77);
        game.S.Capacity = 1000;
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(game)));
    }
}
