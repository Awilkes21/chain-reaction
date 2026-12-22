using Circuit;
using System.Diagnostics;
using static Circuit.Part;

if (args.Length == 0 || args[0] is not ("trace" or "runs" or "sweep" or "hands" or "decks"))
{
    Console.WriteLine("Lab trace [seed] [pulse|swarm|power|general|fixed|solo|open|links|draft]  |  runs [count] [seed]  |  sweep [count] [seed]  |  hands [count] [seed]  |  decks [count] [seed]");
    return;
}
bool traceMode = args[0] == "trace";
uint start = 1;
int n = 100;
if (args.Length > 1 && (traceMode ? !uint.TryParse(args[1], out start) :
    !int.TryParse(args[1], out n) || n is < 1 or > 10_000_000) ||
    args.Length > 2 && (traceMode ? args[2] is not ("pulse" or "swarm" or "power" or "general" or "fixed" or "solo" or "open" or "links" or "draft") :
    !uint.TryParse(args[2], out start)))
{
    Console.Error.WriteLine("Use a count of 1 to 10000000, a uint seed and a listed bot.");
    Environment.ExitCode = 2;
    return;
}
var clock = Stopwatch.StartNew();
if (args[0] == "hands") Hands(n, start);
else if (args[0] == "sweep") Sweep(n, start);
else if (args[0] == "trace") Play(start, args.ElementAtOrDefault(2) ?? "general", true);
else
{
    string[] bots = args[0] == "decks" ? ["general", "links", "draft"] : ["fixed", "general", "pulse", "swarm", "power", "solo", "open"];
    foreach (string bot in bots)
    {
        int[] clears = new int[Run.Rounds.Length];
        var scores = new List<long>();
        var parts = Catalog.Parts.Keys.ToDictionary(p => p, _ => 0);
        int bypasses = 0, hits = 0, caps = 0, shots = 0, pairs = 0;
        for (uint i = 0; i < n; i++)
        {
            var g = Play(start + i, bot, false, r =>
            {
                hits += r.Hits;
                bypasses += r.Bypasses;
                if (r.Limited) caps++;
                foreach (var e in r.Events)
                    if (e.Kind == ActionKind.Hit) parts[e.Part!.Value]++;
            });
            shots += g.S.Fired;
            pairs += g.S.Linked;
            scores.Add(g.S.Best);
            for (int j = 0; j < (g.S.Phase == Phase.Won ? clears.Length : g.S.Index); j++) clears[j]++;
        }
        scores.Sort();
        Console.WriteLine($"{bot,-8} cumulative clears [{string.Join(", ", clears)}] of {n}. Peak shot p10/50/90 {scores[n / 10]}/{scores[n / 2]}/{scores[n * 9 / 10]}. Dry {bypasses}/{hits + bypasses}. Caps {caps}. Linked shots {pairs}/{shots}");
        Console.WriteLine("  Paid/free hits  " + string.Join(" ", parts.OrderByDescending(kv => kv.Value).Select(k => $"{k.Key}={k.Value}")));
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
            board[j] = new(p, p != Fork && d.Pick(3) == 0);
        }
        var plans = Catalog.Prints.Keys.ToArray();
        d.Shuffle(plans);
        var trait = (Trait)d.Pick(6);
        int value = (1 + d.Pick(15)) * (trait == Trait.Inverse ? -1 : 1);
        var s = new Shot(board, new(value, trait), d.Pick(2), 5 + d.Pick(11),
            d.Next(), plans[..d.Pick(8)], (TestLoad)d.Pick(4));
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
            example = $"#{i} {s.Cell}   {string.Join(" ", board.Select(c => c!.Kind + (c.Cross ? "/" : "")))}   {string.Join(" ", s.Plans!)}";
        }
    }
    Array.Sort(scores);
    Console.WriteLine($"{n} boards. Limits {limits}, dry {dry}, longest trace {longest}. Median {scores[n / 2]}, p99 {scores[n * 99 / 100]}, max {max}\n{example}");
}

static Run Play(uint seed, string bot, bool trace, Action<Result>? measure = null)
{
    var g = new Run(seed);
    var d = new Circuit.Dice(seed + 4096);
    var s = g.S;
    if (bot != "solo") g.Swap(12, 8);
    else g.Swap(13, 2);
    while (g.Playing)
    {
        if (bot != "fixed")
        {
            // Small local search using legal edits. Sample alternative placements for the best cell.
            var best = s.Rack;
            int choice = Enumerable.Range(0, s.Hand.Count).MaxBy(i => g.Preview(i).Score);
            var value = g.Preview(choice).Score;
            for (int j = 0; j < (s.Used == 0 ? 70 : 20); j++)
            {
                int a = d.Pick(20);
                if (best.At(a) == null || bot == "solo" && best.At(a)!.Kind == Fork) continue;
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
        if (bot is "links" or "draft")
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
        if (trace && partner is int link) Console.WriteLine($"Link with {s.Hand[link]}");
        if (trace) Console.WriteLine($"\nRound {s.Index + 1} / shot {s.Used + 1}  {s.Hand[index]}   {string.Join(" ", s.Rack.Board.Select(c => c == null ? "." : c.Kind + (c.Cross ? "/" : "")))}");
        var result = g.Fire(index, partner);
        measure?.Invoke(result);
        if (trace)
        {
            foreach (var e in result.Events)
                Console.WriteLine($"  {e.Slot,2} {e.Kind,-10} {e.Part,-10} {e.Plan,-10} {e.Before,6} > {e.After,-6} {e.Energy}E  +{e.Points}");
            Console.WriteLine($"Score {s.Points}/{g.Round.Quota}  Cash {s.Cash}   {s.Phase}");
        }
        if (g.Shopping)
        {
            if (bot != "fixed")
            {
                if (trace) Console.WriteLine("Stock " + string.Join(", ", s.Stock.Select(o => o!.Part?.ToString() ?? o.Plan?.ToString() ?? o.Cell!.Value.ToString())));
                int Rank(Offer o) => (bot, o.Part, o.Plan) switch
                {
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
                for (int j = 0; j < 3; j++)
                {
                    // Reserve the second purchase for a compatible cell when affordable.
                    if (bot == "draft" && j == 1 && s.Draft.Length > 0 && s.Cash >= 3)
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
                    var id = Enumerable.Range(0, 6).Where(i => s.Stock[i] is Offer item && Rank(item) > 0 && item.Price <= s.Cash)
                        .OrderByDescending(i => Rank(s.Stock[i]!)).FirstOrDefault(-1);
                    if (id >= 0 && g.Buy(id)) { if (trace) Console.WriteLine($"Buy {id}"); continue; }
                    if (s.Capacity < 10 && g.ServiceCell(Service.Expand, 0)) continue;
                    if (s.Cash < 5 || !g.Reroll()) break;
                }
            }
            g.Next();
        }
    }
    return g;
}
