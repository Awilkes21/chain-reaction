using Circuit;

namespace Circuit.Tests;

public class ReinforcedProfileTests
{
    private static ReinforcedModel Fresh()
    {
        var parent = ContextModel.Load(Path.Combine(AppContext.BaseDirectory, "Models", "contextual.json"));
        return RouteTrainer.Start(parent, 41_000_001, 4, 2);
    }

    [Fact]
    public void PublishedCheckpointPlaysTheSelectedEpochAndChangesALegalRoute()
    {
        var model = ReinforcedModel.Load(Path.Combine(AppContext.BaseDirectory, "Models", "reinforced.json"));
        Assert.True(model.BestEpoch > 0);
        // A later training epoch can have different weights. Deployment must
        // still use the selected epoch, including after resuming training.
        var later = model with { Epoch = model.Epoch + 1, Current = new double[RouteChoice.Size] };
        Assert.Equal(Fresh().Parent.Champion, model.Parent.Champion);

        var choices = new List<(string Prior, string Played)>();
        int Choose(RouteChoice choice, Action<string>? log)
        {
            int played = model.Choose(choice, log);
            Assert.Equal(choice.Greedy(model.Best, null), played);
            Assert.Equal(played, later.Choose(choice, log));
            string Name(int i) => model.Actions[choice.Options[i].Id];
            choices.Add((Name(choice.Preferred), Name(played)));
            return played;
        }
        var trial = Trial.Play(65_000_016, model.Mode, model.Parent.Champion, model.Parent.Choose, Choose);
        Assert.True(trial.Won);
        Assert.Contains(("Flyback", "Coupler"), choices);
    }

    [Fact]
    public void ReinforcedRequiresARouteModelAndIsNeverADefault()
    {
        Assert.True(Study.Valid("reinforced"));
        Assert.DoesNotContain("reinforced", Study.Policies);
        Assert.DoesNotContain("reinforced", Pressure.Profiles);
        Assert.Throws<ArgumentException>(() => new Study("reinforced"));
        var parent = Fresh().Parent;
        Assert.Throws<ArgumentException>(() => new Study("reinforced", parent.Champion, parent));
    }

    [Fact]
    public void MixedProfilesShareParentsAndOnlyReinforcedGetsTheRoutePolicy()
    {
        var model = Fresh();
        var reinforced = new Study("reinforced", reinforced: model);
        Assert.Equal(Skill.Expert, reinforced.Level);
        Assert.Same(model.Parent.Champion, reinforced.Model);
        Assert.Equal((PurchasePolicy)model.Parent.Choose, reinforced.PurchasePolicy);
        Assert.Equal((RoutePolicy)model.Choose, reinforced.RoutePolicy);

        var contextual = new Study("contextual", reinforced: model);
        Assert.Same(reinforced.Model, contextual.Model);
        Assert.Equal(reinforced.PurchasePolicy, contextual.PurchasePolicy);
        Assert.Null(contextual.RoutePolicy);

        var evolved = new Study("evolved", reinforced: model);
        Assert.Same(reinforced.Model, evolved.Model);
        Assert.Null(evolved.PurchasePolicy);
        Assert.Null(evolved.RoutePolicy);

        foreach (var name in new[] { "expert", "adaptive" })
        {
            var control = new Study(name, reinforced: model);
            Assert.Null(control.Model);
            Assert.Null(control.PurchasePolicy);
            Assert.Null(control.RoutePolicy);
        }
    }

    [Fact]
    public void StudyAndPressureMatchDirectInferenceWithBothPolicies()
    {
        var model = Fresh();
        // Force a non-default opening choice so ignoring the route delegate fails.
        var weights = new double[RouteChoice.Size];
        weights[Array.IndexOf(RouteChoice.Actions, "Reclaimer") * RouteChoice.Features.Length] = 0.6;
        weights[Array.IndexOf(RouteChoice.Actions, "Foundry") * RouteChoice.Features.Length] = -0.6;
        model = model with { BestEpoch = 1, Epoch = 1, Best = weights, Current = weights };
        const uint seed = 55_000_029;
        var study = new Study("reinforced", reinforced: model);
        study.Begin();
        var end = Simulation.Play(seed, "bench", false, study: study, game: new Run(seed, Difficulty.Redline));
        study.End(end);
        var expected = Pilot.Finish(new Run(seed, Difficulty.Redline), Skill.Expert, new Study("expert"),
            weights: model.Parent.Champion, purchase: model.Parent.Choose, route: model.Choose);
        Assert.Equal(Saves.Encode(expected), Saves.Encode(end));
        Assert.Equal(Site.Reclaimer, end.Grid.At(1, end.S.Path[1])!.Site);
        var control = Pilot.Finish(new Run(seed, Difficulty.Redline), Skill.Expert, new Study("expert"),
            weights: model.Parent.Champion, purchase: model.Parent.Choose);
        Assert.NotEqual(control.S.Path[1], end.S.Path[1]);

        var classic = Pressure.Play(seed, "reinforced", Difficulty.Classic, reinforced: model);
        var redline = Pressure.Play(seed, "reinforced", Difficulty.Redline, reinforced: model);
        Assert.Equal(classic.Rounds.Take(3), redline.Rounds.Take(3));
        Assert.Equal(end.S.Fired, redline.Rounds.Sum(r => r.Shots));
        Assert.Equal(end.S.Best, redline.Peak);
        Assert.Equal(end.S.Phase == Phase.Won, redline.Win);
        Assert.Equal(Pressure.Play(seed, "contextual", Difficulty.Redline, context: model.Parent).Rounds,
            Pressure.Play(seed, "contextual", Difficulty.Redline, reinforced: model).Rounds);
    }
}
