using Circuit;

// A win dominates any number of near misses. Only break ties on normalized
// progress and then on unused shots. Raw peak scores would favor a few outliers.
internal readonly record struct Fitness(int Wins, long Progress, int Speed) : IComparable<Fitness>
{
    public int CompareTo(Fitness other) =>
        (Wins, Progress, Speed).CompareTo((other.Wins, other.Progress, other.Speed));

    public static Fitness Sum(IEnumerable<Trial> samples)
    {
        int wins = 0, speed = 0;
        long progress = 0;
        foreach (var s in samples)
        {
            if (s.Won) wins++;
            progress += s.Progress;
            speed += s.Speed;
        }
        return new(wins, progress, speed);
    }
}

internal readonly record struct Trial(bool Won, int Progress, int Speed, int Shots, int Links,
    int DeckSize, long Peak, TestLoad Boss)
{
    internal static Trial Play(uint seed, Difficulty mode, Weights? weights, PurchasePolicy? purchase = null,
        RoutePolicy? route = null)
    {
        var study = new Study("expert");
        study.Begin();
        var game = Pilot.Finish(new Run(seed, mode), Skill.Expert, study, weights: weights, purchase: purchase, route: route);
        return From(game);
    }

    internal static Trial From(Run game)
    {
        var s = game.S;
        bool won = s.Phase == Phase.Won;
        int progress = won ? Run.Rounds.Length * 1000 :
            s.Index * 1000 + (int)(1000 * s.Points / game.Round.Quota);
        return new(won, progress, game.SpeedEarnings, s.Fired, s.Linked, s.Cells.Count,
            s.Best, game.Grid.At(Run.Rounds.Length - 1, 1)!.Round.Load);
    }
}

internal static class Evolution
{
    internal static TrainingCheckpoint Start(Difficulty mode, uint seed, int size, int batch, int validation)
    {
        TrainingCheckpoint.CheckSettings(mode, seed, size, batch, validation);
        var population = Breed([Weights.Expert], Weights.Expert, size, seed, 0);
        return new(TrainingCheckpoint.CurrentVersion, mode, seed, batch, validation, 0, Weights.Expert, population);
    }

    // Distinct training batches each generation, identical for all contenders.
    // Each worker owns a Run and writes a single indexed outcome.
    internal static Trial[][] Sample(Weights?[] candidates, Difficulty mode, uint start, int count, int workers)
    {
        var samples = candidates.Select(_ => new Trial[count]).ToArray();
        Parallel.For(0, count * candidates.Length, new ParallelOptions { MaxDegreeOfParallelism = workers }, i =>
        {
            int candidate = i / count, offset = i % count;
            samples[candidate][offset] = Trial.Play(start + (uint)offset, mode, candidates[candidate]);
        });
        return samples;
    }

    internal static TrainingCheckpoint Train(TrainingCheckpoint state, int generations, int workers,
        Action<TrainingCheckpoint, Fitness, Fitness, bool>? completed = null)
    {
        if (generations < 1 || generations > TrainingCheckpoint.MaxTrainingSeeds / state.BatchSize - state.Generation)
            throw new ArgumentException("Use at least one generation and at most one million total training seeds.");
        Fitness Validate(Weights model) => Fitness.Sum(Sample([model], state.Mode, state.ValidationStart,
            state.ValidationSize, workers)[0]);

        // Recompute on resume. A saved score cannot influence selection.
        var validation = Validate(state.Champion);
        for (int g = 0; g < generations; g++)
        {
            var scores = Sample(state.Population, state.Mode, state.NextStart, state.BatchSize, workers);
            var ranked = state.Population.Select((model, i) => (model, score: Fitness.Sum(scores[i])))
                .OrderByDescending(x => x.score).ToArray(); // stable ties favor earlier elites
            var leader = ranked[0];
            var challenger = leader.model == state.Champion ? validation : Validate(leader.model);
            bool promoted = challenger.CompareTo(validation) > 0;
            var champion = promoted ? leader.model : state.Champion;
            if (promoted) validation = challenger;
            int size = ranked.Length;
            var parents = ranked.Take(Math.Max(2, size / 4)).Select(x => x.model).ToArray();
            int generation = state.Generation + 1;
            var next = Breed(parents, champion, size, state.Seed, generation);
            state = state with { Generation = generation, Champion = champion, Population = next };
            completed?.Invoke(state, leader.score, validation, promoted);
        }
        return state;
    }

    private static Weights[] Breed(Weights[] parents, Weights champion, int size, uint seed, int generation)
    {
        var rng = new Dice(unchecked((seed ^ 0xa1279f53u) + (uint)generation * 0x85ebca6bu));
        var next = parents.Append(champion).Distinct().ToList();
        var pool = next.Select(p => p.Genes()).ToArray();
        for (int attempt = 0; next.Count < size; attempt++)
        {
            var a = pool[rng.Pick(pool.Length)];
            var b = pool[rng.Pick(pool.Length)];
            var genes = new int[a.Length];
            int forced = rng.Pick(genes.Length);
            for (int j = 0; j < genes.Length; j++)
            {
                int value = rng.Pick(2) == 0 ? a[j] : b[j];
                if (j == forced || rng.Pick(genes.Length) < 3)
                {
                    int low = Weights.Minimum[j], high = Weights.Maximum[j];
                    int step = 1 + rng.Pick(Math.Max(1, (high - low) / 4));
                    int direction = value == high ? -1 : value == low || rng.Pick(2) == 0 ? 1 : -1;
                    value = Math.Clamp(value + direction * step, low, high);
                }
                genes[j] = value;
            }
            var child = Weights.FromGenes(genes);
            if (!next.Contains(child) || attempt >= size * 8) next.Add(child);
        }
        return next.ToArray();
    }
}
