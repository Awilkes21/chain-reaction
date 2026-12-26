using Circuit;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

// Population is ready for the NEXT batch. The champion is the deployable policy.
// No elapsed times or worker settings enter the file or the seed schedule.
internal sealed record TrainingCheckpoint(int Version, Difficulty Mode, uint Seed, int BatchSize,
    int ValidationSize, int Generation, Weights Champion, Weights[] Population)
{
    public const int CurrentVersion = 1;
    public const int MaxTrainingSeeds = 1_000_000;
    [JsonIgnore] public uint ValidationStart => Seed + 2_000_000;
    [JsonIgnore] public uint TestStart => Seed + 4_000_000;
    [JsonIgnore] public uint NextStart => Seed + (uint)(Generation * BatchSize);

    internal static void CheckSettings(Difficulty mode, uint seed, int population, int batch, int validation)
    {
        const uint maxStart = uint.MaxValue - 4_050_000;
        if (!Enum.IsDefined(mode) || seed > maxStart)
            throw new ArgumentException($"Use a valid difficulty and a seed from 0 through {maxStart}.");
        if (population is < 4 or > 128 || batch is < 1 or > 4096 || validation is < 1 or > 50_000)
            throw new ArgumentException("Use population 4..128, batch 1..4096 and validation 1..50000.");
    }

    internal void CheckEvaluation(uint start, int count)
    {
        ulong end = (ulong)start + (uint)count;
        if (count is < 1 or > 50_000 || end > (ulong)uint.MaxValue + 1)
            throw new ArgumentException("Use 1..50000 evaluation seeds without wrapping uint.");
        // Keep the whole training block reserved, including future resume batches.
        if (start < Seed + MaxTrainingSeeds && end > Seed ||
            start < ValidationStart + ValidationSize && end > ValidationStart)
            throw new ArgumentException("Evaluation overlaps training or validation. Omit the start seed for a separate block.");
    }

    internal void Validate()
    {
        if (Version != CurrentVersion || Champion is null || Population is null || Population.Any(p => p is null))
            throw new InvalidDataException("Missing weights or incompatible training checkpoint version.");
        CheckSettings(Mode, Seed, Population.Length, BatchSize, ValidationSize);
        if (Generation < 0 || Generation > MaxTrainingSeeds / BatchSize)
            throw new InvalidDataException("Invalid generation number.");
        Champion.Validate();
        foreach (var member in Population) member.Validate();
        if (!Population.Contains(Champion))
            throw new InvalidDataException("The next population must include its champion.");
    }

    internal static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        NewLine = "\n", // Match Git's text normalization for reproducible model files.
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter<Difficulty>(allowIntegerValues: false) },
        TypeInfoResolver = new DefaultJsonTypeInfoResolver().WithAddedModifier(info =>
        {
            if (info.Type == typeof(Weights))
                foreach (var property in info.Properties) property.IsRequired = true;
        })
    };

    internal static TrainingCheckpoint Load(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length > 1_048_576) throw new InvalidDataException("Oversized training checkpoint.");
        var checkpoint = JsonSerializer.Deserialize<TrainingCheckpoint>(input, Json)
            ?? throw new InvalidDataException("Missing training checkpoint.");
        checkpoint.Validate();
        return checkpoint;
    }

    internal void Save(string path, bool replace)
    {
        Validate();
        SaveFile(path, this, replace);
    }

    internal static void SaveFile<T>(string path, T model, bool replace)
    {
        var full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        var temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = File.Create(temp)) JsonSerializer.Serialize(output, model, Json);
            File.Move(temp, full, replace);
        }
        finally { File.Delete(temp); }
    }
}
