using Circuit;
using System.Text.Json;

// Resume from the latest optimizer state. Play the best validation epoch,
// which may be epoch zero (unchanged contextual routing).
internal sealed record ReinforcedModel(int Version, ContextModel Parent, uint Seed, int Batch, int ValidationSize,
    string[] Actions, string[] Features, int Epoch, double[] Current, double[] FirstMoment,
    double[] SecondMoment, int BestEpoch, double[] Best)
{
    internal const int CurrentVersion = 2;
    internal const int Updates = 8;
    internal const int TrainingWindow = 50_000;
    internal Difficulty Mode => Parent.Parent.Mode;
    internal uint ValidationStart => Seed + 2_000_000;
    internal uint TestStart => Seed + 4_000_000;
    internal uint NextStart => Seed + (uint)(Epoch * Batch * Updates);
    internal int MaxEpoch => TrainingWindow / (Batch * Updates);

    internal int Choose(RouteChoice choice, Action<string>? log) => choice.Greedy(Best, log);

    internal void CheckEvaluation(uint start, int count)
    {
        Parent.CheckEvaluation(start, count);
        ulong end = (ulong)start + (uint)count;
        if (start < Seed + TrainingWindow && end > Seed ||
            start < ValidationStart + ValidationSize && end > ValidationStart)
            throw new ArgumentException("Evaluation overlaps reinforcement training or validation.");
    }

    internal void Validate()
    {
        if (Version != CurrentVersion || Parent == null || Features == null || !Features.SequenceEqual(RouteChoice.Features) ||
            Actions == null || !Actions.SequenceEqual(RouteChoice.Actions))
            throw new InvalidDataException("Missing or incompatible reinforcement model schema.");
        Parent.Validate();
        if (Batch is < 1 or > 512 || Seed > uint.MaxValue - 4_050_000)
            throw new ArgumentException("Use a batch size of 1..512 and a seed leaving room for validation and testing.");
        Parent.CheckEvaluation(Seed, TrainingWindow);
        Parent.CheckEvaluation(ValidationStart, ValidationSize);
        Parent.CheckEvaluation(TestStart, 50_000);
        static bool Invalid(double[] values, double low, double high) => values == null ||
            values.Length != RouteChoice.Size || values.Any(v => !double.IsFinite(v) || v < low || v > high);
        static bool OutsideBall(double[] weights) => weights.Chunk(RouteChoice.Features.Length)
            .Any(row => row.Sum(x => x * x) > RouteChoice.Radius * RouteChoice.Radius + 1e-12);
        if (Epoch < 0 || Epoch > MaxEpoch || BestEpoch < 0 || BestEpoch > Epoch ||
            Invalid(Current, -1, 1) || Invalid(Best, -1, 1) || OutsideBall(Current) || OutsideBall(Best) || Invalid(FirstMoment, -10, 10) ||
            Invalid(SecondMoment, 0, 100) ||
            FirstMoment.Where((m, i) => m != 0 && SecondMoment[i] == 0).Any() ||
            BestEpoch == 0 && Best.Any(x => x != 0) ||
            BestEpoch == Epoch && !Current.SequenceEqual(Best) ||
            Epoch == 0 && (FirstMoment.Any(x => x != 0) || SecondMoment.Any(x => x != 0)))
            throw new InvalidDataException("Invalid reinforcement epoch, weights or optimizer state.");
    }

    internal static ReinforcedModel Load(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length > 1_048_576) throw new InvalidDataException("Oversized reinforcement checkpoint.");
        var model = JsonSerializer.Deserialize<ReinforcedModel>(input, TrainingCheckpoint.Json)
            ?? throw new InvalidDataException("Missing reinforcement checkpoint.");
        model.Validate();
        return model;
    }

    internal void Save(string path, bool replace = false)
    {
        Validate();
        TrainingCheckpoint.SaveFile(path, this, replace);
    }
}
