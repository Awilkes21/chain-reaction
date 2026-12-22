using Circuit;
using System.Diagnostics;
using static Circuit.Part;

if (args.Length == 0 || args[0] is not ("trace" or "runs" or "sweep" or "hands" or "decks" or "routes" or "forks" or "openings" or "exposure" or "study"))
{
    Console.WriteLine("Lab trace [seed] [pulse|swarm|power|general|fixed|solo|open|links|draft|lean|risk|paired|wired|bench|noFork|oneFork|stack]  |  runs [count] [seed]  |  sweep [count] [seed]  |  hands [count] [seed]  |  decks [count] [seed]  |  routes [count] [seed]  |  forks [count] [seed]  |  openings  |  exposure [even count] [seed]  |  study [count] [seed] [policy ...]");
    return;
}
bool traceMode = args[0] == "trace";
uint start = 1;
int n = 100;
if (args.Length > 1 && (traceMode ? !uint.TryParse(args[1], out start) :
    !int.TryParse(args[1], out n) || n is < 1 or > 10_000_000) ||
    args.Length > 2 && (traceMode ? args[2] is not ("pulse" or "swarm" or "power" or "general" or "fixed" or "solo" or "open" or "links" or "draft" or "lean" or "risk" or "paired" or "wired" or "bench" or "noFork" or "oneFork" or "stack") :
    !uint.TryParse(args[2], out start)))
{
    Console.Error.WriteLine("Use a count of 1 to 10000000, a uint seed and a listed bot.");
    Environment.ExitCode = 2;
    return;
}
var clock = Stopwatch.StartNew();
if (args[0] == "study")
{
    string[] policies = args.Length > 3 ? args[3..] : Study.Policies;
    foreach (string policy in policies)
    {
        if (!Study.Valid(policy))
        {
            Console.Error.WriteLine("Study policies include " + string.Join(", ", Study.Policies) + ", take0..4 or pass0..4.");
            Environment.ExitCode = 2;
            return;
        }
        var study = new Study(policy);
        for (uint i = 0; i < n; i++)
        {
            study.Begin();
            study.End(Play(start + i, "bench", false, study: study));
        }
        study.Report(start);
    }
}
else if (args[0] == "exposure") Exposure(n, start);
else if (args[0] == "openings") Openings();
else if (args[0] == "hands") Hands(n, start);
else if (args[0] == "sweep") Sweep(n, start);
else if (args[0] == "trace") Play(start, args.ElementAtOrDefault(2) ?? "general", true);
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

// Compute the optimum for each legal feed once. All five-cell subsets then
// share those results. An unused or unpowered Fork counts as no split.
static void Openings()
{
    var deck = Deck.Starter();
    var layout = Layout.Starter();
    var parts = layout.Board.Concat(layout.Bench).OfType<Chip>().ToArray();
    var board = new Chip?[Engine.Slots];
    List<(int Mask, Cell Lead, Cell? Partner)> feeds = [];
    for (int i = 0; i < deck.Count; i++)
    {
        feeds.Add((1 << i, deck[i], null));
        for (int j = 0; j < deck.Count; j++)
            if (i != j && deck[i].LinksWith(deck[j]))
                feeds.Add(((1 << i) | (1 << j), deck[i], deck[j]));
    }
    long[,] best = new long[feeds.Count, 2];
    int layouts = 0;
    void Place(int index, int columns)
    {
        if (index < parts.Length)
        {
            Place(index + 1, columns); // Leave this chip on the bench.
            var chip = parts[index];
            for (int slot = 0; slot < Math.Min(Engine.Slots, parts.Length * 2); slot++)
            {
                if (board[slot] != null) continue;
                int occupied = columns | (1 << (slot / 2));
                board[slot] = chip;
                Place(index + 1, occupied);
                if (chip.Kind != Fork)
                {
                    board[slot] = chip with { Cross = true };
                    Place(index + 1, occupied);
                }
                board[slot] = null;
            }
            return;
        }
        // Compress empty columns. Moving every later socket left preserves arrival order.
        if ((columns & (columns + 1)) != 0) return;
        layouts++;
        for (int i = 0; i < feeds.Count; i++)
            for (int lane = 0; lane < 2; lane++)
            {
                var (_, lead, partner) = feeds[i];
                var shot = Engine.Run(new(board, lead, Track: lane, Partner: partner));
                int split = shot.Events.Any(e => e.Kind == ActionKind.Hit && e.Part == Fork) ? 1 : 0;
                best[i, split] = Math.Max(best[i, split], shot.Score);
            }
    }
    Place(0, 0);
    int hands = 0, splitWins = 0, otherWins = 0, splitClears = 0, otherClears = 0;
    for (int mask = 0; mask < (1 << deck.Count); mask++)
    {
        if (System.Numerics.BitOperations.PopCount((uint)mask) != Run.HandSize) continue;
        hands++;
        var legal = Enumerable.Range(0, feeds.Count).Where(i => (feeds[i].Mask & mask) == feeds[i].Mask);
        var other = legal.Max(i => best[i, 0]);
        var split = legal.Max(i => best[i, 1]);
        if (split > other) splitWins++;
        if (other > split) otherWins++;
        if (split >= Run.Rounds[0].Quota) splitClears++;
        if (other >= Run.Rounds[0].Quota) otherClears++;
    }
    Console.WriteLine($"{layouts} layouts, {hands} hands. Fork scores higher {splitWins}, lower {otherWins}, tied {hands - splitWins - otherWins}. One-shot clears with Fork {splitClears}, without {otherClears}.");
}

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
        var load = (TestLoad)d.Pick(4);
        var second = (Trait)d.Pick(6);
        var s = new Shot(board, new(value, trait), d.Pick(2), 5 + d.Pick(11),
            d.Next(), plans[..d.Pick(8)], load,
            Partner: d.Pick(2) == 0 ? null : new Cell(second == Trait.Inverse ? -Math.Abs(value) : Math.Abs(value), second),
            Cores: cores, DeckSize: 5 + d.Pick(20), HotSlot: load == TestLoad.Friction ? d.Pick(12) : null,
            BypassLimiter: load == TestLoad.Limiter && d.Pick(2) == 0);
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

static Run Play(uint seed, string bot, bool trace, Action<Run, Result>? measure = null, Study? study = null)
{
    var g = new Run(seed);
    var d = new Circuit.Dice(seed + 4096);
    var s = g.S;
    // Fork comparisons start with both spares on the bench and use identical feed search.
    bool compare = bot is "bench" or "noFork" or "oneFork" or "stack";
    if (!compare && bot != "solo") g.Swap(12, 8);
    if (bot == "solo") g.Swap(13, 2);
    int depth = study?.Depth ?? 70;
    while (g.Playing)
    {
        if (bot != "fixed")
        {
            // Small local search using legal edits. Sample alternative placements for the best cell.
            var best = s.Rack;
            int choice = Enumerable.Range(0, s.Hand.Count).MaxBy(i => g.Preview(i).Score);
            var value = g.Preview(choice).Score;
            for (int j = 0; j < (s.Used == 0 ? depth : depth * 2 / 7); j++)
            {
                int a = d.Pick(20);
                if (best.At(a) == null || (bot is "solo" or "noFork") && best.At(a)!.Kind == Fork) continue;
                var candidate = best.Swap(a, d.Pick(12));
                if (d.Pick(4) == 0)
                {
                    var k = d.Pick(12);
                    if (candidate.Board[k] is { Kind: not Fork } chip)
                        candidate.Board[k] = chip with { Cross = !chip.Cross };
                }
                var r = g.Preview(choice, candidate);
                if (r.Score > value || r.Score == value && j % 5 == 0)
                {
                    best = candidate;
                    value = r.Score;
                }
            }
            if (!g.Edit(best)) throw new Exception(g.Error);
        }
        int index = Enumerable.Range(0, s.Hand.Count).MaxBy(i => g.Preview(i).Score);
        int? partner = null;
        if (compare || bot is "links" or "draft" or "risk" or "lean" or "paired" or "wired")
        {
            long bestSingle = g.Preview(index).Score;
            long bestScore = bestSingle;
            for (int a = 0; a < s.Hand.Count; a++)
                for (int b = 0; b < s.Hand.Count; b++)
                {
                    if (!g.CanLink(a, b)) continue;
                    long score = g.Preview(a, partner: b).Score;
                    if (score <= bestScore) continue;
                    (index, partner, bestScore) = (a, b, score);
                }
        }
        study?.Consider(g, ref index, ref partner);
        if (trace && s.Used == 0) Console.WriteLine($"{g.Current.Name}  /  {g.Cores}  /  {s.Cells.Count} cells");
        if (trace && partner is int link) Console.WriteLine($"Link with {s.Hand[link]}");
        if (trace) Console.WriteLine($"\nRound {s.Index + 1} / shot {s.Used + 1}  {s.Hand[index]}   {string.Join(" ", s.Rack.Board.Select(c => c == null ? "." : c.Kind + (c.Cross ? "/" : "")))}");
        study?.BeforeShot(g, index, partner);
        var result = g.Fire(index, partner);
        study?.AfterShot(g, result);
        measure?.Invoke(g, result);
        if (trace)
        {
            foreach (var e in result.Events)
                Console.WriteLine($"  {e.Slot,2} {e.Kind,-10} {e.Part,-10} {(e.Module != Core.None ? e.Module.Title() : e.Boss != TestLoad.Normal ? e.Boss.ToString() : e.Plan?.ToString()),-10} {e.Before,6} > {e.After,-6} {e.Energy}E  +{e.Points}");
            Console.WriteLine($"Score {s.Points}/{g.Round.Quota}  Cash {s.Cash}   {s.Phase}");
        }
        if (trace && s.Phase is Phase.Won or Phase.Shopping) Console.WriteLine(g.Reward);
        if (g.Shopping)
        {
            Station destination = bot switch
            {
                "risk" => Prefer(Site.Overload, Core.Flyback, Core.Crossover),
                "lean" => Prefer(Site.Reclaimer, Core.ThinFilm, Core.WarmStart),
                "paired" => Prefer(Site.Archive, Core.Coupler, Core.Mirror),
                "wired" => Prefer(Site.Foundry, Core.Crossover, Core.Flyback),
                _ => g.Grid.DefaultExit(g.Current)
            };
            Station Prefer(Site job, Core first, Core second) => g.NextSites.MaxBy(node =>
                (node.Core == first ? 5 : node.Core == second ? 3 : 0) +
                (node.Site == job ? 5 : node.Site == Site.Overload ? -1 : 0) +
                (g.Grid.Exits(node).Any(t => t.Site == job) ? 1 : 0))!;

            if (bot != "fixed")
            {
                study?.Stock(g);
                if (trace) Console.WriteLine("Stock " + string.Join(", ", s.Stock.Select(o => o!.Part?.ToString() ?? o.Plan?.ToString() ?? o.Cell!.Value.ToString())));
                while (g.Price(Service.Trim) == 0 || (bot == "lean" && s.Cells.Count > 6 && s.Cash >= 7))
                {
                    int drop = Enumerable.Range(0, s.Cells.Count).MinBy(i => s.Cells[i].Value + (s.Cells[i].Trait == Trait.Plain ? 0 : 3));
                    bool boost = s.Cells.Count <= 6 || bot != "lean";
                    if (boost && g.Price(Service.Boost) != 0) break;
                    int target = boost ? Enumerable.Range(0, s.Cells.Count).Where(i => Math.Abs(s.Cells[i].Value) < 30).OrderByDescending(i => s.Cells[i].Value).FirstOrDefault(-1) : drop;
                    if (!g.ServiceCell(boost ? Service.Boost : Service.Trim, target)) break;
                    study?.Service(boost ? Service.Boost : Service.Trim);
                    if (trace) Console.WriteLine($"{(boost ? "Boost" : "Cut")} #{target}");
                }
                int Rank(Offer o) => study?.Priority(g, o) ?? (bot, o.Part, o.Plan) switch
                {
                    ("stack", Fork, _) => 15,
                    ("open", _, _) => 1,
                    ("solo", Fork or Relay or Bus, _) or ("solo", _, Plan.Chorus or Plan.Aftershock or Plan.Tripwire) => 0,
                    ("solo", Gain or Gate or Turbine or Lens or Part.Dice or Dynamo, _) => 12,
                    ("swarm", Fork or Relay or Dynamo, _) or ("swarm", _, Plan.Chorus or Plan.Aftershock or Plan.Return or Plan.Tripwire) => 12,
                    ("power", Turbine or Dynamo or Gate, _) or ("power", _, Plan.Ground or Plan.Flywheel or Plan.Dividend) => 12,
                    ("pulse", Gain or Gate or Lens or Part.Dice, _) or ("pulse", _, Plan.Echo or Plan.Legacy) => 12,
                    (_, _, Plan.Echo or Plan.Legacy or Plan.Tripwire or Plan.Ground or Plan.Ramp) => 9,
                    (_, Gain or Gate or Lens or Turbine or Relay or Part.Dice or Fork, _) => 8,
                    (_, _, Plan.Chorus or Plan.Aftershock or Plan.Return or Plan.Flywheel) => 7,
                    (_, Dynamo or Delay or Coil or Vault, _) => 6,
                    _ when o.Cell is { Value: > 8 } => 5,
                    _ => 0
                };
                int used = study?.Purchase(g) ?? 0;
                for (int j = used; j < 3; j++)
                {
                    // Reserve the second purchase for a compatible cell when affordable.
                    if (bot is "draft" or "paired" && j == 1 && s.Draft.Length > 0 && s.Cash >= 3)
                    {
                        int pick = Enumerable.Range(0, s.Draft.Length).MaxBy(k =>
                            Deck.Links(s.Cells, s.Draft[k]) * 4 + s.Draft[k].Value);
                        var candidate = s.Draft[pick];
                        int drop = Enumerable.Range(0, s.Cells.Count)
                            .Where(k => s.Cells[k].Trait == Trait.Plain && !s.Cells[k].LinksWith(candidate))
                            .OrderBy(k => Deck.Links(s.Cells, s.Cells[k], k)).ThenBy(k => s.Cells[k].Value)
                            .FirstOrDefault(-1);
                        if (g.DraftCell(pick, drop == -1 ? null : drop))
                        {
                            if (trace) Console.WriteLine($"Draft {candidate} replacing index {drop}");
                            continue;
                        }
                    }
                    var id = Enumerable.Range(0, 6).Where(i => s.Stock[i] is Offer item &&
                        study?.Skip(g, i) != true && (item.Part != Fork || bot is not ("oneFork" or "noFork" or "solo")) && (Rank(item) > 0 || g.Price(item) == 0) && g.Price(item) <= s.Cash)
                        .OrderByDescending(i => Rank(s.Stock[i]!) + (g.Price(s.Stock[i]!) == 0 ? 20 : 0)).FirstOrDefault(-1);
                    if (id >= 0 && s.Stock[id] is Offer take && g.Buy(id))
                    {
                        study?.Bought(take);
                        if (trace) Console.WriteLine($"Buy {id}");
                        continue;
                    }
                    if (s.Capacity < 10 && g.ServiceCell(Service.Expand, 0)) { study?.Service(Service.Expand); continue; }
                    if (s.Cash < 5 || !g.Reroll()) break;
                    study?.Stock(g);
                }
            }
            study?.Leave(g);
            if (!g.Next(destination.Lane)) throw new Exception(g.Error);
        }
    }
    return g;
}
