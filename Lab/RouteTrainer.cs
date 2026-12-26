using Circuit;

internal static class RouteTrainer
{
    internal static ReinforcedModel Start(ContextModel parent, uint seed, int batch, int validation)
    {
        int n = RouteChoice.Size;
        var model = new ReinforcedModel(ReinforcedModel.CurrentVersion, parent, seed, batch, validation, RouteChoice.Actions, RouteChoice.Features,
            0, new double[n], new double[n], new double[n], 0, new double[n]);
        model.Validate();
        return model;
    }

    // A win always outranks a loss. Capped partial progress and speed give
    // useful credit even when the two runs agree about survival.
    internal static double Reward(Trial trial) =>
        (trial.Won ? 1 : 0) + trial.Progress / 25_000d + trial.Speed * 0.025;

    internal sealed record Episode(double Return, double[] Gradient, int Decisions, double Entropy);

    internal static Episode Play(ReinforcedModel model, uint seed, uint exploration)
    {
        var dice = new Dice(exploration);
        var gradient = new double[RouteChoice.Size];
        int decisions = 0;
        double entropy = 0;
        int Sample(RouteChoice choice, Action<string>? _)
        {
            var probabilities = choice.Probabilities(model.Current);
            double draw = dice.Next() / 4294967296d;
            int chosen = 0;
            while (chosen < probabilities.Length - 1 && draw >= probabilities[chosen])
                draw -= probabilities[chosen++];
            choice.Accumulate(probabilities, chosen, gradient);
            decisions++;
            foreach (double p in probabilities) entropy -= p * Math.Log(p);
            return chosen;
        }
        var trial = Trial.Play(seed, model.Mode, model.Parent.Champion, model.Parent.Choose, Sample);
        return new(Reward(trial), gradient, decisions, entropy);
    }

    // Two independent action streams share the game seed. Each sampled
    // trajectory acts as a baseline for the other, cancelling seed difficulty.
    internal static void AddPair(Episode a, Episode b, double[] gradient)
    {
        double advantage = (a.Return - b.Return) * 0.5;
        for (int j = 0; j < gradient.Length; j++)
            gradient[j] += advantage * (a.Gradient[j] - b.Gradient[j]);
    }

    private static ReinforcedModel Update(ReinforcedModel model, double[] sum, int step)
    {
        // Adam ascent, with fixed limits on deployed logits' coefficients.
        var weights = new double[sum.Length];
        var first = new double[sum.Length];
        var second = new double[sum.Length];
        double correction1 = 1 - Math.Pow(0.9, step);
        double correction2 = 1 - Math.Pow(0.999, step);
        for (int j = 0; j < sum.Length; j++)
        {
            double g = sum[j] / model.Batch;
            first[j] = 0.9 * model.FirstMoment[j] + 0.1 * g;
            second[j] = 0.999 * model.SecondMoment[j] + 0.001 * g * g;
            double delta = 0.045 * (first[j] / correction1) / (Math.Sqrt(second[j] / correction2) + 1e-8);
            weights[j] = model.Current[j] + delta;
        }
        // Project Adam's step onto a ball for each action. In combination
        // with unit features, no logit can move more than Radius from its prior.
        int width = RouteChoice.Features.Length;
        for (int start = 0; start < weights.Length; start += width)
        {
            double squared = 0;
            for (int j = start; j < start + width; j++) squared += weights[j] * weights[j];
            if (squared <= RouteChoice.Radius * RouteChoice.Radius) continue;
            double factor = RouteChoice.Radius / Math.Sqrt(squared);
            for (int j = start; j < start + width; j++) weights[j] *= factor;
        }
        return model with { Current = weights, FirstMoment = first, SecondMoment = second };
    }

    internal static ReinforcedModel Train(ReinforcedModel model, int epochs, int workers,
        Action<ReinforcedModel>? checkpoint = null, Action<string>? log = null)
    {
        model.Validate();
        if (epochs < 1 || epochs > model.MaxEpoch - model.Epoch)
            throw new ArgumentException("Specify positive epochs within the 50,000 training seed limit.");
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = workers };
        Fitness Validate(double[] weights)
        {
            var results = new Trial[model.ValidationSize];
            Parallel.For(0, results.Length, parallel, i =>
                results[i] = Trial.Play(model.ValidationStart + (uint)i, model.Mode, model.Parent.Champion,
                    model.Parent.Choose, (choice, _) => choice.Greedy(weights, null)));
            return Fitness.Sum(results);
        }
        var best = Validate(model.Best);
        log?.Invoke($"{model.Mode} validation {model.ValidationStart}+{model.ValidationSize} " +
            $"incumbent epoch={model.BestEpoch} wins={best.Wins} progress={best.Progress} speed={best.Speed}");
        for (int epoch = 0; epoch < epochs; epoch++)
        {
            uint start = model.NextStart;
            int different = 0, decisions = 0;
            double entropy = 0;
            for (int update = 0; update < ReinforcedModel.Updates; update++)
            {
                var samples = new Episode[model.Batch * 2];
                uint first = start + (uint)(update * model.Batch);
                Parallel.For(0, samples.Length, parallel, i =>
                {
                    uint seed = first + (uint)(i / 2);
                    samples[i] = Play(model, seed, seed ^ (i % 2 == 0 ? 0x538d9b1fu : 0xb8ae36e2u));
                });
                // Frozen policy for the whole batch. Reduce in seed order.
                var sum = new double[RouteChoice.Size];
                for (int i = 0; i < samples.Length; i += 2)
                {
                    var a = samples[i];
                    var b = samples[i + 1];
                    AddPair(a, b, sum);
                    if (a.Return != b.Return) different++;
                    decisions += a.Decisions + b.Decisions;
                    entropy += a.Entropy + b.Entropy;
                }
                model = Update(model, sum, model.Epoch * ReinforcedModel.Updates + update + 1);
            }
            model = model with { Epoch = model.Epoch + 1 };
            var candidate = Validate(model.Current);
            if (candidate.CompareTo(best) > 0)
            {
                best = candidate;
                model = model with { BestEpoch = model.Epoch, Best = model.Current };
            }
            checkpoint?.Invoke(model);
            log?.Invoke($"Epoch {model.Epoch} seeds={start}+{model.Batch * ReinforcedModel.Updates} " +
                $"different returns={different} decisions={decisions} entropy={entropy / Math.Max(1, decisions):F3} " +
                $"validation wins={candidate.Wins} progress={candidate.Progress} speed={candidate.Speed} selected epoch={model.BestEpoch}");
        }
        return model;
    }
}
