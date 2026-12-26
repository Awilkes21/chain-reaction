using System.Text.Json;
using System.Text.Json.Serialization;
using Circuit;

namespace ConsoleDemo;

// The wire format deliberately omits the hidden reserve, stock and executable catalog delegates.
public record Module(string Name, string Mark, string Detail, int Cost, bool Cross, bool CanCross);
public record Input(string Trait, int Value, string Detail, bool Compatible);
public record Trace(long Score, int Energy, int Hits, int Outputs, int Bypasses, List<PulseEvent> Events)
{
    public static Trace From(Result r) => new(r.Score, r.Energy, r.Hits, r.Outputs, r.Bypasses, r.Events);
}
public record Frame(int Challenge, int Quota, long Points, int Shots, int Power, string Boss,
    int Track, Module?[] Slots, Input[] Hand, int Lead, int Link, string? Next, bool Undo,
    string Phase, int Reward, Trace? Preview, Trace? Fired, string Error);
public record Step(string Text, string Action, int A = -1, int B = -1);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(Frame))]
[JsonSerializable(typeof(Step[]))]
internal partial class Wire : JsonSerializerContext;

public sealed class Session
{
    private Run run = Start(0);
    private int challenge, lead, link = -1;
    private State S => run.S;
    private int? Partner => link < 0 ? null : link;

    // Reachable checkpoints, including actual shop rolls and deals. Never seed an artificial hand.
    private static Run Start(int index)
    {
        var r = new Run(9, Difficulty.Standard);
        void Check(bool ok)
        {
            if (!ok) throw new InvalidOperationException($"Checkpoint {index} no longer available. {r.Error}");
        }
        if (index == 0) return r;
        r.Fire(3);
        r.Fire(0);
        Check(r.Buy(0) && r.Next(0));
        if (index == 1) return r;
        Check(r.Swap(12, 6) && r.Swap(14, 9));
        r.Fire(3, 1);
        r.Fire(2);
        r.Fire(0);
        Check(r.Reroll() && r.Buy(2) && r.Next());
        return r;
    }

    // A pointer passing over a socket must never consume an edit or alter the current preview.
    public double Fit(int from, int to)
    {
        int count = S.Rack.Board.Length + S.Rack.Bench.Length;
        if (!run.Playing || (uint)from >= count || (uint)to >= count || from == to ||
            S.Rack.At(from) == null) return -1;
        return run.Preview(lead, S.Rack.Swap(from, to), Partner).Score;
    }

    public string Act(string action, int a = -1, int b = -1)
    {
        Trace? fired = null;
        bool Valid(int i) => (uint)i < S.Hand.Count;
        string Apply()
        {
            if (action == "start" && a is >= 0 and <= 2)
            {
                run = Start(a);
                challenge = a;
                lead = 0;
                link = -1;
                return "";
            }
            if (action == "view") return "";
            if (!run.Playing) return "This challenge is over. Restart to try again.";
            switch (action)
            {
                case "select" when Valid(a):
                    lead = a;
                    link = -1;
                    break;
                case "link" when a == -1 || run.CanLink(lead, a):
                    link = a == link ? -1 : a;
                    break;
                case "link": return "Match the number or a non-Plain trait to link cells.";
                case "swap": return run.Swap(a, b) ? "" : run.Error;
                case "cross": return run.Toggle(a) ? "" : run.Error;
                case "track" when a is 0 or 1:
                    return S.Rack.Track == a || run.Edit(S.Rack with { Track = a }) ? "" : run.Error;
                case "undo": return run.Undo() ? "" : run.Error;
                case "redraw":
                    if (!run.Discard(lead)) return run.Error;
                    link = -1;
                    break;
                case "fire":
                    fired = Trace.From(run.Fire(lead, Partner));
                    lead = 0;
                    link = -1;
                    break;
                default: return "That action is unavailable.";
            }
            return "";
        }

        var error = Apply();
        return JsonSerializer.Serialize(Snapshot(error, fired), Wire.Default.Frame);
    }

    private Frame Snapshot(string error, Trace? fired)
    {
        Module? PartInfo(Chip? c)
        {
            if (c == null) return null;
            var spec = Catalog.Parts[c.Kind];
            return new(spec.Name, spec.Mark, spec.Detail, spec.Cost, c.Cross, c.Kind != Part.Fork);
        }
        var hand = S.Hand.Select((c, i) => new Input(c.Trait.ToString(), c.Value,
            c.Trait.Describe(), run.CanLink(lead, i))).ToArray();
        var next = run.Playing && !S.Vent && S.Pile.Count > 0 ? S.Pile[0] : (Cell?)null;
        return new(challenge, run.Round.Quota, S.Points, Run.Shots - S.Used, run.Energy,
            run.BossStatus(link >= 0), S.Rack.Track, S.Rack.Board.Concat(S.Rack.Bench).Select(PartInfo).ToArray(),
            hand, lead, link, next is Cell cell ? $"{cell.Trait} {cell.Value}" : null,
            run.CanUndo, S.Phase.ToString(), S.LastReward,
            run.Playing ? Trace.From(run.Preview(lead, partner: Partner)) : null, fired, error);
    }

    // Cues are ordinary commands. Playback goes through the same validation and scoring as manual play.
    public string Solution()
    {
        Step[] steps = challenge switch
        {
            0 => [
                new("Select Charged 4 for extra power.", "select", 1),
                new("Link Twin 4 to start both tracks at 8.", "link", 4),
                new("Move Bias to A2, leaving A1 open.", "swap", 0, 2),
                new("Put Dynamo at B1 to generate energy.", "swap", 13, 1),
                new("Cross B1 into A2. Both signals now hit Gain.", "cross", 1),
                new("Fit Fork at A4 to copy both amplified signals.", "swap", 12, 6),
                new("Fire both tracks together.", "fire")],
            1 => [
                new("Fit Fork at A4, just after Gain.", "swap", 12, 6),
                new("Fit Relay at B5 to triple the new copy.", "swap", 14, 9),
                new("Select Charged 4.", "select", 3),
                new("Link Twin 4 to send an extra copy through Relay.", "link", 1),
                new("Fire the linked pair.", "fire"),
                new("Select Plain 7 to feed Fork again.", "select", 2),
                new("Fire a second shot.", "fire"),
                new("Select Plain 5 for the last shot.", "select", 0),
                new("Fire to meet the contract.", "fire")],
            _ => [
                new("Fit Bus at A6 with B6 empty. It can pull both tracks.", "swap", 12, 10),
                new("Put Dynamo at A5. The extra energy powers Relay and Bus.", "swap", 13, 8),
                new("Select Plain 9.", "select", 4),
                new("Fire. One merged pulse also earns Focus.", "fire"),
                new("Select Plain 8.", "select", 0),
                new("Fire the second shot.", "fire")]
        };
        return JsonSerializer.Serialize(steps, Wire.Default.StepArray);
    }
}
