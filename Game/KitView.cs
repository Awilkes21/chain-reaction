using Circuit;
using Godot;

namespace Works;

public partial class Machine
{
    bool viewInstalled;
    int KitDeadline => S.Index < Kits.SecondBatch ? Kits.SecondBatch : Run.Rounds.Length - 1;
    bool LastKitShop => S.Index + 1 == KitDeadline;
    IEnumerable<Mod> InstalledKits() => Kits.All.Keys.Where(m => (S.Mods & m) != 0);

    void KitSheet()
    {
        var offers = game.KitOffers;
        var mods = viewInstalled ? InstalledKits().ToArray() : offers.ToArray();
        if (offers.Count > 0 && S.Mods != Mod.None)
            Button(689, 99, 272, 46, viewInstalled ? "VIEW OFFERS" : "INSTALLED MODS",
                viewInstalled ? Cmd.Kits : Cmd.Installed, color: Ivory);
        if (game.Shopping) Text(1012, 107, $"CASH   ${S.Cash}", 25, Lime, 188, mono);
        string window = LastKitShop ? "LAST CALL" : $"SHOPS  {(S.Index < Kits.SecondBatch ? 1 : Kits.SecondBatch + 1)}–{KitDeadline}";
        Text(226, 188, viewInstalled ? "IN SERVICE" : window, 23, LastKitShop && !viewInstalled ? Orange : Amber, 180, mono);
        string info = viewInstalled
            ? "Rules stay active for this run even if you sell the part." + (S.Index < Kits.SecondBatch ? " New kits after round 4." : "")
            : "Choose one. Get the part on your bench and keep its rule for the run. Rerolls leave kits alone.";
        Text(421, 188, info, 21, Milk, 953);

        bool full = !S.Rack.Bench.Contains(null);
        bool ready = !full && S.Cash >= Kits.Price;
        for (int i = 0; i < mods.Length; i++)
        {
            var mod = mods[i];
            var kit = Kits.All[mod];
            var part = Catalog.Parts[kit.Part];
            float x = 800 - 195 * mods.Length + 390 * i + 9;
            var tint = Face(kit.Part);
            Bevel(new(x, 234, 372, 531), Case);
            Box(x + 4, 238, 364, 6, tint);
            Screw(x + 20, 271);
            Screw(x + 352, 271);
            Mid(x + 34, 250, 304, kit.Name.ToUpperInvariant(), 34, Milk, bold);

            // The supplied part and the passive rule have separate labels and lifetimes.
            Bevel(new(x + 15, 300, 342, 78), Ivory);
            Box(x + 21, 306, 66, 66, tint);
            Mid(x + 23, 325, 62, part.Mark, 24, Ink, mono);
            Text(x + 97, 306, part.Name.ToUpperInvariant(), 20, Ink, 193);
            Text(x + 297, 306, $"{PartCost(kit.Part)} E", 18, Steel, 52, mono);
            Wrap(x + 97, 331, 252, KitPartNote(mod), 16, Ink);
            Register(new(x + 15, 300, 342, 78), Cmd.Info, tip: PartTip(kit.Part));

            Text(x + 21, 388, "MOD RULE", 17, tint, 315, mono);
            Wrap(x + 21, 411, 332, kit.Detail, 19, Milk);
            Text(x + 21, 505, KitFit(mod), 16, Sky, 330, mono);
            Bevel(new(x + 15, 535, 342, 62), Ink, true);
            Lamp(x + 34, 566, Lime);
            Mid(x + 48, 553, 296, KitExample(mod), 21, Lime, mono);
            Wrap(x + 21, 615, 332, kit.Hint, 18, Pale);

            if (viewInstalled)
            {
                int wired = S.Rack.Board.Count(c => c?.Kind == kit.Part);
                int spare = S.Rack.Bench.Count(c => c?.Kind == kit.Part);
                Mid(x + 15, 705, 342, $"{part.Name}   /   {wired} wired   {spare} spare", 19, Amber);
            }
            else
            {
                string caption = full ? "BENCH FULL" : !ready ? $"NEED ${Kits.Price - S.Cash} MORE" : $"INSTALL    ${Kits.Price}";
                Button(x + 15, 687, 342, 60, caption, Cmd.Install,
                    full ? "Sell a spare on the supply counter to make room." : $"Includes {part.Name}. Uses cash only. Locks in your choice for this batch.",
                    (int)mod, Orange, 23, ready);
            }
        }
    }

    string KitFit(Mod mod)
    {
        int Parts(Part kind) => S.Rack.Board.Concat(S.Rack.Bench).Count(c => c?.Kind == kind);
        int Cells(Trait trait) => S.Cells.Count(c => c.Has(trait));
        int matches = S.Cells.Where(c => !c.Bond.HasValue).GroupBy(c => Math.Abs(c.Value)).Sum(g => g.Count() * (g.Count() - 1) / 2);
        return mod switch
        {
            Mod.Sideband or Mod.Compressor => $"Forks {Parts(Part.Fork)}   /   Twin cells {Cells(Trait.Twin)}",
            Mod.Recall => $"Vaults {Parts(Part.Vault)}   /   Delays {Parts(Part.Delay)}",
            Mod.Short when last != null => $"Base {S.Capacity}E   /   Last shot {last.Energy}E left",
            Mod.Short => $"Base {S.Capacity}E   /   Gains {Parts(Part.Gain)}",
            Mod.Reflow => $"Non-Live cells {S.Cells.Count - Cells(Trait.Live)}   /   Salvage {(S.Plans.Contains(Plan.Salvage) ? "ON" : "OFF")}",
            Mod.Inverter => $"Crossed parts {S.Rack.Board.Count(c => c?.Cross == true)}   /   Polarity {(S.Plans.Contains(Plan.Polarity) ? "ON" : "OFF")}",
            Mod.Resonance => $"Deck pairs of equal magnitude {matches}",
            Mod.Overclock => $"Base {S.Capacity}E   /   Charged cells {Cells(Trait.Charged)}",
            _ => throw new ArgumentOutOfRangeException(nameof(mod))
        };
    }

    static string KitPartNote(Mod mod) => mod switch
    {
        Mod.Sideband => "Triple copies. Add 2 to originals.",
        Mod.Compressor => "Sum arrivals. Add 6 per extra.",
        Mod.Recall => "Add the previous input, then store this one.",
        Mod.Short => "Add 3 more with each hit this round.",
        Mod.Reflow => "Burn for ×6. Live discharges without burning.",
        Mod.Inverter => "Triple and rectify negatives. Otherwise add 3.",
        Mod.Resonance => "Double even numbers. Add 1 to odd numbers.",
        Mod.Overclock => "Roll ×1, ×1, ×2 or ×4 each shot.",
        _ => throw new ArgumentOutOfRangeException(nameof(mod))
    };

    // Printed signal examples before Focus, blueprints or other upgrades.
    static string KitExample(Mod mod) => mod switch
    {
        Mod.Sideband => "COPY 4  →  12 + 12",
        Mod.Compressor => "8 + 4 + 6  →  36",
        Mod.Recall => "4 + STORED 8 → 12 B + 8 A",
        Mod.Short => "1E  /  4  →  7  →  13",
        Mod.Reflow => "SOLO 4  →  24 + FUSE",
        Mod.Inverter => "GAIN 4  →  −8  →  24",
        Mod.Resonance => "4 + 4  →  16 + 16",
        Mod.Overclock => "5E  /  CROSS 4  →  16",
        _ => throw new ArgumentOutOfRangeException(nameof(mod))
    };
}
