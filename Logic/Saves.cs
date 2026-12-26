using System.Text.Json;
using System.Text.Json.Serialization;

namespace Circuit;

public static class Saves
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    public static string Encode(Run run) => JsonSerializer.Serialize(run.S, Options);

    public static Run Decode(string json)
    {
        State s = JsonSerializer.Deserialize<State>(json, Options) ?? throw new InvalidDataException();
        if (!Enum.IsDefined(s.Difficulty) || s.Version is not (1 or 2) || !Enum.IsDefined(s.Phase) || (uint)s.Index >= Run.Rounds.Length ||
            (uint)s.Used > Run.Shots || s.Capacity is < 7 or > Shop.MaxCapacity ||
            (uint)s.Carry > 4 || (uint)s.Cash > 10000 || (uint)s.Rerolls > 1024 ||
            s.Points < 0 || s.Total < s.Points || s.Total > 10_000_000_000_000 ||
            s.Cells.Count is < Run.HandSize or > Shop.MaxDeck || s.Pile.Count > Shop.MaxDeck ||
            s.Stock.Length != (s.Phase == Phase.Shopping ? 6 : 0) ||
            (s.PressUsed && s.Phase != Phase.Shopping) ||
            ((s.SpliceReady || s.Primed != null) && (s.Phase != Phase.Shopping || !Run.SpliceShop(s.Index))) ||
            (s.Primed is int pin && (s.SpliceReady || (uint)pin >= s.Cells.Count)) ||
            (s.SpliceReady && s.Stock[5]?.Cell == null) ||
            s.Linked < 0 || s.Linked > s.Fired || s.Fired > Run.Shots * Run.Rounds.Length ||
            s.Hand.Count > Run.HandSize || !s.Cells.Concat(s.Hand).Concat(s.Pile).All(Deck.Valid) ||
            s.Plans.Any(p => !Enum.IsDefined(p)) || s.Plans.Distinct().Count() != s.Plans.Count ||
            !s.Rack.Valid()) throw new InvalidDataException("Corrupt or incompatible save.");

        var run = new Run(s);
        bool cleared = s.Points >= run.Round.Quota;
        bool last = s.Index == Run.Rounds.Length - 1;
        if (s.Phase != (cleared ? (last ? Phase.Won : Phase.Shopping)
                : s.Used == Run.Shots ? Phase.Lost : Phase.Playing) ||
            (s.Phase == Phase.Playing && s.Hand.Count < Run.HandSize - s.Used * 2) ||
            (s.Draft.Length != 0 && (s.Draft.Length != 3 || s.Stock.Length != 6 ||
                s.Stock[5]?.Cell != s.Draft[0] || !s.Draft.All(Deck.Valid))) ||
            s.Stock.OfType<Offer>().Any(o => o.Price is < 1 or > 20 ||
                (o.Cell != null ? 1 : 0) + (o.Part != null ? 1 : 0) + (o.Plan != null ? 1 : 0) != 1 ||
                o.Part is Part p && !Enum.IsDefined(p) ||
                o.Plan is Plan bp && (!Enum.IsDefined(bp) || s.Plans.Contains(bp)) ||
                o.Cell is Cell cell && !Deck.Valid(cell))) throw new InvalidDataException("Invalid run phase.");
        return run;
    }

    public static void Write(Run run, string path) => WriteEncoded(Encode(run), path);

    public static void WriteEncoded(string json, string path) => WriteEncoded(json, path, null);

    internal static void WriteEncoded(string json, string path, string? previous)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, json);
            if (previous != null) File.Replace(temporary, path, previous);
            else File.Move(temporary, path, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
