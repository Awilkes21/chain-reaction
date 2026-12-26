using Circuit;
using Godot;
using static Works.Synth;

namespace Works;

public partial class Machine
{
    static string CellName(Cell c) => c.Bond is Trait second ? $"{c.Trait}+{second} {c.Value}" :
        c.Etch != Etch.None ? $"{c.Etch} {c.Trait} {c.Value}" : $"{c.Trait} {c.Value}";

    static string EtchTip(Etch etch) => etch switch
    {
        Etch.Jumper => "Link neighboring magnitudes in either order for 1E. Normal matches keep their usual fees.",
        Etch.Buffer => "Recover 2E after the first paid hit. Leave more for Turbine or keep the circuit running.",
        Etch.Ghost => "Launch as a copy. Start with Relay to triple it, or trigger Aftershock on the first part.",
        Etch.Surge => "Repeat the first paid part for free, excluding Fuse. Put your best multiplier first.",
        Etch.Drain => "Also links magnitudes totaling 10. Triple the input, then drain all energy. Start with Dynamo to restore 3E.",
        _ => ""
    };

    string CellTip(Cell c)
    {
        string lead = c.Trait == Trait.Inverse && game.Cores.HasFlag(Core.Polarizer)
            ? "Polarizer triples a negative lead and makes it positive." : c.Trait.Describe();
        if (c.Bond is Trait bond)
        {
            string effect = bond == Trait.Inverse ? "Counts for Mirror and Inverse orders. Lead sets sign." : bond.Describe();
            return $"{CellName(c)}. Solo only, −{Cell.FusionCost}E. {lead} {bond} bond. {effect}";
        }
        if (c.Etch == Etch.None) return lead;
        return $"{CellName(c)}. {EtchTip(c.Etch)} " + (c.Trait == Trait.Plain ? "" : lead);
    }

    static string ShortMark(Etch etch) => etch switch
    {
        Etch.Jumper => "JMP", Etch.Buffer => "BUF", Etch.Ghost => "GHO",
        Etch.Surge => "SRG", Etch.Drain => "DRN", _ => ""
    };

    // Every small cell uses the same two-line face. Keep the underlying trait visible on upgrades.
    void CellTile(Rect2 rect, Cell c, Cmd action, int index, bool primed = false)
    {
        float x = rect.Position.X, y = rect.Position.Y, w = rect.Size.X, h = rect.Size.Y;
        Bevel(rect, Over(rect) ? Milk : Tint(c.Trait));
        int size = h > 55 ? 26 : 21;
        if (c.Bond is Trait bond)
        {
            Box(x + w / 2, y + 3, w / 2 - 3, h - 6, Tint(bond));
            Mid(x + 3, y + 2, w - 6, c.Value.ToString(), size, Ink, mono);
            string traits = $"{c.Trait}+{bond}";
            if (label.GetStringSize(traits, fontSize: 12).X > w - 7)
                traits = $"{c.Trait.ToString()[..3]}+{bond.ToString()[..3]}";
            Mid(x + 3, y + h - 21, w - 6, traits, 15, Ink);
        }
        else
        {
            bool etched = c.Etch != Etch.None;
            Mid(x + 3, y + 2, etched ? w * .39f : w - 6, c.Value.ToString(), size, Ink, mono);
            if (etched)
            {
                Box(x + w * .45f, y + 5, w * .5f, size - 2, Ink);
                Mid(x + w * .46f, y + 6, w * .48f, w < 75 ? ShortMark(c.Etch) : c.Etch.ToString(), 14, Amber);
            }
            Mid(x + 3, y + h - 21, w - 6, c.Trait.ToString().ToUpperInvariant(), 15, Ink);
        }
        if (primed) Lamp(x + w - 3, y + 3, Amber, true, 5);
        Register(rect, action, index, (primed ? "Guaranteed next hand. " : "") + CellTip(c));
    }

    Press operation;
    int donor, material;
    bool choosingLead;
    PressPreview projection = null!;
    string testLine = "", pairLine = "", fuseLine = "";
    static readonly Press[] PressModes = Enum.GetValues<Press>();

    void PressKey(Key key)
    {
        if (key is >= Key.Key1 and <= Key.Key6) Act(Cmd.Operation, (int)(key - Key.Key1));
        if (key == Key.Enter) Act(Cmd.CommitPress);
        if (key == Key.X) Act(Cmd.Reverse);
        if (key is Key.Left or Key.Right or Key.Up or Key.Down)
        {
            int step = key switch { Key.Up => -12, Key.Down => 12, Key.Left => -1, _ => 1 };
            Act(Cmd.Material, (material + S.Cells.Count * 3 + step) % S.Cells.Count);
        }
    }

    void PressAction(Cmd action, int id)
    {
        if (S.PressUsed || action != Cmd.Press && sheet != Sheet.Press) return;
        switch (action)
        {
            case Cmd.Press:
                sheet = Sheet.Press;
                choosingLead = false;
                operation = game.RareCell != null ? Press.Rare : Press.Jumper;
                donor = -1;
                material = deckIndex;
                break;
            case Cmd.Operation:
                if ((Press)id == Press.Rare && game.RareCell == null) return;
                if (operation == Press.Fuse && donor >= 0) material = deckIndex;
                operation = (Press)id;
                choosingLead = operation == Press.Fuse && (S.Cells[deckIndex].Bond != null || S.Cells[deckIndex].Etch != Etch.None);
                donor = -1;
                break;
            case Cmd.Material:
                if (operation == Press.Rare) return;
                material = id;
                if (operation != Press.Fuse || choosingLead)
                {
                    deckIndex = id;
                    choosingLead = false;
                }
                else if (id == deckIndex)
                {
                    donor = -1;
                    choosingLead = true;
                }
                else donor = id;
                break;
            case Cmd.Reverse:
                if (operation != Press.Fuse) return;
                if (donor < 0) { choosingLead = !choosingLead; break; }
                (deckIndex, donor) = (donor, deckIndex);
                material = donor;
                break;
            case Cmd.CommitPress:
                if (!projection.Allowed) { Notify(projection.Error); return; }
                if (Change(game.ApplyPress(operation, deckIndex, donor), Tone.Cash))
                {
                    deckIndex = projection.Selected;
                    sheet = Sheet.None;
                    Notify(operation == Press.Trim ? "Cell removed. Press resets next shop." :
                        $"{CellName(S.Cells[deckIndex])} ready. Press resets next shop.");
                }
                return;
        }
        PreviewPress();
    }

    // Recompute comparisons only on selection changes. Compare both lead orders on the projected deck.
    void PreviewPress()
    {
        projection = game.PreviewPress(operation, choosingLead ? -1 : deckIndex, donor);
        testLine = pairLine = "";
        if (!projection.Projected) return;
        var old = S.Cells[deckIndex];
        long before = operation is Press.Rare or Press.Split ? 0 : game.TestCell(old).Score;
        if (operation == Press.Trim)
        {
            testLine = $"Solo lost   {Num(before)} pts";
            pairLine = $"Links lost   {Deck.Links(S.Cells, old, deckIndex)}";
            return;
        }
        var deck = projection.Cells;
        var cell = deck[projection.Selected];
        Result Test(Cell a, Cell? b = null) => game.TestCell(a, partner: b, deckSize: deck.Count);
        var solo = Test(cell);
        testLine = $"Solo   {Num(solo.Score)} pts   /   {solo.Energy}E left";
        if (operation is Press.Jumper or Press.Buffer) testLine = $"Solo   {Num(before)} → {Num(solo.Score)} pts   /   {solo.Energy}E left";
        if (operation == Press.Split) testLine = $"Solo   {Num(solo.Score)} and {Num(Test(deck[^1]).Score)} pts";
        if (cell.Bond.HasValue)
        {
            pairLine = "Solo only   /   No links";
            fuseLine = $"Solo before fusion   /   {Num(before)} and {Num(game.TestCell(S.Cells[donor]).Score)} pts.";
            return;
        }
        long best = -1;
        for (int i = 0; i < deck.Count; i++)
        {
            if (i == projection.Selected || !deck[i].LinksWith(cell)) continue;
            Compare(cell, deck[i]);
            Compare(deck[i], cell);
        }
        if (best < 0) pairLine = "No matching partner";
        void Compare(Cell a, Cell b)
        {
            long score = Test(a, b).Score;
            if (score <= best) return;
            best = score;
            pairLine = $"{CellName(a)} + {CellName(b)}   /   {Num(score)} pts";
        }
    }

    string PressTip(Press mode) => mode switch
    {
        Press.Trim => "Remove one cell for free. Cut weak draws to find key cells sooner. At five cells you lose your redraw.",
        Press.Jumper => EtchTip(Etch.Jumper),
        Press.Buffer => EtchTip(Etch.Buffer),
        Press.Fuse => $"Add magnitudes. Keep the orange cell’s sign and both traits. Fires solo for {Cell.FusionCost}E. Only bare cells can fuse.",
        Press.Split => "Divide the value. The larger half keeps its trait and etch. The other gets the bond or becomes Plain.",
        _ => game.RareCell is Cell c ? EtchTip(c.Etch) : "Rare cells arrive in shops 1, 3 and 6."
    };

    void PressSheet()
    {
        var rare = game.RareCell;
        Text(493, 111, "ONE USE PER SHOP    /    PERMANENT THIS RUN", 19, Pale, 495, mono);
        Text(1042, 107, $"${S.Cash}", 25, Lime, 148, mono);
        for (int i = 0; i < PressModes.Length; i++)
        {
            var mode = PressModes[i];
            bool enabled = mode != Press.Rare || rare.HasValue;
            float x = 227 + i * 192;
            string name = mode.ToString().ToUpperInvariant();
            int cost = Run.PressPrice(mode);
            string fee = cost == 0 ? "FREE" : $"${cost}";
            if (mode == Press.Rare && rare is Cell c) name = c.Etch.ToString().ToUpperInvariant();
            Button(x, 193, 179, 54, enabled ? $"{i + 1}   {name}   {fee}" : "RARE   /   OFF", Cmd.Operation,
                PressTip(mode), i, mode == operation ? Orange : mode == Press.Rare ? Violet : null, 18, enabled);
        }
        bool fuse = operation == Press.Fuse, add = operation == Press.Rare;
        string instruction = add ? "RARE    /    Adds a cell. Blue outlines show its partners." :
            choosingLead ? "FUSE    /    Pick a bare cell to lead. Its sign carries over." :
            fuse ? $"FUSE    /    {CellName(S.Cells[deckIndex])} leads. Pick a donor or click the lead to change it." :
            operation == Press.Trim ? "TRIM    /    Select a cell to remove for the rest of the run." :
            "SELECT A CELL    /    Blue outlines show its partners after pressing.";
        Text(229, 272, instruction, 19, Milk, 867);
        if (fuse) Button(1119, 261, 245, 36, donor >= 0 ? "SWAP LEAD    [X]" : choosingLead ? "CANCEL    [X]" : "CHANGE LEAD    [X]", Cmd.Reverse, size: 17);
        else Text(1133, 272, $"{S.Cells.Count} / {Shop.MaxDeck} CELLS", 18, Pale, 226, mono);
        for (int i = 0; i < S.Cells.Count; i++)
        {
            var box = new Rect2(229 + i % 12 * 96, 315 + i / 12 * 78, 81, 62);
            CellTile(box, S.Cells[i], add ? Cmd.Info : Cmd.Material, i, i == S.Primed);
            if (!add && !choosingLead && i == deckIndex) Rim(box.Grow(4), Orange, 3);
            else if (fuse && i == donor) Rim(box.Grow(4), Sky, 3);
            else if (!fuse && operation != Press.Trim && projection.Projected &&
                S.Cells[i].LinksWith(projection.Cells[projection.Selected])) Rim(box.Grow(4), Sky);
        }
        Bevel(new(218, 478, 1164, 292), Case);
        var cells = projection.Cells;
        int n = cells.Count;
        bool show = projection.Projected;
        Text(244, 499, operation switch
        {
            Press.Rare => "RARE INPUT", Press.Fuse => "FUSED INPUT", Press.Split => "SPLIT OUTPUT",
            Press.Trim => "REMOVE FROM DECK", _ => "PERMANENT ETCH"
        }, 18, Amber, 337, mono);
        if (show || operation == Press.Trim)
        {
            var result = operation == Press.Trim ? S.Cells[deckIndex] : cells[projection.Selected];
            Text(244, 538, CellName(result) + (operation == Press.Split ? "  /  " + CellName(cells[^1]) : ""), 28, Milk, 404);
        }
        else Text(244, 538, choosingLead ? "Select a lead" : add ? CellName(rare!.Value) : CellName(S.Cells[deckIndex]), 27, Milk, 404);
        Wrap(244, 589, 390, PressTip(operation), 18, Milk);
        Text(244, 700, testLine, 18, Lime, 385, mono);
        Text(244, 728, pairLine, 18, Sky, 385, mono);
        Bevel(new(663, 499, 365, 248), Ink, true);
        Text(685, 516, "DECK     /     BEFORE → AFTER", 17, Pale, 325, mono);
        static int Draw(int total, int? primed) => (int)Math.Round((Run.HandSize - (primed.HasValue ? 1 : 0)) * 100d / (total - (primed.HasValue ? 1 : 0)));
        void Stat(int row, string label, int before, int after, string unit = "")
        {
            float y = 560 + row * 43;
            Text(685, y, label, 18, Milk, 151);
            Text(844, y, $"{before}{unit} → {after}{unit}", 19, before == after ? Pale : Sky, 170, mono);
        }
        Stat(0, "Link pairs", Deck.Pairs(S.Cells), Deck.Pairs(cells));
        Stat(1, "Reserve", S.Cells.Count - Run.HandSize, n - Run.HandSize);
        Stat(2, "Unpinned draw", Draw(S.Cells.Count, S.Primed), Draw(n, projection.Primed), "%");
        Stat(3, game.Cores.HasFlag(Core.ThinFilm) ? "Thin Film" : "If Thin Film", Deck.ThinBonus(S.Cells.Count), Deck.ThinBonus(n), "E");
        Register(new(665, 500, 363, 247), Cmd.Info, tip: "Draw chance per unpinned cell in the opening hand. The gold light marks a guaranteed cell. Thin Film gives this much extra energy on solo shots if installed.");
        string warning = !projection.Allowed ? projection.Error :
            S.Primed.HasValue && projection.Primed == null ? "Removes your guaranteed draw." :
            n == Run.HandSize ? "No reserve. All five cells start in hand." :
            projection.Primed is int pin ? $"Guaranteed next hand   /   {CellName(cells[pin])}" :
            add ? "Only offered here. Rerolls keep this rare cell." :
            fuse ? fuseLine :
            operation == Press.Split ? "New cells can link immediately. An even split gives matching numbers." :
            operation == Press.Trim ? "Use Remove on the shelf if you want to save the press for another edit." :
            "Both cells in a link can trigger their etches. Each effect fires once.";
        Text(1057, 514, projection.Allowed ? $"CASH   ${S.Cash} → ${S.Cash - projection.Cost}" : $"COST   ${projection.Cost}", 19, Lime, 292, mono);
        Wrap(1057, 563, 289, warning, 19, projection.Allowed ? Milk : Amber);
        string verb = operation switch { Press.Rare => "ADD RARE", Press.Trim => "TRIM FREE", _ => operation.ToString().ToUpperInvariant() };
        Button(1056, 662, 297, 70, verb + "   [ENTER]", Cmd.CommitPress, projection.Error, color: Orange, size: 23, enabled: projection.Allowed);
        Text(234, 771, "Fresh circuit with current cores. The best pair for the first result is shown lead first. Station rules excluded.", 15, Pale, 1119);
    }
}
