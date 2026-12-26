namespace Circuit;

// Each load owns only its fields. Breaker memory lives on the chip so that
// rearranging the board cannot transfer the outage to a different component.
public readonly record struct BossState(int Pressure = 0, long Bank = 0, int? Inlet = null,
    Trait? LastTrait = null, int Tracks = 0)
{
    // Two taxed shots at the signal ceiling, even with Polarity and Ground,
    // fit below this bound. Reject forged banks before doing score arithmetic.
    private const long MaxBank = Engine.MaxSignals * Engine.Ceiling * 4;

    public int SafeSpend() => 6 - Pressure;
    public int Excess(int spent) => Math.Clamp(spent - SafeSpend(), 0, 4);
    public static int BoostedOutlet(int shotIndex) => 1 - shotIndex % 2;
    public static long StampLimit(int quota) => quota * 3L / 5;

    public bool Valid(TestLoad load) =>
        (Pressure == 0 || load == TestLoad.Backpressure && Pressure == 2) &&
        (Bank == 0 || Bank is > 0 and <= MaxBank && Inlet.HasValue) &&
        (Inlet == null || load == TestLoad.Tax && Inlet is 0 or 1) &&
        (LastTrait == null || load == TestLoad.Resonance && Enum.IsDefined(LastTrait.Value)) &&
        (Tracks == 0 || load == TestLoad.Inspector && Tracks is >= 1 and <= 3);
}

internal static class Bosses
{
    internal static void Trip(Chip?[] before, Chip?[] board, int energy, List<PulseEvent> log)
    {
        int winner = -1, most = 0;
        // The engine visits sockets in increasing index order and resolves
        // all arrivals before moving on. Strict comparison keeps the first hit.
        for (int slot = 0; slot < board.Length; slot++)
        {
            if (board[slot] is not Chip chip) continue;
            if (chip.Tripped)
            {
                board[slot] = chip with { Tripped = false };
                continue;
            }
            int count = chip.Hits - before[slot]!.Hits;
            if (count > most) (winner, most) = (slot, count);
        }
        if (winner < 0) return;
        var target = board[winner]!;
        board[winner] = target with { Tripped = true };
        log.Add(new(ActionKind.Boss, winner, most, 0, energy, Part: target.Kind, Boss: TestLoad.Breaker));
    }

    // Final adjustments use the fully settled gross. In particular no Focus,
    // Ground or other multiplier can apply to a payment from the previous shot.
    internal static Result Settle(Shot shot, Result result, int tracks)
    {
        var prior = shot.BossState;
        long gross = result.Score, credited = gross;
        BossState next;
        switch (shot.Load)
        {
            case TestLoad.Backpressure:
                int excess = prior.Excess(result.Spent);
                credited = gross * (10 - excess) / 10;
                next = new(Pressure: excess > 0 ? 2 : 0);
                break;
            case TestLoad.Tax:
                bool collect = gross > 0 && prior.Inlet != shot.Track;
                long payout = collect ? prior.Bank : 0;
                long deposit = shot.ShotIndex == Run.Shots - 1 ? 0 : gross * 2 / 5;
                credited = gross - deposit + payout;
                // An empty shot cannot collect or move the bank to the new inlet.
                int inlet = gross == 0 && prior.Bank > 0 ? prior.Inlet!.Value : shot.Track;
                next = new(Bank: prior.Bank - payout + deposit, Inlet: inlet);
                if (!next.Valid(shot.Load)) throw new ArgumentException("Tax bank exceeds the round limit.");
                break;
            case TestLoad.Resonance:
                if (prior.LastTrait is Trait previous)
                    credited = shot.Cell.Trait == previous ? gross * 3 / 5 : gross * 5 / 4;
                else if (shot.Cell.Trait == Trait.Plain)
                    credited = gross * 3 / 5;
                next = new(LastTrait: shot.Cell.Trait);
                break;
            case TestLoad.Inspector:
                next = new(Tracks: prior.Tracks | tracks);
                if (next.Tracks != 3 && shot.Quota > 0)
                    credited = Math.Min(gross, Math.Max(0, BossState.StampLimit(shot.Quota) - shot.RoundPoints));
                break;
            default:
                return result;
        }
        result.Events.Add(new(ActionKind.Boss, Engine.Slots + 2, gross, credited, result.Energy,
            Points: credited - gross, Boss: shot.Load));
        return result with { Score = credited, NextBoss = next };
    }
}
