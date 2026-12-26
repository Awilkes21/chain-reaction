using Circuit;

internal static class Pilot
{
    public static Run Finish(Run g, Skill skill, Study study, Action<Run, Result>? measure = null, bool trace = false,
        ExpertTrial trial = ExpertTrial.Full, Weights? weights = null, PurchasePolicy? purchase = null,
        RoutePolicy? route = null, Func<Run, Station, (Station Target, bool Hardwire)>? wiring = null,
        Action<Run>? afterShopping = null, Action<Run, int, int?, int?>? beforeShot = null)
    {
        weights?.Validate();
        void Say(string line) { if (trace) Console.WriteLine(line); }
        var s = g.S;
        while (g.Playing || g.Shopping)
        {
            if (g.Shopping)
            {
                Supply.Visit(g, skill, study, trace ? Say : null, trial, weights, purchase);
                afterShopping?.Invoke(g);
                var target = Supply.Route(g, skill, weights, route, trace ? Say : null);
                bool hardwire = false;
                if (target.Site == Site.Core && wiring != null) (target, hardwire) = wiring(g, target);
                study.Leave(g);
                Say($"Route {(hardwire ? target.Core.Alternate().Title() : target.Name)} via {target.Lane + 1}, quota {target.Round.Quota}, bank ${s.Cash}");
                if (!g.Next(target.Lane, hardwire)) throw new InvalidOperationException(g.Error);
                continue;
            }

            var choice = Tactics.Choose(g, skill, trial: trial, weights: weights);
            int probes = choice.Probes;
            int drop = Discard(g, choice);
            if (drop >= 0)
            {
                Say($"Redraw {s.Hand[drop]} for {s.Pile[0]}");
                if (!g.Discard(drop)) throw new InvalidOperationException(g.Error);
                study.Redrawn();
                // Retain the original shot if the new search misses it.
                var retry = Tactics.Choose(g, skill, trial: trial, weights: weights);
                probes += retry.Probes;
                if (retry.Merit >= choice.Merit) choice = retry;
            }
            var (rack, input, forecast, _, _) = choice;
            if (!g.Edit(rack)) throw new InvalidOperationException(g.Error);
            if (trace)
            {
                string chip(Chip? c) => c == null ? "." : c.Kind + (c.Cross ? "/" : "") + (c.Memory != 0 ? $"({c.Memory})" : "");
                Say($"R{s.Index + 1}.{s.Used + 1} {g.Current.Name} {s.Points}/{g.Round.Quota} " +
                    $"{s.Hand[input.Lead]} {(input.Partner is int j ? "+ " + s.Hand[j] : "")}   IN {(rack.Track == 0 ? "A" : "B")}   {probes} previews");
                for (int lane = 0; lane < 2; lane++) Say("  " + string.Join(" ", rack.Board.Where((_, i) => i % 2 == lane).Select(chip)));
            }
            study.BeforeShot(g, input.Lead, input.Partner);
            beforeShot?.Invoke(g, input.Lead, input.Partner, probes);
            var result = g.Fire(input.Lead, input.Partner);
            if (result.Score != forecast.Score || result.Energy != forecast.Energy || result.Spent != forecast.Spent ||
                result.NextBoss != forecast.NextBoss || result.NextBoss != g.S.BossState || !result.Events.SequenceEqual(forecast.Events) ||
                !result.Board.SequenceEqual(forecast.Board) || result.Score != result.Events.Sum(e => e.Points))
                throw new InvalidOperationException($"Preview mismatch on seed {s.Seed}, shot {s.Fired}");
            study.AfterShot(g, result);
            measure?.Invoke(g, result);
            Say($"  +{result.Score}  energy {result.Energy}  cash ${s.Cash}  {s.Phase}");
        }
        return g;
    }

    internal static int Discard(Run g, Decision choice)
    {
        var s = g.S;
        if (s.Vent || s.Pile.Count == 0 || s.Points + choice.Shot.Score >= g.Round.Quota) return -1;
        var spare = Enumerable.Range(0, s.Hand.Count).Where(i => i != choice.Input.Lead && i != choice.Input.Partner).ToArray();
        if (spare.Length == 0) return -1;
        int drop = spare.MinBy(i => g.Preview(i, choice.Rack).Score);
        var next = s.Pile[0];
        return s.Used == Run.Shots - 1 || Math.Abs(next.Value) > Math.Abs(s.Hand[drop].Value) ||
               s.Hand.Where((_, i) => i != drop).Any(next.LinksWith) ? drop : -1;
    }
}
