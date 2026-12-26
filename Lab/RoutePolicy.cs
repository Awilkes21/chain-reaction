using Circuit;

// All options are legal exits, in the same order as the game's map. A policy
// sees public observations and priorities, never the live Run or its RNG.
internal delegate int RoutePolicy(RouteChoice choice, Action<string>? log);
internal sealed record RouteOption(int Id, double Prior, double[] Features);
internal sealed record RouteChoice(RouteOption[] Options)
{
    internal static readonly string[] Actions = [
        "Reclaimer", "Foundry", "Archive", "Overload",
        "ThinFilm", "Coupler", "Mirror", "Crossover", "Flyback", "WarmStart"
    ];
    internal static readonly string[] Features = [
        "bias", "stage", "cash", "spareShots", "surplus", "capacity", "benchSpace",
        "plans", "links", "trim", "inverse", "twins", "relay", "storage", "turbine",
        "coupler", "thinFilm", "thermal", "switchback", "canReclaim", "canArchive", "canOverload"
    ];
    // Unit observations and a per-destination norm budget put a hard bound
    // on the correction, even when several correlated features fire together.
    internal const double Radius = 0.65;
    internal int Preferred => Array.FindIndex(Options, o => o.Prior == 0);
    internal static int Size => Actions.Length * Features.Length;

    internal static RouteChoice Read(Run game, Station[] exits, int[] ranks)
    {
        var s = game.S;
        bool Has(Part part) => s.Rack.Board.Any(c => c?.Kind == part) || s.Rack.Bench.Any(c => c?.Kind == part);
        // Public variable bosses are considered after the shared opening.
        bool Ahead(int index, TestLoad load) => s.Index >= 2 && s.Index < index && game.Grid.At(index, 1)!.Round.Load == load;
        double[] state = [
            1, (exits[0].Index / 3) / 2d, Math.Min(1, s.Cash / 10d),
            (Run.Shots - s.Used) / 2d, Math.Min(1, (s.Points / (double)game.Round.Quota - 1) / 2),
            (s.Capacity - 7d) / (Shop.MaxCapacity - 7),
            s.Rack.Bench.Count(c => c == null) / (double)s.Rack.Bench.Length,
            s.Plans.Count / (double)Catalog.Prints.Count, Math.Min(1, Deck.Pairs(s.Cells) / 10d),
            Deck.ThinBonus(s.Cells.Count) / 4d,
            Math.Min(1, s.Cells.Count(c => c.Trait == Trait.Inverse) / 3d),
            Math.Min(1, s.Cells.Count(c => c.Trait == Trait.Twin) / 3d),
            Has(Part.Relay) ? 1 : 0, Has(Part.Vault) || Has(Part.Delay) ? 1 : 0, Has(Part.Turbine) ? 1 : 0,
            game.Cores.HasFlag(Core.Coupler) ? 1 : 0, game.Cores.HasFlag(Core.ThinFilm) ? 1 : 0,
            Ahead(5, TestLoad.Thermal) ? 1 : 0, Ahead(8, TestLoad.Switchback) ? 1 : 0
        ];
        int high = ranks.Max();
        var options = new RouteOption[exits.Length];
        for (int i = 0; i < exits.Length; i++)
        {
            var exit = exits[i];
            bool core = exit.Site == Site.Core;
            string name = core ? exit.Core.ToString() : exit.Site.ToString();
            int id = Array.IndexOf(Actions, name);
            if (id < 0) throw new InvalidOperationException($"Unknown routing action {name}.");
            var next = core ? game.Grid.Exits(exit).Select(station => station.Site).ToArray() : [];
            double[] features = [.. state, next.Contains(Site.Reclaimer) ? 1 : 0,
                next.Contains(Site.Archive) ? 1 : 0, next.Contains(Site.Overload) ? 1 : 0];
            // Keep a constant intercept so the bias-only control is independent of state.
            features[0] = 0.5;
            double squared = features.Skip(1).Sum(x => x * x);
            double scale = squared == 0 ? 0 : Math.Sqrt(0.75 / squared);
            for (int j = 1; j < features.Length; j++) features[j] *= scale;
            // Preserve the parent's winner while keeping even weak cores explorable.
            double prior = Math.Max(-2, (ranks[i] - high) / (core ? 15d : 6d));
            options[i] = new(id, prior, features);
        }
        return new(options);
    }

    internal double[] Scores(double[] weights, bool biasOnly = false)
    {
        var scores = new double[Options.Length];
        for (int i = 0; i < Options.Length; i++)
        {
            var option = Options[i];
            int offset = option.Id * Features.Length;
            scores[i] = option.Prior;
            for (int j = 0; j < (biasOnly ? 1 : Features.Length); j++)
                scores[i] += weights[offset + j] * option.Features[j];
        }
        return scores;
    }

    internal int Greedy(double[] weights, Action<string>? log, bool biasOnly = false)
    {
        var scores = Scores(weights, biasOnly);
        int best = Array.IndexOf(scores, scores.Max());
        if (log != null)
        {
            for (int i = 0; i < Options.Length; i++)
                log($"  {Actions[Options[i].Id]} prior {Options[i].Prior:F3} learned {scores[i] - Options[i].Prior:+0.000;-0.000;0} total {scores[i]:F3}");
            log($"Reinforced {Actions[Options[Preferred].Id]} -> {Actions[Options[best].Id]}");
        }
        return best;
    }

    internal double[] Probabilities(double[] weights)
    {
        var scores = Scores(weights);
        double high = scores.Max(), sum = 0;
        for (int i = 0; i < scores.Length; i++) sum += scores[i] = Math.Exp(scores[i] - high);
        for (int i = 0; i < scores.Length; i++) scores[i] /= sum;
        return scores;
    }

    // Gradient of log softmax = chosen features minus expected features.
    internal void Accumulate(double[] probabilities, int chosen, double[] gradient)
    {
        for (int i = 0; i < Options.Length; i++)
        {
            int offset = Options[i].Id * Features.Length;
            double factor = (i == chosen ? 1 : 0) - probabilities[i];
            for (int j = 0; j < Features.Length; j++)
                gradient[offset + j] += factor * Options[i].Features[j];
        }
    }
}
