namespace Circuit;

public sealed partial class Run
{
    public PowerGrid Grid { get; }
    public Station Current => Grid.At(S.Index, S.Path[S.Index])!;
    public IEnumerable<Station> NextSites => Grid.Exits(Current);
    public Core Cores => Installed(3) | Installed(6);
    private Core Installed(int index) => index >= S.GridStart && index < S.Path.Count ?
        Grid.At(index, S.Path[index])!.Core : Core.None;

    public Payout Reward => new(5, Shots - S.Used, S.Filled ? 2 : 0, Current.Site == Site.Overload ? PowerGrid.ContractBonus : 0);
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
        Round.Load == TestLoad.Limiter && S.Used > 0 && S.LastLinked != linked;

    public string BossStatus(bool linked) => Round.Load switch
    {
        TestLoad.Sag => S.FullPower ? "Full power restored. End at 0E to keep it." : "−2E. End at 0E for full power next shot.",
        TestLoad.Friction when S.HotSlot is int slot =>
            $"{(slot % 2 == 0 ? "A" : "B")}{slot / 2 + 1} costs +2E once. Repeat hits cost +1E.",
        TestLoad.Friction => "Repeat hits +1E. First active socket heats up.",
        TestLoad.Limiter when BypassLimiter(linked) => "Feed switched. Full output this shot.",
        TestLoad.Limiter when S.Used > 0 => "Half above 70. " + (S.LastLinked ? "Fire one cell to bypass." : "Link a pair to bypass."),
        TestLoad.Limiter => "Half above 70. Switch feed next shot to bypass.",
        _ => ""
    };
}
