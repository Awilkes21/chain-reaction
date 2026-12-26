using System.ComponentModel.DataAnnotations;
using System.Reflection;

// Defaults reproduce Expert. These are preferences only: legality, visibility,
// the search budget and the priority of actually clearing a quota stay fixed.
internal sealed record Weights
{
    internal static readonly Weights Expert = new();

    // Base purchase ranks, before inventory and synergy adjustments.
    [Range(5, 27)] public int Vault { get; init; } = 16;
    [Range(5, 27)] public int Delay { get; init; } = 15;
    [Range(5, 27)] public int Gain { get; init; } = 17;
    [Range(5, 27)] public int Gate { get; init; } = 16;
    [Range(5, 23)] public int Turbine { get; init; } = 14;
    [Range(3, 21)] public int Fork { get; init; } = 10;
    [Range(4, 26)] public int RelayWithCopies { get; init; } = 16;
    [Range(3, 21)] public int Dynamo { get; init; } = 9;
    [Range(3, 21)] public int Fuse { get; init; } = 11;
    [Range(7, 28)] public int Echo { get; init; } = 21;
    [Range(7, 28)] public int Tripwire { get; init; } = 19;
    [Range(7, 28)] public int Ground { get; init; } = 17;
    [Range(7, 28)] public int Ramp { get; init; } = 18;
    [Range(7, 28)] public int Legacy { get; init; } = 18;

    // Route, energy and deck tradeoffs.
    [Range(100, 225)] public int OverloadPercent { get; init; } = 150;
    [Range(3, 15)] public int Reclaimer { get; init; } = 7;
    [Range(5, 19)] public int ExpandAtRank { get; init; } = 12;
    [Range(1, 12)] public int TrimBelow { get; init; } = 5;
    [Range(2, 16)] public int DraftGain { get; init; } = 8;
    [Range(0, 15)] public int TwinBonus { get; init; } = 6;
    [Range(0, 18)] public int ChargedBonus { get; init; } = 9;

    // Merit on non-clearing shots. A point of immediate output is worth 100.
    [Range(0, 300)] public int VaultMemory { get; init; } = 145;
    [Range(0, 200)] public int DelayMemory { get; init; } = 75;
    [Range(0, 15)] public int RestorePower { get; init; } = 5;
    [Range(0, 12)] public int Cash { get; init; } = 2;

    // One ordering for evolution and validation. Reflection only runs at the
    // model boundary, never when scoring a candidate shot or ranking an item.
    private static readonly PropertyInfo[] Fields = typeof(Weights).GetProperties(BindingFlags.Instance | BindingFlags.Public)
        .OrderBy(p => p.Name, StringComparer.Ordinal).ToArray();
    internal static readonly int[] Minimum = Fields.Select(p => (int)p.GetCustomAttribute<RangeAttribute>()!.Minimum).ToArray();
    internal static readonly int[] Maximum = Fields.Select(p => (int)p.GetCustomAttribute<RangeAttribute>()!.Maximum).ToArray();

    internal int[] Genes() => Fields.Select(p => (int)p.GetValue(this)!).ToArray();

    internal string ChangesFromExpert()
    {
        var original = Expert.Genes();
        var learned = Genes();
        var changes = Enumerable.Range(0, Fields.Length).Where(i => original[i] != learned[i])
            .Select(i => $"{Fields[i].Name} {original[i]} -> {learned[i]}");
        return string.Join(", ", changes.DefaultIfEmpty("unchanged"));
    }

    internal static Weights FromGenes(int[] genes)
    {
        Check(genes);
        var weights = new Weights();
        for (int i = 0; i < genes.Length; i++) Fields[i].SetValue(weights, genes[i]);
        return weights;
    }

    internal void Validate() => Check(Genes());

    private static void Check(int[] genes)
    {
        ArgumentNullException.ThrowIfNull(genes);
        if (genes.Length != Fields.Length) throw new ArgumentException($"Expected {Fields.Length} weights.");
        for (int i = 0; i < genes.Length; i++)
            if (genes[i] < Minimum[i] || genes[i] > Maximum[i])
                throw new ArgumentOutOfRangeException(Fields[i].Name, genes[i], $"Expected {Minimum[i]} to {Maximum[i]}.");
    }
}
