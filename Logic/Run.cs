namespace Circuit;

public enum Phase { Playing, Shopping, Won, Lost }
public enum Order { Spare, Parallel, Busy, Big, Exact, Dual, Risk, Intake, Mixed }

public sealed record Round(int Quota, Order Order, TestLoad Load = TestLoad.Normal)
{
    public string Request => Order switch
    {
        Order.Spare => "Keep 3+ energy",
        Order.Intake => "Both tracks or 44+ with one output",
        Order.Parallel => "Score on both tracks",
        Order.Busy => "Make 6+ hits",
        Order.Big => "Score 100+ on one pulse",
        Order.Exact => "Use all energy",
        Order.Dual => "4 outputs or one pulse worth 200+",
        Order.Mixed => "Link two different traits",
        Order.Risk => "Fire Inverse or link different traits",
        _ => throw new ArgumentOutOfRangeException()
    };

    public bool Filled(Result r, Cell cell, Cell? partner) => Filled(r, cell) || partner is Cell other && Filled(r, other);

    public bool Filled(Result r, Cell cell) => Order switch
    {
        Order.Spare => r.Energy >= 3,
        Order.Intake when r.Outputs == 1 => r.Score >= 44,
        Order.Parallel or Order.Intake => r.Events.Where(e => e.Kind == ActionKind.Output && e.Points > 0)
            .Select(e => e.Slot).Distinct().Count() == 2,
        Order.Busy => r.Hits >= 6,
        Order.Big => r.Events.Any(e => e.Kind == ActionKind.Output && e.Points >= 100),
        Order.Exact => r.Energy == 0,
        Order.Dual => r.Outputs >= 4 || r.Outputs == 1 && r.Events.Any(e => e.Kind == ActionKind.Output && e.Points >= 200),
        Order.Risk when cell.Has(Trait.Inverse) => true,
        Order.Mixed or Order.Risk => r.Events.Any(e => e.Kind == ActionKind.Link && e.Cell is Cell partner && partner.Trait != cell.Trait),
        _ => throw new ArgumentOutOfRangeException()
    };
}

public readonly record struct PairTest(Cell Lead, Cell Partner, long Score);

public sealed record Layout(Chip?[] Board, Chip?[] Bench, int Track)
{
    public static Layout Starter()
    {
        Chip?[] board = new Chip?[Engine.Slots];
        board[0] = new(Part.Bias);
        board[4] = new(Part.Gain);
        return new(board, [new(Part.Fork), new(Part.Dynamo), null, null, null, null, null, null], 0);
    }

    public Chip? At(int index) => index < Engine.Slots ? Board[index] : Bench[index - Engine.Slots];
    public bool Valid() => Board.Length == Engine.Slots && Bench.Length == 8 && Track is 0 or 1
        && Board.Concat(Bench).All(Engine.Valid);

    // A benched part also sits out the shot. Leave the input layout intact
    // so history, replays and Lab's continuation forecasts see the same state.
    public Layout AfterShot(Result result)
    {
        var bench = Bench;
        if (Array.Exists(bench, c => c?.Tripped == true))
            bench = bench.Select(c => c?.Tripped == true ? c with { Tripped = false } : c).ToArray();
        return this with { Board = result.Board, Bench = bench };
    }

    public Layout Swap(int a, int b)
    {
        var parts = Board.Concat(Bench).ToArray();
        (parts[a], parts[b]) = (parts[b], parts[a]);
        return new(parts[..Engine.Slots], parts[Engine.Slots..], Track);
    }
}

// Save data contains only settled decisions. Animation and undo are deliberately transient.
public sealed class State
{
    public int Version { get; set; } = 2;
    public Difficulty Difficulty { get; set; } // Missing in existing saves means Classic.
    public bool ExpandedBosses { get; set; } // Absent on saves with the original two late boss pools.
    public BossState BossState { get; set; }
    public bool LastSingleOutput { get; set; }
    public bool OriginalOverload { get; set; }
    public bool Stabilized { get; set; }
    public uint Seed { get; set; }
    public Phase Phase { get; set; }
    public int Index { get; set; }
    public List<int> Path { get; set; } = [];
    public int GridStart { get; set; }
    public Core Hardwired { get; set; }
    public int Credits { get; set; }
    public int? HotSlot { get; set; }
    public bool LastLinked { get; set; }
    public bool FullPower { get; set; }
    public int Used { get; set; }
    public int Cash { get; set; }
    public int Capacity { get; set; } = 7;
    public int Carry { get; set; }
    public int Rerolls { get; set; }
    public int LastReward { get; set; }
    public bool Vent { get; set; }
    public bool Filled { get; set; }
    public long Points { get; set; }
    public long Total { get; set; }
    public long Best { get; set; }
    public int Fired { get; set; }
    public int Linked { get; set; }
    public int TotalHits { get; set; }
    public int JittersIssued { get; set; }
    public Layout Rack { get; set; } = Layout.Starter();
    public Mod Mods { get; set; }
    public List<Plan> Plans { get; set; } = [];
    public List<Cell> Cells { get; set; } = Deck.Starter();
    public List<Cell> Hand { get; set; } = [];
    public List<Cell> Pile { get; set; } = [];
    public Offer?[] Stock { get; set; } = [];
    public Cell[] Draft { get; set; } = [];
    public bool PressUsed { get; set; }
    public bool SpliceReady { get; set; }
    public int? Primed { get; set; }
}

public sealed partial class Run
{
    public static readonly Round[] Rounds =
    [
        new(65, Order.Intake), new(120, Order.Spare), new(165, Order.Exact, TestLoad.Sag),
        new(255, Order.Busy), new(390, Order.Big), new(600, Order.Dual, TestLoad.Friction),
        new(850, Order.Risk), new(1200, Order.Exact), new(1800, Order.Parallel, TestLoad.Limiter)
    ];

    public const int Shots = 3, HandSize = 5;
    public State S { get; }
    public Round Round => RoundAt(Current);
    public int Energy => S.Capacity + S.Carry - (Round.Load == TestLoad.Sag && !S.FullPower ? 2 : 0);
    public uint ShotSeed => Stream(2, S.Used);
    public static bool SpliceShop(int index) => index is 0 or 2 or 5;
    public int RollCost => 1 + S.Rerolls;
    public bool CanUndo => edits.Count > 0;
    public bool Playing => S.Phase == Phase.Playing;
    public bool Shopping => S.Phase == Phase.Shopping;
    public string Error { get; private set; } = "";
    private readonly Stack<Layout> edits = new();
    private Shot? clearingShot;

    public Run(uint seed, Difficulty difficulty = Difficulty.Classic)
    {
        S = new() { Seed = seed, Path = [1], Difficulty = difficulty, ExpandedBosses = true };
        Grid = new(seed, difficulty: difficulty);
        Deal();
    }

    internal Run(State state)
    {
        S = state;
        if (!ValidKits()) throw new InvalidDataException("Invalid mod kit selection.");
        bool legacy = S.Version == 1;
        if (legacy)
        {
            // Don't lower an active quota under a player's already accumulated score.
            S.OriginalOverload = S.Index >= 1;
            S.Version = 2;
        }
        Grid = new(state.Seed, S.Path.Count == 0 ? S.Index + 1 : S.GridStart, S.OriginalOverload, S.Difficulty, S.ExpandedBosses);
        if (S.Path.Count == 0)
        {
            // Old saves keep their active quota and gain no retroactive cores or credit.
            S.GridStart = S.Index + 1;
            S.Path.Add(1);
            while (S.Path.Count <= S.Index)
                S.Path.Add(Grid.DefaultExit(Grid.At(S.Path.Count - 1, S.Path[^1])!).Lane);
        }
        if (S.Path.Count != S.Index + 1 || !Grid.Valid(S.Path, S.Hardwired, S.GridStart) || S.GridStart < 0 || S.GridStart > S.Path.Count
            || S.Credits < 0 || S.Credits > (Shopping ? MaxCredits : 0)
            || S.HotSlot is < 0 or >= Engine.Slots || (S.HotSlot != null && Round.Load != TestLoad.Friction)
            || !ValidEncounter()
            || (S.Stabilized && (Round.Load != TestLoad.Limiter || S.Used == 0))
            || (S.LastSingleOutput && (S.Used == 0 || Round.Load != TestLoad.Switchback))
            || (S.FullPower && Round.Load != TestLoad.Sag))
            throw new InvalidDataException("Invalid power grid state.");
        // Pre-identity saves assign Jitters once, in board then bench order.
        var jitters = S.Rack.Board.Concat(S.Rack.Bench).OfType<Chip>().Where(c => c.Kind == Part.Dice).ToArray();
        if (legacy && S.JittersIssued == 0 && jitters.All(c => c.JitterId == 0))
        {
            foreach (var row in new[] { S.Rack.Board, S.Rack.Bench })
                for (int i = 0; i < row.Length; i++)
                    if (row[i] is { Kind: Part.Dice } chip) row[i] = chip with { JitterId = ++S.JittersIssued };
        }
        else if (S.JittersIssued is < 0 or > 10000 || jitters.Any(c => c.JitterId <= 0 || c.JitterId > S.JittersIssued)
            || jitters.DistinctBy(c => c.JitterId).Count() != jitters.Length)
            throw new InvalidDataException("Invalid Jitter identities.");
        // A v1 shop saved before drafts existed still has the original offer.
        if (Shopping && S.Draft.Length == 0 && S.Stock[5]?.Cell is Cell cell)
            S.Draft = Shop.Draft(Stream(4, S.Rerolls), cell, S.Cells);
    }

    private bool ValidEncounter()
    {
        var memory = S.BossState;
        if (!memory.Valid(Round.Load) || (S.Used == 0 && memory != default)) return false;
        if (Round.Load == TestLoad.Resonance && (S.Used > 0) != memory.LastTrait.HasValue) return false;
        if (Round.Load == TestLoad.Tax && (S.Used > 0) != memory.Inlet.HasValue) return false;
        if (Round.Load == TestLoad.Inspector && memory.Tracks != 3 && S.Points > BossState.StampLimit(Round.Quota)) return false;
        var tripped = S.Rack.Board.Concat(S.Rack.Bench).OfType<Chip>().Where(c => c.Tripped).ToArray();
        return tripped.Length == 0 || tripped.Length == 1 && Round.Load == TestLoad.Breaker &&
            (S.Used == 0 ? tripped[0].Hits == 0 : tripped[0].Hits > 0);
    }

    private void Restock()
    {
        S.Stock = Shop.Draw(Stream(3, S.Rerolls), S.Plans, S.Rack.Board.Concat(S.Rack.Bench).Any(c => c?.Kind == Part.Fuse));
        S.Draft = Shop.Draft(Stream(4, S.Rerolls), S.Stock[5]!.Cell!.Value, S.Cells);
    }
    private bool Fail(string message) { Error = message; return false; }
    private uint Stream(int domain, int step, int next = 0) =>
        new Dice(unchecked(S.Seed + (uint)((S.Index + next) * 65536 + domain * 4096 + step))).Next();

    private static Chip? Clear(Chip? c) => c is null ? null : c with { Hits = 0, Memory = 0, Tripped = false };

    // A common reference for comparing shop options before the next route is known.
    public Result TestCell(Cell cell, bool add = false, Cell? partner = null, int? deckSize = null)
    {
        if (!Shopping || !Deck.Valid(cell) || partner is Cell mate && !Deck.Valid(mate) || add && S.Cells.Count == Shop.MaxDeck)
            throw new InvalidOperationException("No legal shop test.");
        return Engine.Run(new(S.Rack.Board.Select(Clear).ToArray(), cell, S.Rack.Track, S.Capacity,
            Stream(2, 0, 1), S.Plans.ToArray(), Partner: partner, Cores: Cores, DeckSize: deckSize ?? S.Cells.Count + (add ? 1 : 0), Mods: S.Mods));
    }

    // Both lead orders matter. A replacement cannot link to the card it displaced.
    public PairTest? BestLink(Cell candidate, int? replace = null)
    {
        if (!Shopping || !Deck.Valid(candidate) || (replace.HasValue ?
            (uint)replace.Value >= S.Cells.Count : S.Cells.Count >= Shop.MaxDeck))
            throw new InvalidOperationException("No legal draft comparison.");
        PairTest? best = null;
        void Check(Cell a, Cell b)
        {
            long score = TestCell(a, replace == null, b).Score;
            if (best == null || score > best.Value.Score) best = new(a, b, score);
        }
        for (int i = 0; i < S.Cells.Count; i++)
        {
            if (i == replace || !S.Cells[i].LinksWith(candidate)) continue;
            Check(candidate, S.Cells[i]);
            Check(S.Cells[i], candidate);
        }
        return best;
    }

    // Only the opening outage uses the preceding job's cumulative hits. Ties
    // go to the earliest physical slot. Selling the target promotes the next one.
    public static int BreakerTarget(Layout rack)
    {
        int target = -1, hits = 0;
        for (int i = 0; i < rack.Board.Length + rack.Bench.Length; i++)
            if (rack.At(i) is Chip c && c.Hits > hits) (target, hits) = (i, c.Hits);
        return target;
    }

    private void Deal()
    {
        clearingShot = null;
        S.Phase = Phase.Playing;
        S.Filled = S.Vent = false;
        S.LastSingleOutput = S.FullPower = S.LastLinked = S.Stabilized = false;
        S.HotSlot = null;
        S.BossState = default;
        S.Credits = 0;
        S.Used = S.Carry = S.Rerolls = 0;
        S.Points = 0;
        S.Stock = [];
        S.Draft = [];
        S.Pile = Deck.Shuffle(S.Cells, Stream(1, 0), S.Primed);
        S.PressUsed = false;
        S.SpliceReady = false;
        S.Primed = null;
        S.Hand = S.Pile.GetRange(0, HandSize);
        S.Pile.RemoveRange(0, HandSize);
        int trip = Round.Load == TestLoad.Breaker ? BreakerTarget(S.Rack) : -1;
        S.Rack = new(S.Rack.Board.Select(Clear).ToArray(), S.Rack.Bench.Select(Clear).ToArray(), S.Rack.Track);
        if (trip >= 0)
        {
            var offline = S.Rack.At(trip)! with { Tripped = true };
            if (trip < Engine.Slots) S.Rack.Board[trip] = offline;
            else S.Rack.Bench[trip - Engine.Slots] = offline;
        }
    }

    public bool Edit(Layout rack)
    {
        if (!Playing || !rack.Valid()) return Fail("Invalid layout.");
        var pool = S.Rack.Board.Concat(S.Rack.Bench).ToList();
        foreach (var part in rack.Board.Concat(rack.Bench))
        {
            int match = pool.FindIndex(c => part is null ? c is null :
                c != null && (c with { Cross = part.Cross }) == part);
            if (match < 0) return Fail("Part unavailable.");
            pool.RemoveAt(match);
        }
        if (edits.Count >= 512) return Fail("Undo or fire before making more edits.");
        edits.Push(S.Rack);
        S.Rack = rack;
        return true;
    }

    public bool Swap(int from, int to)
    {
        if (from is < 0 or >= 20 || to is < 0 or >= 20 || from == to || S.Rack.At(from) == null)
            return Fail("Choose a part, then another socket.");
        return Edit(S.Rack.Swap(from, to));
    }

    public bool Toggle(int slot)
    {
        if (slot is < 0 or >= Engine.Slots || S.Rack.Board[slot] is not Chip chip)
            return Fail("Fit a part before switching tracks.");
        if (chip.Kind == Part.Fork) return Fail("Fork already feeds both tracks.");
        var board = (Chip?[])S.Rack.Board.Clone();
        board[slot] = chip with { Cross = !chip.Cross };
        return Edit(S.Rack with { Board = board });
    }

    public bool Undo()
    {
        if (!Playing || !edits.TryPop(out var last)) return Fail("No edits since the last shot.");
        S.Rack = last;
        return true;
    }

    public bool Discard(int i)
    {
        if (!Playing || S.Vent || i < 0 || i >= S.Hand.Count || S.Pile.Count == 0)
            return Fail("One redraw per round, while supplies last.");
        S.Vent = true;
        Replace(i);
        return true;
    }

    private void Replace(int i)
    {
        if (S.Pile.Count == 0) { S.Hand.RemoveAt(i); return; }
        S.Hand[i] = S.Pile[0];
        S.Pile.RemoveAt(0);
    }

    public bool CanLink(int lead, int partner) => Playing && lead != partner &&
        (uint)lead < S.Hand.Count && (uint)partner < S.Hand.Count &&
        S.Hand[lead].LinksWith(S.Hand[partner]);

    private Shot Prepare(int i, Layout? layout, int? partner)
    {
        if (!Playing || i < 0 || i >= S.Hand.Count) throw new InvalidOperationException("No playable cell.");
        if (partner is int j && !CanLink(i, j)) throw new InvalidOperationException("Select two distinct, matching cells.");
        var rack = layout ?? S.Rack;
        return new(rack.Board, S.Hand[i], rack.Track, Energy, ShotSeed,
            S.Plans.ToArray(), Round.Load, partner is int k ? S.Hand[k] : null,
            Cores, S.Cells.Count, S.HotSlot, BypassLimiter(partner.HasValue), Current.Inspected && S.Used == 0 ? Round : null, S.LastSingleOutput, Mods: S.Mods,
            BossState: S.BossState, ShotIndex: S.Used, Quota: Round.Quota, RoundPoints: S.Points);
    }

    public Result Preview(int i, Layout? layout = null, int? partner = null) => Engine.Run(Prepare(i, layout, partner));

    // Replay the round-winning shot in isolation. Like the visual log, this snapshot
    // exists only until the next deal and is not reconstructed on a save reload.
    public Result? PreviewUpgrade(Plan? blueprint = null)
    {
        if (!Shopping || clearingShot is not Shot shot) return null;
        if (blueprint is not Plan plan) return Engine.Run(shot with { Energy = Math.Min(Engine.MaxEnergy, shot.Energy + 1) });
        if (shot.Plans!.Contains(plan)) return null;
        return Engine.Run(shot with { Plans = [.. shot.Plans!, plan] });
    }

    public Result Fire(int i, int? partner = null)
    {
        var input = Prepare(i, null, partner);
        var r = Engine.Run(input);
        edits.Clear();
        S.Rack = S.Rack.AfterShot(r);
        S.BossState = r.NextBoss;
        S.Carry = S.Plans.Contains(Plan.Flywheel) ? Math.Min(4, r.Energy) : 0;
        S.Cash += r.Cash;
        S.Filled |= MeetsOrder(r, i, partner);
        S.Points += r.Score;
        S.Total += r.Score;
        S.Best = Math.Max(S.Best, r.Score);
        S.LastLinked = partner.HasValue;
        S.LastSingleOutput = Round.Load == TestLoad.Switchback && r.Outputs == 1;
        S.Stabilized = Round.Load == TestLoad.Limiter && r.Outputs == 1 && r.Energy >= 5;
        S.FullPower = Round.Load == TestLoad.Sag && r.Energy == 0;
        if (Round.Load == TestLoad.Friction)
            S.HotSlot = r.Events.Where(e => e.Kind == ActionKind.Hit).Select(e => (int?)e.Slot).FirstOrDefault();
        S.Used++;
        S.Fired++;
        S.TotalHits += r.Hits;
        // Latch keeps the lead, so only its partner is spent. Return path
        // instead keeps the partner. Coupler can replace both spent inputs.
        if (partner is int j)
        {
            S.Linked++;
            if (r.Kept == HeldCell.Lead) Replace(j);
            else if (r.Kept == HeldCell.None && (Cores & Core.Coupler) != 0 && S.Pile.Count >= 2) Replace(j);
            else if (r.Kept != HeldCell.Partner)
            {
                S.Hand.RemoveAt(j);
                if (j < i) i--;
            }
        }
        if (r.Kept != HeldCell.Lead) Replace(i);
        if (S.Points >= Round.Quota)
        {
            S.LastReward = Reward.Total;
            S.Credits = MaxCredits;
            S.Cash += S.LastReward;
            S.Phase = S.Index == Rounds.Length - 1 ? Phase.Won : Phase.Shopping;
            if (Shopping)
            {
                S.SpliceReady = SpliceShop(S.Index);
                clearingShot = input;
                Restock();
            }
        }
        else if (S.Used >= Shots) S.Phase = Phase.Lost;
        return r;
    }

    public bool Buy(int i)
    {
        if (!Shopping || i < 0 || i >= S.Stock.Length || S.Stock[i] is not Offer offer)
            return Fail("Offer unavailable.");
        int price = Price(offer);
        if (S.Cash < price) return Fail("Insufficient cash.");
        if (offer.Part is Part part)
        {
            if (!AddPart(part)) return false;
        }
        else if (offer.Plan is Plan plan) S.Plans.Add(plan);
        else if (offer.Cell != null) return DraftCell(0);
        else return Fail("No stock.");
        S.Cash -= price;
        if (price == 0) S.Credits--;
        S.Stock[i] = null;
        return true;
    }

    public bool Splice(int pick, int index)
    {
        if (!Shopping || !S.SpliceReady || (uint)pick >= S.Draft.Length || (uint)index >= S.Cells.Count || S.Stock[5]?.Cell == null)
            return Fail("No splice available.");
        var original = S.Cells[index];
        var trait = S.Draft[pick].Trait;
        if (original.Trait == trait) return Fail("Choose a different trait.");
        S.Cells[index] = Deck.Splice(original, trait);
        FinishDraft(index);
        return true;
    }

    // The first draft after Intake or a boss is dealt next round.
    void FinishDraft(int index)
    {
        if (S.SpliceReady) S.Primed = index;
        S.SpliceReady = false;
        S.Stock[5] = null;
        S.Draft = [];
    }

    public bool DraftCell(int pick, int? replace = null)
    {
        if (!Shopping || (uint)pick >= S.Draft.Length || S.Stock[5] is not { Cell: not null } offer)
            return Fail("Draft unavailable.");
        if (S.Cash < offer.Price) return Fail("Insufficient cash.");
        if (replace is int index)
        {
            if ((uint)index >= S.Cells.Count || S.Cells[index] == S.Draft[pick])
                return Fail("Choose a different cell to replace.");
            S.Cells[index] = S.Draft[pick];
        }
        else
        {
            if (S.Cells.Count >= Shop.MaxDeck) return Fail("Deck full. Replace a cell instead.");
            S.Cells.Add(S.Draft[pick]);
        }
        S.Cash -= offer.Price;
        FinishDraft(replace ?? (S.Cells.Count - 1));
        return true;
    }

    public bool Sell(int i)
    {
        if (!Shopping || i < 0 || i >= S.Rack.Bench.Length || S.Rack.Bench[i] == null)
            return Fail("Choose a spare to sell.");
        S.Rack.Bench[i] = null;
        S.Cash++;
        return true;
    }

    public bool Reroll()
    {
        if (!Shopping || S.Cash < RollCost) return Fail("Insufficient cash.");
        S.Cash -= RollCost;
        S.Rerolls++;
        Restock();
        return true;
    }

    public bool ServiceCell(Service service, int i)
    {
        if (!Shopping || !Enum.IsDefined(service) || i < 0 || i >= S.Cells.Count)
            return Fail("Select a cell.");
        int cost = Price(service);
        if (S.Cash < cost) return Fail("Insufficient cash.");
        var cell = S.Cells[i];
        switch (service)
        {
            case Service.Expand when S.Capacity < Shop.MaxCapacity: S.Capacity++; break;
            case Service.Boost when Math.Abs(cell.Value) < 30:
                S.Cells[i] = Deck.Boost(cell);
                break;
            case Service.Clone when S.Cells.Count < Shop.MaxDeck: S.Cells.Add(cell); break;
            case Service.Trim when S.Cells.Count > HandSize:
                S.Cells.RemoveAt(i);
                if (S.Primed == i) S.Primed = null;
                else if (S.Primed > i) S.Primed--;
                break;
            case Service.Charge when cell.Trait != Trait.Charged:
                S.Cells[i] = Deck.Charge(cell); break;
            default: return Fail("At limit or already charged.");
        }
        S.Cash -= cost;
        if (cost == 0) S.Credits--;
        return true;
    }

    // Choose by physical index so even a primed duplicate keeps its place in the deal.
    public int PolarizerTarget => Enumerable.Range(0, S.Cells.Count)
        .Where(i => S.Cells[i].Trait == Trait.Plain).OrderByDescending(i => S.Cells[i].Value).FirstOrDefault(-1);

    public bool Next(int? lane = null, bool hardwire = false)
    {
        if (!Shopping) return Fail("Clear the quota first.");
        var next = lane is int l ? Grid.At(S.Index + 1, l) : DefaultExit;
        if (next == null || !CanEnter(next)) return Fail("Choose a connected station.");
        if (hardwire && next.Site != Site.Core) return Fail("Choose a core to hardwire.");
        if (hardwire)
        {
            S.Hardwired |= next.Core;
            if (next.Core == Core.Mirror)
            {
                int i = PolarizerTarget;
                if (i >= 0) S.Cells[i] = S.Cells[i] with { Value = -S.Cells[i].Value, Trait = Trait.Inverse };
            }
        }
        S.Path.Add(next.Lane);
        S.Index++;
        Deal();
        return true;
    }
}
