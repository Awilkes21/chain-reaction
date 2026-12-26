namespace Circuit;

public sealed partial class Run
{
    public PowerGrid Grid { get; }
    public Station Current => Grid.At(S.Index, S.Path[S.Index])!;
    public bool Hardwired(Station station) => (S.Hardwired & station.Core) != 0;
    public Core CoreAt(Station station) => Hardwired(station) ? station.Core.Alternate() : station.Core;
    public IEnumerable<Station> NextSites => Grid.Exits(Current, Hardwired(Current));
    public Station DefaultExit => Grid.DefaultExit(Current, Hardwired(Current));
    public bool CanEnter(Station site) => Shopping && PowerGrid.Connects(Current, site, Hardwired(Current));
    public Core Cores => Installed(3) | Installed(6);
    private Core Installed(int index) => index >= S.GridStart && index < S.Path.Count ?
        CoreAt(Grid.At(index, S.Path[index])!) : Core.None;

    public Round RoundAt(Station site, bool hardwire = false)
    {
        if (hardwire && site.Core == Core.Mirror && PolarizerTarget >= 0) return site.Round;
        if (site.Round.Order != Order.Risk || S.Cells.Any(c => c.Has(Trait.Inverse))) return site.Round;
        bool mixed = S.Cells.Any(a => S.Cells.Any(b => a.Trait != b.Trait && a.LinksWith(b)));
        return site.Round with { Order = mixed ? Order.Mixed : Order.Spare };
    }

    private bool MeetsOrder(Result shot, int lead, int? partner) =>
        Round.Filled(shot, S.Hand[lead], partner is int i ? S.Hand[i] : null);
    private Payout PayoutFor(int used, bool filled) =>
        new(Schedules.BasePay(S.Difficulty, S.Index), Shots - used, filled ? 2 : 0, Current.Site == Site.Overload ? PowerGrid.ContractBonus : 0);
    public Payout Reward => PayoutFor(S.Used, S.Filled);
    public Payout ForecastPayout(Result shot, int lead, int? partner = null) =>
        Playing && S.Points + shot.Score >= Round.Quota ? PayoutFor(S.Used + 1, S.Filled || MeetsOrder(shot, lead, partner)) : default;
    public int SpeedEarnings => (S.Index + (S.Phase is Phase.Shopping or Phase.Won ? 1 : 0)) * Shots -
        (S.Fired - (S.Phase is Phase.Playing or Phase.Lost ? S.Used : 0));

    private int MaxCredits => S.Index < S.GridStart ? 0 : Current.Site switch
    {
        Site.Reclaimer => 2,
        Site.Foundry or Site.Archive => 1,
        _ => 0
    };

    private bool AwardsPart(Site site) => site == Site.Foundry || (site == Site.Archive && S.Plans.Count == Catalog.Prints.Count);
    public bool FreePart => AwardsPart(Current.Site);

    // Only reveal eligible stock from the very next job. A Fuse may burn
    // before the clear, changing the part that accompanies Salvage.
    public IEnumerable<Offer> ServicePreview(Station site)
    {
        if (!CanEnter(site) || site.Site is not (Site.Archive or Site.Foundry)) return [];
        var seed = Stream(3, 0, 1);
        bool parts = AwardsPart(site.Site);
        var stock = Shop.Draw(seed, S.Plans).OfType<Offer>();
        if (parts && S.Rack.Board.Concat(S.Rack.Bench).Any(c => c?.Kind == Part.Fuse))
            stock = stock.Intersect(Shop.Draw(seed, S.Plans, hasFuse: true).OfType<Offer>());
        return stock.Where(o => parts ? o.Part != null : o.Plan != null);
    }
    public int Price(Offer stock) => S.Credits > 0 &&
        ((FreePart && stock.Part != null) ||
         (Current.Site == Site.Archive && stock.Plan != null)) ? 0 : stock.Price;
    public int Price(Service service) =>
        S.Credits > 0 && Current.Site == Site.Reclaimer && service is Service.Trim or Service.Boost ?
            0 : Shop.Cost(service, S.Capacity);

    public bool BypassLimiter(bool linked) =>
        Round.Load == TestLoad.Limiter && S.Used > 0 && (S.Stabilized || S.LastLinked != linked);

    // The next stage starts in the shop after a boss, before the player picks a core.
    public Station StageBoss => Grid.At(Math.Min(8, (S.Index + (Shopping ? 1 : 0)) / 3 * 3 + 2), 1)!;

    public string BossStatus(bool linked) => Round.Load switch
    {
        TestLoad.Breaker when S.Rack.Board.Concat(S.Rack.Bench).FirstOrDefault(c => c?.Tripped == true) is Chip off =>
            $"{Catalog.Parts[off.Kind].Name} offline this shot. Signals pass straight through.",
        TestLoad.Breaker => "Most hits trips a part for one shot. First hit wins ties.",
        TestLoad.Backpressure => $"Budget {S.BossState.SafeSpend()}E on parts. −10% per extra E, up to −40%.",
        TestLoad.PhaseShift => $"Outlet {(S.Used == 1 ? "A" : "B")} pays 125%. Other pays 60%. Flips each shot.",
        TestLoad.Tax when S.BossState.Bank > 0 => $"Bank {S.BossState.Bank:N0}. Score from inlet {(S.BossState.Inlet == 0 ? "B" : "A")} to collect.",
        TestLoad.Tax => S.Used == 2 ? "Final shot pays in full." : "40% held. Switch inlet next shot to collect.",
        TestLoad.Resonance when S.BossState.LastTrait is Trait trait => $"Last lead {trait}. Change for 125%. Repeat for 60%.",
        TestLoad.Resonance => "Open with a special lead. Plain earns 60%.",
        TestLoad.Inspector => S.BossState.Tracks switch
        {
            1 => "A stamped. Score on B to lift the cap.",
            2 => "B stamped. Score on A to lift the cap.",
            3 => "Both outlets stamped. No cap.",
            _ => "Score on both outlets to pass 60% of quota."
        },
        TestLoad.Sag => S.FullPower ? "Full power restored. End at 0E to keep it." : "−2E. End at 0E for full power next shot.",
        TestLoad.Thermal => "Used parts cost +1E on later shots.",
        TestLoad.Switchback => S.LastSingleOutput ? "Need 2+ outputs. One earns 2/3." : "Need one output. 2+ earn 2/3.",
        TestLoad.Friction when S.HotSlot is int slot =>
            $"{(slot % 2 == 0 ? "A" : "B")}{slot / 2 + 1} costs +2E once. Repeat hits cost +1E.",
        TestLoad.Friction => "Repeat hits +1E. First active socket heats up.",
        TestLoad.Limiter when S.Stabilized => "5E reserve. Full output this shot.",
        TestLoad.Limiter when BypassLimiter(linked) => "Feed switched. Full output this shot.",
        TestLoad.Limiter when S.Used > 0 => "Half above 70. " + (S.LastLinked ? "Fire one cell to bypass." : "Link a pair to bypass."),
        TestLoad.Limiter => "Half above 70. Switch feed or bank 5E on one output.",
        _ => ""
    };
}
