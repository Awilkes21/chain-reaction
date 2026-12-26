using Circuit;
using System.Text.Json;
using System.Text.Json.Serialization;

// Items[0] is always the evolved purchase. A policy returns an index into
// this list, never a raw shelf slot. It has no reference to the live Run.
internal delegate int PurchasePolicy(ShelfChoice choice, Action<string>? log);
internal sealed record ShelfChoice(double[] Features, ShelfItem[] Items);
internal sealed record ShelfItem(int Slot, Offer Offer, int Rank, int Price)
{
    public string Name => (Offer.Part?.ToString() ?? Offer.Plan!.Value.ToString());
    public int Id => Offer.Part is Part part ? (int)part : ContextModel.PartCount + (int)Offer.Plan!.Value;
}

// Both heads are fitted independently. The intercept-only control estimates
// how much of any improvement is available just by learning global item ranks.
internal sealed record PurchaseHead(double[][] Coefficients, int Scale)
{
    internal double Score(ShelfItem item, double[] features)
    {
        var row = Coefficients[item.Id];
        double value = 0;
        for (int i = 0; i < row.Length; i++) value += row[i] * features[i];
        return item.Rank + Math.Clamp(Scale * value, -6, 6);
    }

    internal int Choose(ShelfChoice choice, Action<string>? log)
    {
        int best = 0;
        double high = double.NegativeInfinity;
        for (int i = 0; i < choice.Items.Length; i++)
        {
            var item = choice.Items[i];
            double score = Score(item, choice.Features);
            if (score > high) (best, high) = (i, score);
            if (log == null) continue;
            var w = Coefficients[item.Id];
            var terms = Enumerable.Range(1, w.Length - 1)
                .Select(j => (name: ShopFeatures.Names[j], value: Scale * w[j] * choice.Features[j]))
                .OrderByDescending(d => Math.Abs(d.value)).ToArray();
            var factors = terms.Take(2).Where(d => Math.Abs(d.value) >= 0.005)
                .Select(d => $"{d.name} {d.value:+0.00;-0.00}")
                .Prepend($"bias {Scale * w[0]:+0.00;-0.00;0}")
                .Append($"other {terms.Skip(2).Sum(d => d.value):+0.00;-0.00;0}");
            var capped = Math.Abs(Scale * w[0] + terms.Sum(d => d.value)) > 6 ? " capped" : "";
            log($"  {item.Name} ${item.Price} rank {item.Rank} -> {score:F2}{capped} ({string.Join(", ", factors)})");
        }
        log?.Invoke($"Contextual {choice.Items[0].Name} -> {choice.Items[best].Name}");
        return best;
    }

    internal void Validate(int width)
    {
        if (!ContextTrainer.Scales.Contains(Scale) || Coefficients == null ||
            Coefficients.Length != ContextModel.Items.Length ||
            Coefficients.Any(row => row == null || row.Length != width ||
                row.Any(v => !double.IsFinite(v) || Math.Abs(v) > 100)))
            throw new InvalidDataException("Invalid purchase coefficients or adjustment scale.");
    }
}

internal sealed record ContextModel(int Version, TrainingCheckpoint Parent, uint Seed, int Count,
    int ValidationSize, int Pairs, string[] Features, string[] Actions, PurchaseHead Global, PurchaseHead Context)
{
    internal static readonly int PartCount = Enum.GetValues<Part>().Length;
    internal static readonly string[] Items = [.. Enum.GetNames<Part>(), .. Enum.GetNames<Plan>()];
    [JsonIgnore] public Weights Champion => Parent.Champion;
    [JsonIgnore] public uint ValidationStart => Seed + 2_000_000;
    [JsonIgnore] public uint TestStart => Seed + 4_000_000;

    internal int Choose(ShelfChoice choice, Action<string>? log) => Context.Choose(choice, log);

    internal static void CheckSettings(TrainingCheckpoint parent, uint seed, int count, int validation)
    {
        parent.Validate();
        if (seed > uint.MaxValue - 4_050_000)
            throw new ArgumentException("Context training seed leaves too little room for validation and evaluation.");
        parent.CheckEvaluation(seed, count);
        parent.CheckEvaluation(seed + 2_000_000, validation);
        parent.CheckEvaluation(seed + 4_000_000, 50_000);
    }

    internal void CheckEvaluation(uint start, int count)
    {
        Parent.CheckEvaluation(start, count);
        ulong end = (ulong)start + (uint)count;
        if (start < Seed + Count && end > Seed || start < ValidationStart + ValidationSize && end > ValidationStart)
            throw new ArgumentException("Evaluation overlaps contextual training or validation.");
    }

    internal void Validate()
    {
        if (Version != 1 || Parent == null || Features == null || !Features.SequenceEqual(ShopFeatures.Names) ||
            Actions == null || !Actions.SequenceEqual(Items) || Context == null || Global == null)
            throw new InvalidDataException("Missing or incompatible contextual model schema.");
        CheckSettings(Parent, Seed, Count, ValidationSize);
        if (Pairs < 0 || Pairs > Count * (Run.Rounds.Length - 1))
            throw new InvalidDataException("Invalid training pair count.");
        Global.Validate(1);
        Context.Validate(Features.Length);
    }

    internal static ContextModel Load(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length > 1_048_576) throw new InvalidDataException("Oversized contextual model.");
        var model = JsonSerializer.Deserialize<ContextModel>(input, TrainingCheckpoint.Json)
            ?? throw new InvalidDataException("Missing contextual model.");
        model.Validate();
        return model;
    }

    internal void Save(string path)
    {
        Validate();
        TrainingCheckpoint.SaveFile(path, this, false);
    }
}
