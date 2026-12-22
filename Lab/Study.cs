using Circuit;

// End-to-end cohorts share the legal action loop and shop stream. Measurements
// count separate stock rolls, successful transactions and subsequent hits.
internal sealed class Study
{
    public static readonly string[] Policies = ["rookie", "standard", "deep", "adaptive", "stock", "draft", "specialist", "cut", "skip", "simple"];
    public int Depth { get; }
    readonly string policy;
    readonly int force;
    readonly bool omit;
    public Study(string name)
    {
        policy = name;
        force = name.StartsWith("take") || name.StartsWith("pass") ? int.Parse(name[4..]) : -1;
        omit = name.StartsWith("pass");
        if (!Policies.Contains(name) && (force < 0 || force > 4)) throw new ArgumentException("Study policies: " + string.Join(", ", Policies) + ", take0..4 or pass0..4");
        Depth = name switch { "rookie" or "stock" or "simple" => 18, "deep" => 210, _ => 70 };
    }

    sealed class Stage
    {
        public List<double> First = [], Total = [];
        public int Cleared, Single;
        public int[] Traits = new int[6];
        public int Pairs;
    }
    sealed class Record
    {
        public int Seen, Buys, Owners, Active, OwnersWon;
    }
    sealed class Group
    {
        public int Count, Third, Wins, Size, Pairs;
        public int[] Traits = new int[6];
    }
    readonly Stage[] stages = Run.Rounds.Select(_ => new Stage()).ToArray();
    readonly Dictionary<string, Record> offers = [];
    readonly Dictionary<string, Group> groups = [];
    readonly HashSet<string> owned = [], activated = [];
    readonly List<long> peaks = [];
    readonly int[] played = new int[6], services = new int[5];
    int splices;
    int shots, low, linked, shops, drafts, swaps, lateShots, lateLower, lateLinked, lateRewire, redraws;
    int solo, multi, inverse, late, charged, live;
    bool sparse, recovered, behind;
    string first = "";
    Layout? prior;

    public void Begin()
    {
        owned.Clear(); activated.Clear();
        sparse = recovered = behind = false;
        first = "";
        solo = multi = inverse = late = charged = live = 0;
        prior = null;
    }
    static string Key(Offer o) => o.Part?.ToString() ?? o.Plan?.ToString() ?? "Cell";

    public void Stock(Run g)
    {
        if (g.S.Rerolls == 0) shops++;
        foreach (var o in g.S.Stock.OfType<Offer>())
        {
            string key = Key(o);
            if (!offers.TryGetValue(key, out var row)) offers[key] = row = new();
            row.Seen++;
        }
        if (g.S.Index == 0 && g.S.Rerolls == 0)
        {
            sparse = !g.S.Stock.OfType<Offer>().Any(o => o.Part is Part.Gain or Part.Gate or Part.Dice or Part.Turbine || o.Plan == Plan.Echo);
            if (force >= 0) first = Key(g.S.Stock[force]!);
        }
    }
    public void Bought(Offer o)
    {
        offers[Key(o)].Buys++;
        if (o.Cell != null) drafts++;
        else owned.Add(Key(o));
    }
    public void Service(Service s) => services[(int)s]++;
    public bool Skip(Run g, int index) => omit && g.S.Index == 0 && g.S.Rerolls == 0 && index == force;

    public int? Priority(Run g, Offer o)
    {
        if (policy == "stock") return 1;
        if (policy == "specialist" && o.Part is Part.Bus or Part.Tap or Part.Fuse) return 15;
        if (policy != "adaptive") return null;
        var s = g.S;
        bool Has(Part part) => s.Rack.Board.Concat(s.Rack.Bench).Any(c => c?.Kind == part);
        bool Many(Trait t) => s.Cells.Count(c => c.Trait == t) >= 2;
        return (o.Part, o.Plan) switch
        {
            (Part.Rectifier, _) when Many(Trait.Inverse) => 12,
            (Part.Turbine, _) when Many(Trait.Charged) => 12,
            (Part.Relay, _) when Many(Trait.Twin) => 11,
            (Part.Bus, _) when Many(Trait.Twin) && !Has(Part.Bus) => 10,
            (Part.Tap, _) when s.Rack.Board.Count(c => c != null) >= 3 && !Has(Part.Tap) => 7,
            (Part.Fuse, _) when s.Plans.Contains(Plan.Salvage) || Many(Trait.Live) => 10,
            (_, Plan.Salvage) when Has(Part.Fuse) => 10,
            (_, Plan.Polarity) when Many(Trait.Inverse) => 10,
            (_, Plan.Chorus) when Many(Trait.Twin) => 10,
            _ => null
        };
    }

    // Prefer cells the current machine can process, with a second term for
    // link opportunities. The player can inspect these same characteristics.
    int Potential(Run g, Cell c)
    {
        var all = g.S.Rack.Board.Concat(g.S.Rack.Bench).OfType<Chip>().Select(p => p.Kind).ToArray();
        bool Has(Part p) => all.Contains(p);
        int v = Math.Abs(c.Value);
        return v + (c.Trait switch
        {
            Trait.Charged => Has(Part.Turbine) ? 11 : 5,
            Trait.Live => Has(Part.Fuse) ? 11 : 5,
            Trait.Twin => Has(Part.Relay) || Has(Part.Bus) ? 10 : 2,
            Trait.Inverse => Has(Part.Rectifier) || g.S.Plans.Contains(Plan.Polarity) || (g.Cores & Core.Mirror) != 0 ? 14 : -8,
            Trait.Gold => 4,
            _ => 0
        }) + (Has(Part.Lens) && v < 10 ? 4 : 0);
    }
    int Weakest(Run g) => Enumerable.Range(0, g.S.Cells.Count).MinBy(i => Potential(g, g.S.Cells[i]) + 2 * Deck.Links(g.S.Cells, g.S.Cells[i], i));
    bool Draft(Run g)
    {
        var s = g.S;
        if (s.Stock[5] is not Offer draft) return false;
        int pick = Enumerable.Range(0, s.Draft.Length).MaxBy(i => Potential(g, s.Draft[i]) + 2 * Deck.Links(s.Cells, s.Draft[i]));
        int drop = Weakest(g);
        if (!g.DraftCell(pick, drop)) return false;
        Bought(draft); swaps++; return true;
    }
    public int Purchase(Run g)
    {
        var s = g.S;
        if (s.SpliceReady && policy is not ("skip" or "simple"))
        {
            int pick = Enumerable.Range(0, s.Draft.Length).MaxBy(i => Potential(g, s.Draft[i]) + 2 * Deck.Links(s.Cells, s.Draft[i]));
            int slot = Enumerable.Range(0, s.Cells.Count).Where(i => s.Cells[i].Trait != s.Draft[pick].Trait)
                .OrderByDescending(i => 2 * Math.Abs(s.Cells[i].Value) - Potential(g, s.Cells[i])).FirstOrDefault(-1);
            if (slot >= 0 && g.Splice(pick, slot)) splices++;
        }
        if (force >= 0 && !omit && s.Index == 0)
        {
            var offer = s.Stock[force]!;
            if (!g.Buy(force)) throw new Exception(g.Error);
            Bought(offer);
            return 1;
        }
        if (policy == "cut" && s.Cells.Count > 6 && s.Cash >= 7 && g.ServiceCell(Circuit.Service.Trim, Weakest(g)))
        {
            Service(Circuit.Service.Trim); return 1;
        }
        if (policy == "draft" || policy == "adaptive" && s.Cash >= 8 && s.Draft.Any(c => Potential(g, c) >= 14))
            return Draft(g) ? 1 : 0;
        return 0;
    }
    public void Leave(Run g)
    {
        if (g.S.Index == 0 && g.S.Used == 3) recovered = true;
    }
    public void Consider(Run g, ref int lead, ref int? partner)
    {
        if (policy != "adaptive" || g.S.Vent || g.S.Pile.Count == 0 || g.S.Hand.Count < 3) return;
        var s = g.S;
        var result = g.Preview(lead, partner: partner);
        if (s.Points + result.Score >= g.Round.Quota) return;
        int keep = lead, other = partner ?? -1;
        int drop = Enumerable.Range(0, s.Hand.Count).Where(i => i != keep && i != other).MinBy(i => g.Preview(i).Score);
        if (!g.Discard(drop)) return;
        redraws++;
        for (int i = 0; i < s.Hand.Count; i++)
            for (int j = -1; j < s.Hand.Count; j++)
            {
                if (j >= 0 && !g.CanLink(i, j)) continue;
                int? k = j < 0 ? null : j;
                var r = g.Preview(i, partner: k);
                if (r.Score > result.Score) (lead, partner, result) = (i, k, r);
            }
    }
    public void BeforeShot(Run g, int lead, int? partner)
    {
        var s = g.S;
        shots++;
        bool lower = Math.Abs(s.Hand[lead].Value) < s.Hand.Max(c => Math.Abs(c.Value));
        if (lower) low++;
        if (partner != null) linked++;
        if (s.Used == 0)
        {
            foreach (var c in s.Cells) stages[s.Index].Traits[(int)c.Trait]++;
            stages[s.Index].Pairs += Deck.Pairs(s.Cells);
        }
        if (s.Index >= 6)
        {
            lateShots++;
            if (lower) lateLower++;
            if (partner != null) lateLinked++;
            if (prior != null && !prior.Board.SequenceEqual(s.Rack.Board)) lateRewire++;
        }
        foreach (int i in partner is int j ? new[] { lead, j } : new[] { lead })
        {
            var t = s.Hand[i].Trait; played[(int)t]++;
            if (s.Index < 3) continue;
            if (t == Trait.Inverse) inverse++;
            if (t == Trait.Charged) charged++;
            if (t == Trait.Live) live++;
        }
    }
    public void AfterShot(Run g, Result r)
    {
        prior = g.S.Rack;
        var s = g.S;
        var stage = stages[s.Index];
        if (s.Index >= 3) { late++; if (r.Outputs == 1) solo++; else multi++; }
        foreach (var e in r.Events)
        {
            if (e.Kind == ActionKind.Hit && owned.Contains(e.Part!.Value.ToString())) activated.Add(e.Part.Value.ToString());
            if (e.Plan is Plan p) activated.Add(p.ToString());
        }
        if (s.Carry > 0 && g.Playing) activated.Add(nameof(Plan.Flywheel));
        if (s.Index == 1 && s.Used == 1 && r.Score * 3 < g.Round.Quota) behind = true;
        if (s.Used == 1) stage.First.Add((double)r.Score / g.Round.Quota);
        if (g.Playing) return;
        stage.Total.Add((double)s.Points / g.Round.Quota);
        if (s.Phase == Phase.Lost) return;
        stage.Cleared++;
        if (s.Used == 1) stage.Single++;
    }
    public void End(Run g)
    {
        var s = g.S;
        bool won = s.Phase == Phase.Won;
        void Add(string key)
        {
            if (!groups.TryGetValue(key, out var row)) groups[key] = row = new();
            row.Count++;
            if (s.Index >= 3) row.Third++;
            if (won) row.Wins++;
            row.Size += s.Cells.Count; row.Pairs += Deck.Pairs(s.Cells);
            foreach (var c in s.Cells) row.Traits[(int)c.Trait]++;
        }
        foreach (var key in owned)
        {
            var row = offers[key];
            row.Owners++;
            if (won) row.OwnersWon++;
            if (activated.Contains(key)) row.Active++;
        }
        peaks.Add(s.Best);
        Add(won ? "won" : "lost");
        Add(sparse ? "weak" : "strong");
        if (first != "") Add(first);
        if (recovered) Add("used3");
        if (behind) Add("behind");
        if (late >= 3)
        {
            Add(multi * 2 >= late ? "branch" : "single");
            if (live * 3 >= late) Add("live");
            if (charged * 3 >= late) Add("charged");
            if (inverse * 3 >= late) Add("inverse");
            if (s.Cells.Count <= 7) Add("thin");
        }
    }
    public void Report(uint start)
    {
        int n = peaks.Count;
        static string Quantiles(IEnumerable<double> data)
        {
            var a = data.Order().ToArray();
            return a.Length == 0 ? "-" : string.Join("/", new[] { 1, 5, 9 }.Select(p => a[a.Length * p / 10].ToString("0.00")));
        }
        string Join(IEnumerable<int> a) => string.Join("/", a);
        Console.WriteLine($"{policy} {start}+{n} clear={Join(stages.Select(r => r.Cleared))} peak={Quantiles(peaks.Select(x => (double)x))} shots={shots} lower={low} links={linked} redraws={redraws} late={lateShots}/{lateLower}/{lateLinked}/{lateRewire} shops={shops} splices={splices} drafts={drafts} swaps={swaps} services={Join(services)} played={Join(played)}");
        if (force < 0)
        {
            foreach (var r in stages) Console.WriteLine($" R{Array.IndexOf(stages, r) + 1} n={r.Total.Count} fail={r.Total.Count - r.Cleared} one={r.Single} first={Quantiles(r.First)} total={Quantiles(r.Total)} traits={Join(r.Traits)} pairs={r.Pairs}");
            foreach (var (k, r) in offers.OrderBy(k => k.Key)) Console.WriteLine($" {k} stock={r.Seen} buys={r.Buys} owners={r.Owners} hit={r.Active} won={r.OwnersWon}");
        }
        foreach (var (k, r) in groups.OrderBy(k => k.Key))
            Console.WriteLine($" {k} runs={r.Count} brownout={r.Third} won={r.Wins} cells={r.Size} traits={Join(r.Traits)} pairs={r.Pairs}");
    }
}
