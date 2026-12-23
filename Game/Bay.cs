using Circuit;
using Godot;
using ActionKind = Circuit.ActionKind;

namespace Works;

public partial class Machine
{
    static Vector2 Center(int slot) => new(slot < 0 ? 74 : slot >= 12 ? 1134 : 189 + 166 * (slot / 2),
        288 + 158 * (slot & 1));

    static Vector2 Port(int slot, bool output)
    {
        var pos = Center(slot);
        if (slot is >= 0 and < 12) pos.X += output ? 62 : -62;
        return pos;
    }

    static Vector2 Cable(int a, int b, float t)
    {
        var start = Port(a, true);
        var end = Port(b, false);
        float bend = Math.Abs(start.Y - end.Y) > 1 ? 39 : 12;
        float drop = bend == 39 ? 0 : 9;
        return start.BezierInterpolate(start + new Vector2(bend, drop), end + new Vector2(-bend, drop), end, t);
    }

    void Wire(int a, int b, bool live)
    {
        Color color = live ? TrackColor(a & 1) : Steel;
        var curve = new Vector2[25];
        for (int i = 0; i < curve.Length; i++) curve[i] = Cable(a, b, i / 24f);
        DrawPolyline(curve, Black, 13, true);
        DrawPolyline(curve, color.Darkened(.44f), 9, true);
        DrawPolyline(curve, color, 6, true);
        for (int i = 0; i < curve.Length; i++) curve[i].Y -= 1.4f;
        DrawPolyline(curve, color.Lightened(.24f), 1.5f, true);
    }

    void Bay()
    {
        var r = playingBack ? last : trial ?? preview;
        var visible = proposed ?? Rack;
        var paths = r?.Events.Where(e => e.Kind == ActionKind.Travel).Select(e => (e.From, e.Slot)).ToHashSet() ?? [];
        Bevel(new(14, 148, 1176, 418), Case);
        Bevel(new(29, 197, 1146, 331), new("1d242b"), true);
        Text(39, 161, "PATCH BAY", 22, Milk, 145);
        bool boss = game.Current.Site == Site.Boss;
        string status = playingBack ? previousRule : game.BossStatus(partner.HasValue);
        string message = boss ? $"{game.Current.Name.ToUpperInvariant()}    /    {status}" :
            S.Index == 0 ? "Click an OUT jack to switch tracks. Right-click a part to remove." :
            game.Current.Site switch
            {
                Site.Core => $"{game.Current.Name.ToUpperInvariant()}    /    Core installed. Hover over it below for details.",
                Site.Archive => "ARCHIVE    /    Clear for one free blueprint.",
                Site.Reclaimer => "RECLAIMER    /    Clear for two free cell removals or boosts.",
                Site.Foundry => "FOUNDRY    /    Clear for one free part.",
                _ => $"OVERLOAD    /    +{game.Current.Premium}% quota for an extra ${PowerGrid.ContractBonus}."
            };
        Text(189, 164, message, 17, boss ? Amber : Pale, 541);
        Register(new(186, 152, 546, 42), Cmd.Info, tip: game.Current.Rule);
        Button(771, 157, 226, 31, "PREVIEW LOG   [P]", Cmd.Trace,
            "Inspect every signal, energy change and scoring step.", size: 16, enabled: preview != null);
        Button(1010, 157, 152, 31, "UNDO   [Z]", Cmd.Undo, "Undo the last layout edit.", size: 16, enabled: game.CanUndo);
        for (int i = 0; i < 56; i++)
        {
            float x = 51 + i * 20;
            Box(x, 202, 2, i % 5 == 0 ? 9 : 4, Steel);
            Box(x, 521 - (i % 5 == 0 ? 7 : 3), 2, i % 5 == 0 ? 7 : 3, Steel);
        }
        for (int s = 0; s < 12; s++)
        {
            var c = Center(s);
            Bevel(new(c.X - 65, c.Y - 63, 130, 126), Ink, true, 2);
            for (int j = 0; j < 6; j++)
            {
                Box(c.X - 43 + j * 16, c.Y - 49, 6, 9, Black);
                Box(c.X - 43 + j * 16, c.Y + 40, 6, 9, Black);
            }
        }
        for (int s = -2; s < 12; s++)
        {
            var part = s >= 0 ? visible.At(s) : null;
            int target = part?.Cross == true ? (s + 2) ^ 1 : s + 2;
            Wire(s, target, paths.Contains((s, target)));
            if (part?.Kind == Part.Fork || paths.Contains((s, target ^ 1)))
                Wire(s, target ^ 1, paths.Contains((s, target ^ 1)));
        }
        for (int lane = 0; lane <= 1; lane++)
        {
            float y = Center(lane).Y;
            var tint = TrackColor(lane);
            bool active = paths.Any(p => p.From == lane - 2);
            Rect2 inlet = new(40, y - 56, 66, 115);
            Bevel(inlet, Rack.Track == lane ? tint : Case);
            Mid(43, y - 49, 61, "IN", 15, Rack.Track == lane ? Ink : Pale, mono);
            Mid(43, y + 22, 61, lane == 0 ? "A" : "B", 22, Rack.Track == lane ? Ink : Pale, bold);
            Jack(74, y, tint.Lightened(.27f), 17);
            Lamp(74, y, tint, active, 7);
            Register(inlet, Cmd.Inlet, lane, $"Start on track {(lane == 0 ? "A" : "B")}. Twin cells feed both.");
            if (Over(inlet)) Rim(inlet, Milk);
            Bevel(new(1102, y - 56, 62, 115), Ink, true);
            Mid(1105, y - 49, 56, "OUT", 15, Pale, mono);
            Jack(1134, y, tint, 17);
            long points = r?.Events.Where(e => e.Kind == ActionKind.Output && e.Slot == 12 + lane).Sum(e => e.Points) ?? 0;
            Mid(1106, y + 24, 55, Num(points), 20, points == 0 ? Steel : tint, mono);
            Register(new(1102, y - 56, 62, 115), Cmd.Info, tip: "Track subtotal before Focus and blueprint bonuses.");
            if (playingBack && activeColumn >= 6 && points > 0) Lamp(1134, y, tint, true, 9);
        }
        for (int s = 0; s < 12; s++)
        {
            var c = Center(s);
            var box = new Rect2(c.X - 64, c.Y - 62, 128, 124);
            var chip = visible.Board[s];
            bool on = paths.Any(pair => pair.Slot == s);
            var color = on ? TrackColor(s & 1) : Steel;
            if (chip == null)
            {
                Line(c.X - 59, c.Y, c.X + 59, c.Y, Black, 11);
                Line(c.X - 59, c.Y, c.X + 59, c.Y, color, 4);
                for (int j = 0; j < 2; j++)
                {
                    float x = c.X - 9 + j * 12;
                    Line(x, c.Y - 7, x + 7, c.Y, color, 3);
                    Line(x, c.Y + 7, x + 7, c.Y, color, 3);
                }
                Jack(c.X - 62, c.Y, color, 9);
                Jack(c.X + 62, c.Y, color, 9);
                Mid(c.X - 44, c.Y + 15, 88, SlotName(s), 15, Steel.Lightened(.2f), mono);
                if (Over(box) || dragging || held >= 0)
                {
                    Mid(c.X - 40, c.Y - 36, 80, "+", 24, Milk, mono);
                    Rim(box.Grow(1), Over(box) ? Milk : Pale, Over(box) ? 3 : 1);
                }
                Register(box, Cmd.Slot, s, "Empty socket. Signals continue straight through.");
            }
            else
            {
                bool dry = r?.Events.Any(e => e.Slot == s && e.Kind == ActionKind.Bypass) == true;
                string memory = chip.Kind is Part.Delay or Part.Vault ? $" Stored {chip.Memory}." : "";
                Register(box, Cmd.Slot, s, $"{PartTip(chip.Kind)} {chip.Hits} hits this round.{memory}" +
                    (Heated(chip) ? " Hot. Cost includes 1E extra per hit." : "") + (dry ? " Low energy. At least one arrival will pass unchanged." : ""));
                Faceplate(c.X, c.Y, chip, s, on, dry, r);
                Rect2 jack = new(c.X + 39, c.Y - 26, 42, 53);
                Register(new(c.X + 21, c.Y + 28, 39, 26), Cmd.Jack, s, "Click to switch the output track.");
                Register(jack, Cmd.Jack, s, chip.Kind == Part.Fork ? "Straight sends full value. The other track gets half, rounded toward zero. ±1 stays ±1." :
                    chip.Cross ? "Crossed. Click to continue straight." : "Straight. Click to cross to the other track.");
                if (trial != null && Over(box)) Register(box, Cmd.Slot, s);
                if (Over(jack)) Disc(c.X + 62, c.Y, 7, Milk);
                else if (Over(box) || held == s) Rim(box.Grow(3), held == s ? Orange : Milk, 3);
            }
        }
        if ((playingBack ? previousHot : S.HotSlot) is int heated)
        {
            var c = Center(heated);
            Rim(new(c.X - 68, c.Y - 65, 136, 130), Red, 3);
            Box(c.X - 26, c.Y - 72, 52, 19, Red);
            Mid(c.X - 24, c.Y - 73, 48, "+2E", 16, Ink, mono);
        }
        if (playingBack) Flight();
        var load = game.Round.Load;
        string hint = trial != null ? $"Test fit    /    {Num(preview!.Score)} → {Num(trial.Score)} points. Place to apply, Esc to cancel." :
            load != TestLoad.Normal ? load switch
            {
                TestLoad.Sag => "Spend every last unit of energy to recover full power.",
                TestLoad.Thermal => "Red costs include heat. Bench swaps keep heat on the part.",
                TestLoad.Switchback when r?.Events.Any(e => e.Kind == ActionKind.Boss) == true => "Mismatch. Change the output count or take two-thirds credit.",
                TestLoad.Switchback => "Full credit. Next shot, switch between one and multiple outputs.",
                TestLoad.Friction => "The first working socket heats up. Move its part before firing again.",
                _ => "Switch single ↔ linked, or finish on one output with 5E for full power next shot."
            } :
            held != -1 ? PartTip(Rack.At(held)!.Kind) :
            r?.Events.Any(e => e.Kind == ActionKind.Burn) == true ? "Fuse burns for ×6. Live keeps it at ×2 or double Live at ×3." :
            r?.Events.Any(e => e.Kind == ActionKind.Hit && e.Part == Part.Fuse) == true ? "Live discharges to Plain. Fuse stays in the machine." :
            r?.Events.Any(e => e.Kind == ActionKind.Merge) == true ? "Bus joins arrivals. A single output restores Focus." :
            S.Index == 0 && !Rack.Board.Any(c => c?.Kind == Part.Fork)
            ? "After Gain, try Dynamo for Focus or Fork to score on both tracks." : "Flows left to right. Empty sockets pass signals through.";
        if (game.Playing && !playingBack && game.Current.Inspected && S.Used == 0 && trial == null)
            hint = r != null && game.Round.Filled(r, S.Hand[selected], partner is int k ? S.Hand[k] : null)
                ? "First shot passes inspection. Full score for meeting the order."
                : $"First shot inspection   /   Meet the order or earn half above {Num(game.Round.Quota / 2)}.";
        string order = S.Filled ? "ORDER FILLED   +$2" : "ORDER   +$2   /   " + game.Round.Request;
        Text(40, 534, hint, 18, load == TestLoad.Normal && !(game.Current.Inspected && S.Used == 0) ? Milk : Amber, 635);
        Text(732, 534, order, 18, S.Filled ? Lime : Sky, 433);
        Register(new(717, 529, 447, 34), Cmd.Info, tip: "Meet this condition on any one shot, then clear this round for $2 extra. " + (S.Index switch { 0 => "44 includes Focus. Try a Plain 8 with Bias, Gain and Dynamo.", 5 => "The single pulse needs 200 before Focus or other bonuses.", 8 => "The last order is a final feat. Cash is shown in the run summary.", _ => "" }));
    }

    void Faceplate(float x, float y, Chip chip, int s, bool on, bool dry, Result? forecast)
    {
        var spec = Catalog.Parts[chip.Kind];
        Color tint = Face(chip.Kind);
        var p = sparks.LastOrDefault(a => a.Slot == s);
        bool flash = playingBack && sparks.Contains(p) && playTime - p.Time < .24f;
        bool set = dropped == s && time - placedAt < .23f;
        var r = new Rect2(x - 63, y - 61, 126, 122);
        if (flash || set) Rim(r.Grow(4), flash ? Amber : Milk, 4);
        Bevel(r, flash ? Milk : Ivory);
        Box(x - 59, y - 57, 118, 26, tint);
        Mid(x - 51, y - 54, 102, spec.Name.ToUpperInvariant(), 18, Ink);
        Bevel(new(x - 43, y - 24, 86, 48), Black, true, 2);
        string mark = chip.Kind switch
        {
            Part.Bias when S.Plans.Contains(Plan.Legacy) => "+" + Catalog.BiasValue(S.Plans.Count),
            Part.Dice => PartMark(chip),
            Part.Fuse when forecast?.Events.Any(e => e.Slot == s && e.Kind == ActionKind.Burn) == true => "BURN",
            Part.Fuse when forecast?.Events.FirstOrDefault(e => e.Slot == s && e.Kind == ActionKind.Hit) is { IncomingLive: 4 } => "×3",
            Part.Fuse when forecast?.Events.Any(e => e.Slot == s && e.Kind == ActionKind.Hit) == true => "×2",
            Part.Tap when forecast?.Events.FirstOrDefault(e => e.Slot == s && e.Kind == ActionKind.Hit) is { LiveBonus: > 0 } hit => "+" + hit.LiveBonus,
            Part.Bus when forecast?.Events.Any(e => e.Slot == s && e.Kind == ActionKind.Merge) == true => "JOIN",
            Part.Coil => "+" + (chip.Hits + 1) * 3,
            Part.Delay or Part.Vault when chip.Hits > 0 => Num(chip.Memory),
            _ => spec.Mark
        };
        Mid(x - 40, y - 22, 80, mark, 34, flash ? Milk : tint, mono);
        Jack(x - 62, y, on ? TrackColor(s & 1) : Pale);
        Jack(x + 62, y, tint, 14);
        string flow = chip.Kind == Part.Fork ? "A+B" : chip.Cross ? "X" : "OUT";
        Text(x + 22, y + 30, flow, 15, Ink, 35, mono);
        Lamp(x - 46, y + 40, dry ? Red : Orange, on || flash);
        int cost = PartCost(chip.Kind) + (Heated(chip) ? 1 : 0);
        Text(x - 32, y + 30, $"{cost}E", 17, Heated(chip) ? new Color("9c3014") : Ink, 42, mono);
        if (dry) Mid(x - 12, y + 31, 30, "!", 16, new Color("9c3014"), mono);
        if (flash)
        {
            float age = (playTime - p.Time) / .24f;
            for (int k = 0; k < 8; k++)
            {
                var dir = Vector2.FromAngle(k * MathF.PI / 4 + .28f);
                var start = new Vector2(x, y) + dir * (73 + age * 17);
                DrawLine(start, start + dir * (13 - 10 * age), Alpha(tint, 1 - age), 3, true);
            }
        }
    }

    static string SlotName(int slot) => slot switch
    {
        < 0 => "IN",
        >= 14 => "SUM",
        >= 12 => slot == 12 ? "OUT A" : "OUT B",
        _ => $"{(slot % 2 == 0 ? "A" : "B")}{slot / 2 + 1}"
    };

    void Flight()
    {
        float phase = playTime / beat;
        foreach (var e in last!.Events)
        {
            if (e.Kind == ActionKind.Travel)
            {
                float t = phase - e.Slot / 2;
                if (t is < 0 or > 1) continue;
                Vector2 pos = t < .7f ? Cable(e.From, e.Slot, t / .7f)
                    : Port(e.Slot, false).Lerp(Port(e.Slot, true), (t - .7f) / .3f);
                Color color = TrackColor(e.Slot & 1);
                for (int k = 4; k > 0; k--) Disc(pos.X, pos.Y, 6 + k * 4, Alpha(color, .11f));
                Disc(pos.X, pos.Y, 10, color);
                Disc(pos.X, pos.Y, 6, Milk);
            }
        }
        var contacts = last.Events.Where(e => e.Kind is ActionKind.Hit or ActionKind.Bypass && e.Slot / 2 == activeColumn);
        foreach (var group in contacts.GroupBy(e => e.Slot))
        {
            var c = Center(group.Key);
            int count = group.Count();
            int dry = group.Count(e => e.Kind == ActionKind.Bypass);
            string value = count == 1 ? Num(group.First().After) : $"{count - dry} HITS";
            Bevel(new(c.X - 42, c.Y - 24, 84, 48), Ink, true);
            Mid(c.X - 40, c.Y - 15, 80, dry == count ? "DRY" : value, 26, dry > 0 ? Red : Milk, mono);
        }
        if (activeColumn == Circuit.Engine.Columns)
        {
            float f = Math.Clamp((playTime - beat * 6.8f) * (speed + 1) * 2, 0, 1);
            float y = 336 - 20 * f;
            Bevel(new(439, y, 320, 71), Black);
            Mid(450, y + 8, 298, "+" + Num(last.Score), 43, Lime, mono);
            for (int j = 0; j < 14; j++)
            {
                float x = 599 + (j % 2 == 0 ? 1 : -1) * (160 + 130 * f);
                float v = y + 35 + (j / 2 - 3) * f * 25;
                Box(x, v, 14, 4, Alpha(j % 3 == 0 ? Lime : Amber, 1 - f));
            }
        }
    }
}
