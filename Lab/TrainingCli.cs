using Circuit;
using System.Diagnostics;
using System.Text.Json;

internal static class TrainingCli
{
    internal const string Usage = """
        Lab train <new.json> [generations=5] [population=8] [batch=32] [seed=1000001] [validation=128] [--redline]
        Lab resume <checkpoint.json> [additional generations=1]
        Lab evaluate <checkpoint.json> [count=250] [first seed] [--redline|--overtime|--standard|--classic]
        Lab reinforce <contextual.json> <new.json> [epochs=2] [batch=64] [seed=31000001] [validation=256]
        Lab resume-rl <checkpoint.json> [additional epochs=1]
        Lab evaluate-rl <checkpoint.json> [count=250] [first seed] [--redline|--overtime|--standard|--classic]
        Lab fit <checkpoint.json> <new.json> [count=512] [seed=21000001] [validation=128]
        Lab evaluate-context <model.json> [count=250] [first seed] [--redline|--overtime|--standard|--classic]
        """;

    internal static int Run(string[] args)
    {
        try
        {
            var timer = Stopwatch.StartNew();
            int workers = Math.Min(Environment.ProcessorCount, 6);
            Difficulty? mode = args[^1] switch
            {
                "--redline" => Difficulty.Redline, "--overtime" => Difficulty.Overtime,
                "--standard" => Difficulty.Standard, "--classic" => Difficulty.Classic, _ => null
            };
            if (mode.HasValue) args = args[..^1];
            if (args.Length < 2 || string.IsNullOrWhiteSpace(args[1]) || !args[1].EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Specify a .json checkpoint path.");
            string path = args[1];
            int Number(int i, int fallback) => args.Length <= i ? fallback :
                int.TryParse(args[i], out int value) ? value : throw new ArgumentException($"Invalid number '{args[i]}'.");
            uint Seed(int i, uint fallback) => args.Length <= i ? fallback :
                uint.TryParse(args[i], out uint value) ? value : throw new ArgumentException($"Invalid seed '{args[i]}'.");

            if (args[0] is "reinforce" or "resume-rl")
            {
                bool resume = args[0] == "resume-rl";
                if (mode.HasValue || (resume ? args.Length > 3 : args.Length is < 3 or > 7))
                    throw new ArgumentException("Reinforcement inherits its parent's difficulty. Check the arguments.");
                string output = resume ? path : args[2];
                if (!output.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || !resume && File.Exists(output))
                    throw new ArgumentException("Use a new .json file or resume-rl.");
                var model = resume ? ReinforcedModel.Load(path) : RouteTrainer.Start(ContextModel.Load(path),
                    Seed(5, 31_000_001), Number(4, 64), Number(6, 256));
                var trained = RouteTrainer.Train(model, resume ? Number(2, 1) : Number(3, 2), workers,
                    state => state.Save(output, resume || state.Epoch > 1), Console.WriteLine);
                Console.WriteLine($"Saved {output}. Selected epoch {trained.BestEpoch}. Default evaluation starts at {trained.TestStart}.");
            }
            else if (args[0] == "evaluate-rl" && args.Length <= 4)
            {
                var model = ReinforcedModel.Load(path);
                Evaluate(model, mode ?? model.Mode, Seed(3, model.TestStart), Number(2, 250), workers);
            }
            else if (args[0] == "fit" && args.Length is >= 3 and <= 6 && !mode.HasValue)
            {
                string output = args[2];
                if (!output.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || File.Exists(output))
                    throw new ArgumentException("Specify a new .json output file.");
                var parent = TrainingCheckpoint.Load(path);
                uint seed = Seed(4, 21_000_001);
                int count = Number(3, 512);
                Console.WriteLine($"Fitting {parent.Mode} purchases on {seed}+{count} with generation {parent.Generation}.");
                var fitted = ContextTrainer.Fit(parent, seed, count, Number(5, 128), workers, Console.WriteLine);
                fitted.Save(output);
                Console.WriteLine($"Saved {output}. Default evaluation starts at {fitted.TestStart}.");
            }
            else if (args[0] == "evaluate-context" && args.Length <= 4)
            {
                var model = ContextModel.Load(path);
                Evaluate(model, mode ?? model.Parent.Mode, Seed(3, model.TestStart), Number(2, 250), workers);
            }
            else if (args[0] == "evaluate" && args.Length <= 4)
            {
                var model = TrainingCheckpoint.Load(path);
                Evaluate(model, mode ?? model.Mode, Seed(3, model.TestStart), Number(2, 250), workers);
            }
            else
            {
                bool resume = args[0] == "resume";
                if (resume ? args.Length > 3 || mode.HasValue : args[0] != "train" || args.Length > 7)
                    throw new ArgumentException("Unexpected arguments.");
                if (!resume && File.Exists(path))
                    throw new IOException("Checkpoint exists. Use resume or choose a new path.");
                var checkpoint = resume ? TrainingCheckpoint.Load(path) :
                    Evolution.Start(mode ?? Difficulty.Redline, Seed(5, 1_000_001), Number(3, 8), Number(4, 32), Number(6, 128));
                int generations = Number(2, resume ? 1 : 5);
                Console.WriteLine($"{checkpoint.Mode} population={checkpoint.Population.Length} batch={checkpoint.BatchSize} " +
                    $"next seed={checkpoint.NextStart} validation={checkpoint.ValidationStart}+{checkpoint.ValidationSize}");
                var trained = Evolution.Train(checkpoint, generations, workers, (state, best, validation, promoted) =>
                {
                    state.Save(path, resume || state.Generation > 1);
                    Console.WriteLine($"Generation {state.Generation} batch wins={best.Wins}/{state.BatchSize} " +
                        $"champion validation={validation.Wins}/{state.ValidationSize} progress={validation.Progress} " +
                        $"speed={validation.Speed} {(promoted ? "promoted" : "retained")}");
                });
                Console.WriteLine($"Champion vs Expert: {trained.Champion.ChangesFromExpert()}");
                Console.WriteLine($"Saved {path}. Default evaluation starts at {trained.TestStart}. Use a new range after tuning against a report.");
            }
            Console.WriteLine($"Elapsed {timer.Elapsed.TotalSeconds:0.00}s");
            return 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
            or JsonException or ArgumentException or NotSupportedException)
        {
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine(Usage);
            return 2;
        }
    }

    private static void Evaluate(TrainingCheckpoint model, Difficulty mode, uint start, int count, int workers)
    {
        model.CheckEvaluation(start, count);
        Console.WriteLine($"Generation {model.Generation} trained on {model.Mode}. Paired {mode} seeds {start}+{count}");
        var samples = Evolution.Sample([null, model.Champion], mode, start, count, workers);
        CompareRuns("expert", samples[0], "evolved", samples[1], start);
    }

    private static void Evaluate(ContextModel model, Difficulty mode, uint start, int count, int workers)
    {
        model.CheckEvaluation(start, count);
        Console.WriteLine($"Fitted on {model.Parent.Mode} with {model.Pairs} pairs. Paired {mode} seeds {start}+{count}");
        var baseline = Evolution.Sample([model.Champion], mode, start, count, workers)[0];
        Trial[] Sample(string name, PurchaseHead head)
        {
            var trials = new Trial[count];
            var decisions = new int[count];
            var changes = new int[count];
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = workers }, i =>
            {
                int Choose(ShelfChoice choice, Action<string>? log)
                {
                    int chosen = head.Choose(choice, log);
                    decisions[i]++;
                    if (chosen != 0) changes[i]++;
                    return chosen;
                }
                trials[i] = Trial.Play(start + (uint)i, mode, model.Champion, Choose);
            });
            Console.WriteLine($"{name} scale={head.Scale} changed {changes.Sum()}/{decisions.Sum()} contested purchases " +
                $"in {changes.Count(x => x > 0)}/{count} runs.");
            return trials;
        }
        var global = Sample("item-only", model.Global);
        var contextual = Sample("contextual", model.Context);
        CompareRuns("evolved", baseline, "contextual", contextual, start);
        CompareRuns("item-only", global, "contextual", contextual, start);
    }

    private static void Evaluate(ReinforcedModel model, Difficulty mode, uint start, int count, int workers)
    {
        model.CheckEvaluation(start, count);
        Console.WriteLine($"Routing epoch {model.BestEpoch}/{model.Epoch} trained on {model.Mode}. Paired {mode} seeds {start}+{count}");
        Trial[] Sample(string name, RoutePolicy policy)
        {
            var trials = new Trial[count];
            var changed = new int[count];
            var visits = new int[count, RouteChoice.Actions.Length];
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = workers }, i =>
            {
                int Choose(RouteChoice choice, Action<string>? log)
                {
                    int picked = policy(choice, log);
                    if (picked != choice.Preferred) changed[i]++;
                    visits[i, choice.Options[picked].Id]++;
                    return picked;
                }
                trials[i] = Trial.Play(start + (uint)i, mode, model.Parent.Champion, model.Parent.Choose, Choose);
            });
            var totals = RouteChoice.Actions.Select((_, j) => Enumerable.Range(0, count).Sum(i => visits[i, j])).ToArray();
            Console.WriteLine($"{name} changed {changed.Sum()}/{totals.Sum()} route choices in {changed.Count(x => x != 0)}/{count} runs. " +
                string.Join(" ", RouteChoice.Actions.Select((action, j) => $"{action}={totals[j]}")));
            return trials;
        }
        var parent = Sample("contextual", (choice, _) => choice.Preferred);
        var bias = Sample("bias-only", (choice, _) => choice.Greedy(model.Best, null, biasOnly: true));
        var reinforced = Sample("reinforced", model.Choose);
        CompareRuns("contextual", parent, "reinforced", reinforced, start);
        CompareRuns("bias-only", bias, "reinforced", reinforced, start);
    }

    private static void CompareRuns(string before, Trial[] control, string after, Trial[] treatment, uint start)
    {
        var pairs = control.Zip(treatment).ToArray();
        Report(before, control);
        Report(after, treatment);
        Compare("all", pairs);
        foreach (var group in pairs.GroupBy(p => p.First.Boss).OrderBy(g => g.Key))
            Compare(group.Key.Title(), group.ToArray());
        foreach (bool gain in new[] { true, false })
        {
            int example = Array.FindIndex(pairs, p => p.First.Won != p.Second.Won && p.Second.Won == gain);
            if (example >= 0) Console.WriteLine($"Replay {(gain ? "gain" : "loss")} on seed {start + (uint)example}.");
        }

        static void Report(string name, Trial[] trials)
        {
            var scores = trials.Select(t => t.Peak).Order().ToArray();
            int n = scores.Length;
            var result = Fitness.Sum(trials);
            Console.WriteLine($"{name} wins={result.Wins}/{n} ({100.0 * result.Wins / n:F2}%) " +
                $"progress={result.Progress / (1000.0 * n):F3} speed={result.Speed / (double)n:F2} " +
                $"links={trials.Sum(t => t.Links)}/{trials.Sum(t => t.Shots)} deck={trials.Average(t => t.DeckSize):F2} " +
                $"peak p10/50/90={scores[n / 10]}/{scores[n / 2]}/{scores[n * 9 / 10]}");
        }
        void Compare(string label, (Trial First, Trial Second)[] rows)
        {
            int gains = rows.Count(p => !p.First.Won && p.Second.Won);
            int losses = rows.Count(p => p.First.Won && !p.Second.Won);
            Console.WriteLine($"{label} n={rows.Length} {before}={rows.Count(p => p.First.Won)} {after}={rows.Count(p => p.Second.Won)} " +
                $"gains={gains} losses={losses} change={100.0 * (gains - losses) / rows.Length:F2} pp");
        }
    }
}
