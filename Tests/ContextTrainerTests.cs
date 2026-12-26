using System.Text.Json;
using System.Text.Json.Nodes;
using Circuit;

namespace Circuit.Tests;

public class ContextTrainerTests
{
    private static readonly TrainingCheckpoint Parent = Evolution.Start(Difficulty.Redline, 1, 4, 2, 4);
    private const uint Seed = 21_000_001;

    [Fact]
    public void OppositeOutcomesInDifferentStatesReverseTheLearnedPreference()
    {
        // Exactly the same two items with equal initial priority. Only the
        // machine feature distinguishes the profitable choice in each state.
        var a = new ShelfItem(1, new(4, Part.Fork), 12, 4);
        var b = new ShelfItem(2, new(5, Part.Gain), 12, 5);
        var without = new ShelfChoice([1, 0], [a, b]);
        var with = without with { Features = [1, 1] };
        ContextTrainer.Pair[] observations = [
            new(a.Id, b.Id, without.Features, 1),
            new(a.Id, b.Id, with.Features, -1)
        ];
        var trained = ContextTrainer.Learn(observations, 2) with { Scale = 48 };
        Assert.Equal(1, trained.Choose(without, null));
        Assert.Equal(0, trained.Choose(with, null));
        var global = ContextTrainer.Learn(observations, 1) with { Scale = 48 };
        Assert.Equal(global.Score(a, with.Features), global.Score(a, without.Features));
        Assert.Equal(0, global.Choose(without, null));
        Assert.Equal(0, (trained with { Scale = 0 }).Choose(without, null));
        Assert.Equal(18, (trained with { Scale = 128 }).Score(a, [1, 100]));
    }

    [Fact]
    public void CounterfactualLabelsMatchChangingOnlyOnePurchaseInUninterruptedRuns()
    {
        var rows = ContextTrainer.Collect(Parent, Seed);
        Assert.InRange(rows.Length, 1, Run.Rounds.Length - 1);
        double Play(int force)
        {
            int decisions = 0;
            double margin = 0;
            int Choose(ShelfChoice choice, Action<string>? _)
            {
                if (decisions++ != force) return 0;
                var row = rows[force];
                Assert.Equal(row.Features, choice.Features);
                Assert.Equal(row.A, choice.Items[0].Id);
                return Array.FindIndex(choice.Items, item => item.Id == row.B);
            }
            var game = Pilot.Finish(new Run(Seed, Parent.Mode), Skill.Expert, new Study("expert"),
                (g, _) => { if (!g.Playing) margin += Math.Min(2, (double)g.S.Points / g.Round.Quota); },
                purchase: Choose, weights: Parent.Champion);
            if (force < 0) Assert.Equal(rows.Length, decisions);
            else Assert.True(decisions > force);
            var trial = Trial.From(game);
            return (trial.Won ? 1 : 0) + 0.00005 * trial.Progress + 0.04 * trial.Speed + 0.02 * margin;
        }
        double baseline = Play(-1);
        for (int i = 0; i < rows.Length; i++)
            Assert.Equal(Play(i) - baseline, rows[i].Difference, 12);
    }

    [Fact]
    public void ParallelFitReproducesTheExactArtifactAndLoaderRejectsIncompatibleFiles()
    {
        var dir = Directory.CreateTempSubdirectory("lab-context-");
        try
        {
            var first = Path.Combine(dir.FullName, "one.json");
            var second = Path.Combine(dir.FullName, "two.json");
            var model = ContextTrainer.Fit(Parent, Seed, 5, 2, 1);
            Assert.True(model.Pairs > 0);
            Assert.Contains(model.Context.Coefficients, row => row.Skip(1).Any(x => x != 0));
            model.Save(first);
            Assert.Throws<IOException>(() => model.Save(first));
            ContextTrainer.Fit(Parent, Seed, 5, 2, 3).Save(second);
            Assert.Equal(File.ReadAllBytes(first), File.ReadAllBytes(second));
            var loaded = ContextModel.Load(first);
            Assert.Equal(Parent.Champion, loaded.Champion);
            Assert.Equal(Trial.Play(model.TestStart, Parent.Mode, model.Champion, model.Choose),
                Trial.Play(loaded.TestStart, Parent.Mode, loaded.Champion, loaded.Choose));

            var original = File.ReadAllText(first);
            void Reject(Action<JsonNode> mutate)
            {
                var json = JsonNode.Parse(original)!;
                mutate(json);
                File.WriteAllText(second, json.ToJsonString());
                Assert.Throws<InvalidDataException>(() => ContextModel.Load(second));
            }
            Reject(node => node["Version"] = 2);
            Reject(node => node["Features"]![0] = "renamed");
            Reject(node => node["Actions"]![1] = "renamed");
            Reject(node => node["Global"]!["Scale"] = -1);
            Reject(node => node["Context"]!["Coefficients"]![0] = null);
            Reject(node => node["Context"]!["Coefficients"]![1]![0] = 1e20);
            Reject(node => node["Parent"]!["Champion"] = null);
            File.WriteAllText(second, original.Replace("\"Pairs\"", "\"Bogus\""));
            Assert.Throws<JsonException>(() => ContextModel.Load(second));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void PreventsLeakageAcrossBothStagesIncludingPartialOverlaps()
    {
        var model = new ContextModel(1, Parent, Seed, 20, 10, 0, [], [], new([], 0), new([], 0));
        model.CheckEvaluation(Seed - 10, 10);
        model.CheckEvaluation(Seed + 20, 1);
        model.CheckEvaluation(model.TestStart, 50_000);
        foreach (uint start in new[] { Seed, model.ValidationStart, Parent.Seed, Parent.ValidationStart })
            Assert.Throws<ArgumentException>(() => model.CheckEvaluation(start - 1, 2));
        Assert.Throws<ArgumentException>(() => model.CheckEvaluation(uint.MaxValue, 2));
        Assert.Throws<ArgumentException>(() => ContextModel.CheckSettings(Parent, Parent.NextStart, 2, 2));
        Assert.Throws<ArgumentException>(() => ContextModel.CheckSettings(Parent, Parent.ValidationStart, 2, 2));
        Assert.Throws<ArgumentException>(() => ContextModel.CheckSettings(Parent, uint.MaxValue, 2, 2));
        Assert.Throws<ArgumentException>(() => ContextModel.CheckSettings(Parent, Seed, 0, 2));
        Assert.Throws<ArgumentException>(() => ContextModel.CheckSettings(Parent, Seed, 1, 50_001));
    }
}
