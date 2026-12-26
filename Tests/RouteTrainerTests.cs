using Circuit;
using System.Text.Json.Nodes;

namespace Circuit.Tests;

public class RouteTrainerTests
{
    private static readonly ContextModel Parent = ContextModel.Load(
        Path.Combine(AppContext.BaseDirectory, "Models", "contextual.json"));
    private static ReinforcedModel Fresh() => RouteTrainer.Start(Parent, 41_000_001, 1, 2);

    [Fact]
    public void SoftmaxGradientMatchesFiniteDifferencesOnRealExits()
    {
        var g = RunTests.Clear();
        RouteChoice? observed = null;
        Supply.Route(g, Skill.Expert, route: (choice, _) => { observed = choice; return 1; });
        var options = Assert.IsType<RouteChoice>(observed);
        var weights = Enumerable.Range(0, RouteChoice.Size).Select(i => Math.Sin(i)).ToArray();
        var p = options.Probabilities(weights);
        Assert.Equal(1, p.Sum(), 12);
        Assert.All(p, x => Assert.True(x > 0 && x < 1));
        var gradient = new double[weights.Length];
        options.Accumulate(p, 1, gradient);
        const double h = 1e-5;
        for (int j = 0; j < weights.Length; j++)
        {
            double original = weights[j];
            weights[j] = original + h;
            double high = Math.Log(options.Probabilities(weights)[1]);
            weights[j] = original - h;
            double low = Math.Log(options.Probabilities(weights)[1]);
            weights[j] = original;
            Assert.Equal((high - low) / (2 * h), gradient[j], 8);
        }
    }

    [Fact]
    public void RelativeReturnRewardsTheBetterPathAndEqualReturnsCancel()
    {
        var a = new RouteTrainer.Episode(1.5, [1, -1], 4, 0);
        var b = new RouteTrainer.Episode(0.5, [-0.5, 0.5], 2, 0);
        double[] sum = [0, 0];
        RouteTrainer.AddPair(a, b with { Return = a.Return }, sum);
        Assert.Equal(new double[] { 0, 0 }, sum);
        RouteTrainer.AddPair(a, b, sum);
        Assert.Equal(new double[] { 0.75, -0.75 }, sum);
        RouteTrainer.AddPair(b, a, sum);
        Assert.Equal(new double[] { 1.5, -1.5 }, sum);
        var win = new Trial(true, 9000, 0, 27, 0, 10, 0, TestLoad.Limiter);
        var loss = win with { Won = false, Progress = 8999, Speed = 16, Peak = long.MaxValue };
        Assert.True(RouteTrainer.Reward(win) > RouteTrainer.Reward(loss));
    }

    [Fact]
    public void ExploringReplaysExactlyAndOnlyDecisionsAccumulateCredit()
    {
        var model = Fresh();
        var a = RouteTrainer.Play(model, model.Seed, 17);
        var b = RouteTrainer.Play(model, model.Seed, 17);
        Assert.InRange(a.Decisions, 1, 5);
        Assert.Equal(a.Return, b.Return);
        Assert.Equal(a.Entropy, b.Entropy);
        Assert.Equal(a.Gradient, b.Gradient);
        Assert.InRange(a.Entropy, 0.01, a.Decisions * Math.Log(3));
        Assert.All(model.Current, x => Assert.Equal(0, x));
        Assert.False(a.Gradient.SequenceEqual(RouteTrainer.Play(model, model.Seed, 31).Gradient));
    }

    [Fact]
    public void RouteFeaturesReflectConnectedServicesAndIgnoreHiddenInformation()
    {
        var g = new Run(7, Difficulty.Redline);
        for (int i = 0; i < 3; i++)
        {
            if (i > 0) Assert.True(g.Next());
            g.S.Points = g.Round.Quota - 1;
            g.S.Hand[0] = new(8);
            g.Fire(0);
            Assert.True(g.Shopping);
        }
        var exits = g.NextSites.ToArray();
        var before = RouteChoice.Read(g, exits, [0, 0, 0]);
        g.S.Pile.Reverse();
        g.S.Seed++;
        var after = RouteChoice.Read(g, exits, [0, 0, 0]);
        for (int i = 0; i < exits.Length; i++)
        {
            var values = before.Options[i].Features;
            Assert.Equal(values, after.Options[i].Features);
            Assert.Equal(RouteChoice.Features.Length, values.Length);
            Assert.All(values, v => Assert.InRange(v, 0, 1));
            Assert.Equal(1.0, values.Sum(x => x * x), 12);
            Assert.Equal(2, values.TakeLast(3).Count(x => x > 0));
            foreach (var target in g.Grid.Exits(exits[i]))
                Assert.True(values[Array.IndexOf(RouteChoice.Features, target.Site switch
                {
                    Site.Archive => "canArchive", Site.Overload => "canOverload", _ => "canReclaim"
                })] > 0);
        }
    }

    [Fact]
    public void ZeroPolicyReproducesContextualAndSkipsForcedBossTransitions()
    {
        var model = Fresh();
        int visited = 0;
        int Choose(RouteChoice choice, Action<string>? log)
        {
            Assert.InRange(choice.Options.Length, 2, 3);
            visited++;
            return model.Choose(choice, log);
        }
        const uint seed = 25_000_002;
        var control = Trial.Play(seed, model.Mode, Parent.Champion, Parent.Choose);
        Assert.True(control.Won);
        Assert.Equal(control, Trial.Play(seed, model.Mode, Parent.Champion, Parent.Choose, Choose));
        Assert.Equal(5, visited);
    }

    [Fact]
    public void ResumeAcrossWorkerCountsReproducesTrainingAndDeploymentByteForByte()
    {
        var folder = Directory.CreateTempSubdirectory("lab-rl-");
        try
        {
            var path = Path.Combine(folder.FullName, "model.json");
            var full = Path.Combine(folder.FullName, "full.json");
            var initial = Fresh() with { Batch = 2 };
            var uninterrupted = RouteTrainer.Train(initial, 2, 1);
            uninterrupted.Save(full);
            var mid = RouteTrainer.Train(initial, 1, 3);
            mid.Save(path);
            Assert.Throws<IOException>(() => mid.Save(path));
            var resumed = RouteTrainer.Train(ReinforcedModel.Load(path), 1, 2);
            resumed.Save(path, true);
            Assert.Equal(File.ReadAllBytes(full), File.ReadAllBytes(path));
            Assert.Equal(initial.Seed + 32, resumed.NextStart);
            Assert.Contains(resumed.Current, v => v != 0);
            foreach (var row in resumed.Current.Chunk(RouteChoice.Features.Length))
                Assert.True(Math.Sqrt(row.Sum(v => v * v)) <= RouteChoice.Radius + 1e-12);
            Assert.Contains(resumed.SecondMoment, v => v > 0);
            Assert.All(initial.Current, v => Assert.Equal(0, v));

            var json = File.ReadAllText(full);
            void Reject(Action<JsonNode> change)
            {
                var node = JsonNode.Parse(json)!;
                change(node);
                File.WriteAllText(path, node.ToJsonString());
                Assert.Throws<InvalidDataException>(() => ReinforcedModel.Load(path));
            }
            Reject(node =>
            {
                node["FirstMoment"]![0] = 0.1;
                node["SecondMoment"]![0] = 0;
            });
            Reject(node => node["SecondMoment"]![5] = -1);
            Reject(node => node["Actions"]![0] = "invalid");
            Reject(node => node["Parent"]!["Features"]![0] = "bad");
            Reject(node => node["BestEpoch"] = 3);
            Reject(node => node["Current"]![0] = 3);
            Reject(node =>
            {
                node["Current"]![0] = 0.5;
                node["Current"]![1] = 0.5;
            });
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public void RejectsPartialOverlapsWithAllThreeStagesAndFutureBatches()
    {
        var model = Fresh();
        foreach (var seed in new[] { model.Seed, model.ValidationStart, Parent.Seed, Parent.ValidationStart,
            Parent.Parent.Seed, Parent.Parent.ValidationStart })
            Assert.Throws<ArgumentException>(() => model.CheckEvaluation(seed - 1, 2));
        Assert.Throws<ArgumentException>(() => model.CheckEvaluation(model.Seed + 49_999, 1));
        model.CheckEvaluation(model.Seed + 50_000, 1);
        model.CheckEvaluation(model.TestStart, 50_000);
        Assert.Throws<ArgumentException>(() => RouteTrainer.Start(Parent, Parent.Seed - 1, 1, 1));
        Assert.Throws<ArgumentException>(() => RouteTrainer.Start(Parent, uint.MaxValue, 1, 1));
        Assert.Throws<ArgumentException>(() => RouteTrainer.Train(model, model.MaxEpoch + 1, 1));
    }
}
