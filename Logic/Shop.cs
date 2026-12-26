namespace Circuit;

public enum Service { Boost, Clone, Trim, Charge, Expand }
public sealed record Offer(int Price, Part? Part = null, Plan? Plan = null, Cell? Cell = null);

public static class Shop
{
    public const int MaxDeck = 24, MaxCapacity = 11;
    public static int Cost(Service service, int capacity) => service switch
    {
        Service.Boost => 3,
        Service.Clone => 3,
        Service.Trim => 2,
        Service.Charge => 4,
        Service.Expand => 6 + 2 * (capacity - 7),
        _ => throw new ArgumentOutOfRangeException()
    };

    // Keep the old stock roll as option one. A separate stream adds two choices that
    // fit this deck. Snapshot all three so workshop edits cannot secretly reroll them.
    public static Cell[] Draft(uint seed, Cell first, IReadOnlyList<Cell> deck)
    {
        var dice = new Dice(seed);
        var traits = Enum.GetValues<Trait>().Where(t => t != Trait.Plain && t != first.Trait).ToList();
        dice.Shuffle(traits);
        static Cell Make(int value, Trait trait) => new(trait == Trait.Inverse ? -value : value, trait);
        // A bond can supply neither a numeric match nor a matching trait.
        var targets = deck.Where(c => c.Bond == null).ToArray();
        if (targets.Length == 0) targets = [first];
        int magnitude = Math.Abs(targets[dice.Pick(targets.Length)].Value);
        var match = Make(magnitude, traits[0]);
        var familiar = traits.Skip(1).FirstOrDefault(t => targets.Any(c => c.Trait == t), traits[1]);
        var third = Make(targets.Any(c => c.Trait == familiar) ? 4 + dice.Pick(6) : magnitude, familiar);
        return [first, match, third];
    }

    public static Offer?[] Draw(uint seed, IReadOnlyList<Plan> owned, bool hasFuse = false)
    {
        Dice dice = new(seed);
        var parts = Catalog.Parts.Keys.ToList();
        var plans = Catalog.Prints.Keys.Except(owned).ToList();
        dice.Shuffle(parts);
        dice.Shuffle(plans);
        var trait = (Trait)(1 + dice.Pick(5));
        int value = 7 + dice.Pick(5);
        if (trait == Trait.Inverse) value = -value - 3;
        // Keep Salvage actionable. Change the last part only, without advancing another draw.
        int fuseIndex = parts.IndexOf(Part.Fuse);
        if (!hasFuse && plans.Take(2).Contains(Plan.Salvage) && fuseIndex >= 3)
            (parts[2], parts[fuseIndex]) = (parts[fuseIndex], parts[2]);
        Offer Stock(Part p) => new(Catalog.Parts[p].Price, Part: p);
        return [Stock(parts[0]), Stock(parts[1]), Stock(parts[2]),
            plans.Count > 0 ? new(5, Plan: plans[0]) : Stock(parts[3]),
            plans.Count > 1 ? new(5, Plan: plans[1]) : Stock(parts[4]),
            new(3, Cell: new(value, trait))];
    }
}

public static class Deck
{
    public static List<Cell> Starter() =>
    [
        new(3, Trait.Live), new(4, Trait.Twin), new(4, Trait.Charged), new(5, Trait.Gold),
        new(5), new(6), new(7), new(8), new(9), new(-7, Trait.Inverse)
    ];

    public static List<Cell> Shuffle(IEnumerable<Cell> deck, uint seed, int? primed = null)
    {
        var pile = deck.ToList();
        if (primed is int i)
        {
            // Track the chosen physical cell, even in a deck with duplicates.
            var positions = Enumerable.Range(0, pile.Count).ToList();
            new Dice(seed).Shuffle(positions);
            int position = positions.IndexOf(i);
            if (position < 0) throw new ArgumentOutOfRangeException(nameof(primed));
            if (position >= Run.HandSize) (positions[0], positions[position]) = (positions[position], positions[0]);
            return positions.Select(j => pile[j]).ToList();
        }
        new Dice(seed).Shuffle(pile);
        return pile;
    }

    public static Cell Splice(Cell original, Trait trait) =>
        original with
        {
            Value = (trait == Trait.Inverse ? -1 : 1) * Math.Max(original.Bond.HasValue ? 2 : 1, Math.Abs(original.Value) - 2),
            Trait = trait
        };

    public static int ThinBonus(int count) => Math.Clamp(10 - count, 0, 4);
    public static int Pairs(IReadOnlyList<Cell> cells)
    {
        int pairs = 0;
        for (int i = 0; i < cells.Count; i++)
            for (int j = 0; j < i; j++) if (cells[i].LinksWith(cells[j])) pairs++;
        return pairs;
    }

    public static Cell Boost(Cell cell) => cell with { Value = Math.Sign(cell.Value) * Math.Min(30, Math.Abs(cell.Value) + 3) };
    public static Cell Charge(Cell cell) => cell with { Value = Math.Abs(cell.Value), Trait = Trait.Charged };

    public static int Links(IReadOnlyList<Cell> cells, Cell candidate, int ignore = -1)
    {
        int n = 0;
        for (int i = 0; i < cells.Count; i++)
            if (i != ignore && cells[i].LinksWith(candidate)) n++;
        return n;
    }

    public static bool Valid(Cell cell) => cell.ValidMarks && Enum.IsDefined(cell.Trait) &&
        Math.Abs((long)cell.Value) is >= 1 and <= 30 && (cell.Value < 0) == (cell.Trait == Trait.Inverse);
}
