using static Simulation;
using Circuit;
using System.Diagnostics;
using static Circuit.Part;

// Play.cmd passes its full argument list so long comparisons keep every flag.
if (args.Length > 0 && args[0].Equals("lab", StringComparison.OrdinalIgnoreCase)) args = args[1..];

if (args.Length > 0 && args[0] is "train" or "resume" or "evaluate" or "fit" or "evaluate-context" or "reinforce" or "resume-rl" or "evaluate-rl")
{
    Environment.ExitCode = TrainingCli.Run(args);
    return;
}

const string modelUsage = "For trace, study or pressure, use evolved --model <checkpoint>, contextual --model <fitted-model> or reinforced --model <route-model> before any final difficulty flag. Mixed comparisons use the parent policies from the supplied model.";
if (args.Length == 0 || args[0] is not ("trace" or "runs" or "sweep" or "hands" or "decks" or "routes" or "forks" or "openings" or "exposure" or "pressure" or "isolate" or "study" or "kits" or "wiring" or "workshop" or "bosses"))
{
    if (args.Length > 0 && args[0] is not ("--help" or "-h" or "help"))
    {
        Console.Error.WriteLine($"Unknown Lab command '{args[0]}'.");
        Environment.ExitCode = 2;
    }
    Console.WriteLine($"""
        Lab trace [seed] [profile] [--model file] [difficulty]
        Lab study [count] [first seed] [profiles ...] [--model file] [difficulty]
        Lab pressure [count] [first seed] [profiles ...] [--model file]
        Lab isolate [count] [first seed] [difficulty]
        Lab kits [count] [first seed] [difficulty] (default Standard)
        Lab wiring [count] [first seed] [--kits] [difficulty] (default Redline)
        Lab workshop [count] [first seed] [difficulty] (default Redline)
        Lab bosses [count] [first seed] [difficulty] (default Redline)

        Profiles: {string.Join(", ", Study.Players)}
        Study policies: {string.Join(", ", Study.Policies)}
        Difficulty flags: --classic, --standard, --overtime, --redline
        Trace and study default to Classic. Pressure checks all four settings.
        {modelUsage}

        {TrainingCli.Usage}

        Lab runs|sweep|hands|decks|routes|forks [count] [first seed]
        Lab openings
        Lab exposure [even count] [first seed]
        Trace also accepts pulse, swarm, power, general, fixed, solo, open, links,
        draft, lean, risk, paired, wired, bench, noFork, oneFork and stack.
        """);
    return;
}
bool traceMode = args[0] == "trace";
bool isolate = args[0] == "isolate";
bool kits = args[0] == "kits";
bool wiring = args[0] == "wiring";
bool workshop = args[0] == "workshop";
bool bosses = args[0] == "bosses";
bool experiment = isolate || wiring || workshop || bosses;
Difficulty difficulty = kits ? Difficulty.Standard : experiment ? Difficulty.Redline : Difficulty.Classic;
if ((traceMode || kits || experiment || args[0] == "study") && args[^1] is "--standard" or "--overtime" or "--redline" or "--classic")
{
    difficulty = Enum.Parse<Difficulty>(args[^1][2..], true);
    args = args[..^1];
}
bool includeKits = wiring && args[^1] == "--kits";
if (includeKits) args = args[..^1];
Weights? champion = null;
ContextModel? context = null;
ReinforcedModel? reinforced = null;
static bool NeedsModel(string name) => name is "evolved" or "contextual" or "reinforced";
int model = Array.IndexOf(args, "--model");
if (model >= 0 || args.Any(NeedsModel))
{
    int firstProfile = traceMode ? 2 : 3;
    string[] profiles = model > firstProfile ? args[firstProfile..model] : [];
    if (args[0] is not ("trace" or "study" or "pressure") ||
        model != args.Length - 2 || !profiles.Any(NeedsModel) ||
        string.IsNullOrWhiteSpace(args[^1]) || args[^1].StartsWith("--"))
    {
        Console.Error.WriteLine(modelUsage);
        Environment.ExitCode = 2;
        return;
    }
    try
    {
        if (profiles.Contains("reinforced")) reinforced = ReinforcedModel.Load(args[^1]);
        else if (profiles.Contains("contextual")) context = ContextModel.Load(args[^1]);
        else champion = TrainingCheckpoint.Load(args[^1]).Champion;
    }
    catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException)
    {
        Console.Error.WriteLine($"Cannot load model '{args[^1]}'. {ex.Message}");
        Environment.ExitCode = 2;
        return;
    }
    args = args[..model];
}
if ((kits || experiment) && args.Length > 3)
{
    Console.Error.WriteLine($"{args[0]} accepts a count, a seed and an optional --classic, --standard, --overtime or --redline.");
    Environment.ExitCode = 2;
    return;
}
if (traceMode && args.Length > 3)
{
    Console.Error.WriteLine("Trace accepts a seed, a policy and an optional --classic, --standard, --overtime or --redline.");
    Environment.ExitCode = 2;
    return;
}
uint start = 1;
int n = 100;
if (args.Length > 1 && (traceMode ? !uint.TryParse(args[1], out start) :
    !int.TryParse(args[1], out n) || n is < 1 or > 10_000_000) ||
    args.Length > 2 && (traceMode ? !Study.Policies.Contains(args[2]) && !Study.Players.Contains(args[2]) && args[2] is not ("pulse" or "swarm" or "power" or "general" or "fixed" or "solo" or "open" or "links" or "draft" or "lean" or "risk" or "paired" or "wired" or "bench" or "noFork" or "oneFork" or "stack") :
    !uint.TryParse(args[2], out start)))
{
    Console.Error.WriteLine("Use a count of 1 to 10000000, a uint seed and a listed bot.");
    Environment.ExitCode = 2;
    return;
}
if (!traceMode && (ulong)start + (uint)n > (ulong)uint.MaxValue + 1)
{
    Console.Error.WriteLine("Seed range would wrap around. Reduce the count or first seed.");
    Environment.ExitCode = 2;
    return;
}
var clock = Stopwatch.StartNew();
if (isolate) Isolation.Compare(n, start, difficulty);
else if (kits) KitStudy.Compare(n, start, difficulty);
else if (wiring) WiringStudy.Compare(n, start, difficulty, includeKits);
else if (workshop) DeckStudy.Compare(n, start, difficulty);
else if (bosses) BossStudy.Compare(n, start, difficulty);
else if (args[0] == "pressure") Pressure.Compare(n, start, args.Length > 3 ? args[3..] : [], champion, context, reinforced);
else if (args[0] == "study")
{
    string[] policies = args.Length > 3 ? args[3..] : Study.Policies;
    if (policies.Any(policy => !Study.Valid(policy)))
    {
        Console.Error.WriteLine("Study policies include " + string.Join(", ", Study.Policies.Concat(Study.Players)) + ", take0..4 or pass0..4.");
        Environment.ExitCode = 2;
        return;
    }
    Console.WriteLine($"Study {difficulty} seeds {start}+{n}");
    foreach (string policy in policies)
    {
        var study = new Study(policy, champion, context, reinforced);
        for (uint i = 0; i < n; i++)
        {
            study.Begin();
            study.End(Play(start + i, "bench", false, study: study, game: new Run(start + i, difficulty)));
        }
        study.Report(start);
    }
}
else if (args[0] == "exposure") Exposure(n, start);
else if (args[0] == "openings") OpeningCheck.Evaluate(Console.Out);
else if (args[0] == "hands") Hands(n, start);
else if (args[0] == "sweep") Sweep(n, start);
else if (args[0] == "trace")
{
    string name = args.ElementAtOrDefault(2) ?? "general";
    Console.WriteLine($"Seed {start}  {difficulty}  {name}");
    bool player = Study.Players.Contains(name) || Study.Policies.Contains(name) && name != "draft";
    var study = player ? new Study(name, champion, context, reinforced) : null;
    study?.Begin();
    Play(start, player ? "bench" : name, true, study: study, game: new Run(start, difficulty));
}
else
{
    string[] bots = args[0] switch
    {
        "forks" => ["bench", "noFork", "oneFork", "stack"],
        "routes" => ["links", "lean", "risk", "paired", "wired"],
        "decks" => ["general", "links", "draft"],
        _ => ["fixed", "general", "pulse", "swarm", "power", "solo", "open"]
    };
    foreach (string bot in bots)
    {
        int[] clears = new int[Run.Rounds.Length];
        int[] singles = new int[clears.Length], orders = new int[clears.Length];
        long firstCash = 0;
        var scores = new List<long>();
        var parts = Catalog.Parts.Keys.ToDictionary(p => p, _ => 0);
        long speed = 0, risks = 0, cells = 0;
        int bypasses = 0, hits = 0, caps = 0, shots = 0, pairs = 0;
        for (uint i = 0; i < n; i++)
        {
            var g = Play(start + i, bot, false, (run, r) =>
            {
                if (run.Shopping || run.S.Phase == Phase.Won)
                {
                    if (run.S.Index == 0) firstCash += run.S.Cash;
                    if (run.S.Used == 1) singles[run.S.Index]++;
                    if (run.S.Filled) orders[run.S.Index]++;
                }
                hits += r.Hits;
                bypasses += r.Bypasses;
                if (r.Limited) caps++;
                foreach (var e in r.Events)
                    if (e.Kind == ActionKind.Hit) parts[e.Part!.Value]++;
            });
            speed += g.SpeedEarnings;
            risks += g.S.Path.Select((lane, i) => g.Grid.At(i, lane)!.Site).Count(s => s == Site.Overload);
            cells += g.S.Cells.Count;
            shots += g.S.Fired;
            pairs += g.S.Linked;
            scores.Add(g.S.Best);
            for (int j = 0; j < (g.S.Phase == Phase.Won ? clears.Length : g.S.Index); j++) clears[j]++;
        }
        scores.Sort();
        Console.WriteLine($"{bot,-8} cumulative clears [{string.Join(", ", clears)}] of {n}. Peak shot p10/50/90 {scores[n / 10]}/{scores[n / 2]}/{scores[n * 9 / 10]}. Dry {bypasses}/{hits + bypasses}. Caps {caps}. Linked shots {pairs}/{shots}");
        if (args[0] == "forks") Console.WriteLine($"  First shop ${firstCash / (double)n:0.00} per run. One-shot clears [{string.Join(", ", singles)}]. Orders [{string.Join(", ", orders)}].");
        else if (args[0] == "routes") Console.WriteLine($"  Per run    speed cash {speed / (double)n:0.00}    contracts attempted {risks / (double)n:0.00}    final deck {cells / (double)n:0.00}");
        else Console.WriteLine("  Paid/free hits  " + string.Join(" ", parts.OrderByDescending(kv => kv.Value).Select(k => $"{k.Key}={k.Value}")));
    }
}
Console.WriteLine($"Elapsed {clock.Elapsed.TotalSeconds:0.00}s");

static void Hands(int n, uint start)
{
    int smaller = 0, special = 0;
    long single = 0, linked = 0;
    int improved = 0, possible = 0;
    for (uint i = 0; i < n; i++)
    {
        var game = new Run(start + i);
        var hand = game.S.Hand;
        int pick = Enumerable.Range(0, hand.Count).MaxBy(j => game.Preview(j).Score);
        long points = game.Preview(pick).Score;
        single += points;
        long best = -1;
        for (int a = 0; a < hand.Count; a++)
            for (int b = 0; b < hand.Count; b++)
                if (game.CanLink(a, b)) best = Math.Max(best, game.Preview(a, partner: b).Score);
        if (best >= 0) possible++;
        if (best > points) improved++;
        linked += Math.Max(points, best);
        if (points > game.Preview(hand.FindIndex(c => c.Value == hand.Max(x => x.Value))).Score) smaller++;
        if (hand[pick].Trait != Trait.Plain) special++;
    }
    Console.WriteLine($"Link available {possible}, better than best single {improved}. Mean best with links {linked / (double)n:0.00}.");
    Console.WriteLine($"Starter board, {n} seeded opening hands. Highest face value beaten {smaller}, special cell picked {special}. Mean best single {single / (double)n:0.00}.");
}

static void Sweep(int n, uint seed)
{
    var d = new Circuit.Dice(seed);
    long max = -1;
    int limits = 0, longest = 0, dry = 0;
    string example = "";
    var scores = new long[n];
    for (int i = 0; i < n; i++)
    {
        var board = new Chip?[12];
        for (int j = 0; j < board.Length; j++)
        {
            Part p = (Part)d.Pick(Catalog.Parts.Count);
            board[j] = new(p, p != Fork && d.Pick(3) == 0, JitterId: p == Part.Dice ? j + 1 : 0);
        }
        var plans = Catalog.Prints.Keys.ToArray();
        d.Shuffle(plans);
        var trait = (Trait)d.Pick(6);
        int value = (1 + d.Pick(15)) * (trait == Trait.Inverse ? -1 : 1);
        Core cores = Core.None;
        for (int j = 0, count = d.Pick(3); j < count; j++) cores |= (Core)(1 << d.Pick(6));
        var load = (TestLoad)d.Pick(Enum.GetValues<TestLoad>().Length);
        var second = (Trait)d.Pick(6);
        var s = new Shot(board, new(value, trait), d.Pick(2), 5 + d.Pick(11),
            d.Next(), plans[..d.Pick(8)], load,
            Partner: d.Pick(2) == 0 ? null : new Cell(second == Trait.Inverse ? -Math.Abs(value) : Math.Abs(value), second),
            Cores: cores, DeckSize: 5 + d.Pick(20), HotSlot: load == TestLoad.Friction ? d.Pick(12) : null,
            BypassLimiter: load == TestLoad.Limiter && d.Pick(2) == 0, NeedMultiple: load == TestLoad.Switchback && d.Pick(2) == 0,
            Quota: Run.Rounds[^1].Quota);
        if (load == TestLoad.Thermal)
            for (int j = 0; j < board.Length; j++) if (d.Pick(2) == 0) board[j] = board[j]! with { Hits = 1 };
        var r = Engine.Run(s);
        if (r.Energy is < 0 or > Engine.MaxEnergy || r.Score != r.Events.Sum(e => e.Points) ||
            r.Outputs > Engine.MaxSignals || r.Hits > Engine.MaxHits) throw new Exception($"Invariant failure at {i}");
        longest = Math.Max(r.Events.Count, longest);
        if (r.Limited) limits++;
        if (r.Bypasses > 0) dry++;
        scores[i] = r.Score;
        if (r.Score > max)
        {
            max = r.Score;
            example = $"#{i} {s.Cell} {s.Partner} {s.Cores} {s.Load}   {string.Join(" ", board.Select(c => c!.Kind + (c.Cross ? "/" : "")))}   {string.Join(" ", s.Plans!)}";
        }
    }
    Array.Sort(scores);
    Console.WriteLine($"{n} boards. Limits {limits}, dry {dry}, longest trace {longest}. Median {scores[n / 2]}, p99 {scores[n * 99 / 100]}, max {max}\n{example}");
}

// Pair each seed with another seed's opening shop. Only the selected
// stock changes. Round one, the route grid and every RNG stream stay fixed.
static void Exposure(int count, uint start)
{
    if (count % 2 != 0)
    {
        Console.Error.WriteLine("Exposure needs an even number of seeds.");
        Environment.ExitCode = 2;
        return;
    }
    foreach (string policy in new[] { "rookie", "simple", "reader", "standard", "adaptive" })
    {
        int[,] passes = new int[4, 3], changes = new int[4, 3];
        for (uint i = 0; i < count / 2; i++)
        {
            var stock = new Offer?[2][];
            var draft = new Cell[2][];
            var original = new bool[2, 3];
            for (int mode = 0; mode < 4; mode++)
            {
                for (int side = 0; side < 2; side++)
                {
                    uint seed = start + i + (uint)(side * (count / 2));
                    var study = new Study(policy);
                    study.Begin();
                    var end = Play(seed, "bench", false, (g, _) =>
                    {
                        var state = g.S;
                        if (!g.Shopping || state.Index != 0) return;
                        if (mode == 0)
                        {
                            stock[side] = [.. state.Stock];
                            draft[side] = [.. state.Draft];
                            return;
                        }
                        if ((mode & 1) != 0) Array.Copy(stock[1 - side], state.Stock, 5);
                        if ((mode & 2) != 0)
                        {
                            state.Stock[5] = stock[1 - side][5];
                            state.Draft = [.. draft[1 - side]];
                        }
                    }, study).S;
                    if (stock[side] == null) throw new InvalidOperationException("Exposure requires both seeds to clear Intake.");
                    bool[] cleared = [end.Index >= 2, end.Index >= 3, end.Phase == Phase.Won];
                    for (int j = 0; j < cleared.Length; j++)
                    {
                        if (mode == 0) original[side, j] = cleared[j];
                        if (cleared[j]) passes[mode, j]++;
                        if (cleared[j] != original[side, j]) changes[mode, j]++;
                    }
                }
            }
        }
        string[] modes = ["original", "hardware", "draft", "both"];
        for (int mode = 0; mode < modes.Length; mode++)
            Console.WriteLine($"{policy} {start}+{count} {modes[mode]} R2/R3/win={passes[mode, 0]}/{passes[mode, 1]}/{passes[mode, 2]} changed={changes[mode, 0]}/{changes[mode, 1]}/{changes[mode, 2]}");
    }
}
