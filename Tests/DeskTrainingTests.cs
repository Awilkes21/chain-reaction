using System.Text.Json;
using LabDesk;

namespace Circuit.Tests;

public class DeskTrainingTests
{
    static readonly TrainingOptions Settings = new(Difficulty.Redline, 9, 4, 2, 2, 3);

    [Fact]
    public void DownloadedCheckpointResumesExactlyLikeTheCli()
    {
        var frames = Training.Stream(Settings, CancellationToken.None).ToArray();
        Assert.Equal(Settings.Generations, frames.Length);
        var initial = Evolution.Start(Settings.Mode, Settings.Seed, Settings.Population, Settings.Batch, Settings.Validation);
        var expected = Evolution.Train(initial, Settings.Generations, 1);
        Assert.Equal(JsonSerializer.Serialize(expected, TrainingCheckpoint.Json), frames[^1].Checkpoint);
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, frames[0].Checkpoint);
            var first = TrainingCheckpoint.Load(path);
            Assert.Equal(1, first.Generation);
            var resumed = Evolution.Train(first, Settings.Generations - 1, 1);
            Assert.Equal(frames[^1].Checkpoint, JsonSerializer.Serialize(resumed, TrainingCheckpoint.Json));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void FramesShowTheScoredPopulationAndItsActualParents()
    {
        var options = Settings with { Population = 8 };
        var state = Evolution.Start(options.Mode, options.Seed, options.Population, options.Batch, options.Validation);
        var byId = new Dictionary<int, Weights>();
        var previous = new HashSet<int>();
        var promoted = false;
        var cross = false;
        foreach (var frame in Training.Stream(options, CancellationToken.None))
        {
            Assert.Equal(state.NextStart, frame.BatchStart);
            Assert.Equal(state.ValidationStart, frame.ValidationStart);
            Assert.Equal(state.Generation + 1, frame.Generation);
            Assert.Equal(state.Population.Length, frame.Candidates.Length);
            var scores = Evolution.Sample(state.Population, options.Mode, state.NextStart, options.Batch, 1)
                .Select(Fitness.Sum).ToArray();
            int leader = Array.IndexOf(scores, scores.Max());
            Assert.Equal(frame.Candidates[leader].Id, frame.LeaderId);
            Assert.Equal(scores[leader], frame.Training);
            for (int i = 0; i < frame.Candidates.Length; i++)
            {
                var candidate = frame.Candidates[i];
                var model = state.Population[i];
                byId.Add(candidate.Id, model);
                Assert.Equal(scores[i], new(candidate.Wins, candidate.Progress, candidate.Speed));
                Assert.Equal(model.ChangesFromExpert(), candidate.Changes);
                if (candidate.Id == 1)
                {
                    Assert.Empty(candidate.Parents);
                    Assert.Equal(Weights.Expert, model);
                    Assert.False(candidate.Carried);
                    continue;
                }
                Assert.InRange(candidate.Parents.Length, 1, 2);
                if (frame.Generation == 1) Assert.Equal(1, Assert.Single(candidate.Parents));
                else Assert.All(candidate.Parents, p => Assert.Contains(p, previous));
                if (candidate.Carried) Assert.Equal(model, byId[Assert.Single(candidate.Parents)]);
                cross |= candidate.Parents.Length == 2;
            }
            previous = frame.Candidates.Select(c => c.Id).ToHashSet();
            state = JsonSerializer.Deserialize<TrainingCheckpoint>(frame.Checkpoint, TrainingCheckpoint.Json)!;
            Assert.Equal(state.Champion, byId[frame.ChampionId]);
            if (frame.Promoted) Assert.Equal(frame.LeaderId, frame.ChampionId);
            promoted |= frame.Promoted;
            var validated = Evolution.Sample([state.Champion], options.Mode, state.ValidationStart, options.Validation, 1);
            Assert.Equal(Fitness.Sum(validated[0]), frame.Validation);
        }
        Assert.True(promoted);
        Assert.True(cross);
    }

    [Fact]
    public void CancellationStopsBeforeSamplingOrBetweenGenerations()
    {
        using var source = new CancellationTokenSource();
        using var reader = Training.Stream(Settings, source.Token).GetEnumerator();
        Assert.True(reader.MoveNext());
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => reader.MoveNext());
        Assert.Throws<OperationCanceledException>(() => Training.Stream(Settings, source.Token).First());
    }

    [Fact]
    public void InteractiveRequestsBoundEveryDimensionAndReserveValidationSeeds()
    {
        new TrainingOptions(Difficulty.Standard, uint.MaxValue - 4_050_000, 16, 32, 64, 20).Validate();
        foreach (var invalid in new[]
        {
            Settings with { Population = 3 }, Settings with { Population = 17 },
            Settings with { Generations = 0 }, Settings with { Generations = 21 },
            Settings with { Batch = 0 }, Settings with { Batch = 33 },
            Settings with { Validation = 0 }, Settings with { Validation = 65 },
            Settings with { Mode = (Difficulty)99 }, Settings with { Seed = uint.MaxValue }
        })
            Assert.Throws<ArgumentException>(invalid.Validate);
    }
}
