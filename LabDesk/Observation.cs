using Circuit;

namespace LabDesk;

internal readonly record struct ShotTime(float At, float Launch);

// Hand indices and socket positions refer to the instant before Fire. Number,
// Round and Shot are one-based. Points, Total, Cash and Phase are settled.
internal sealed record ShotFrame(
    string Bot, uint Seed, Difficulty Mode, int Number, int Round, int Shot,
    string Station, TestLoad Load, string Rule, string Status, string Order, bool OrderFilled,
    int Quota, long PointsBefore, long Points, long Total, int CashBefore, int Cash, Phase Phase,
    int EnergyBefore, BossState BossBefore, int? HotSlot, int DeckSize, int Lead, int? Partner,
    Cell[] Hand, Layout Rack, string[] Plans, string[] Cores, string[] Mods,
    string[] Decisions, int? Probes, Result Result)
{
    readonly Works.ShotTimeline timeline = new(Result, EnergyBefore);
    public float Duration => timeline.Duration;
    public IEnumerable<ShotTime> Timing => timeline.Cues.Select(c => new ShotTime(c.At, c.Launch));
}

internal static class Observation
{
    internal static readonly string[] Bots = [.. Pressure.Profiles, "evolved", "contextual", "reinforced"];

    // Use the exact parents embedded in the published route model, just as the
    // CLI does for a paired study. Every run has its own mutable Study.
    static readonly Lazy<ReinforcedModel> Model = new(() =>
        ReinforcedModel.Load(Path.Combine(AppContext.BaseDirectory, "Models", "reinforced.json")));

    internal static Study CreateStudy(string bot, Weights? champion = null)
    {
        if (bot == "champion")
        {
            ArgumentNullException.ThrowIfNull(champion);
            champion.Validate();
            return new Study("evolved", champion: champion);
        }
        if (!Bots.Contains(bot)) throw new ArgumentException("Unknown Lab bot.", nameof(bot));
        return bot is "reinforced" or "contextual" or "evolved"
            ? new Study(bot, reinforced: Model.Value) : new Study(bot);
    }

    sealed record Selection(int Lead, int? Partner, int? Probes, Cell[] Hand, Layout Rack,
        int Energy, int Cash, long Points, BossState Boss, int? HotSlot, string Status);

    internal static Run Play(uint seed, Difficulty mode, string bot, Action<ShotFrame> emit, CancellationToken token,
        Weights? champion = null)
    {
        token.ThrowIfCancellationRequested();
        var study = CreateStudy(bot, champion);
        study.Begin();
        var game = new Run(seed, mode);
        var decisions = new List<string>();
        Selection before = null!;
        Inventory? stock = null;
        var prior = game.S.Rack;
        bool redrawn = false;

        void AfterShopping(Run g)
        {
            token.ThrowIfCancellationRequested();
            stock!.Changes(g.S, decisions);
        }

        void BeforeShot(Run g, int lead, int? partner, int? probes)
        {
            token.ThrowIfCancellationRequested();
            var s = g.S;
            if (s.Used == 0)
            {
                redrawn = false;
                decisions.Add($"Route to {g.Current.Name}");
            }
            if (s.Vent && !redrawn) decisions.Add("Redraw one cell");
            redrawn = s.Vent;
            if (prior.Track != s.Rack.Track) decisions.Add($"Switch inlet to {(s.Rack.Track == 0 ? "A" : "B")}");
            static (Part?, bool?, int?) Socket(Chip? c) => (c?.Kind, c?.Cross, c?.JitterId);
            int edits = prior.Board.Zip(s.Rack.Board).Count(pair => Socket(pair.First) != Socket(pair.Second));
            if (edits > 0) decisions.Add(edits == 1 ? "Change one socket" : $"Change {edits} sockets");
            before = new(lead, partner, probes, [.. s.Hand], new([.. s.Rack.Board], [.. s.Rack.Bench], s.Rack.Track),
                g.Energy, s.Cash, s.Points, s.BossState, s.HotSlot, g.BossStatus(partner.HasValue));
        }

        void Settled(Run g, Result result)
        {
            token.ThrowIfCancellationRequested();
            var s = g.S;
            // Chip records are immutable, but the result board is also the
            // active rack and the event list is mutable. Keep observers isolated.
            var copy = result with { Board = [.. result.Board], Events = [.. result.Events] };
            emit(new(bot, seed, mode, s.Fired, s.Index + 1, s.Used,
                g.Current.Name, g.Round.Load, g.Current.Rule, before.Status, g.Round.Request, s.Filled,
                g.Round.Quota, before.Points, s.Points, s.Total, before.Cash, s.Cash, s.Phase,
                before.Energy, before.Boss, before.HotSlot, s.Cells.Count, before.Lead, before.Partner,
                before.Hand, before.Rack, s.Plans.Select(p => Catalog.Prints[p].Name).ToArray(),
                Enum.GetValues<Core>().Where(c => (g.Cores & c) != 0).Select(c => c.Title()).ToArray(),
                Kits.All.Where(p => (s.Mods & p.Key) != 0).Select(p => p.Value.Name).ToArray(),
                [.. decisions], before.Probes, copy));
            token.ThrowIfCancellationRequested();
            decisions.Clear();
            prior = s.Rack;
            if (g.Shopping) stock = Inventory.Read(s);
        }

        return Simulation.Play(seed, "bench", false, Settled, study, game, BeforeShot, AfterShopping);
    }

    // Both policy families can alter a deck several times per visit. Show the
    // net inventory changes rather than treating every offer as a purchase.
    sealed record Inventory(Part[] Parts, Plan[] Plans, Cell[] Cells, int Capacity)
    {
        public static Inventory Read(State s) => new(
            s.Rack.Board.Concat(s.Rack.Bench).OfType<Chip>().Select(c => c.Kind).ToArray(),
            [.. s.Plans], [.. s.Cells], s.Capacity);

        static IEnumerable<T> Added<T>(T[] first, T[] second)
        {
            var remaining = first.ToList();
            foreach (var item in second)
                if (!remaining.Remove(item)) yield return item;
        }

        public void Changes(State s, List<string> notes)
        {
            var next = Read(s);
            if (s.Rerolls > 0) notes.Add($"Reroll ×{s.Rerolls}");
            foreach (var part in Added(Parts, next.Parts)) notes.Add("Acquire " + Catalog.Parts[part].Name);
            foreach (var plan in next.Plans.Except(Plans)) notes.Add("Install " + Catalog.Prints[plan].Name);
            if (Capacity != next.Capacity) notes.Add($"Power {Capacity} → {next.Capacity}E");
            static string Name(Cell c) => $"{c.Trait} {c.Value}";
            foreach (var cell in Added(next.Cells, Cells)) notes.Add("Deck − " + Name(cell));
            foreach (var cell in Added(Cells, next.Cells)) notes.Add("Deck + " + Name(cell));
        }
    }
}
