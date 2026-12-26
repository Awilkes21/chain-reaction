using Circuit;

// One public snapshot per purchase decision. Feature order is part of the
// trained model, so keep each column's name and computation together.
internal static class ShopFeatures
{
    private sealed record Feature(string Name, Func<Run, double> Value);

    private static readonly Feature[] Columns =
    [
        new("bias", _ => 1),
        new("progress", g => (double)g.S.Index / (Run.Rounds.Length - 1)),
        new("cash", g => Math.Min(1, g.S.Cash / 20d)),
        new("credits", g => g.S.Credits / 2d),
        new("capacity", g => (g.S.Capacity - 7d) / (Shop.MaxCapacity - 7)),
        new("spareShots", g => (Run.Shots - g.S.Used) / (double)Run.Shots),
        new("benchRoom", g => g.S.Rack.Bench.Count(c => c is null) / (double)g.S.Rack.Bench.Length),
        new("deckSize", g => g.S.Cells.Count / (double)Shop.MaxDeck),
        new("thinBonus", g => Deck.ThinBonus(g.S.Cells.Count) / 4d),
        new("magnitude", g => g.S.Cells.Average(c => Math.Abs(c.Value)) / 30d),
        new("links", g => Math.Min(1, Deck.Pairs(g.S.Cells) / (double)g.S.Cells.Count)),
        .. Enum.GetValues<Trait>().Where(t => t != Trait.Plain).Select(t =>
            new Feature($"trait.{t}", g => Math.Min(1, g.S.Cells.Count(c => c.Trait == t) / 3d))),
        .. Enum.GetValues<Part>().Select(p =>
            new Feature($"part.{p}", g => Owns(g.S.Rack, p) ? 1 : 0)),
        .. Enum.GetValues<Plan>().Select(p =>
            new Feature($"plan.{p}", g => g.S.Plans.Contains(p) ? 1 : 0)),
        // Published checkpoints have six core inputs and follow standard wiring.
        .. Enum.GetValues<Core>().Where(c => (c & CoreInfo.Standard) != 0).Select(c =>
            new Feature($"core.{c}", g => (g.Cores & c) != 0 ? 1 : 0)),
        // Preserve the published feature order. New encounters have no learned flag.
        .. new[] { TestLoad.Sag, TestLoad.Friction, TestLoad.Limiter, TestLoad.Thermal, TestLoad.Switchback }.Select(b =>
            new Feature($"boss.{b}", g => Ahead(g, b) ? 1 : 0))
    ];

    public static readonly string[] Names = Columns.Select(c => c.Name).ToArray();

    public static double[] Read(Run game)
    {
        var values = new double[Columns.Length];
        for (int i = 0; i < values.Length; i++) values[i] = Columns[i].Value(game);
        return values;
    }

    private static bool Owns(Layout rack, Part kind)
    {
        foreach (var chip in rack.Board) if (chip?.Kind == kind) return true;
        foreach (var chip in rack.Bench) if (chip?.Kind == kind) return true;
        return false;
    }

    private static bool Ahead(Run game, TestLoad boss)
    {
        // Keep the common opening identical across difficulties. Consider the
        // variable bosses on the public map starting at the shop after Sag.
        for (int i = 2; i < Run.Rounds.Length; i += 3)
        {
            if (game.S.Index < 2 && i > 2) break;
            if (i > game.S.Index && game.Grid.At(i, 1)!.Round.Load == boss) return true;
        }
        return false;
    }
}
