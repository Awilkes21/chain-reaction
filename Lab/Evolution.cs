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
    // A null second parent identifies an unchanged survivor. A mutation can
    // draw the same parent twice. Observe only accepted births, never RNG draws.
    internal delegate void Birth(Weights first, Weights? second);
    internal readonly record struct Generation(TrainingCheckpoint Next, Fitness[] Scores,
        int Leader, Fitness Validation, bool Promoted);

    internal static TrainingCheckpoint Start(Difficulty mode, uint seed, int size, int batch, int validation,
        Birth? birth = null)
    {
        TrainingCheckpoint.CheckSettings(mode, seed, size, batch, validation);
        var population = Breed([Weights.Expert], Weights.Expert, size, seed, 0, birth);
        return new(TrainingCheckpoint.CurrentVersion, mode, seed, batch, validation, 0, Weights.Expert, population);
    }

    // Distinct training batches each generation, identical for all contenders.
    // Each worker owns a Run and writes a single indexed outcome.
    internal static Trial[][] Sample(Weights?[] candidates, Difficulty mode, uint start, int count, int workers,
        CancellationToken token = default)
    {
        var samples = candidates.Select(_ => new Trial[count]).ToArray();
        var options = new ParallelOptions { MaxDegreeOfParallelism = workers, CancellationToken = token };
        Parallel.For(0, count * candidates.Length, options, i =>
        {
            int candidate = i / count, offset = i % count;
            samples[candidate][offset] = Trial.Play(start + (uint)offset, mode, candidates[candidate]);
        });
        return samples;
    }

    internal static TrainingCheckpoint Train(TrainingCheckpoint state, int generations, int workers,
        Action<TrainingCheckpoint, Fitness, Fitness, bool>? completed = null)
    {
        foreach (var step in Generations(state, generations, workers))
        {
            state = step.Next;
            completed?.Invoke(state, step.Scores[step.Leader], step.Validation, step.Promoted);
        }
        return state;
    }

    // Both the CLI and the graphical Lab consume this same selection loop.
    internal static IEnumerable<Generation> Generations(TrainingCheckpoint state, int generations, int workers,
        Birth? birth = null, CancellationToken token = default)
    {
        if (generations < 1 || generations > TrainingCheckpoint.MaxTrainingSeeds / state.BatchSize - state.Generation)
            throw new ArgumentException("Use at least one generation and at most one million total training seeds.");
        Fitness Validate(Weights model) => Fitness.Sum(Sample([model], state.Mode, state.ValidationStart,
            state.ValidationSize, workers, token)[0]);

        // Recompute on resume. A saved score cannot influence selection.
        var validation = Validate(state.Champion);
        for (int g = 0; g < generations; g++)
        {
            var scores = Sample(state.Population, state.Mode, state.NextStart, state.BatchSize, workers, token)
                .Select(Fitness.Sum).ToArray();
            var ranked = Enumerable.Range(0, scores.Length)
                .OrderByDescending(i => scores[i]).ToArray(); // stable ties favor earlier elites
            var leader = ranked[0];
            var model = state.Population[leader];
            var challenger = model == state.Champion ? validation : Validate(model);
            bool promoted = challenger.CompareTo(validation) > 0;
            var champion = promoted ? model : state.Champion;
            if (promoted) validation = challenger;
            int size = ranked.Length;
            var parents = ranked.Take(Math.Max(2, size / 4)).Select(i => state.Population[i]).ToArray();
            int generation = state.Generation + 1;
            var next = Breed(parents, champion, size, state.Seed, generation, birth);
            state = state with { Generation = generation, Champion = champion, Population = next };
            yield return new(state, scores, leader, validation, promoted);
        }
    }

    private static Weights[] Breed(Weights[] parents, Weights champion, int size, uint seed, int generation, Birth? birth)
    {
        var rng = new Dice(unchecked((seed ^ 0xa1279f53u) + (uint)generation * 0x85ebca6bu));
        var next = parents.Append(champion).Distinct().ToList();
        foreach (var survivor in next) birth?.Invoke(survivor, null);
        var pool = next.Select(p => p.Genes()).ToArray();
        for (int attempt = 0; next.Count < size; attempt++)
        {
            int first = rng.Pick(pool.Length), second = rng.Pick(pool.Length);
            var a = pool[first];
            var b = pool[second];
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
            if (!next.Contains(child) || attempt >= size * 8)
            {
                next.Add(child);
                birth?.Invoke(next[first], next[second]);
            }
        }
        return next.ToArray();
    }
}
