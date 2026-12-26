using Circuit;

namespace Circuit.Tests;

public class DeckStudyTests
{
    [Fact]
    public void EstimateWeightsEveryFiveCellHandAndUsesTheBetterLeadOrder()
    {
        var game = RunTests.Clear();
        game.S.Rack = Layout.Starter();
        Cell[] deck = [new(-9, Trait.Inverse), new(9), new(1), new(2), new(3), new(4)];
        // Of the six possible hands, four hold both nines. In the other two,
        // either the positive nine or the four is the highest-scoring input.
        double Value(int i, int? j = null) => Math.Log2(1 + game.TestCell(deck[i],
            partner: j is int index ? deck[index] : null, deckSize: deck.Length).Score);
        Assert.True(Value(1, 0) > Value(0, 1));
        double expected = (4 * Value(1, 0) + Value(1) + Value(5)) / 6;
        var estimate = new DeckStudy.HandEstimate(game);
        Assert.Equal(expected, estimate.Value(deck), 10);
        Assert.Equal(expected, estimate.Value(deck.Reverse().ToArray()), 10);
        // If the positive nine is guaranteed, the hand without it is impossible.
        Assert.Equal((4 * Value(1, 0) + Value(1)) / 5, estimate.Value(deck, 1), 10);
    }

    [Fact]
    public void AdaptivePreservesOpeningCashAndTwoReserveDraws()
    {
        var game = RunTests.Clear();
        Assert.Null(DeckStudy.Choose(game, DeckStudy.Policy.Adaptive));
        game.S.Index = 5;
        game.S.Cash = 0;
        game.S.Cells = [new(1), new(1), new(2), new(2), new(3), new(3), new(4)];
        Assert.Null(DeckStudy.Choose(game, DeckStudy.Policy.Adaptive));
    }

    [Fact]
    public void ChoicesUseThePublicShopAndStayWithinTheBudget()
    {
        var game = RunTests.Clear();
        var save = Saves.Encode(game);
        foreach (var policy in Enum.GetValues<DeckStudy.Policy>())
        {
            var choice = DeckStudy.Choose(game, policy);
            Assert.Equal(save, Saves.Encode(game));
            game.S.Pile.Reverse();
            Assert.Equal(choice, DeckStudy.Choose(game, policy));
            game.S.Pile.Reverse();
            if (choice is { } c) Assert.True(game.PreviewPress(c.Operation, c.Index, c.Donor).Allowed);
        }
        Assert.Equal(Press.Rare, DeckStudy.Choose(game, DeckStudy.Policy.Rare)?.Operation);
        game.S.Cash = 0;
        Assert.Null(DeckStudy.Choose(game, DeckStudy.Policy.Rare));
        var trim = Assert.IsType<DeckStudy.Choice>(DeckStudy.Choose(game, DeckStudy.Policy.Compact));
        Assert.Equal(Press.Trim, trim.Operation);
        Assert.True(game.ApplyPress(trim.Operation, trim.Index));
        Assert.Null(DeckStudy.Choose(game, DeckStudy.Policy.Compact));
    }

    [Fact]
    public void ExpertIsUnchangedAndPressPoliciesReplayOnMatchedSeeds()
    {
        const uint seed = 1;
        const Difficulty mode = Difficulty.Redline;
        var baseline = DeckStudy.Play(seed, mode, DeckStudy.Policy.Expert);
        Assert.Equal(Trial.Play(seed, mode, null), baseline.Trial);
        Assert.Equal(0, baseline.Purchases.Sum());
        Assert.Equal(0, baseline.MarkedShots);
        foreach (var policy in new[] { DeckStudy.Policy.Compact, DeckStudy.Policy.Links, DeckStudy.Policy.Rare, DeckStudy.Policy.Adaptive })
        {
            var sample = DeckStudy.Play(seed, mode, policy);
            Assert.InRange(sample.Purchases.Sum(), 0, sample.Shops);
            Assert.InRange(sample.Purchases[(int)Press.Rare], 0, sample.RareOffers);
            Assert.InRange(sample.MarkedShots, sample.FusedShots, sample.Trial.Shots);
            if (policy == DeckStudy.Policy.Rare)
            {
                Assert.True(sample.Purchases[(int)Press.Rare] > 0);
                Assert.Equal(sample.Purchases.Sum(), sample.Purchases[(int)Press.Rare]);
            }
            var replay = DeckStudy.Play(seed, mode, policy);
            Assert.Equal(sample.Trial, replay.Trial);
            Assert.Equal(sample.Purchases, replay.Purchases);
            Assert.Equal(sample.Triggers, replay.Triggers);
            Assert.Equal(sample.Spent, replay.Spent);
        }
    }
}
