namespace Circuit;

public enum Press { Trim, Jumper, Buffer, Fuse, Split, Rare }

public sealed record PressPreview(int Cost, string Error, IReadOnlyList<Cell> Cells, int Selected, int? Primed)
{
    public bool Allowed => Error.Length == 0;
    public bool Projected { get; init; }
}

public sealed partial class Run
{
    private Cell[]? rareCells;

    // One independent shuffle for the three milestone shops. Neither a reroll
    // nor a normal draft can advance it, and a reload reconstructs it from seed.
    public Cell? RareCell
    {
        get
        {
            if (!Shopping || !SpliceShop(S.Index)) return null;
            if (rareCells == null)
            {
                rareCells = [new(5, Trait.Plain, Etch.Ghost), new(3, Trait.Live, Etch.Surge), new(6, Trait.Plain, Etch.Drain)];
                new Dice(S.Seed ^ 0xac7192d3u).Shuffle(rareCells);
            }
            return rareCells[S.Index switch { 0 => 0, 2 => 1, _ => 2 }];
        }
    }

    public static int PressPrice(Press operation) => operation switch
    {
        Press.Trim => 0,
        Press.Split or Press.Jumper or Press.Buffer or Press.Rare => 1,
        Press.Fuse => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(operation))
    };

    public PressPreview PreviewPress(Press operation, int index, int donor = -1)
    {
        int cost = Enum.IsDefined(operation) ? PressPrice(operation) : 0;
        var cells = S.Cells.ToList();
        int selected = Math.Clamp(index, 0, cells.Count - 1);
        int? primed = S.Primed;
        PressPreview Result(string error, bool projected = false) =>
            new(cost, error, cells.AsReadOnly(), selected, primed) { Projected = projected };
        static bool Bare(Cell c) => c.Etch == Etch.None && c.Bond == null;
        static int Signed(int magnitude, Trait trait) => trait == Trait.Inverse ? -magnitude : magnitude;

        if (!Shopping) return Result("Open the press in a shop.");
        if (S.PressUsed) return Result("Press already used this visit.");
        if (operation != Press.Rare && (uint)index >= cells.Count) return Result("Select a cell.");
        var cell = cells[selected];
        switch (operation)
        {
            case Press.Trim:
                if (cells.Count <= HandSize) return Result($"Keep at least {HandSize} cells.");
                cells.RemoveAt(index);
                if (primed == index) primed = null;
                else if (primed > index) primed--;
                selected = Math.Min(index, cells.Count - 1);
                break;
            case Press.Jumper:
            case Press.Buffer:
                if (!Bare(cell)) return Result("Choose an unetched, unfused cell.");
                cells[index] = cell with { Etch = operation == Press.Jumper ? Etch.Jumper : Etch.Buffer };
                break;
            case Press.Fuse:
                if (cells.Count <= HandSize) return Result($"Keep at least {HandSize} cells.");
                if ((uint)donor >= cells.Count || donor == index) return Result("Choose a different donor cell.");
                var other = cells[donor];
                if (!Bare(cell) || !Bare(other)) return Result("Both cells must be unetched and unfused.");
                int sum = Math.Abs(cell.Value) + Math.Abs(other.Value);
                if (sum > 30) return Result("Combined magnitude cannot exceed 30.");
                cells[index] = new(Signed(sum, cell.Trait), cell.Trait, Bond: other.Trait);
                cells.RemoveAt(donor);
                if (donor < index) selected--;
                // A guarantee on either ingredient follows the result, even with duplicate values.
                if (primed == index || primed == donor) primed = selected;
                else if (primed > donor) primed--;
                break;
            case Press.Split:
                if (cells.Count >= Shop.MaxDeck) return Result("Deck full. Remove a cell first.");
                int magnitude = Math.Abs(cell.Value);
                if (magnitude < 2) return Result("Split a cell of magnitude 2 or more.");
                int half = magnitude / 2;
                Trait second = cell.Bond ?? Trait.Plain;
                cells[index] = cell with { Value = Signed(magnitude - half, cell.Trait), Bond = null };
                cells.Add(new(Signed(half, second), second));
                break;
            case Press.Rare:
                if (RareCell is not Cell rare) return Result("Rare cells appear after Intake and bosses.");
                if (cells.Count >= Shop.MaxDeck) return Result("Deck full. Remove a cell first.");
                selected = cells.Count;
                cells.Add(rare);
                break;
            default:
                return Result("Choose a press operation.");
        }
        // A valid operation can still be previewed while saving up or selling a spare.
        return Result(S.Cash < cost ? $"Need ${cost} for this operation." : "", projected: true);
    }

    public bool ApplyPress(Press operation, int index, int donor = -1)
    {
        var change = PreviewPress(operation, index, donor);
        if (!change.Allowed) return Fail(change.Error);
        S.Cells = [.. change.Cells];
        S.Primed = change.Primed;
        S.Cash -= change.Cost;
        S.PressUsed = true;
        return true;
    }
}
