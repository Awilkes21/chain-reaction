using System.Text.Json;
using Circuit;

namespace Circuit.Tests;

public class WeightsTests
{
    [Fact]
    public void EveryGeneRoundTripsIndependentlyAndBoundsAreEnforced()
    {
        var defaults = new Weights();
        defaults.Validate();
        var values = defaults.Genes();
        Assert.Equal(values.Length, Weights.Minimum.Length);
        Assert.Equal(values.Length, Weights.Maximum.Length);
        Assert.Throws<ArgumentException>(() => Weights.FromGenes(values[..^1]));
        for (int i = 0; i < values.Length; i++)
        {
            int[] one = [.. values];
            foreach (int value in new[] { Weights.Minimum[i], Weights.Maximum[i] })
            {
                one[i] = value;
                var changed = Weights.FromGenes(one);
                Assert.Equal(one, changed.Genes());
                Assert.Equal(changed, JsonSerializer.Deserialize<Weights>(JsonSerializer.Serialize(changed)));
            }
            one[i] = Weights.Minimum[i] - 1;
            Assert.ThrowsAny<ArgumentException>(() => Weights.FromGenes(one));
            one[i] = Weights.Maximum[i] + 1;
            Assert.ThrowsAny<ArgumentException>(() => Weights.FromGenes(one));
        }
        Assert.Equal(values, defaults.Genes());
        Assert.ThrowsAny<ArgumentException>(() => new Weights { Cash = int.MaxValue }.Validate());
    }

    [Fact]
    public void NeutralWeightsReproduceTheExpertShowcase()
    {
        static Run Finish(Weights? weights)
        {
            var study = new Study("expert");
            study.Begin();
            return Pilot.Finish(new Run(1, Difficulty.Redline), Skill.Expert, study, weights: weights);
        }
        var baseline = Finish(null);
        Assert.Equal(281_568, baseline.S.Best);
        Assert.Equal(Saves.Encode(baseline), Saves.Encode(Finish(new Weights())));
    }

    [Fact]
    public void WeightsChangeRoutingAndPurchasesWithIdenticalResources()
    {
        static Run Buy(Weights weights)
        {
            var run = RunTests.Clear();
            run.S.SpliceReady = false;
            run.S.Stock = [new(5, Part.Vault), null, null, new(5, Plan: Plan.Echo), null, null];
            run.S.Cash = 5;
            Supply.Visit(run, Skill.Expert, new Study("expert"), null, weights: weights);
            Assert.Equal(0, run.S.Cash);
            return run;
        }
        var baseline = Buy(new());
        var tuned = Buy(new() { Vault = 26 });
        Assert.Contains(Plan.Echo, baseline.S.Plans);
        Assert.Contains(tuned.S.Rack.Bench, c => c?.Kind == Part.Vault);
        Assert.DoesNotContain(Plan.Echo, tuned.S.Plans);
        var g = new Run(9);
        var pick = Tactics.Choose(g, Skill.Expert);
        Assert.True(g.Edit(pick.Rack));
        g.Fire(pick.Input.Lead, pick.Input.Partner);
        Assert.True(g.Shopping);
        Assert.Equal(Site.Foundry, Supply.Route(g, Skill.Expert).Site);
        Assert.Equal(Site.Overload, Supply.Route(g, Skill.Expert, new() { OverloadPercent = 100 }).Site);
        Assert.Equal(Site.Reclaimer, Supply.Route(g, Skill.Expert, new() { Reclaimer = 12 }).Site);
    }

    [Fact]
    public void MemoryPreferenceBreaksEqualScoreTiesWithoutChangingTheForecast()
    {
        var game = new Run(1);
        game.S.Hand = [new(5)];
        game.S.Rack = new Layout(new Chip?[Engine.Slots], new Chip?[8], 0);
        game.S.Rack.Board[0] = new(Part.Vault);
        game.S.Rack.Board[2] = new(Part.Bias);
        Decision Pick(int value) => Tactics.Choose(game, Skill.Expert,
            trial: ExpertTrial.NoForecast, weights: new Weights { VaultMemory = value });
        var immediate = Pick(0);
        var store = Pick(300);
        Assert.Equal(immediate.Shot.Score, store.Shot.Score);
        Assert.Equal(5, immediate.Shot.Board.Single(c => c?.Kind == Part.Vault)!.Memory);
        Assert.Equal(9, store.Shot.Board.Single(c => c?.Kind == Part.Vault)!.Memory);
        Assert.True(game.Edit(store.Rack));
        Assert.Equal(store.Shot.Events, game.Fire(0).Events);
    }

    [Fact]
    public void ExtremeWeightsRespectVisibleDrawsAndLegalActions()
    {
        foreach (var genes in new[] { Weights.Minimum, Weights.Maximum })
        {
            var weights = Weights.FromGenes(genes);
            var game = new Run(27, Difficulty.Redline);
            var play = Tactics.Choose(game, Skill.Expert, weights: weights);
            game.S.Pile.Reverse(1, game.S.Pile.Count - 1);
            var after = Tactics.Choose(game, Skill.Expert, weights: weights);
            Assert.Equal(play.Input, after.Input);
            Assert.Equal(play.Shot.Events, after.Shot.Events);
            var study = new Study("expert");
            study.Begin();
            Pilot.Finish(game, Skill.Expert, study, weights: weights);
            Assert.True(game.S.Phase is Phase.Won or Phase.Lost);
            Assert.True(game.Grid.Valid(game.S.Path));
            Assert.InRange(game.S.Fired, 1, Run.Shots * Run.Rounds.Length);
        }
    }
}
