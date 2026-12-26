using System.Text.Json;
using Circuit;
using ConsoleDemo;

// Compare the JSON contract against a native Run before exporting it for browser replay.
var session = new Session();
var cases = new List<ParityCase>();
var game = new Run(9, Difficulty.Standard);
int lead = 0, link = -1, assertions = 0, shots = 0, rejected = 0;
Trace? previous = null;

void Check(bool ok, string description)
{
    assertions++;
    if (!ok) throw new InvalidOperationException($"Step {cases.Count} ({cases.LastOrDefault()?.Action}): {description}");
}

// Reach the same stations via named purchases and routes, independent of Session's stock indices.
Run Checkpoint(int index)
{
    var native = new Run(9, Difficulty.Standard);
    if (index == 0) return native;
    void Buy(Part part) => Check(native.Buy(Array.FindIndex(native.S.Stock, o => o?.Part == part)), $"Buy {part}");
    native.Fire(3);
    native.Fire(0);
    Buy(Part.Relay);
    Check(native.Next(native.NextSites.Single(s => s.Site == Site.Overload).Lane), "Enter Overload");
    if (index == 1) return native;
    Check(native.Swap(12, 6) && native.Swap(14, 9), "Set up branching circuit");
    native.Fire(3, 1);
    native.Fire(2);
    native.Fire(0);
    Check(native.Reroll(), "Reroll for Bus");
    Buy(Part.Bus);
    Check(native.Next() && native.Round.Load == TestLoad.Sag, "Enter Brownout");
    return native;
}

void Compare(Trace? trace, Result? result, string name)
{
    Check((trace == null) == (result == null), $"{name} availability");
    if (trace == null || result == null) return;
    Check(trace.Score == result.Score && trace.Score == trace.Events.Sum(e => e.Points), $"{name} scoring");
    Check(trace.Energy == result.Energy && trace.Energy == trace.Events[^1].Energy, $"{name} energy");
    Check(trace.Hits == result.Hits && trace.Outputs == result.Outputs && trace.Bypasses == result.Bypasses, $"{name} counts");
    Check(trace.Events.SequenceEqual(result.Events), $"{name} ordered events");
}

Frame Act(string action, int a = -1, int b = -1, bool illegal = false)
{
    var json = session.Act(action, a, b);
    cases.Add(new(action, a, b, JsonSerializer.Deserialize<JsonElement>(json)));
    var frame = JsonSerializer.Deserialize(json, Wire.Default.Frame)!;
    Check((frame.Error.Length > 0) == illegal, $"unexpected validation for {action}({a},{b}) {frame.Error}");
    Result? fired = null;
    if (illegal) rejected++; // Compare against unchanged native state on each rejected command.
    else switch (action)
    {
        case "start":
            game = Checkpoint(a);
            lead = 0;
            link = -1;
            break;
        case "select": lead = a; link = -1; break;
        case "link": link = link == a ? -1 : a; break;
        case "swap": Check(game.Swap(a, b), "swap"); break;
        case "cross": Check(game.Toggle(a), "cross"); break;
        case "track":
            if (game.S.Rack.Track != a) Check(game.Edit(game.S.Rack with { Track = a }), "change track");
            break;
        case "undo": Check(game.Undo(), "undo"); break;
        case "redraw": Check(game.Discard(lead), "redraw"); link = -1; break;
        case "fire":
            fired = game.Fire(lead, link < 0 ? null : link);
            Compare(previous, fired, "pre-fire preview");
            shots++;
            lead = 0;
            link = -1;
            break;
        case "view": break;
        default: throw new ArgumentException(action);
    }

    var s = game.S;
    Check(frame.Challenge == s.Index && frame.Quota == game.Round.Quota && frame.Phase == s.Phase.ToString(), "round");
    Check(frame.Shots == Run.Shots - s.Used && frame.Points == s.Points && frame.Reward == s.LastReward, "totals");
    Check(frame.Power == game.Energy && frame.Boss == game.BossStatus(link >= 0), "power and load");
    Check(frame.Lead == lead && frame.Link == link && frame.Hand.Length == s.Hand.Count, "selection");
    for (int i = 0; i < s.Hand.Count; i++)
    {
        var c = s.Hand[i];
        Check(frame.Hand[i] == new Input(c.Trait.ToString(), c.Value, c.Trait.Describe(), game.CanLink(lead, i)), $"cell {i}");
    }
    string? next = game.Playing && !s.Vent && s.Pile.Count > 0 ? $"{s.Pile[0].Trait} {s.Pile[0].Value}" : null;
    Check(frame.Next == next, "redraw");
    Check(frame.Undo == game.CanUndo && frame.Track == s.Rack.Track && frame.Slots.Length == 20, "layout");
    for (int i = 0; i < frame.Slots.Length; i++)
    {
        var chip = s.Rack.At(i);
        if (chip == null) Check(frame.Slots[i] == null, $"empty slot {i}");
        else
        {
            var spec = Catalog.Parts[chip.Kind];
            Check(frame.Slots[i] == new Module(spec.Name, spec.Mark, spec.Detail, spec.Cost, chip.Cross, chip.Kind != Part.Fork),
                $"part in slot {i}");
        }
    }
    Compare(frame.Preview, game.Playing ? game.Preview(lead, partner: link < 0 ? null : link) : null, "preview");
    Compare(frame.Fired, fired, "committed shot");
    previous = frame.Preview;
    return frame;
}

void Reject(string action, int a = -1, int b = -1) => Act(action, a, b, illegal: true);

void Solution(int index, int quota, params long[] scores)
{
    var frame = Act("start", index);
    Check(frame.Quota == quota && !frame.Undo && frame.Points == 0 && frame.Shots == 3, "fresh challenge");
    var steps = JsonSerializer.Deserialize(session.Solution(), Wire.Default.StepArray)!;
    var actual = new List<long>();
    foreach (var step in steps)
    {
        if (step.Action is "select" or "link")
        {
            var c = frame.Hand[step.A];
            Check(step.Text.Contains($"{c.Trait} {c.Value}"), $"wrong cell in cue '{step.Text}'");
        }
        if (step.Action == "swap")
        {
            string target = $"{(step.B % 2 == 0 ? "A" : "B")}{step.B / 2 + 1}";
            Check(step.Text.Contains(frame.Slots[step.A]!.Name) && step.Text.Contains(target), $"wrong move in '{step.Text}'");
        }
        frame = Act(step.Action, step.A, step.B);
        if (frame.Fired is { } shot) actual.Add(shot.Score);
    }
    Check(actual.SequenceEqual(scores) && frame.Points == scores.Sum() && frame.Phase == "Shopping", "solution outcome");
    var last = frame.Fired!;
    if (index == 0)
    {
        Check(last.Energy == 0 && last.Outputs == 4 && frame.Reward == 9, "seed 9 payout and energy");
        Check(last.Events.Where(e => e.Kind == ActionKind.Output).Select(e => e.Points).SequenceEqual([24L,20,12,10]), "split output values");
    }
    if (index == 2)
        Check(last.Outputs == 1 && last.Events.Any(e => e.Kind == ActionKind.Merge) &&
              last.Events.Any(e => e.Kind == ActionKind.Focus && e.Points == 32), "Bus and Focus");
    Reject("fire");
    Reject("swap", 0, 1);
    Act("view");
}

var opening = Act("start", 0);
Check(session.Fit(13, 6) == 44 && session.Fit(12, 6) == 36, "candidate socket preview");
Check(session.Fit(0, -1) == -1 && session.Fit(3, 12) == -1 && session.Fit(1, 100) == -1, "invalid test fit");
Check(Act("view") is { Undo:false, Preview.Score:36 }, "hover is non-mutating");
Check(opening.Preview?.Score == 36 && opening.Power == 7 && opening.Preview.Energy == 4, "seed 9 opening");
Reject("start", 3);
Reject("unknown");
Reject("select", 5);
Reject("select", -1);
Reject("link", 0);
Reject("link", 4);
Reject("swap", -1, 4);
Reject("swap", 0, 20);
Reject("swap", 0, 0);
Reject("swap", 3, 4);
Reject("track", 2);
Reject("cross", 3);
Reject("cross", 12);
Reject("undo");
Act("track", 0);
Act("swap", 12, 6);
Reject("cross", 6);
Act("swap", 0, 4);
Act("swap", 4, 17);
Act("cross", 0);
Act("track", 1);
for (int i = 0; i < 5; i++) Act("undo");
Reject("undo");
Act("select", 1);
Check(Act("link", 4).Preview?.Score == 32, "linked feed");
Act("link", 4);
Act("link", 4);
Act("link", -1);
Act("link", 4);
Reject("link", 2);
Act("redraw");
Reject("redraw");
Act("fire");
Reject("undo");

Act("start", 0);
Act("track", 1);
for (int i = 0; i < Run.Shots; i++) Act("fire");
Check(Act("view").Phase == "Lost", "three misses end the challenge");
Reject("select", 0);
Reject("fire");
Reject("undo");
Act("start", 0);
Check(cases[0].Frame.GetRawText() == cases[^1].Frame.GetRawText(), "byte-identical reset");

Act("start", 2);
Act("swap", 12, 10);
Check(Act("select", 4).Preview is { Energy: 0, Bypasses: 2 }, "Brownout runs dry");
Check(Act("fire").Power == 7, "draining energy restores full power");
Act("select", 2);
Check(Act("fire").Power == 5, "unused energy resets Brownout");

Solution(0, 65, 66);
Solution(1, 144, 84, 55, 45);
Solution(2, 165, 103, 96);

Directory.CreateDirectory("artifacts");
File.WriteAllText("artifacts/parity.json", JsonSerializer.Serialize(cases, JsonSerializerOptions.Web));
Console.WriteLine($"{assertions} checks passed across {cases.Count} frames, {shots} shots, {rejected} rejections and 3 solutions.");
Console.WriteLine("Wrote artifacts/parity.json");

record ParityCase(string Action, int A, int B, JsonElement Frame);
