using Circuit;
using static Circuit.Part;

internal static class Simulation
{
    internal static Run Play(uint seed, string bot, bool trace, Action<Run, Result>? measure = null, Study? study = null,
        Run? game = null, Action<Run, int, int?, int?>? beforeShot = null, Action<Run>? afterShopping = null)
    {
        var g = game ?? new Run(seed);
        if (study?.Level is Skill level)
            return Pilot.Finish(g, level, study, measure, trace, weights: study.Model,
                purchase: study.PurchasePolicy, route: study.RoutePolicy, beforeShot: beforeShot, afterShopping: afterShopping);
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
                // The local swap search never changes the inlet. Give it one
                // explicit comparison when changing lanes would recover a bank.
                if (s.BossState.Bank > 0 && best.Track == s.BossState.Inlet)
                {
                    var alternate = Tactics.Mirror(best);
                    if (g.Preview(choice, alternate).Score > value) best = alternate;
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
            beforeShot?.Invoke(g, index, partner, null);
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
                afterShopping?.Invoke(g);
                study?.Leave(g);
                if (!g.Next(destination.Lane)) throw new Exception(g.Error);
            }
        }
        return g;
    }
}
