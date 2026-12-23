namespace Circuit;

public sealed partial class Run
{
    public PowerGrid Grid { get; }
    public Station Current => Grid.At(S.Index, S.Path[S.Index])!;
    public IEnumerable<Station> NextSites => Grid.Exits(Current);
    public Core Cores => Installed(3) | Installed(6);
    private Core Installed(int index) => index >= S.GridStart && index < S.Path.Count ?
        Grid.At(index, S.Path[index])!.Core : Core.None;

    public Round RoundAt(Station site)
    {
        if (site.Round.Order != Order.Risk || S.Cells.Any(c => c.Trait == Trait.Inverse)) return site.Round;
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

    public bool FreePart => Current.Site == Site.Foundry || (Current.Site == Site.Archive && S.Plans.Count == Catalog.Prints.Count);
    public int Price(Offer stock) => S.Credits > 0 &&
        ((FreePart && stock.Part != null) ||
         (Current.Site == Site.Archive && stock.Plan != null)) ? 0 : stock.Price;
    public int Price(Service service) =>
        S.Credits > 0 && Current.Site == Site.Reclaimer && service is Service.Trim or Service.Boost ?
            0 : Shop.Cost(service, S.Capacity);

    public bool BypassLimiter(bool linked) =>
        Round.Load == TestLoad.Limiter && S.Used > 0 && (S.Stabilized || S.LastLinked != linked);

    public string BossStatus(bool linked) => Round.Load switch
    {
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
