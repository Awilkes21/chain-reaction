using System.Text.Json;
using System.Text.Json.Nodes;
using Circuit;

namespace Circuit.Tests;

public class EvolutionTests
{
    private static TrainingCheckpoint Fresh(uint seed = 71) =>
        Evolution.Start(Difficulty.Redline, seed, 4, 2, 2);

    [Fact]
    public void WinsDominateProgressAndSpeedAndPeakDoesNotAffectSelection()
    {
        var win = new Trial(true, 9000, 0, 27, 0, 10, 12000, TestLoad.Limiter);
        var loss = win with { Won = false, Progress = 8999, Peak = long.MaxValue, Speed = 16 };
        Assert.True(Fitness.Sum([win, loss with { Progress = 0 }]).CompareTo(Fitness.Sum([loss, loss])) > 0);
        Assert.True(Fitness.Sum([loss]).CompareTo(Fitness.Sum([loss with { Progress = 8998 }])) > 0);
        Assert.True(Fitness.Sum([win with { Speed = 1 }]).CompareTo(Fitness.Sum([win])) > 0);
        Assert.Equal(Fitness.Sum([win]), Fitness.Sum([win with { Peak = long.MaxValue }]));
    }

    [Fact]
    public void PopulationIsBoundedDiverseSeededAndStartsWithExpert()
    {
        var state = Fresh();
        Assert.Equal(Weights.Expert, state.Champion);
        Assert.Equal(state.Champion, state.Population[0]);
        Assert.Equal(state.Population.Length, state.Population.Distinct().Count());
        Assert.Equal(state.Population, Fresh().Population);
        Assert.False(state.Population.SequenceEqual(Fresh(72).Population));
        foreach (var candidate in state.Population) candidate.Validate();
    }

    [Fact]
    public void ResumeAndParallelismProduceIdenticalFilesAndRetainTheChampion()
    {
        var dir = Directory.CreateTempSubdirectory("lab-evolution-");
        try
        {
            var first = Path.Combine(dir.FullName, "checkpoint.json");
            var second = Path.Combine(dir.FullName, "control.json");
            // This small fixture promotes a challenger under the expanded boss roster.
            var initial = Fresh(9);
            var control = Evolution.Train(initial, 2, 1);
            control.Save(second, false);
            var mid = Evolution.Train(initial, 1, 2);
            Assert.NotEqual(initial.Champion, mid.Champion);
            Assert.Equal(initial.Seed + 2, mid.NextStart);
            mid.Save(first, false);
            Assert.Equal(mid.Champion, TrainingCheckpoint.Load(first).Champion);
            Assert.Throws<IOException>(() => initial.Save(first, false));
            var resumed = Evolution.Train(TrainingCheckpoint.Load(first), 1, 2);
            resumed.Save(first, true);
            Assert.Equal(File.ReadAllBytes(second), File.ReadAllBytes(first));
            Assert.Equal(2, resumed.Generation);
            Assert.Contains(resumed.Champion, resumed.Population);
            var checkedModels = Evolution.Sample([Weights.Expert, mid.Champion, resumed.Champion],
                initial.Mode, initial.ValidationStart, initial.ValidationSize, 2);
            Assert.True(Fitness.Sum(checkedModels[2]).CompareTo(Fitness.Sum(checkedModels[1])) >= 0);
            Assert.True(Fitness.Sum(checkedModels[1]).CompareTo(Fitness.Sum(checkedModels[0])) >= 0);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public void SampleUsesMatchedSeedsAndKeepsWorkerOrderOutOfDecisions()
    {
        var s = Fresh();
        var sample = Evolution.Sample([null, Weights.Expert], s.Mode, s.TestStart, 3, 2);
        Assert.Equal(sample[0], sample[1]);
        for (uint i = 0; i < 3; i++)
            Assert.Equal(Trial.Play(s.TestStart + i, s.Mode, null), sample[0][i]);
    }

    [Fact]
    public void ReservedSeedBlocksRejectPartialOverlapAndWraparound()
    {
        var s = Fresh(50);
        s.CheckEvaluation(0, 50);
        s.CheckEvaluation(s.TestStart, 50_000);
        s.CheckEvaluation(uint.MaxValue, 1);
        Assert.Throws<ArgumentException>(() => s.CheckEvaluation(0, 51));
        Assert.Throws<ArgumentException>(() => s.CheckEvaluation(s.NextStart + 99, 10));
        Assert.Throws<ArgumentException>(() => s.CheckEvaluation(s.ValidationStart - 1, 2));
        Assert.Throws<ArgumentException>(() => s.CheckEvaluation(s.ValidationStart + 1, 1));
        s.CheckEvaluation(s.ValidationStart + 2, 1);
        Assert.Throws<ArgumentException>(() => s.CheckEvaluation(uint.MaxValue, 2));
        Assert.Throws<ArgumentException>(() => s.CheckEvaluation(s.TestStart, 0));
        Assert.Throws<ArgumentException>(() => Fresh(uint.MaxValue));
        Assert.Throws<ArgumentException>(() => Evolution.Start(Difficulty.Redline, 0, 3, 1, 1));
        Assert.Throws<ArgumentException>(() => Evolution.Train(s, 0, 1));
        Assert.Throws<ArgumentException>(() => Evolution.Train(s, int.MaxValue, 1));
    }

    [Fact]
    public void MalformedOrIncompleteCheckpointsCannotSilentlyBecomeExpert()
    {
        string path = Path.GetTempFileName();
        try
        {
            Fresh().Save(path, true);
            string good = File.ReadAllText(path);
            void Corrupt(Action<JsonNode> edit)
            {
                var json = JsonNode.Parse(good)!;
                edit(json);
                File.WriteAllText(path, json.ToJsonString());
            }
            Corrupt(j => j["Version"] = 2);
            Assert.Throws<InvalidDataException>(() => TrainingCheckpoint.Load(path));
            Corrupt(j => j["Champion"]!.AsObject().Remove("Vault"));
            Assert.Throws<JsonException>(() => TrainingCheckpoint.Load(path));
            Corrupt(j => j["Champion"]!["Nonexistent"] = 5);
            Assert.Throws<JsonException>(() => TrainingCheckpoint.Load(path));
            Corrupt(j => j["Champion"]!["Vault"] = 27);
            Assert.Throws<InvalidDataException>(() => TrainingCheckpoint.Load(path));
            Corrupt(j => j["Population"]![0]!["Gain"] = 9999);
            Assert.Throws<ArgumentOutOfRangeException>(() => TrainingCheckpoint.Load(path));
            Corrupt(j => j["Population"]![1] = null);
            Assert.Throws<InvalidDataException>(() => TrainingCheckpoint.Load(path));
            Corrupt(j => j["Generation"] = -1);
            Assert.Throws<InvalidDataException>(() => TrainingCheckpoint.Load(path));
            File.WriteAllText(path, good[..(good.Length / 2)]);
            Assert.Throws<JsonException>(() => TrainingCheckpoint.Load(path));
        }
        finally { File.Delete(path); }
    }
}
