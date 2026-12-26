using System.Text.Json.Nodes;
using Circuit;

namespace Circuit.Tests;

public class DeckIntegrationTests
{
    [Fact]
    public void DrainComplementsAreSymmetricAndLeaveExistingFeesAlone()
    {
        var drain = new Cell(6, Etch: Etch.Drain);
        var four = new Cell(-4, Trait.Inverse);
        Assert.True(four.LinksWith(drain));
        Assert.True(drain.LinksWith(four));
        Assert.False(drain.LinksWith(new(3)));
        Assert.False(drain.LinksWith(new(4, Trait.Live, Bond: Trait.Twin)));
        Assert.False(Kits.Resonant(new Feed(four, drain), Mod.Resonance));
        Assert.Equal(0, new Feed(drain, four).LinkCost);
        Assert.Equal(3, new Feed(drain, new(6, Trait.Charged)).LinkCost);
        var board = new Chip?[Engine.Slots];
        board[0] = new(Part.Dynamo);
        board[2] = new(Part.Gain);
        var result = Engine.Run(new(board, drain, Partner: four));
        Assert.Equal(56, result.Events.Single(e => e.Kind == ActionKind.Output).Before);
        Assert.Equal(1, result.Energy);
        var reversed = Engine.Run(new(board, four, Partner: drain));
        Assert.Equal(-64, reversed.Events.Single(e => e.Kind == ActionKind.Output).Before);
    }

    [Fact]
    public void InverseBondCountsForOrdersAndMirrorWithoutChangingSign()
    {
        var g = RunTests.Clear();
        g.S.Cells = [new(8, Trait.Gold, Bond: Trait.Inverse), new(1), new(2), new(3), new(4)];
        var station = g.Grid.At(6, 0)!;
        Assert.Equal(Order.Risk, g.RoundAt(station).Order);
        var fused = g.S.Cells[0];
        var result = Engine.Run(new(new Chip?[Engine.Slots], fused, Cores: Core.Mirror));
        Assert.True(g.RoundAt(station).Filled(result, fused));
        Assert.Equal(24, result.Score);
        Assert.Equal(2, result.Cash);
        Assert.Null(g.BestLink(fused, 0));
        Assert.False(Kits.Resonant(new Feed(fused, fused), Mod.Resonance));
    }

    [Fact]
    public void AlternateDraftOffersIgnoreFusedTargetsAndHandleAllFusedDecks()
    {
        var deck = Enumerable.Repeat(new Cell(8, Trait.Gold, Bond: Trait.Live), 5).ToList();
        Assert.Equal(3, Shop.Draft(1, new(9, Trait.Live), deck).Length);
        deck.Add(new(4, Trait.Twin));
        for (uint seed = 1; seed <= 50; seed++)
        {
            var picks = Shop.Draft(seed, new(9, Trait.Live), deck);
            Assert.All(picks.Skip(1), c => Assert.True(c.LinksWith(deck[^1])));
        }
    }

    [Fact]
    public void SpliceBoostChargeAndCloneCarryPermanentChangesIntoTheNextDeal()
    {
        foreach (var input in new Cell[] { new(2, Bond: Trait.Gold), new(2, Etch: Etch.Surge) })
        {
            var g = RunTests.Clear();
            g.S.Cells[0] = input;
            g.S.Cash = 20;
            Assert.True(g.Splice(0, 0));
            Assert.Equal(input.Bond.HasValue ? 2 : 1, Math.Abs(g.S.Cells[0].Value));
            if (g.S.Cells[0].Trait != Trait.Charged) Assert.True(g.ServiceCell(Service.Charge, 0));
            Assert.True(g.ServiceCell(Service.Boost, 0));
            Assert.True(g.ServiceCell(Service.Clone, 0));
            Cell expected = new(input.Bond.HasValue ? 5 : 4, Trait.Charged, input.Etch, input.Bond);
            Assert.Equal(expected, g.S.Cells[^1]);
            Assert.True(g.Next());
            g = Saves.Decode(Saves.Encode(g));
            Assert.Contains(expected, g.S.Hand);
            Assert.Equal(2, g.S.Hand.Concat(g.S.Pile).Count(c => c == expected));
        }
    }

    [Fact]
    public void OldCellsLoadWithoutMarksAndInvalidCombinationsAreRejected()
    {
        var raw = JsonNode.Parse(Saves.Encode(new Run(9)))!;
        foreach (string key in new[] { "Cells", "Hand", "Pile" })
            foreach (var item in raw[key]!.AsArray())
            {
                item!.AsObject().Remove("Etch");
                item.AsObject().Remove("Bond");
            }
        Assert.Equal(Deck.Starter(), Saves.Decode(raw.ToJsonString()).S.Cells);
        raw["Hand"]![0]!["Etch"] = "Buffer";
        raw["Hand"]![0]!["Bond"] = "Twin";
        Assert.Throws<InvalidDataException>(() => Saves.Decode(raw.ToJsonString()));
    }
}
