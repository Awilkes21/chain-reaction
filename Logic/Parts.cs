namespace Circuit;

public enum Part
{
    Bias, Gain, Fork, Bus, Dynamo, Coil, Vault, Gate, Rectifier, Delay,
    Dice, Turbine, Fuse, Relay, Lens, Tap
}

public enum Trait { Plain, Charged, Twin, Inverse, Gold, Live }
public enum Plan
{
    Chorus, Echo, Flywheel, Tripwire, Ground, Polarity, Aftershock, Salvage,
    Ramp, Legacy, Return, Dividend
}
public enum TestLoad { Normal, Sag, Friction, Limiter, Thermal, Switchback,
    Breaker, Backpressure, PhaseShift, Tax, Resonance, Inspector }

public enum Etch { None, Jumper, Buffer, Ghost, Surge, Drain }

public readonly record struct Cell(int Value, Trait Trait = Trait.Plain, Etch Etch = Etch.None, Trait? Bond = null)
{
    public const int FusionCost = 2;
    internal bool ValidMarks => Enum.IsDefined(Etch) &&
        (Bond is not Trait t || Enum.IsDefined(t) && Etch == Etch.None && Math.Abs((long)Value) >= 2);

    public bool Has(Trait trait) => Trait == trait || Bond == trait;
    public bool LinksWith(Cell other)
    {
        if (Bond.HasValue || other.Bond.HasValue) return false;
        var pair = new Feed(this, other);
        return pair.NormalLink || pair.JumperLink || pair.DrainLink;
    }
}

// A compatible pair is one input. The lead cell sets its polarity.
public readonly record struct Feed(Cell Lead, Cell? Partner = null)
{
    public bool Has(Etch etch) => Lead.Etch == etch || Partner?.Etch == etch;
    public bool NormalLink => Partner is Cell other &&
        (Math.Abs((long)Lead.Value) == Math.Abs((long)other.Value) || Lead.Trait != Trait.Plain && Lead.Trait == other.Trait);
    public bool JumperLink => Partner is Cell other && !NormalLink && Has(Etch.Jumper) &&
        Math.Abs(Math.Abs((long)Lead.Value) - Math.Abs((long)other.Value)) == 1;
    public bool DrainLink => Partner is Cell other && !NormalLink && Has(Etch.Drain) &&
        Math.Abs((long)Lead.Value) + Math.Abs((long)other.Value) == 10;
    public int LinkCost => JumperLink ? 1 : NormalLink && Partner?.Trait != Lead.Trait ? 3 : 0;
    public long Value => Lead.Value + Math.Sign(Lead.Value) * Math.Abs((long)(Partner?.Value ?? 0));
    public int Count(Trait trait) => (Lead.Trait == trait ? 1 : 0) + ((Lead.Bond ?? Partner?.Trait) == trait ? 1 : 0);
}
public sealed record Chip(Part Kind, bool Cross = false, int Hits = 0, long Memory = 0, int JitterId = 0, bool Tripped = false);
public readonly record struct Signal(long Value, Trait Trait, int Generation = 0, Trait? SecondTrait = null)
{
    public int LiveBonus => (Trait == Trait.Live ? 2 : 0) + (SecondTrait == Trait.Live ? 2 : 0);
    public Signal Copy() => this with { Generation = Generation + 1 };
}

// Effects describe one paid activation. Routing, limits and scheduling belong to the engine.
public readonly record struct Contact(Signal Signal, Chip Chip, int Energy, int Roll)
{
    public long V => Signal.Value;
    public long Stored => Chip.Memory;
}

public readonly record struct Effect(long Value, int Supply = 0, long Memory = 0,
    bool Split = false, bool Burn = false, Trait? Convert = null, Trait? Second = null);

public sealed record Spec(string Name, string Mark, int Cost, int Price, string Detail,
    Func<Contact, Effect> Fire, bool Joins = false);
public sealed record Print(string Name, string Detail);

public static class Catalog
{
    public static readonly IReadOnlyDictionary<Part, Spec> Parts = new Dictionary<Part, Spec>
    {
        [Part.Bias] = new("Bias", "+4", 1, 3, "Add 4 to each arrival.", c => new(c.V + BiasValue(0))),
        [Part.Gain] = new("Gain", "×2", 2, 5, "Double the signal.", c => new(c.V * 2)),
        [Part.Fork] = new("Fork", "½", 2, 5, "Keep the original. Send half to the other track. ±1 stays ±1.",
            c => new(c.V, Split: true)),
        [Part.Bus] = new("Bus", "SUM", 1, 4, "Merge for +6 per extra. Pull both tracks if opposite socket is empty.",
            c => new(c.V), Joins: true),
        [Part.Dynamo] = new("Dynamo", "+3E", 0, 4, "Generate 3 energy. Subtract 2 from the signal.",
            c => new(c.V - 2, Supply: 3)),
        [Part.Coil] = new("Coil", "+N", 1, 4, "Add 3, then 6, then 9 and so on. Counts hits this round.",
            c => new(c.V + (c.Chip.Hits + 1) * 3L)),
        [Part.Vault] = new("Vault", "HOLD", 1, 4, "Store the first input. Add it twice to the next, then reset.",
            c => c.Chip.Hits % 2 == 0 ? new(c.V, Memory: c.V) : new(c.V + 2 * c.Stored)),
        [Part.Gate] = new("Even gate", "2N", 1, 4, "Even signals double. Odd signals gain 1 instead.",
            c => new(c.V % 2 == 0 ? c.V * 2 : c.V + 1)),
        [Part.Rectifier] = new("Rectifier", "ABS", 1, 3, "Turn negatives positive and triple them. Otherwise add 3.",
            c => new(c.V < 0 ? -3 * c.V : c.V + 3, Convert: Trait.Plain)),
        [Part.Delay] = new("Delay", "+PRE", 1, 4, "Add the previous input, then remember this input.",
            c => new(c.V + c.Stored, Memory: c.V)),
        [Part.Dice] = new("Jitter", "D4", 2, 4, "Roll ×1, ×1, ×2 or ×4. Moving the part keeps its roll this shot.",
            c => new(c.V * JitterMultiplier(c.Roll))),
        [Part.Turbine] = new("Turbine", "RPM", 2, 5, "Multiply by 1 plus one per 3 energy left after payment. Max ×4.",
            c => new(c.V * (1 + Math.Min(3, c.Energy / 3)))),
        [Part.Fuse] = new("Fuse", "×6", 0, 2, "Burn for ×6. Discharge Live for ×2 or double Live for ×3 and keep it.",
            c => c.Signal.LiveBonus > 0 ? new(c.V * (c.Signal.LiveBonus == 4 ? 3 : 2), Convert: Trait.Plain) : new(c.V * 6, Burn: true)),
        [Part.Relay] = new("Relay", "COPY", 1, 4, "Triple any copy. Original signals gain 2.",
            c => new(c.Signal.Generation > 0 ? c.V * 3 : c.V + 2)),
        [Part.Lens] = new("Lens", "<10", 1, 4, "Triple values from 1 to 9. Otherwise add 1.",
            c => new(c.V is >= 1 and <= 9 ? c.V * 3 : c.V + 1)),
        [Part.Tap] = new("Tap", "LIVE", 0, 4, "Make Live (+2 per paid hit). On 1–5 or Live, double it to +4.",
            c => new(c.V, Convert: Trait.Live, Second: c.V is >= 1 and <= 5 || c.Signal.LiveBonus > 0 ? Trait.Live : null))
    };

    public static readonly IReadOnlyDictionary<Plan, Print> Prints = new Dictionary<Plan, Print>
    {
        [Plan.Chorus] = new("Chorus", "If both tracks score, add 10 per positive output pulse."),
        [Plan.Echo] = new("Echo", "Free second hit on the first working part of every shot. Excludes fuses."),
        [Plan.Flywheel] = new("Flywheel", "Carry up to 4E. At 3E left, keep a single ±1–5 in hand this round."),
        [Plan.Tripwire] = new("Tripwire", "Copy the first signal to reach 36 at a working part onto the other track."),
        [Plan.Ground] = new("Ground", "End a shot on exactly zero energy to gain half its output score again."),
        [Plan.Polarity] = new("Polarity", "Negative outputs score double their magnitude."),
        [Plan.Aftershock] = new("Aftershock", "First copy to hit a part each shot copies again on that track."),
        [Plan.Salvage] = new("Salvage", "Earn $3 per fuse burned and restore 4 energy immediately."),
        [Plan.Ramp] = new("Ramp", "Add 1 per previous hit this shot to every working part's result."),
        [Plan.Legacy] = new("Retrofit", "Bias adds 2 more per owned blueprint. Gain costs 1 less."),
        [Plan.Return] = new("Return path", "Paid copy hits refund 1E and keep a link partner this round."),
        [Plan.Dividend] = new("Dividend", "Earn $2 after a shot with 3 or more energy left.")
    };

    public static int Cost(Part part, bool retrofit) =>
        Parts[part].Cost - (retrofit && part == Part.Gain ? 1 : 0);

    public static int JitterRoll(uint shotSeed, int id) =>
        new Dice(unchecked(shotSeed + (uint)id * 0x9e3779b9u)).Pick(4);
    public static int JitterMultiplier(int roll) => roll switch { 3 => 4, 2 => 2, _ => 1 };

    public static long ForkValue(long value) => value is 1 or -1 ? value : value / 2;

    public static int BiasValue(int plans) => 4 + 2 * plans;

    public static string Describe(this Trait t) => t switch
    {
        Trait.Charged => "Start with 3 extra energy.",
        Trait.Twin => "Also send a copy down the opposite track.",
        Trait.Inverse => "Starts negative. Negative outputs normally score zero.",
        Trait.Gold => "Earn $2 when fired.",
        Trait.Live => "Add 2 per paid hit. Stack two to double it. Live saves a Fuse.",
        _ => "A standard signal."
    };

    public static string Title(this TestLoad load) => load switch
    {
        TestLoad.Breaker => "Circuit Breaker",
        TestLoad.Backpressure => "Backpressure",
        TestLoad.PhaseShift => "Phase Shift",
        TestLoad.Tax => "Tax Collector",
        TestLoad.Resonance => "Resonance Lock",
        TestLoad.Inspector => "The Inspector",
        TestLoad.Sag => "Brownout",
        TestLoad.Friction => "Ratchet",
        TestLoad.Limiter => "Governor",
        TestLoad.Thermal => "Heat soak",
        TestLoad.Switchback => "Switchback",
        _ => "Standard"
    };

    public static string Describe(this TestLoad load) => load switch
    {
        TestLoad.Breaker => "Trips the previous job’s busiest part, then the busiest each shot. Ties favor earlier slots. Offline parts pass straight through.",
        TestLoad.Backpressure => "Spend up to 6E on parts. Each extra unit cuts 10% off this shot, up to 40%. Exceeding budget lowers it to 4E until you stay within it.",
        TestLoad.PhaseShift => "The boosted outlet alternates B, A, B. It pays 125%. The other outlet pays 60%. Cross a wire to aim your best pulse.",
        TestLoad.Tax => "Bank 40% of shots one and two. Score from the other inlet to collect the bank. The final shot pays in full.",
        TestLoad.Resonance => "Open with a non-Plain lead for full credit. Then change the lead trait for 125%. A Plain opener or repeat earns 60%.",
        TestLoad.Inspector => "Score on both outlets during the round to pass 60% of quota. The shot that earns the second stamp counts in full.",
        TestLoad.Sag => "Start 2 energy short. Finish at zero energy to restore full power for the next shot.",
        TestLoad.Friction => "Repeat hits cost 1 extra. The first working socket costs 2 more on its first hit next shot. Move the part to dodge.",
        TestLoad.Thermal => "Parts that worked on an earlier shot cost 1 extra energy per hit. Heat follows the part. Swap in cool spares.",
        TestLoad.Switchback => "Open with one output. Then switch between one and multiple outputs each shot. A mismatch earns two thirds of the score.",
        TestLoad.Limiter => "Half credit above 70 per pulse. Switch single ↔ linked to bypass, or end with one output and 5+ energy for full power next shot.",
        _ => "Standard load."
    };
}

// Integer mixer and stable bounded draws. No platform or global random state.
public struct Dice(uint seed)
{
    private uint state = seed;

    public uint Next()
    {
        uint z = unchecked(state += 0x9e3779b9u);
        z = unchecked((z ^ (z >> 16)) * 0x21f0aaadu);
        z = unchecked((z ^ (z >> 15)) * 0x735a2d97u);
        return z ^ (z >> 15);
    }

    public int Pick(int count) => (int)(((ulong)Next() * (uint)count) >> 32);
    public void Shuffle<T>(IList<T> list)
    {
        for (int n = list.Count; n > 1; n--)
        {
            var i = Pick(n);
            (list[i], list[n - 1]) = (list[n - 1], list[i]);
        }
    }
}
