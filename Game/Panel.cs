using Circuit;
using Godot;
using ActionKind = Circuit.ActionKind;

namespace Works;

public partial class Machine
{
    void Button(float x, float y, float w, float h, string text, Cmd action, string tip = "",
        int id = 0, Color? color = null, int size = 19, bool enabled = true)
    {
        Rect2 r = new(x, y, w, h);
        var c = enabled ? color ?? Steel : Case.Darkened(.32f);
        bool hot = enabled && (Over(r) || playingBack && r.HasPoint(mouse) &&
            action is Cmd.Pause or Cmd.Rate or Cmd.Cycle or Cmd.Loop or Cmd.Skip or Cmd.Rewind or Cmd.Sound);
        bool downNow = hot && pressed.Action == action && pressed.Id == id;
        if (downNow) r.Position += new Vector2(0, 3);
        if (hot) c = c.Lightened(.14f);
        Bevel(r, c, downNow);
        if (hot) Rim(r, Milk, 1);
        Mid(x + 6, r.Position.Y + (h - size) * .5f - 2, w - 12, text, size,
            enabled ? color.HasValue ? Ink : Milk : Pale.Darkened(.35f), size >= 30 ? bold : label);
        Register(r, enabled ? action : Cmd.Info, id, tip);
    }

    // Forecast a move without putting it into the undo stack or advancing any random stream.
    Layout? proposed;
    Result? trial;
    void TryPlacement()
    {
        proposed = null;
        trial = null;
        if (sheet != Sheet.None || playingBack || !game.Playing) return;
        int source = dragging ? pressed.Id : held;
        if (source < 0 || Rack.At(source) == null) return;
        for (int i = 0; i < Circuit.Engine.Slots; i++)
        {
            if (source == i || !new Rect2(Center(i) - new Vector2(64, 62), 128, 124).HasPoint(mouse)) continue;
            proposed = Rack.Swap(source, i);
            trial = game.Preview(selected, proposed, partner);
            return;
        }
    }

    public override void _Draw()
    {
        targets.Clear();
        float kick = shake * settings.Impact;
        if (kick > 0) DrawSetTransform(new(MathF.Sin(time * 250) * kick, MathF.Cos(time * 300) * kick));
        Box(-10, -10, 1620, 920, Ink);
        if (InMenu) DrawConsole();
        else
        {
            Bevel(new(14, 12, 1572, 122), Case);
            TryPlacement();
            Header();
            if (sheet == Sheet.Grid) Dispatch();
            else if (Workbench)
            {
                Bay();
                Instrument();
                Trays();
            }
            else if (game.Shopping) Storefront();
            else Summary();
            if (playingBack) Transport();
            else if (Practicing) PracticeBanner();
            else Footer();
        }
        if (sheet is not (Sheet.None or Sheet.Grid)) SheetView();
        if (dragging && proposed == null && pressed.Action == Cmd.Slot && Rack.At(pressed.Id) is Chip chip)
        {
            DrawRect(new(mouse.X - 62, mouse.Y - 25, 136, 70), Alpha(Black, .65f));
            Mini(mouse.X - 68, mouse.Y - 34, chip, -1);
        }
        DrawTextureRect(grain, new(0, 0, 1600, 900), true);
        Target hover = At(mouse);
        Input.SetDefaultCursorShape(hover.Action is Cmd.None or Cmd.Info ? Input.CursorShape.Arrow : Input.CursorShape.PointingHand);
        if (noticeTime > 0)
        {
            var center = VisiblePanel.GetCenter().X;
            float top = Math.Min(773, VisiblePanel.End.Y - 85);
            Bevel(new(center - 430, top, 860, 52), Black);
            Mid(center - 420, top + 13, 840, notice, 22, Amber);
        }
        else if (proposed == null && !dragging && !playingBack && hoverTime > .37f && !string.IsNullOrEmpty(hover.Tip))
        {
            var bounds = VisiblePanel;
            float x = Math.Clamp(mouse.X + 18, bounds.Position.X + 16, bounds.End.X - 424), y = mouse.Y + 28;
            var note = hover.Tip;

            float h = 41;
            string row = "";
            foreach (var word in note.Split(' '))
            {
                if (label.GetStringSize(row + " " + word, fontSize: 19).X > 372)
                { h += 23; row = ""; }
                row += " " + word;
            }
            if (y + h > bounds.End.Y - 16) y = Math.Max(bounds.Position.Y + 16, mouse.Y - h - 14);
            Bevel(new(x, y, 406, h), Ivory);
            Box(x, y, 6, h, Orange);
            Wrap(x + 18, y + 9, 372, note, 19, Ink);
        }
    }

    void Header()
    {
        Screw(30, 28);
        Screw(1570, 28);
        Screw(30, 116);
        Screw(1570, 116);
        // Etched pulse mark and type plate.
        DrawPolyline([new(47, 75), new(60, 75), new(72, 40), new(87, 102), new(100, 68), new(113, 68)], Orange, 8, true);
        Disc(47, 75, 5, Milk);
        Disc(113, 68, 5, Milk);
        Text(130, 26, "CHAIN", 38, Milk, 172, bold);
        Text(130, 65, "REACTION", 42, Milk, 180, bold);
        Box(326, 29, 2, 87, Ink);
        bool boss = game.Current.Site == Site.Boss;
        Text(351, 30, boss ? "BOSS" : "ROUND", 17, boss ? Orange : Pale);
        Text(349, 48, $"{S.Index + 1:00}", 50, Milk, 70, bold);
        Text(412, 64, "/ 09", 23, Pale, 69, mono);
        for (int i = 0; i < 9; i++)
            Box(350 + i * 14, 106, 10, 7, i <= S.Index ? Orange : (i % 3 == 2 ? Pale : Ink));

        long display = S.Points + (playingBack ? Displayed : 0);
        Bevel(new(503, 24, 466, 98), new("171811"), true);
        Text(524, 32, "OUTPUT", 16, Amber, 109, mono);
        Digits(529, 57, 228, display, playingBack && Paid && clip.Cleared ? Lime : Amber);
        Text(774, 39, "QUOTA", 17, Pale, 90, mono);
        if (game.Playing && !playingBack)
            Text(840, 39, $"{Num(game.Round.Quota - S.Points)} TO GO", 16, Amber, 111, mono);
        Text(773, 56, Num(game.Round.Quota), 30, Milk, 170, mono);
        long potential = game.Playing && !playingBack ? (trial ?? preview)?.Score ?? 0 : 0;
        for (int i = 0; i < 22; i++) Box(776 + 7.7f * i, 99, 6, 9,
            i + 1 <= 22d * display / game.Round.Quota ? Lime :
            i + 1 <= 22d * (display + potential) / game.Round.Quota ? Amber : Steel);
        Register(new(769,31,184,83),Cmd.Info,tip:"Green shows points earned. Amber adds the current preview. Meet the quota in three shots.");
        Text(997, 31, "SHOTS LEFT", 17, Pale, 136);
        for (int i = 0; i < Run.Shots; i++)
        {
            bool on = i < Run.Shots - S.Used - (playingBack ? 1 : 0);
            float a = 997 + i * 39;
            Bevel(new(a, 59, 30, 47), Black, true, 2);
            Box(a + 5, 63, 20, 36, on ? Orange : Case);
            Box(a + 8, 66, 14, 28, on ? Amber : Ink);
            if (on) Box(a + 11, 68, 3, 24, Milk);
        }
        Text(1154, 31, "CASH", 17, Pale);
        Text(1151, 59, "$" + (S.Cash + (playingBack && Paid ? clip.Result.Cash + clip.Reward : 0)), 36, Lime, 108, mono);
        if (playingBack)
        {
            PlaybackLabel();
            return;
        }
        Button(1276, 29, 86, 36, Rates[speed], Cmd.Speed, "Playback speed [S]. Switch between 1×, 2×, fast and instant.");
        Button(1371, 29, 83, 36, synth.Muted ? "MUTED" : "SOUND", Cmd.Sound, "Toggle audio [M].", size: 16);
        Button(1463, 29, 85, 36, "GUIDE", Cmd.Help, "Read the quick guide [F1].", color: Ivory, size: 17);
        bool recent = !playingBack && last != null && time - finishedAt < 4;
        Button(1276, 78, 77, 36, recent ? $"+{Num(last!.Score)}" : "LOG [L]", Cmd.Last, "Inspect the last firing [L].", color: recent ? Lime : null, size: 16, enabled: last != null);
        Button(1362, 78, 90, 36, "REPLAY [V]", Cmd.Replay, "Watch the last shot [V] or best shot [H]. Browse the whole run with ↑ and ↓.", color: last != null ? Sky : null, size: 16, enabled: last != null);
        Button(1461, 78, 87, 36, "MENU", Cmd.Menu, "Resume, change settings, start a new run or export a playtest [Esc].", size: 16);
    }

    void Footer()
    {
        Bevel(new(14, 817, 1572, 68), Case);
        Button(32, 831, 138, 39, sheet == Sheet.Grid ? "BACK  [G]" : "GRID  [G]", sheet == Sheet.Grid ? Cmd.Close : Cmd.Grid, "View stations, bosses and active cores.", color: Amber, size: 17);
        Button(183, 831, 142, 39, "DECK   [TAB]", Cmd.Book, "Inspect your deck and blueprints.", size: 17);
        BossStrip();
        var cores = Enum.GetValues<Core>().Where(c => (game.Cores & c) != 0).ToArray();
        bool offers = game.KitOffers.Count > 0;
        if (S.Phase is Phase.Won or Phase.Lost && (playtest?.Count > 0 || uploads?.Enabled == true))
        {
            Button(347,831,240,39,"PLAYTEST DATA",Cmd.Research,"Export local recordings or diagnostics.",color:Sky);
            Text(612,841,uploads?.Enabled == true ? uploads.Status :
                settings.Logging ? "Run recorded locally. Export to share." : "History available. Recording is off.",18,Pale,427);
        }
        else if (S.Plans.Count + cores.Length == 0 && S.Mods == Mod.None && !offers)
            Text(347, 842, "Reach the quota in three shots to open the shop. Clear nine rounds to win.", 18, Pale, 690);
        else
        {
            float left = 345;
            if (offers)
            {
                Button(left, 831, 185, 40, LastKitShop ? "KITS   LAST CALL   [K]" : $"KITS THRU R{KitDeadline}   [K]",
                    Cmd.Kits, $"One choice until you leave the round {KitDeadline} shop. The next reroll won't change it.", color: Orange, size: 17);
                left += 195;
            }
            foreach (var mod in InstalledKits())
            {
                var kit = Kits.All[mod];
                Button(left, 831, 135, 40, kit.Name + "  [K]", Cmd.Installed, kit.Detail, (int)mod, Amber, 17);
                left += 145;
            }
            foreach (var core in cores)
            {
                Bevel(new(left, 831, 118, 40), Violet);
                Mid(left + 4, 841, 110, core.Title(), 17, Ink);
                Register(new(left, 831, 118, 40), Cmd.Info, tip: core.Description() + " " + CoreFit(core) + ".");
                left += 128;
            }
            float step = Math.Min(153, (1045f - left) / Math.Max(1, S.Plans.Count));
            if (step < 90)
                Button(left, 831, Math.Min(150, 1038 - left), 40, $"{S.Plans.Count} PRINTS", Cmd.Book, "Inspect all installed blueprints.", color: Sky, size: 17);
            else
            {
                for (int i = 0; i < S.Plans.Count; i++)
                {
                    var print = Catalog.Prints[S.Plans[i]];
                    float x = left + i * step;
                    Bevel(new(x, 831, step - 8, 40), new("203446"), true, 2);
                    Mid(x + 5, 841, step - 18, print.Name, 17, Sky);
                    Register(new(x, 831, step - 8, 40), Cmd.Book, tip: print.Detail);
                }
            }
        }
        Text(1350, 828, S.Difficulty.ToString().ToUpperInvariant(), 16, S.Difficulty == Difficulty.Redline ? Orange : Amber, 192, mono);
        Text(1350, 851, $"SEED  {S.Seed:00000000}", 17, Pale, 194, mono);
        Register(new(1347, 823, 199, 53), Cmd.Restart, tip: "Set up a run, change difficulty or replay this seed.");
        Screw(1565, 850);
    }

    void Trays()
    {
        Bevel(new(14, 580, 781, 222), Case);
        Text(37, 598, "INPUT CELLS", 23, Milk);
        var cards = S.Hand.ToArray();
        int lead = playingBack ? clip.Record.Lead : selected;
        int? partner = ActivePartner;
        string hint = partner is int p ? $"LINKED   {cards[lead].Value}  &  {cards[p].Value}   →   {new Feed(cards[lead], cards[p]).Value}" :
            playingBack ? "SINGLE FEED" : "Right-click to link";
        Text(195, 600, hint, 17, partner == null ? Pale : Sky, 175);
        bool coupled = (game.Cores & Core.Coupler) != 0;
        bool latch = (game.Cores & Core.Latch) != 0;
        Register(new(192, 590, 180, 39), Cmd.Info, tip: "Match numbers ignoring sign or share a non-Plain trait. Keep the first sign and both effects. Jumper links neighbors for 1E. Drain links totals of 10. Fused cells fire solo. " +
            (latch ? Core.Latch.Description() : coupled ? "Coupler links for free and draws up to two replacements." : (S.Mods & Mod.Resonance) != 0 ? "Resonance waives equal-number fees. Draw one replacement." : "Different traits cost 3E. Draw one replacement."));
        if (playingBack)
        {
            var cell = cards[lead];
            string feed = partner is int j ? $"{CellName(cell)}  +  {CellName(cards[j])}" : CellName(cell);
            Bevel(new(382, 594, 390, 34), Ink, true);
            Mid(390, 600, 374, feed.ToUpperInvariant(), 18, Milk, mono);
        }
        else
        {
            Cell? next = game.Playing && S.Pile.Count > 0 ? S.Pile[0] : null;
            string draw = next is Cell c ? $"NEXT   {CellName(c).ToUpperInvariant()}" : $"PILE   {S.Pile.Count}";
            Button(377, 594, 186, 34, draw, Cmd.Pile, $"Reserve of {S.Pile.Count}. The next cell replaces a fired or discarded input. Click to inspect the pile.", color: next is Cell top ? Tint(top.Trait) : null, size: 16, enabled: !peek);
            Button(575, 594, 197, 34, S.Vent ? "REDRAW USED" : "REDRAW   [R]", Cmd.Redraw,
                "Discard the selected cell and draw another. Once per round.", size: 17,
                enabled: !S.Vent && S.Pile.Count > 0 && !peek);
        }
        for (int i = 0; i < Run.HandSize; i++)
        {
            float x = 39 + 149 * i;
            var shell = new Rect2(x, 648, 132, 133);
            if (i >= cards.Length)
            {
                Bevel(shell.Grow(4), Ink, true);
                for (int j = 0; j < 7; j++) Box(x + 24 + j * 13, 706, 8, 16, Steel);
                Mid(x, 737, 132, "SPENT", 15, Pale, mono);
                continue;
            }
            var cell = cards[i];
            bool chosen = i == lead || partner == i;
            bool matches = !playingBack && game.CanLink(lead, i);
            Color edge = i == lead ? Orange : Sky;
            var tint = Tint(cell.Trait);
            Bevel(shell.Grow(4), Ink, true);
            if (chosen) Rim(shell.Grow(6), edge, 3);
            else if (matches) Rim(shell.Grow(4), Sky, 2);
            for (int k = 0; k < 7; k++) Box(x + 24 + k * 13, 762, 8, 16, Amber.Darkened(.22f));
            float y = chosen ? 639 : Over(shell) ? 643 : 648;
            if (chosen && playingBack && !settings.Reduced) y += 10 * Math.Min(1, playTime * 12);
            Bevel(new(x + 2, y, 128, 119), chosen ? Milk : Ivory.Darkened(.1f));
            Box(x + 6, y + 5, 120, 25, tint == Ivory ? Steel : tint);
            if (cell.Bond is Trait bond)
            {
                Box(x + 66, y + 5, 60, 25, Tint(bond));
                Mid(x + 7, y + 9, 58, cell.Trait.ToString(), 15, tint == Ivory ? Milk : Ink);
                Mid(x + 67, y + 9, 58, bond.ToString(), 15, Ink);
            }
            else Mid(x + 7, y + 8, 118, cell.Trait.ToString().ToUpperInvariant(), 16, tint == Ivory ? Milk : Ink, mono);
            string mark = cell.Bond != null ? $"FUSED −{Cell.FusionCost}E" : cell.Etch == Etch.None ? "" : cell.Etch.ToString().ToUpperInvariant();
            Mid(x + 12, y + 29, 108, cell.Value.ToString(), mark == "" ? 57 : 39, Ink, bold);
            if (mark != "") Mid(x + 8, y + 69, 116, mark, 16, Ink, mono);
            Text(x + 11, y + 93, $"0{i + 1}", 15, Steel, 36, mono);
            string link = i == lead ? "LEAD" : partner == i ? playingBack ? "LINK" : "UNLINK" : matches ? "+ LINK" : "";
            if (link.Length == 0 && !playingBack && game.Playing)
            {
                var others = Enumerable.Range(0, cards.Length).Where(j => game.CanLink(i, j)).Select(j => j + 1);
                string slots = string.Join(" ", others);
                if (slots != "") link = "↔ " + slots;
            }
            var reuse = trial ?? preview;
            if (!playingBack && game.Playing && reuse != null && S.Used < Run.Shots - 1 && S.Points + reuse.Score < game.Round.Quota && ((reuse.Kept == HeldCell.Partner && partner == i) || (reuse.Kept == HeldCell.Lead && i == lead))) link = "KEEP";
            if (link != "")
            {
                Box(x + 39, y + 89, 82, 24, chosen ? edge : matches ? Sky : Steel);
                Mid(x + 41, y + 91, 78, link, 16, chosen || matches ? Ink : Milk, mono);
            }
            else for (int k = 0; k < 9; k++) Box(x + 67 + 6 * k, y + 96, 2 + k % 3, 10, Steel);
            if (chosen) Lamp(x + 115, y + 46, edge, true, 5);
            string tip = CellTip(cell);
            if (Over(shell.Grow(6)) && game.Playing && !playingBack)
            {
                var check = game.Preview(i);
                tip += $" Forecast +{Num(check.Score)} with {check.Energy} energy left.";
            }

            if (link == "KEEP") tip += " This input stays in hand for the next shot.";
            else if (matches && Over(shell.Grow(6)))
            {
                var pair = game.Preview(lead, partner: i);
                string keep = pair.Kept switch
                {
                    HeldCell.Lead => "Latch keeps the lead.",
                    HeldCell.Partner => "Return path keeps the partner.",
                    _ => coupled ? "Coupler refills both if able." : "Spend both and draw one if able."
                };
                int cost = coupled ? 0 : Kits.LinkCost(new Feed(cards[lead], cell), S.Mods);
                tip += $" Link with #{lead + 1} for +{Num(pair.Score)}. Link costs {cost}E. {keep}";
            }
            else if (link.StartsWith("↔")) tip += " The numbers beside the arrows show matching hand slots.";
            Register(shell.Grow(6), Cmd.Pick, i, tip);
            if (matches) Register(new(x + 36, y + 86, 90, 31), Cmd.Link, i, tip);
        }

        if (playingBack) { HitTape(); return; }
        Bevel(new(808, 580, 778, 222), Case);
        Text(831, 598, "BENCH", 23, Milk, 113);
        Text(944, 601, "Drag to a socket or click a part, then its destination.", 18, Pale, 598);
        for (int i = 0; i < 8; i++)
        {
            float x = 833 + i % 4 * 185, y = 640 + i / 4 * 74;
            int id = i + 12;
            Bevel(new(x, y, 171, 63), Ink, true);
            if (Rack.Bench[i] is Chip part) Mini(x, y, part, id);
            else
            {
                for (int j = 0; j < 3; j++) Box(x + 52, y + 21 + 8 * j, 68, 4, Black);
                if (Over(new(x, y, 171, 63)) && (held != -1 || dragging)) Rim(new(x, y, 171, 63), Milk);
                Register(new(x, y, 171, 63), Cmd.Slot, id, "Return a part to this bench slot.");
            }
        }
    }

    bool Overclocked(Chip chip) => chip.Kind == Part.Dice && chip.Cross && (S.Mods & Mod.Overclock) != 0;
    string PartMark(Chip chip) => Overclocked(chip) ? "×4" : chip.Kind == Part.Dice && (playingBack || game.Playing)
        ? "×" + Catalog.JitterMultiplier(Catalog.JitterRoll(game.ShotSeed, chip.JitterId))
        : Catalog.Parts[chip.Kind].Mark;

    bool Heated(Chip chip) => game.Round.Load == TestLoad.Thermal && chip.Hits > 0;
    int PartCost(Chip chip) => Kits.Cost(chip.Kind, S.Plans.Contains(Plan.Legacy), chip.Cross, S.Mods);
    string PartTip(Chip chip)
    {
        if (chip.Tripped) return "Tripped. The outage follows this part even on the bench. It returns after the shot.";
        if (chip.Kind == Part.Dynamo && game.Cores.HasFlag(Core.Exciter)) return Core.Exciter.Description();
        if (Overclocked(chip)) return Kits.All[Mod.Overclock].Detail;
        string text = PartTip(chip.Kind);
        foreach (var mod in InstalledKits())
        {
            var kit = Kits.All[mod];
            if (chip.Kind == kit.Part || mod == Mod.Recall && chip.Kind == Part.Vault)
                return text + " " + kit.Name + " • " + kit.Detail;
        }
        return text;
    }

    int PartCost(Part part) => Catalog.Cost(part, S.Plans.Contains(Plan.Legacy));
    string PartTip(Part part) => part == Part.Bias && S.Plans.Contains(Plan.Legacy)
        ? $"Retrofit active. Add {Catalog.BiasValue(S.Plans.Count)} to each arrival."
        : Catalog.Parts[part].Detail;

    void Mini(float x, float y, Chip part, int id)
    {
        Rect2 r = new(x, y, 171, 63);
        var spec = Catalog.Parts[part.Kind];
        var tint = Face(part.Kind);
        Bevel(r, id >= 0 && Over(r) ? Milk : Ivory);
        Box(x + 4, y + 4, 55, 55, tint);
        Mid(x + 6, y + 16, 51, PartMark(part), 23, Ink, mono);
        Text(x + 67, y + 10, spec.Name.ToUpperInvariant(), 17, Ink, 96);
        int cost = PartCost(part) + (Heated(part) ? 1 : 0);
        Text(x + 67, y + 33, cost + " E", 17, Heated(part) ? new Color("9c3014") : Steel, 68, mono);
        if (part.Tripped)
        {
            Box(x + 4, y + 4, 55, 55, Red);
            Mid(x + 5, y + 16, 53, "OFF", 23, Ink, mono);
        }
        if (part.Cross) Text(x + 132, y + 32, "X", 17, Ink);
        if (id >= 0)
        {
            if (held == id || Over(r)) Rim(r.Grow(1), held == id ? Orange : Milk, 3);
            Register(r, Cmd.Slot, id, PartTip(part) + (Heated(part) ? " Hot. Cost includes 1E extra per hit." : ""));
        }
    }
}
