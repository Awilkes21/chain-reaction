using Circuit;
using Godot;

namespace Works;

public partial class Machine
{
    void Storefront()
    {
        Bevel(new(14, 148, 1572, 654), Case);
        Text(41, 168, "SUPPLY COUNTER", 35, Milk, 360, bold);
        Text(364, 176, $"Round clear   +${S.LastReward}   /   {(S.Filled ? "bonus included" : "bonus missed")}", 20, Lime, 488);
        Button(993, 164, 240, 45, "VIEW CIRCUIT", Cmd.Peek, "Inspect your layout before buying.");
        Button(1252, 164, 298, 45, "REROLL   $" + game.RollCost, Cmd.Reroll, "Replace unsold stock. Cost increases by $1 each time.", enabled: S.Cash >= game.RollCost);
        for (int i = 0; i < 6; i++)
        {
            float x = 41 + 255 * i;
            var o = S.Stock[i];
            Bevel(new(x, 228, 236, 231), Ink, true);
            if (o == null) { Mid(x + 7, 323, 222, "SOLD", 29, Steel, bold); continue; }
            string type, name, detail;
            Color color;
            if (o.Part is Part p)
            {
                var spec = Catalog.Parts[p];
                type = $"PART     /     {PartCost(p)} E";
                name = spec.Name;
                detail = PartTip(p);
                color = Face(p);
            }
            else if (o.Plan is Plan plan)
            {
                type = "BLUEPRINT";
                var print = Catalog.Prints[plan];
                name = print.Name;
                detail = print.Detail;
                color = Sky;
            }
            else
            {
                var cell = o.Cell!.Value;
                type = "INPUT CELL";
                name = cell.Trait + "  " + cell.Value;
                detail = cell.Trait.Describe();
                color = Tint(cell.Trait);
            }
            Box(x + 6, 234, 224, 29, color);
            Text(x + 17, 239, type, 16, Ink, 195, mono);
            Text(x + 16, 270, name.ToUpperInvariant(), 28, Milk, 207, bold);
            Wrap(x + 16, 312, 203, detail, 17, Pale);
            Button(x + 14, 403, 206, 41, "BUY    $" + o.Price, Cmd.Buy,
                o.Plan != null ? "Applies automatically for the rest of this run." : o.Cell != null ?
                    "Add to your deck for subsequent rounds." : "Fit this part from the bench next round.", i,
                    Ivory, 19, S.Cash >= o.Price);
        }
        Bevel(new(40, 477, 950, 229), Ink, true);
        Text(57, 490, "CELL WORKSHOP", 21, Milk);
        Text(253, 492, $"Select a cell to modify   /   {S.Cells.Count} in deck", 17, Pale, 480);
        for (int i = 0; i < S.Cells.Count; i++)
        {
            float x = 60 + i % 12 * 76, y = 526 + i / 12 * 54;
            var cell = S.Cells[i];
            var box = new Rect2(x, y, 65, 45);
            Bevel(box, Over(box) ? Milk : Tint(cell.Trait));
            Mid(x + 1, y + 2, 63, cell.Value.ToString(), 22, Ink, mono);
            Mid(x + 2, y + 25, 61, cell.Trait.ToString().ToUpperInvariant(), 12, Ink);
            if (i == deckIndex) Rim(box.Grow(3), Orange, 3);
            Register(box, Cmd.Deck, i, cell.Trait.Describe());
        }
        string[] verbs = ["+3 VALUE", "COPY", "REMOVE", "CHARGE", "+1 ENERGY"];
        string[] tips = ["Increase magnitude by 3, up to 30. Negative cells become more negative.",
            "Add an exact copy to the deck. Limit 24 cells.", "Remove this cell. Keep at least five.",
            "Replace the trait with Charged. Make the value positive.", "Permanently increase starting energy. Maximum 11."];
        for (int i = 0; i < verbs.Length; i++)
        {
            int cost = Shop.Cost((Service)i, S.Capacity);
            Button(58 + 184 * i, 641, 174, 46, $"{verbs[i]}  ${cost}", Cmd.Service, tips[i], i, i == 4 ? Lime : null, 17,
                cost <= S.Cash && (i != 4 || S.Capacity < Shop.MaxCapacity));
        }
        Bevel(new(1008, 477, 541, 229), Ink, true);
        Text(1025, 490, "SPARE PARTS", 20, Milk);
        Text(1199, 493, "Click a spare to sell for $1", 17, Pale, 315);
        for (int i = 0; i < 8; i++)
        {
            float x = 1027 + i % 4 * 127, y = 531 + i / 4 * 77;
            var chip = S.Rack.Bench[i];
            if (chip == null) { Bevel(new(x, y, 113, 64), Case, true); continue; }
            Button(x, y, 113, 64, Catalog.Parts[chip.Kind].Name, Cmd.Sell, "Sell this spare for $1. " + PartTip(chip.Kind), i, Face(chip.Kind), 17);
        }
        var next = Run.Rounds[S.Index + 1];
        Text(45, 737, $"NEXT    /    {S.Index + 2:00}     QUOTA   {Num(next.Quota)}", 24, Milk, 385, mono);
        Text(474, 739, next.Load == TestLoad.Normal ? "Standard load" : $"{next.Load.ToString().ToUpperInvariant()}    {next.Load.Describe()}", 19, Amber, 660);
        Button(1162, 722, 387, 60, "NEXT ROUND   [ENTER]", Cmd.Next, "Return to the patch bay. Cash carries over.", color: Orange, size: 25);
    }

    void Summary()
    {
        bool won = S.Phase == Phase.Won;
        Bevel(new(14, 148, 1572, 654), Case);
        Bevel(new(92, 188, 1416, 567), Ink, true);
        var c = won ? Lime : Orange;
        Mid(125, 227, 1350, won ? "ALL NINE QUOTAS MET" : "QUOTA MISSED", 63, c, bold);
        Mid(125, 322, 1350, $"Round {S.Index + 1}    /    {Num(S.Points)} of {Num(game.Round.Quota)} required", 26, Milk, mono);
        string[] titles = ["TOTAL OUTPUT", "BEST SHOT", "CELLS FIRED", "PART HITS"];
        long[] vals = [S.Total, S.Best, S.Fired, S.TotalHits];
        for (int i = 0; i < 4; i++)
        {
            float x = 184 + i * 313;
            Mid(x, 418, 292, titles[i], 19, Pale, mono);
            Mid(x, 454, 292, Num(vals[i]), 44, Milk, mono);
        }
        Mid(180, 559, 1240, won ? "Line complete. Try a different circuit on the same seed." :
            "Inspect the last shot to see where the signal lost power, or try another route.", 22, Pale);
        Button(276, 629, 297, 67, "LAST SHOT", Cmd.Last, enabled: last != null);
        Button(598, 629, 367, 67, "RETRY SEED", Cmd.Retry);
        Button(990, 629, 335, 67, "NEW RUN", Cmd.New, color: Orange, size: 30);
    }
}
