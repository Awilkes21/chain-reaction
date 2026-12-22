using Circuit;

namespace Circuit.Tests;

public class SpliceTests
{
    [Theory]
    [InlineData(9, Trait.Inverse, -7)]
    [InlineData(-7, Trait.Live, 5)]
    [InlineData(2, Trait.Gold, 1)]
    [InlineData(1, Trait.Inverse, -1)]
    public void TradeMagnitudeForTheOfferedTrait(int original, Trait trait, int value)
    {
        var result = Deck.Splice(new(original, original < 0 ? Trait.Inverse : Trait.Plain), trait);
        Assert.Equal(new Cell(value, trait), result);
        Assert.True(Deck.Valid(result));
    }

    [Fact]
    public void SplicingConsumesOneDraftAndFollowsTheCellThroughWorkshopAndReload()
    {
        var g = RunTests.Clear();
        Assert.True(g.S.SpliceReady);
        Assert.True(g.Reroll());
        int cash = g.S.Cash;
        var expected = Deck.Splice(g.S.Cells[8], g.S.Draft[0].Trait);
        Assert.True(g.Splice(0, 8));
        Assert.Equal(cash, g.S.Cash);
        Assert.Null(g.S.Stock[5]);
        Assert.Empty(g.S.Draft);
        Assert.Equal(expected, g.S.Cells[8]);
        Assert.True(g.ServiceCell(Service.Trim, 0));
        Assert.Equal(7, g.S.Primed);
        Assert.True(g.Reroll());
        var saved = Saves.Encode(g);
        Assert.False(g.Splice(0, 0));
        Assert.Equal(saved, Saves.Encode(g));
        var copy = Saves.Decode(saved);
        Assert.True(copy.Next());
        Assert.True(g.Next());
        Assert.Contains(expected, g.S.Hand);
        Assert.Null(g.S.Primed);
        Assert.Equal(Saves.Encode(g), Saves.Encode(copy));
    }

    [Fact]
    public void SameTraitAndInvalidTargetsAreAtomicAndCuttingCannotRenewTheOffer()
    {
        var g = RunTests.Clear(7);
        var before = Saves.Encode(g);
        Assert.False(g.Splice(3, 0));
        Assert.False(g.Splice(0, -1));
        Assert.False(g.Splice(0, g.S.Cells.FindIndex(c => c.Trait == g.S.Draft[0].Trait)));
        Assert.Equal(before, Saves.Encode(g));
        Assert.True(g.Splice(0, 8));
        Assert.True(g.ServiceCell(Service.Trim, 8));
        Assert.Null(g.S.Primed);
        Assert.True(g.Reroll());
        Assert.False(g.Splice(0, 6));
    }

    [Fact]
    public void MilestoneDraftPrimesOnlyTheFirstPickAndSavesItsPosition()
    {
        for (uint i = 0; i < 50; i++)
        {
            var g = RunTests.Clear(i);
            var target = g.S.Draft[2];
            Assert.True(g.DraftCell(2));
            Assert.Equal(10, g.S.Primed);
            Assert.True(g.Reroll());
            Assert.False(g.Splice(0, 1));
            var copy = Saves.Decode(Saves.Encode(g));
            Assert.True(copy.Next());
            Assert.Contains(target, copy.S.Hand);
            Assert.Equal(copy.S.Cells.OrderBy(c => c.ToString()), copy.S.Hand.Concat(copy.S.Pile).OrderBy(c => c.ToString()));
        }
    }

    [Fact]
    public void OnlyIntakeAndBossShopsGrantSplices()
    {
        var g = new Run(1);
        for (int round = 1; round <= 8; round++)
        {
            g.S.Points = g.Round.Quota - 1;
            g.S.Hand[0] = new(8);
            g.Fire(0);
            Assert.Equal(round is 1 or 3 or 6, g.S.SpliceReady);
            Assert.True(g.Next());
        }
    }

    [Fact]
    public void GuaranteeTracksTheChosenCopyEvenWhenItsTwinIsAlreadyInHand()
    {
        // Pick the last position of the unmarked shuffle, then put a duplicate
        // in the second position. A value match would leave only one in hand.
        var deck = Deck.Starter();
        const uint seed = 37;
        var original = Deck.Shuffle(deck, seed);
        int marked = deck.IndexOf(original[^1]);
        deck[marked] = original[1];
        var dealt = Deck.Shuffle(deck, seed, marked);
        Assert.Equal(2, dealt.Take(Run.HandSize).Count(c => c == original[1]));
        Assert.Equal(original[0], dealt[^1]);
        Assert.Equal(original.Skip(1).SkipLast(1), dealt.Skip(1).SkipLast(1));
    }

    [Fact]
    public void InvalidPrimingStateIsRejected()
    {
        var g = RunTests.Clear();
        g.S.Primed = 0;
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
        g.S.SpliceReady = false;
        g.S.Primed = 10;
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
    }
}
