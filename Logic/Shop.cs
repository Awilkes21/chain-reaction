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

    public static Offer?[] Draw(uint seed, IReadOnlyList<Plan> owned)
    {
        Dice dice = new(seed);
        var parts = Catalog.Parts.Keys.ToList();
        var plans = Catalog.Prints.Keys.Except(owned).ToList();
        dice.Shuffle(parts);
        dice.Shuffle(plans);
        var trait = (Trait)(1 + dice.Pick(5));
        int value = 7 + dice.Pick(5);
        if (trait == Trait.Inverse) value = -value - 3;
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

    public static List<Cell> Shuffle(IEnumerable<Cell> deck, uint seed)
    {
        var pile = deck.ToList();
        new Dice(seed).Shuffle(pile);
        return pile;
    }

    public static bool Valid(Cell cell) => Enum.IsDefined(cell.Trait) &&
        Math.Abs((long)cell.Value) is >= 1 and <= 30 && (cell.Value < 0) == (cell.Trait == Trait.Inverse);
}
