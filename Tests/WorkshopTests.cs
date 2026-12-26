using Circuit;
using System.Text.Json.Nodes;

namespace Circuit.Tests;

public class WorkshopTests
{
    static void Advance(Run g)
    {
        Assert.True(g.Next());
        Assert.False(g.S.PressUsed);
        Assert.Null(g.RareCell);
        g.S.Points = g.Round.Quota - 1;
        g.S.Total += g.S.Points;
        g.S.Hand[0] = new(8);
        g.Fire(0);
        Assert.True(g.Shopping);
    }

    static void Reject(Run g, Press operation, int index, int donor = -1)
    {
        string before = Saves.Encode(g);
        var preview = g.PreviewPress(operation, index, donor);
        Assert.False(preview.Allowed);
        Assert.False(preview.Projected);
        Assert.NotEmpty(preview.Error);
        Assert.Equal(g.S.Cells, preview.Cells);
        Assert.Equal(g.S.Primed, preview.Primed);
        Assert.False(g.ApplyPress(operation, index, donor));
        Assert.Equal(preview.Error, g.Error);
        Assert.Equal(before, Saves.Encode(g));
    }

    [Theory]
    [InlineData(Press.Trim, 0)]
    [InlineData(Press.Jumper, 1)]
    [InlineData(Press.Buffer, 1)]
    [InlineData(Press.Fuse, 3)]
    [InlineData(Press.Split, 1)]
    [InlineData(Press.Rare, 1)]
    public void PressCommitsExactlyItsPreviewOncePerShop(Press operation, int cost)
    {
        var g = RunTests.Clear();
        g.S.Cash = cost;
        var before = Saves.Encode(g);
        var preview = g.PreviewPress(operation, 0, 1);
        Assert.True(preview.Allowed);
        Assert.True(preview.Projected);
        Assert.Equal(cost, Run.PressPrice(operation));
        Assert.Equal(cost, preview.Cost);
        Assert.Equal(before, Saves.Encode(g));
        Assert.True(g.ApplyPress(operation, 0, 1));
        Assert.Equal(preview.Cells, g.S.Cells);
        Assert.Equal(preview.Primed, g.S.Primed);
        Assert.All(g.S.Cells, cell => Assert.True(Deck.Valid(cell)));
        Assert.Equal(0, g.S.Cash);
        Assert.True(g.S.SpliceReady);
        Assert.True(g.S.PressUsed);
        g = Saves.Decode(Saves.Encode(g));
        Assert.Equal(preview.Cells, g.S.Cells);
        Assert.True(g.S.PressUsed);
        Assert.True(g.Sell(1));
        Assert.True(g.Reroll());
        Reject(g, Press.Trim, 0);
        Advance(g);
        Assert.True(g.ApplyPress(Press.Trim, 0));
    }

    [Fact]
    public void UnaffordablePreviewShowsTheResultButCommitRechecksTheCurrentDeck()
    {
        var g = RunTests.Clear();
        g.S.Cash = 2;
        var before = Saves.Encode(g);
        var preview = g.PreviewPress(Press.Fuse, 2, 0);
        Assert.False(preview.Allowed);
        Assert.True(preview.Projected);
        Assert.Equal(3, preview.Cost);
        Assert.Equal(1, preview.Selected);
        Assert.Equal(new Cell(7, Trait.Charged, Bond: Trait.Live), preview.Cells[1]);
        Assert.False(g.ApplyPress(Press.Fuse, 2, 0));
        Assert.Equal(before, Saves.Encode(g));
        Assert.True(g.Sell(1));
        Assert.True(g.PreviewPress(Press.Fuse, 2, 0).Allowed);
        Assert.True(g.Splice(0, 8));
        Assert.True(g.ApplyPress(Press.Fuse, 2, 0));
        Assert.Equal(7, g.S.Primed);
        Assert.NotEqual(preview.Cells[7], g.S.Cells[7]);
        Assert.Equal(0, g.S.Cash);
    }

    [Theory]
    [InlineData(Press.Jumper, Etch.Jumper)]
    [InlineData(Press.Buffer, Etch.Buffer)]
    public void EtchesKeepTheOriginalSignTraitAndOpeningGuarantee(Press operation, Etch etch)
    {
        var g = RunTests.Clear();
        Assert.True(g.Splice(0, 8));
        var expected = g.S.Cells[8] with { Etch = etch };
        Assert.True(g.ApplyPress(operation, 8));
        Assert.Equal(expected, g.S.Cells[8]);
        Assert.Equal(8, g.S.Primed);
        Assert.True(g.Next());
        Assert.Contains(expected, g.S.Hand);
        Assert.Null(g.S.Primed);
    }

    [Theory]
    [InlineData(8, 0, 8, 7)]
    [InlineData(8, 0, 0, 7)]
    [InlineData(0, 8, 8, 0)]
    [InlineData(0, 8, 0, 0)]
    [InlineData(8, 0, 4, 3)]
    [InlineData(0, 8, 4, 4)]
    public void FusionTracksThePhysicalPrimedCellInEitherOrder(int lead, int donor, int primed, int expectedPin)
    {
        var g = RunTests.Clear();
        g.S.Cash = 6;
        Assert.True(g.DraftCell(0, primed));
        g.S.Cells[lead] = new(-17, Trait.Inverse);
        g.S.Cells[donor] = new(13, Trait.Live);
        var preview = g.PreviewPress(Press.Fuse, lead, donor);
        Assert.True(preview.Allowed);
        Assert.Equal(expectedPin, preview.Primed);
        Assert.Equal(lead > donor ? lead - 1 : lead, preview.Selected);
        Assert.Equal(new Cell(-30, Trait.Inverse, Bond: Trait.Live), preview.Cells[preview.Selected]);
        Assert.True(g.ApplyPress(Press.Fuse, lead, donor));
        g = Saves.Decode(Saves.Encode(g));
        Assert.Equal(preview.Cells, g.S.Cells);
        Assert.Equal(expectedPin, g.S.Primed);
        var expected = g.S.Cells[expectedPin];
        Assert.True(g.Next());
        Assert.Contains(expected, g.S.Hand);
    }

    [Theory]
    [InlineData(0, 7, 0)]
    [InlineData(8, null, 8)]
    [InlineData(9, 8, 8)]
    public void TrimKeepsAdjacentSelectionAndAdjustsOrClearsPriming(int index, int? primed, int selected)
    {
        var g = RunTests.Clear();
        Assert.True(g.Splice(0, 8));
        var preview = g.PreviewPress(Press.Trim, index);
        Assert.Equal(selected, preview.Selected);
        Assert.True(g.ApplyPress(Press.Trim, index));
        Assert.Equal(primed, g.S.Primed);
        Assert.False(g.S.SpliceReady);
    }

    [Fact]
    public void SplitRestoresBothTraitsAndSignsWithoutDuplicatingTheMark()
    {
        var g = RunTests.Clear();
        Assert.True(g.ApplyPress(Press.Fuse, 1, 9));
        Assert.Equal(new Cell(11, Trait.Twin, Bond: Trait.Inverse), g.S.Cells[1]);
        Advance(g);
        var split = g.PreviewPress(Press.Split, 1);
        Assert.Equal(1, split.Selected);
        Assert.Equal(new Cell(6, Trait.Twin), split.Cells[1]);
        Assert.Equal(new Cell(-5, Trait.Inverse), split.Cells[^1]);
        Assert.True(g.ApplyPress(Press.Split, 1));
        Assert.Equal(split.Cells, g.S.Cells);

        g = RunTests.Clear();
        Assert.True(g.Splice(0, 8));
        g.S.Cells[8] = new(-9, Trait.Inverse, Etch.Ghost);
        Assert.True(g.ApplyPress(Press.Split, 8));
        Assert.Equal(new Cell(-5, Trait.Inverse, Etch.Ghost), g.S.Cells[8]);
        Assert.Equal(new Cell(4), g.S.Cells[^1]);
        Assert.Equal(8, g.S.Primed);
        Assert.True(g.Next());
        Assert.Contains(new Cell(-5, Trait.Inverse, Etch.Ghost), g.S.Hand);
    }

    [Fact]
    public void InvalidOperationsAndDeckBoundariesAreAtomic()
    {
        Reject(new Run(1), Press.Trim, 0);
        var g = RunTests.Clear();
        Reject(g, (Press)99, 0);
        Reject(g, Press.Jumper, -1);
        Reject(g, Press.Trim, g.S.Cells.Count);
        Reject(g, Press.Fuse, 0);
        Reject(g, Press.Fuse, 0, 0);
        Reject(g, Press.Fuse, 0, g.S.Cells.Count);
        g.S.Cells[0] = new(1);
        Reject(g, Press.Split, 0);
        g.S.Cells[0] = new(27);
        Reject(g, Press.Fuse, 0, 1);
        foreach (var marked in new[] { new Cell(5, Etch: Etch.Buffer), new Cell(5, Bond: Trait.Plain) })
        {
            g.S.Cells[0] = marked;
            Reject(g, Press.Jumper, 0);
            Reject(g, Press.Buffer, 0);
            Reject(g, Press.Fuse, 0, 1);
            Reject(g, Press.Fuse, 1, 0);
        }
        g.S.Cells = Deck.Starter().Take(Run.HandSize).ToList();
        Reject(g, Press.Trim, 0);
        Reject(g, Press.Fuse, 0, 1);
        g.S.Cells = Enumerable.Repeat(new Cell(2), Shop.MaxDeck).ToList();
        Reject(g, Press.Rare, 0);
        Reject(g, Press.Split, 0);
        Assert.True(g.ApplyPress(Press.Fuse, 0, 1));
        Assert.Equal(new Cell(4, Bond: Trait.Plain), g.S.Cells[0]);
    }

    [Fact]
    public void MilestoneRaresAreASeededPermutationIndependentOfDraftAndRerolls()
    {
        Cell[] offers = [new(5, Trait.Plain, Etch.Ghost), new(3, Trait.Live, Etch.Surge), new(6, Trait.Plain, Etch.Drain)];
        var first = new HashSet<Cell>();
        for (uint seed = 1; seed <= 12; seed++)
        {
            var g = RunTests.Clear(seed);
            var seen = new HashSet<Cell>();
            for (int index = 0; index <= 5; index++)
            {
                if (index > 0) Advance(g);
                if (index is not (0 or 2 or 5))
                {
                    Assert.Null(g.RareCell);
                    Reject(g, Press.Rare, 0);
                    continue;
                }
                Assert.True(g.RareCell.HasValue);
                var offer = g.RareCell.Value;
                Assert.True(seen.Add(offer));
                if (index == 0) first.Add(offer);
                Assert.True(g.Reroll());
                Assert.True(g.Splice(0, g.S.Cells.FindIndex(c => c.Trait == Trait.Plain)));
                g = Saves.Decode(Saves.Encode(g));
                Assert.Equal(offer, g.RareCell);
                var preview = g.PreviewPress(Press.Rare, -1);
                Assert.Equal(g.S.Cells.Count, preview.Selected);
                Assert.True(g.ApplyPress(Press.Rare, -1));
                Assert.Equal(offer, g.S.Cells[^1]);
            }
            Assert.True(seen.SetEquals(offers));
        }
        Assert.True(first.SetEquals(offers));
    }

    [Fact]
    public void OlderShopsHaveAnUnusedPressAndActiveRoundsRejectSpentFlags()
    {
        var g = RunTests.Clear();
        var old = JsonNode.Parse(Saves.Encode(g))!.AsObject();
        Assert.True(old.Remove("PressUsed"));
        g = Saves.Decode(old.ToJsonString());
        Assert.True(g.ApplyPress(Press.Trim, 0));
        Assert.True(g.Next());
        g.S.PressUsed = true;
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
    }
}
