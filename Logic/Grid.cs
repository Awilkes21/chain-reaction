namespace Circuit;

[Flags]
public enum Core
{
    None = 0, ThinFilm = 1, Coupler = 2, Mirror = 4, Crossover = 8, Flyback = 16, WarmStart = 32,
    Tandem = 64, Latch = 128, Polarizer = 256, Bridge = 512, Exciter = 1024, Cascade = 2048
}
public enum Site { Intake, Reclaimer, Foundry, Archive, Overload, Core, Boss }

public sealed record Station(int Index, int Lane, Site Site, Core Core = Core.None)
{
    public int Id => Index * 3 + Lane;
    public int BaseQuota { get; init; } = Run.Rounds[Index].Quota;
    public bool Inspected => Index is 6 or 7;
    public Round Round { get; init; } = Site == Site.Overload
        ? OverloadRound(Index, Index == 1 ? 20 : 30) : Run.Rounds[Index];

    internal static Round OverloadRound(int index, int percent) => Run.Rounds[index] with
    { Quota = (Run.Rounds[index].Quota * (100 + percent) + 99) / 100 };
    public int Premium => Site == Site.Overload ? (Round.Quota - BaseQuota) * 100 / BaseQuota : 0;
    public string Name => Site switch
    {
        Site.Core => Core.Title(),
        Site.Boss => Round.Load.Title(),
        _ => Site.ToString()
    };
    public string Rule => Site switch
    {
        Site.Intake => "Commission your machine and clear the first quota to open the supply counter.",
        Site.Reclaimer => "Clear to get two free workshop actions. Remove cells or boost their value. Keep at least five.",
        Site.Foundry => "Clear to take your first machine part free in the next shop.",
        Site.Archive => "Clear to take a free blueprint in the next shop. If you own them all, take a free part.",
        Site.Overload => $"Quota rises {Premium}%. Clear for an extra ${PowerGrid.ContractBonus} on top of your normal payout.",
        Site.Core => Core.Description(),
        Site.Boss => Round.Load.Describe(),
        _ => throw new ArgumentOutOfRangeException()
    };
}

public static class CoreInfo
{
    // Each station has two mutually exclusive circuits, six bits apart.
    public const Core Standard = Core.ThinFilm | Core.Coupler | Core.Mirror | Core.Crossover | Core.Flyback | Core.WarmStart;
    private const int Offset = 6;
    private const Core Alternatives = (Core)((int)Standard << Offset);
    public static Core Alternate(this Core c) => (c & ~Standard) == 0
        ? (Core)((int)c << Offset) : throw new ArgumentOutOfRangeException(nameof(c));

    public static bool Valid(Core cores) => (cores & ~(Standard | Alternatives)) == 0 &&
        (cores & (cores & Standard).Alternate()) == 0;

    public static string Title(this Core c) => c switch
    {
        Core.ThinFilm => "Thin film",
        Core.WarmStart => "Warm start",
        _ => c.ToString()
    };
    public static string Description(this Core c) => c switch
    {
        Core.ThinFilm => "Single-cell shots gain 1 energy per cell below 10 in your deck, up to 4. Trim for a lean, high-power line.",
        Core.Coupler => "All links are free. Refill both spent cells if your draw pile has enough cells.",
        Core.Mirror => "Using an Inverse cell also sends a positive copy at twice the input magnitude down the other track.",
        Core.Crossover => "The first working cross-wired part adds 5 and turns the original signal into a copy. Try Relay or Return Path.",
        Core.Flyback => "Once per shot, supply the exact energy a part needs when it would otherwise run dry.",
        Core.WarmStart => "Each hit adds 3 more if the part worked on a previous shot this round. Memory follows the part when you move it.",
        Core.Tandem => "A single cell of magnitude 1–5 launches a full copy behind the original on the same track. Try Relay or Bus.",
        Core.Latch => "Link to keep the lead cell and draw for the partner. Normal fees apply. Return path keeps the partner instead.",
        Core.Polarizer => "On install, turn the largest Plain cell Inverse. A negative lead launches the whole input at positive ×3.",
        Core.Bridge => "The first working crossed part each shot also sends half its result straight ahead. Both tracks stay live.",
        Core.Exciter => "The first Dynamo to fire each shot supplies 6E and leaves the signal intact. Put it before Turbine or Gain.",
        Core.Cascade => "Once per shot, the first socket hit twice doubles its second result before Live. Try two arrivals or Echo.",
        _ => throw new ArgumentOutOfRangeException(nameof(c))
    };
}

// Columns follow production rounds. Only adjacent traces conduct. A split before a
// service column commits the player to two of three destinations until the boss.
public sealed class PowerGrid
{
    private readonly Station?[] sites = new Station?[Run.Rounds.Length * 3];
    public IEnumerable<Station> Stations => sites.OfType<Station>();
    public Station? Find(int id) => (uint)id < sites.Length ? sites[id] : null;
    public Station? At(int index, int lane) => lane is >= 0 and < 3 ? Find(index * 3 + lane) : null;

    public const int ContractBonus = 8;
    private static readonly int[] OldQuotas = [65, 120, 150, 235, 340, 470, 660, 900, 1150];

    // Order is part of the seeded ruleset. Each roster uses one independent draw per stage.
    private static readonly TestLoad[] Middle = [TestLoad.Breaker, TestLoad.Friction, TestLoad.Backpressure, TestLoad.Thermal, TestLoad.PhaseShift];
    private static readonly TestLoad[] Final = [TestLoad.Tax, TestLoad.Limiter, TestLoad.Resonance, TestLoad.Switchback, TestLoad.Inspector];

    public PowerGrid(uint seed, int legacyCount = 0, bool originalOverload = false, Difficulty difficulty = Difficulty.Classic,
        bool expandedBosses = true)
    {
        if (!Enum.IsDefined(difficulty)) throw new ArgumentOutOfRangeException(nameof(difficulty));
        var dice = new Dice(seed ^ 0xe1ec7a13u);
        // Boss draws must not perturb any other randomness, including core positions.
        var bosses = new Dice(seed ^ 0x421bd34au);
        void Place(Station node)
        {
            if (difficulty != Difficulty.Classic && node.Index >= 3)
            {
                int basis = Schedules.Quota(difficulty, node.Index);
                int quota = node.Site == Site.Overload ? (basis * 130 + 99) / 100 : basis;
                var load = node.Round.Load;
                if (node.Site == Site.Boss)
                {
                    var pool = node.Index == 5 ? Middle : Final;
                    if (expandedBosses) load = pool[bosses.Pick(pool.Length)];
                    else if (bosses.Pick(2) == 1) load = node.Index == 5 ? TestLoad.Thermal : TestLoad.Switchback;
                }
                node = node with { BaseQuota = basis, Round = node.Round with { Quota = quota, Load = load } };
            }
            if (node.Index < legacyCount && node.Site != Site.Overload)
                node = node with { Round = node.Round with { Quota = OldQuotas[node.Index] } };
            if (originalOverload && node.Site == Site.Overload && node.Index == 1)
                node = node with { Round = Station.OverloadRound(1, 30) };
            sites[node.Id] = node;
        }
        Place(new(0, 1, Site.Intake));
        var deck = new[] { Core.ThinFilm, Core.Coupler, Core.Mirror };
        var machine = new[] { Core.Crossover, Core.Flyback, Core.WarmStart };
        dice.Shuffle(deck);
        dice.Shuffle(machine);
        for (int stage = 0; stage < 3; stage++)
        {
            int column = stage * 3;
            if (stage != 0)
            {
                Core[] choices = stage == 1 ? [deck[0], deck[1], machine[0]] : [deck[2], machine[1], machine[2]];
                dice.Shuffle(choices);
                for (int lane = 0; lane < 3; lane++) Place(new(column, lane, Site.Core, choices[lane]));
            }
            Site[] jobs = [Site.Reclaimer, stage == 0 ? Site.Foundry : Site.Archive, Site.Overload];
            dice.Shuffle(jobs);
            for (int lane = 0; lane < 3; lane++) Place(new(column + 1, lane, jobs[lane]));
            Place(new(column + 2, 1, Site.Boss));
        }
    }

    // Each core has two ordinary traces. Hardwiring switches to the one unused trace.
    public static bool Connects(Station from, Station to, bool hardwire = false)
    {
        if (to.Index != from.Index + 1) return false;
        if (from.Site != Site.Core) return !hardwire;
        return hardwire == (to.Lane == 2 - from.Lane);
    }

    public IEnumerable<Station> Exits(Station from, bool hardwire = false) =>
        Stations.Where(to => Connects(from, to, hardwire));

    public Station DefaultExit(Station from, bool hardwire = false) => Exits(from, hardwire)
        .OrderBy(s => s.Site == Site.Overload).ThenBy(s => s.Lane != 1).First();

    public bool Valid(IReadOnlyList<int> path, Core hardwired = Core.None, int gridStart = 0)
    {
        if (path.Count is < 1 || path.Count > Run.Rounds.Length) return false;
        Core available = Core.None;
        Station? previous = null;
        for (int i = 0; i < path.Count; i++)
        {
            var s = At(i, path[i]);
            if (s == null || (previous != null && !Connects(previous, s, (hardwired & previous.Core) != 0))) return false;
            if (i >= gridStart) available |= s.Core;
            previous = s;
        }
        return (hardwired & ~available) == 0;
    }
}

public readonly record struct Payout(int Base, int Speed, int Order, int Contract)
{
    public int Total => Base + Speed + Order + Contract;
}
