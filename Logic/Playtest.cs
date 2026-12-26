using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Circuit;

// Portable, allowlisted observations. There are no machine, player or installation IDs,
// wall clock times, raw inputs, arbitrary comments or paths in this format.
public enum PlaytestOutcome { Active, Won, Lost, Abandoned }

public sealed record PlaytestRun(string Version, uint Seed, Difficulty Mode, PlaytestOutcome Outcome,
    bool Partial, bool Retry, PlaytestShot[] Shots, PlaytestDecision[] Decisions, bool Legacy = false,
    int StartedAfter = 0);

// Round and Shot are one-based. Rack and Energy are the inputs, before feed effects.
// Activations uses physical socket numbers. Cash and Points include settlement.
public sealed record PlaytestShot(int Round, int Shot, int Quota, TestLoad Load, int Seconds, Cell Lead,
    Cell? Partner, Layout Rack, int Energy, int Spent, int Remaining, int Dry, int Hits, int[] Activations,
    long Score, long Points, bool Cleared, int DeckSize, int Cash);

public sealed record PlaytestDecision(int Round, string Action, int Seconds, int CashDelta,
    Part? Part, Plan? Plan, Mod? Mod, Core? Core, int? Lane, Cell[] Added, Cell[] Removed, int Fired = 0);

public sealed record PlaytestExport(int Schema, PlaytestRun[] Runs)
{
    public const int Current = 1, MaxRuns = 20, MaxBytes = 4 * 1024 * 1024, MaxDecisions = 512;
    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
        MaxDepth = 16
    };

    public string Encode() => JsonSerializer.Serialize(this, Json);

    public static PlaytestExport Decode(string json)
    {
        if (Encoding.UTF8.GetByteCount(json) > MaxBytes) throw new InvalidDataException("Playtest file exceeds 4 MiB.");
        PlaytestExport? data;
        try { data = JsonSerializer.Deserialize<PlaytestExport>(json, Json); }
        catch (JsonException e) { throw new InvalidDataException("Invalid playtest JSON.", e); }
        if (data is null || data.Schema != Current) throw new InvalidDataException("Unsupported playtest format.");
        if (data.Runs.Length is < 1 or > MaxRuns || !data.Runs.All(Valid))
            throw new InvalidDataException("Invalid playtest records.");
        return data;
    }

    static bool Valid(PlaytestRun? run)
    {
        if (run == null || run.Version.Length is < 1 or > 48 ||
            !run.Version.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '+') ||
            !Enum.IsDefined(run.Mode) || !Enum.IsDefined(run.Outcome) ||
            run.Decisions.Length > MaxDecisions || !run.Decisions.All(ValidDecision) ||
            run.StartedAfter < 0 || run.StartedAfter > Run.Rounds.Length * Run.Shots - run.Shots.Length ||
            !run.Partial && run.StartedAfter != 0) return false;

        PlaytestShot? previous = null;
        foreach (var s in run.Shots)
        {
            if (s == null || !ValidShot(s)) return false;
            if (previous == null)
            {
                if (!run.Partial && (s.Round != 1 || s.Shot != 1)) return false;
            }
            else if (previous.Cleared)
            {
                if (s.Round != previous.Round + 1 || s.Shot != 1) return false;
            }
            else if (s.Round != previous.Round || s.Shot != previous.Shot + 1 ||
                s.Points != previous.Points + s.Score || s.Quota != previous.Quota || s.Load != previous.Load)
                return false;
            previous = s;
        }
        if (previous == null) return run.Decisions.Length > 0 &&
            run.Outcome is PlaytestOutcome.Active or PlaytestOutcome.Abandoned;
        if (previous.Cleared && previous.Round == Run.Rounds.Length) return run.Outcome == PlaytestOutcome.Won;
        if (!previous.Cleared && previous.Shot == Run.Shots) return run.Outcome == PlaytestOutcome.Lost;
        return run.Outcome is PlaytestOutcome.Active or PlaytestOutcome.Abandoned;
    }

    static bool ValidShot(PlaytestShot s) =>
        s.Round >= 1 && s.Round <= Run.Rounds.Length && s.Shot is >= 1 and <= Run.Shots &&
        s.Quota is > 0 and <= 1_000_000 && Enum.IsDefined(s.Load) && s.Seconds is >= 0 and <= 3600 &&
        Deck.Valid(s.Lead) && (s.Partner is not Cell pair || Deck.Valid(pair) && s.Lead.LinksWith(pair)) &&
        s.Rack.Valid() && s.Energy is >= 0 and <= Engine.MaxEnergy && s.Remaining is >= 0 and <= Engine.MaxEnergy &&
        s.Spent is >= 0 and <= Engine.MaxHits * Engine.MaxEnergy && s.Dry is >= 0 and <= Engine.MaxSignals * Engine.Columns &&
        s.Hits is >= 0 and <= Engine.MaxHits && s.Activations.Length == Engine.Slots &&
        !s.Activations.Where((n, i) => n < 0 || n > s.Hits || n > 0 && s.Rack.Board[i] == null).Any() &&
        s.Activations.Sum() == s.Hits && s.Score >= 0 && s.Points >= s.Score && s.Points <= 10_000_000_000_000 &&
        (s.Shot != 1 || s.Points == s.Score) && s.Cleared == (s.Points >= s.Quota) &&
        s.DeckSize is >= Run.HandSize and <= Shop.MaxDeck && s.Cash is >= 0 and <= 10000;

    static bool ValidDecision(PlaytestDecision? d) =>
        d != null && d.Round >= 1 && d.Round <= Run.Rounds.Length && d.Seconds is >= 0 and <= 3600 &&
        d.CashDelta is >= -10000 and <= 10000 && d.Lane is null or >= 0 and <= 2 &&
        d.Fired >= 0 && d.Fired <= Run.Shots * Run.Rounds.Length &&
        (d.Part is not Part part || Enum.IsDefined(part)) && (d.Plan is not Plan plan || Enum.IsDefined(plan)) &&
        (d.Mod is not Mod mod || Kits.All.ContainsKey(mod)) &&
        (d.Core is not Core core || core != Core.None && Enum.IsDefined(core)) &&
        d.Added.Length <= 2 && d.Removed.Length <= 2 && d.Added.All(Deck.Valid) && d.Removed.All(Deck.Valid) &&
        d.Action switch
        {
            "Route" or "Hardwire" => d.Lane != null,
            "Buy" or "Sell" => d.Part != null,
            "Install" => d.Mod != null && d.Part == Kits.All[d.Mod.Value].Part,
            "Blueprint" => d.Plan != null,
            "Redraw" or "Reroll" or "Expand" or "Clone" or "Boost" or "Charge" or "Trim" or
            "Draft" or "Replace" or "Splice" or "PressTrim" or "PressFuse" or "PressSplit" or
            "PressJumper" or "PressBuffer" or "PressRare" => true,
            _ => false
        };
}
