using Circuit;
using System.Text;

namespace Works;

// A separate history, never embedded in saves or replays. Capture only settled
// actions on the attached live run. Rewiring is represented by the rack at Fire.
internal sealed class PlaytestLog
{
    readonly string path = "";
    readonly Action<string> notify = _ => { };
    readonly Action<PlaytestRun>? checkpoint;
    readonly List<PlaytestRun> records = [];
    Run? live;
    PlaytestRun? current;
    Inventory? before;
    double seconds, idle;
    bool blocked, enabled, vent;
    public int Count => records.Count;
    public bool Blocked => blocked;

    // The online recorder has its own timeline. It never opens the local log or
    // sends files previously recorded for manual export.
    public PlaytestLog(Action<PlaytestRun> checkpoint, PlaytestRun? previous = null)
    {
        this.checkpoint = checkpoint;
        if (previous != null) records.Add(previous);
        enabled = true;
    }

    public PlaytestLog(string folder, Action<string> notify)
    {
        path = Path.Combine(folder, "playtests-v1.json");
        this.notify = notify;
        if (!File.Exists(path)) return;
        try
        {
            if (new FileInfo(path).Length > PlaytestExport.MaxBytes) throw new InvalidDataException();
            records.AddRange(PlaytestExport.Decode(File.ReadAllText(path)).Runs);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // Leave an unknown version untouched. Only the explicit Clear operation can replace it.
            blocked = true;
            notify("Playtest history unreadable. Clear it to restart logging.");
        }
    }

    public void SetEnabled(bool active, Run game)
    {
        if (!active && current is { Outcome: PlaytestOutcome.Active, Partial: false } &&
            ReferenceEquals(records.LastOrDefault(), current))
            Record(current with { Partial = true });
        enabled = active;
        if (active && !blocked && ReferenceEquals(live, game)) return;
        live = null;
        current = null;
        before = null;
        if (!active) return;
        if (blocked) { notify("Clear unreadable history to enable logging."); return; }
        if (!game.Playing && !game.Shopping) return;
        Attach(game, false);
        if (records.LastOrDefault() is { Outcome: PlaytestOutcome.Active } prior && Compatible(game, prior))
            current = prior;
    }

    // Resuming the app is not abandonment. A reset, restore of an older save or
    // opt-out gap must not splice a different sequence into a complete sample.
    internal static bool Compatible(Run game, PlaytestRun prior)
    {
        var s = game.S;
        if (prior.Seed != s.Seed || prior.Mode != s.Difficulty || prior.Version != ReleaseInfo.Version ||
            prior.Legacy != Legacy(s) || prior.StartedAfter + prior.Shots.Length != s.Fired) return false;
        var last = prior.Shots.LastOrDefault();
        var decision = prior.Decisions.LastOrDefault();
        if (decision?.Fired > s.Fired || decision?.Round > s.Index + 1) return false;
        if (last == null) return decision?.Fired == s.Fired;
        if (s.Used == 0)
        {
            if (!last.Cleared || last.Round != s.Index || decision?.Round != s.Index + 1) return false;
        }
        else if (last.Round != s.Index + 1 || last.Shot != s.Used || last.Points != s.Points) return false;
        return s.Cash == last.Cash + prior.Decisions.Where(d => d.Fired == s.Fired).Sum(d => d.CashDelta);
    }

    static bool Legacy(State s) => !s.ExpandedBosses || s.OriginalOverload || s.GridStart != 0;

    void Attach(Run game, bool retry)
    {
        live = game;
        var s = game.S;
        current = new(ReleaseInfo.Version, s.Seed, s.Difficulty, PlaytestOutcome.Active,
            s.Fired != 0 || s.Vent, retry, [], [], Legacy(s), s.Fired);
        seconds = idle = 0;
        Baseline(game);
    }

    void Baseline(Run game)
    {
        vent = game.S.Vent;
        before = game.Shopping ? Inventory.Read(game.S) : null;
    }

    public void NewRun(Run game, bool retry)
    {
        if (!enabled || blocked) return;
        if (current is { Outcome: PlaytestOutcome.Active } && ReferenceEquals(records.LastOrDefault(), current))
            Record(current with { Outcome = PlaytestOutcome.Abandoned });
        Attach(game, retry);
    }

    // Active time excludes overlays, playback and loss of focus, plus idle periods
    // over a minute. Store coarse duration only. Input events themselves are discarded.
    public void Tick(double dt, bool active)
    {
        if (!active || current?.Outcome != PlaytestOutcome.Active || !double.IsFinite(dt) || dt <= 0) return;
        seconds = Math.Min(3600, seconds + Math.Min(dt, 60 - idle));
        idle = Math.Min(60, idle + dt);
    }

    public void Activity() => idle = 0;
    int Elapsed()
    {
        int elapsed = (int)Math.Round(seconds);
        seconds = idle = 0;
        return elapsed;
    }

    public void Shot(Run game, Run source, int lead, int? partner, Result result)
    {
        if (!ReferenceEquals(game, live) || current?.Outcome != PlaytestOutcome.Active) return;
        var s = game.S;
        int[] activations = new int[Engine.Slots];
        foreach (var e in result.Events)
            if (e.Kind == ActionKind.Hit) activations[e.Slot]++;
        var shot = new PlaytestShot(s.Index + 1, s.Used, source.Round.Quota, source.Round.Load, Elapsed(),
            source.S.Hand[lead], partner is int p ? source.S.Hand[p] : null, source.S.Rack, source.Energy,
            result.Spent, result.Energy, result.Bypasses, result.Hits, activations, result.Score,
            s.Points, s.Phase is Phase.Shopping or Phase.Won, source.S.Cells.Count, s.Cash);
        var outcome = s.Phase switch
        {
            Phase.Lost => PlaytestOutcome.Lost,
            Phase.Won => PlaytestOutcome.Won,
            _ => PlaytestOutcome.Active
        };
        Baseline(game);
        Record(current with { Shots = [.. current.Shots, shot], Outcome = outcome });
    }

    // Save() follows every successful shop operation, route or redraw, and many
    // uninteresting edits. Only committed changes to inventory become decisions.
    public void Observe(Run game)
    {
        if (!ReferenceEquals(game, live) || current?.Outcome != PlaytestOutcome.Active) return;
        var s = game.S;
        PlaytestDecision? d = before?.Diff(game);
        if (game.Playing && s.Vent && !vent)
            d = new(s.Index + 1, "Redraw", 0, 0, null, null, null, null, null, [], [], s.Fired);
        if (d == null) return;
        Baseline(game);
        d = d with { Seconds = Elapsed() };
        if (current.Decisions.Length < PlaytestExport.MaxDecisions)
            Record(current with { Decisions = [.. current.Decisions, d] });
        else if (!current.Partial)
            Record(current with { Partial = true });
    }

    sealed record Inventory(int Cash, int Rerolls, int Capacity, bool PressUsed, bool Draft, Mod Mods,
        int PlanCount, Cell[] Deck, Part?[] Bench)
    {
        public static Inventory Read(State s) =>
            new(s.Cash, s.Rerolls, s.Capacity, s.PressUsed, s.Draft.Length > 0, s.Mods, s.Plans.Count,
                [.. s.Cells], s.Rack.Bench.Select(c => c?.Kind).ToArray());

        public PlaytestDecision? Diff(Run game)
        {
            var s = game.S;
            // Subtract as multisets. One copy of a repeated cell may have changed.
            var removed = Deck.ToList();
            var added = s.Cells.Where(cell => !removed.Remove(cell)).ToArray();
            int delta = s.Cash - Cash;
            PlaytestDecision Decision(string action, Part? part = null, Plan? plan = null, Mod? mod = null,
                Core? core = null, int? lane = null) => new(s.Index + 1, action, 0, delta, part, plan,
                mod, core, lane, added, removed.ToArray(), s.Fired);
            if (game.Playing)
            {
                var site = game.Current;
                return Decision(game.Hardwired(site) ? "Hardwire" : "Route",
                    core: site.Site == Site.Core ? game.CoreAt(site) : null, lane: site.Lane);
            }
            if (Rerolls != s.Rerolls) return Decision("Reroll");
            if (PlanCount != s.Plans.Count) return Decision("Blueprint", plan: s.Plans[^1]);
            if (Mods != s.Mods)
            {
                var kit = s.Mods & ~Mods;
                return Decision("Install", Kits.All[kit].Part, mod: kit);
            }
            if (Capacity != s.Capacity) return Decision("Expand");
            for (int i = 0; i < Bench.Length; i++)
                if (s.Rack.Bench[i]?.Kind != Bench[i])
                    return s.Rack.Bench[i] is Chip part ? Decision("Buy", part.Kind) : Decision("Sell", Bench[i]);
            if (PressUsed != s.PressUsed)
                return Decision((added.Length, removed.Count) switch
                {
                    (0, _) => "PressTrim", (2, _) => "PressSplit", (_, 2) => "PressFuse",
                    (_, 0) => "PressRare", _ => added[0].Etch == Etch.Jumper ? "PressJumper" : "PressBuffer"
                });
            if (Draft && s.Draft.Length == 0) return Decision(delta == 0 ? "Splice" : removed.Count > 0 ? "Replace" : "Draft");
            if (removed.Count > 0) return Decision(added.Length == 0 ? "Trim" :
                removed[0].Trait == added[0].Trait ? "Boost" : "Charge");
            return added.Length > 0 ? Decision("Clone") : null;
        }
    }

    void Record(PlaytestRun next)
    {
        if (current != null && ReferenceEquals(records.LastOrDefault(), current)) records[^1] = next;
        else records.Add(next);
        current = next;
        if (records.Count > PlaytestExport.MaxRuns) records.RemoveAt(0);
        if (checkpoint != null)
        {
            checkpoint(next);
            return;
        }
        try
        {
            // Bound both disk and import costs, even with unusually long shop sessions.
            string json = Serialize();
            while (records.Count > 1 && Encoding.UTF8.GetByteCount(json) > PlaytestExport.MaxBytes)
            {
                records.RemoveAt(0);
                json = Serialize();
            }
            Saves.WriteEncoded(json, path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            notify("Could not save playtest history. Still recording this session.");
        }
    }

    string Serialize() => new PlaytestExport(PlaytestExport.Current, [.. records]).Encode();

    public string? Export()
    {
        if (records.Count == 0) { notify("No playtest history to export."); return null; }
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(path)!, "exports"));
            string name = $"playtests-{DateTime.Now:yyyyMMdd-HHmmss-fffffff}.json";
            string output = Path.Combine(folder.FullName, name);
            Saves.WriteEncoded(Serialize(), output);
            notify($"Saved exports/{name}. Use Open Folder to find it.");
            return output;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            notify("Playtest export failed. Check the user data folder.");
            return null;
        }
    }

    public void Clear(Run game)
    {
        try
        {
            File.Delete(path);
            records.Clear();
            blocked = false;
            current = null;
            live = null;
            SetEnabled(enabled, game);
            notify("Local history cleared. Exported files kept.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            notify("Could not clear history. Check the user data folder.");
        }
    }
}
