using Circuit;

namespace Circuit.Tests;

public class ContextProfileTests
{
    private static readonly Lazy<ContextModel> Fitted = new(() =>
    {
        var parent = Evolution.Train(Evolution.Start(Difficulty.Redline, 3, 4, 2, 2), 1, 1);
        return ContextTrainer.Fit(parent, 21_000_001, 4, 2, 1);
    });

    [Fact]
    public void PublishedModelReversesTheSameTwoOffersInDifferentRealShops()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "Models");
        var model = ContextModel.Load(Path.Combine(dir, "contextual.json"));
        Assert.Equal(TrainingCheckpoint.Load(Path.Combine(dir, "redline.json")).Champion, model.Champion);
        ShelfChoice Find(uint seed)
        {
            var matches = new List<ShelfChoice>();
            int Record(ShelfChoice choice, Action<string>? log)
            {
                if (choice.Items is [{ Offer.Part: Part.Tap, Rank: 13, Price: 4 },
                                     { Offer.Part: Part.Gate, Rank: 11, Price: 4 }])
                    matches.Add(choice);
                return model.Choose(choice, log);
            }
            // Replay these published training examples with their original boss roster.
            var original = new Run(seed, model.Parent.Mode);
            original.S.ExpandedBosses = false;
            var study = new Study("expert");
            study.Begin();
            Pilot.Finish(Saves.Decode(Saves.Encode(original)), Skill.Expert, study, weights: model.Champion, purchase: Record);
            return Assert.Single(matches);
        }
        var first = Find(25_000_002);
        var second = Find(25_000_009);
        Assert.Equal(model.Global.Choose(first, null), model.Global.Choose(second, null));
        Assert.Equal(0, model.Choose(first, null));
        Assert.Equal(1, model.Choose(second, null));
    }

    [Fact]
    public void ContextualRequiresAFittedModelAndIsNeverADefault()
    {
        Assert.True(Study.Valid("contextual"));
        Assert.DoesNotContain("contextual", Study.Policies);
        Assert.DoesNotContain("contextual", Pressure.Profiles);
        Assert.Throws<ArgumentException>(() => new Study("contextual"));
        Assert.Throws<ArgumentException>(() => new Study("contextual", Weights.Expert));
    }

    [Fact]
    public void OnlyContextualGetsThePurchasePolicyInAMixedComparison()
    {
        var model = Fitted.Value;
        var contextual = new Study("contextual", context: model);
        Assert.Equal(Skill.Expert, contextual.Level);
        Assert.Same(model.Champion, contextual.Model);
        Assert.Equal((PurchasePolicy)model.Choose, contextual.PurchasePolicy);
        var evolved = new Study("evolved", context: model);
        Assert.Same(model.Champion, evolved.Model);
        Assert.Null(evolved.PurchasePolicy);
        foreach (var name in new[] { "expert", "adaptive" })
        {
            var control = new Study(name, context: model);
            Assert.Null(control.Model);
            Assert.Null(control.PurchasePolicy);
        }
    }

    [Fact]
    public void StudyMatchesDirectInferenceAndPressureKeepsMatchedOpenings()
    {
        var model = Fitted.Value;
        const uint seed = 35_000_029;
        var study = new Study("contextual", context: model);
        study.Begin();
        var end = Simulation.Play(seed, "bench", false, study: study, game: new Run(seed, Difficulty.Redline));
        study.End(end);
        var expected = Pilot.Finish(new Run(seed, Difficulty.Redline), Skill.Expert, new Study("expert"),
            weights: model.Champion, purchase: model.Choose);
        Assert.Equal(Saves.Encode(expected), Saves.Encode(end));
        var classic = Pressure.Play(seed, "contextual", Difficulty.Classic, context: model);
        var redline = Pressure.Play(seed, "contextual", Difficulty.Redline, context: model);
        Assert.Equal(classic.Rounds.Take(3), redline.Rounds.Take(3));
        Assert.Equal(end.S.Fired, redline.Rounds.Sum(r => r.Shots));
        Assert.Equal(end.S.Best, redline.Peak);
        Assert.Equal(end.S.Phase == Phase.Won, redline.Win);
        Assert.Equal(Pressure.Play(seed, "evolved", Difficulty.Redline, model.Champion).Rounds,
            Pressure.Play(seed, "evolved", Difficulty.Redline, context: model).Rounds);
    }
}
