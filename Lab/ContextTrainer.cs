using Circuit;

internal static class ContextTrainer
{
    // One pair encodes the return of taking B instead of A at the same shop.
    internal sealed record Pair(int A, int B, double[] Features, double Difference);
    internal static readonly int[] Scales = [0, 16, 48, 128];

    internal static ContextModel Fit(TrainingCheckpoint parent, uint seed, int count, int validation,
        int workers, Action<string>? log = null)
    {
        ContextModel.CheckSettings(parent, seed, count, validation);
        var batches = new Pair[count][];
        var options = new ParallelOptions { MaxDegreeOfParallelism = workers };
        const int block = 512;
        for (int first = 0; first < count; first += block)
        {
            int end = Math.Min(first + block, count);
            Parallel.For(first, end, options, i => batches[i] = Collect(parent, seed + (uint)i));
            log?.Invoke($"Replayed {end}/{count} training seeds.");
        }
        // Concatenation and all floating point reductions are in seed order.
        var pairs = batches.SelectMany(b => b).ToArray();
        log?.Invoke($"Collected {pairs.Length} paired purchases from {count} runs, " +
            $"{pairs.Count(p => p.Difference != 0)} with different returns.");
        uint start = seed + 2_000_000;
        Fitness Test(PurchaseHead? head)
        {
            var trials = new Trial[validation];
            PurchasePolicy? policy = head == null ? null : head.Choose;
            Parallel.For(0, validation, options, i =>
                trials[i] = Trial.Play(start + (uint)i, parent.Mode, parent.Champion, policy));
            return Fitness.Sum(trials);
        }
        var baseline = Test(null);
        log?.Invoke($"Validation {start}+{validation} evolved wins={baseline.Wins}");
        PurchaseHead Calibrate(string name, int width)
        {
            var selected = Learn(pairs, width);
            var best = baseline;
            foreach (int scale in Scales.Skip(1))
            {
                var head = selected with { Scale = scale };
                var result = Test(head);
                bool promote = result.CompareTo(best) > 0;
                log?.Invoke($"{name} scale={scale} wins={result.Wins} progress={result.Progress} speed={result.Speed}");
                if (promote) (selected, best) = (head, result);
            }
            log?.Invoke($"{name} selected scale={selected.Scale}");
            return selected;
        }
        return new(1, parent, seed, count, validation, pairs.Length, ShopFeatures.Names, ContextModel.Items,
            Calibrate("item-only", 1), Calibrate("contextual", ShopFeatures.Names.Length));
    }

    // Capture at shop entry so both branches spend exactly the same steps on
    // free services, splicing, drafting and rerolls before they reach the fork.
    internal static Pair[] Collect(TrainingCheckpoint parent, uint seed)
    {
        var branches = new List<(string Save, ShelfChoice Choice, int Alternative, double Margin)>();
        string? entry = null;
        double prefix = 0;
        var random = new Dice(seed ^ 0xd382ae51u);
        int Capture(ShelfChoice choice, Action<string>? _)
        {
            int alternative = 1 + random.Pick(choice.Items.Length - 1);
            branches.Add((entry!, choice, alternative, prefix));
            return 0;
        }
        double Play(Run game, PurchasePolicy policy, bool capture, double margin = 0)
        {
            var study = new Study("expert");
            study.Begin();
            Pilot.Finish(game, Skill.Expert, study, (g, _) =>
            {
                if (!g.Playing)
                    margin += Math.Min(2, g.S.Points / (double)g.Round.Quota);
                if (capture && g.Shopping) (entry, prefix) = (Saves.Encode(g), margin);
            }, weights: parent.Champion, purchase: policy);
            var t = Trial.From(game);
            // Bounded tie signals distinguish two wins without letting a single
            // spectacular shot dominate. Only differences after the fork count.
            return (t.Won ? 1 : 0) + 0.00005 * t.Progress + 0.04 * t.Speed + 0.02 * margin;
        }

        double baseline = Play(new Run(seed, parent.Mode), Capture, true);
        var rows = new List<Pair>();
        foreach (var (save, choice, alternative, margin) in branches)
        {
            bool forced = false;
            int Substitute(ShelfChoice current, Action<string>? _)
            {
                if (forced) return 0;
                if (!choice.Items.SequenceEqual(current.Items) || !choice.Features.SequenceEqual(current.Features))
                    throw new InvalidOperationException("Shop replay diverged before the training purchase.");
                forced = true;
                return alternative;
            }
            double outcome = Play(Saves.Decode(save), Substitute, false, margin);
            if (!forced) throw new InvalidOperationException("Shop replay missed the training purchase.");
            rows.Add(new(choice.Items[0].Id, choice.Items[alternative].Id, choice.Features, outcome - baseline));
        }
        return rows.ToArray();
    }

    // Ridge regression on sparse x = (features for B) - (features for A).
    // Solve (X'X + penalty) w = X'y by conjugate gradients. Each row touches
    // just two item blocks, so there is no dense examples-by-parameters matrix.
    internal static PurchaseHead Learn(Pair[] pairs, int width)
    {
        int size = ContextModel.Items.Length * width;
        var weights = new double[size];
        var residual = new double[size];
        void Add(double[] vector, Pair pair, double factor)
        {
            for (int j = 0; j < width; j++)
            {
                double v = factor * pair.Features[j];
                vector[pair.B * width + j] += v;
                vector[pair.A * width + j] -= v;
            }
        }
        foreach (var pair in pairs) Add(residual, pair, pair.Difference);
        double[] direction = [.. residual], product = new double[size];
        double norm = residual.Sum(x => x * x);
        for (int step = 0; step < 80 && norm > 1e-14; step++)
        {
            for (int j = 0; j < size; j++)
                product[j] = direction[j] * (j % width == 0 ? 6 : 80);
            foreach (var pair in pairs)
            {
                double diff = 0;
                for (int j = 0; j < width; j++)
                    diff += (direction[pair.B * width + j] - direction[pair.A * width + j]) * pair.Features[j];
                Add(product, pair, diff);
            }
            double denominator = 0;
            for (int j = 0; j < size; j++) denominator += direction[j] * product[j];
            double alpha = norm / denominator;
            for (int j = 0; j < size; j++)
            {
                weights[j] += alpha * direction[j];
                residual[j] -= alpha * product[j];
            }
            double next = residual.Sum(x => x * x);
            for (int j = 0; j < size; j++) direction[j] = residual[j] + (next / norm) * direction[j];
            norm = next;
        }
        return new(weights.Select(x => Math.Round(x, 8)).Chunk(width).ToArray(), 0);
    }
}
