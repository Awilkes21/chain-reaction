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
        var r = playingBack ? clip.Result : trial ?? preview;
        var visible = proposed ?? Rack;
        var paths = r?.Events.Where(e => e.Kind == ActionKind.Travel).Select(e => (e.From, e.Slot)).ToHashSet() ?? [];
        var triggers = r?.Events.Where(IsRule).DistinctBy(e => (e.Slot, e.Mod, e.Module, e.Etch)).ToArray() ?? [];
        Bevel(new(14, 148, 1176, 418), Case);
        Bevel(new(29, 197, 1146, 331), new("1d242b"), true);
        bool boss = game.Current.Site == Site.Boss;
        if (boss)
        {
            var accent = BossTint(game.Round.Load);
            Bevel(new(33, 156, 202, 34), accent);
            Mid(40, 160, 188, game.Current.Name.ToUpperInvariant(), 21, Ink, bold);
            Register(new(33, 156, 202, 34), Cmd.Bosses, tip: game.Current.Rule);
        }
        else Text(39, 161, "PATCH BAY", 22, Milk, 145);
        string status = game.BossStatus(ActivePartner.HasValue);
        string message = boss ? status :
            Practicing ? "Follow the highlighted step below. Esc ends practice." :
            S.Index == 0 ? "Click an OUT jack to switch tracks. Right-click a part to remove." :
            game.Current.Site switch
            {
                Site.Core when game.Hardwired(game.Current) => $"{game.CoreAt(game.Current).Title().ToUpperInvariant()}    /    Hardwired to {game.DefaultExit.Name} next round.",
                Site.Core => $"{game.Current.Name.ToUpperInvariant()}    /    Core installed. Hover over it below for details.",
                Site.Archive => "ARCHIVE    /    Clear for one free blueprint.",
                Site.Reclaimer => "RECLAIMER    /    Clear for two free cell removals or boosts.",
                Site.Foundry => "FOUNDRY    /    Clear for one free part.",
                _ => $"OVERLOAD    /    +{game.Current.Premium}% quota for an extra ${PowerGrid.ContractBonus}."
            };
        if (playingBack && !boss) message = $"SHOT {clip.Shots:00}     /     {game.Current.Name.ToUpperInvariant()}     /     {S.Difficulty.ToString().ToUpperInvariant()}";
        Text(boss ? 249 : 189, 164, message, 17, boss ? Milk : Pale, boss ? 504 : 541);
        Register(new(boss ? 241 : 186, 152, boss ? 519 : 546, 42), Cmd.Info, tip: game.Hardwired(game.Current) ? game.CoreAt(game.Current).Description() : game.Current.Rule);
        if (playingBack) PulseRail();
        else
        {
            Button(771, 157, 226, 31, "PREVIEW LOG   [P]", Cmd.Trace,
                "Inspect every signal, energy change and scoring step.", size: 16, enabled: preview != null);
            Button(1010, 157, 152, 31, "UNDO   [Z]", Cmd.Undo, "Undo the last layout edit.", size: 16, enabled: game.CanUndo);
        }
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
            int target = part is { Tripped: false, Cross: true } ? (s + 2) ^ 1 : s + 2;
            Wire(s, target, paths.Contains((s, target)));
            if (part is { Kind: Part.Fork, Tripped: false } || paths.Contains((s, target ^ 1)))
                Wire(s, target ^ 1, paths.Contains((s, target ^ 1)));
        }
        for (int lane = 0; lane <= 1; lane++)
        {
            float y = Center(lane).Y;
            var tint = TrackColor(lane);
            bool active = paths.Any(p => p.From == lane - 2);
            Rect2 inlet = new(40, y - 56, 66, 115);
            Bevel(inlet, Rack.Track == lane ? tint : Case);
            bool collect = game.Round.Load == TestLoad.Tax && Memory.Bank > 0 && Memory.Inlet != lane;
            if (collect) Rim(inlet.Grow(3), Lime, 3);
            Mid(43, y - 49, 61, collect ? "BANK" : "IN", 15, Rack.Track == lane ? Ink : Pale, mono);
            Mid(43, y + 22, 61, lane == 0 ? "A" : "B", 22, Rack.Track == lane ? Ink : Pale, bold);
            Jack(74, y, tint.Lightened(.27f), 17);
            Lamp(74, y, tint, active, 7);
            Register(inlet, Cmd.Inlet, lane, $"Start on track {(lane == 0 ? "A" : "B")}. Twin cells feed both.");
            if (Over(inlet)) Rim(inlet, Milk);
            Bevel(new(1102, y - 56, 62, 115), Ink, true);
            bool boosted = game.Round.Load == TestLoad.PhaseShift && lane == BossState.BoostedOutlet(BossShot);
            bool stamped = (Memory.Tracks & 1 << lane) != 0;
            bool pending = !stamped && r != null && (r.NextBoss.Tracks & 1 << lane) != 0;
            string outlet = game.Round.Load switch
            {
                TestLoad.PhaseShift => boosted ? "125%" : "60%",
                TestLoad.Inspector => stamped ? "PASS" : pending ? "STAMP" : "NEED",
                _ => "OUT"
            };
            if (boosted || stamped) Rim(new(1100, y - 58, 66, 119), Lime, 3);
            Mid(1105, y - 49, 56, outlet, 15, boosted || stamped ? Lime : pending ? Amber : Pale, mono);
            Jack(1134, y, tint, 17);
            long points = playingBack ? OutletTotal(12 + lane) : r?.Events.Where(e => e.Kind == ActionKind.Output && e.Slot == 12 + lane).Sum(e => e.Points) ?? 0;
            Mid(1106, y + 24, 55, Num(points), 20, points == 0 ? Steel : tint, mono);
            Register(new(1102, y - 56, 62, 115), Cmd.Info, tip: pending ? "This shot will earn the stamp at this outlet." : "Track subtotal before Focus and blueprint bonuses.");
            if (playingBack && points > 0) Lamp(1134, y, tint, true, 9);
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
                Register(box, Cmd.Slot, s, $"{PartTip(chip)} {chip.Hits} hits this round.{memory}" +
                    (Heated(chip) ? " Hot. Cost includes 1E extra per hit." : "") + (dry ? " Low energy. At least one arrival will pass unchanged." : ""));
                Faceplate(c.X, c.Y, chip, s, on, dry, r, triggers);
                if (chip.Tripped)
                {
                    Rim(box.Grow(2), Red, 3);
                    if (Over(box) || held == s) Rim(box.Grow(4), Milk);
                    continue;
                }
                Rect2 jack = new(c.X + 39, c.Y - 26, 42, 53);
                Register(new(c.X + 21, c.Y + 28, 39, 26), Cmd.Jack, s, "Click to switch the output track.");
                Register(jack, Cmd.Jack, s, chip.Kind == Part.Fork ? "Straight sends full value. The other track gets half, rounded toward zero. ±1 stays ±1." :
                    chip.Cross ? "Crossed. Click to continue straight." : "Straight. Click to cross to the other track.");
                if (trial != null && Over(box)) Register(box, Cmd.Slot, s);
                if (Over(jack)) Disc(c.X + 62, c.Y, 7, Milk);
                else if (Over(box) || held == s) Rim(box.Grow(3), held == s ? Orange : Milk, 3);
            }
        }
        if (S.HotSlot is int heated)
        {
            var c = Center(heated);
            Rim(new(c.X - 68, c.Y - 65, 136, 130), Red, 3);
            Box(c.X - 26, c.Y - 72, 52, 19, Red);
            Mid(c.X - 24, c.Y - 73, 48, "+2E", 16, Ink, mono);
        }
        if (playingBack) { Flight(); return; }
        var load = game.Round.Load;
        string hint = trial != null ? $"Test fit    /    {Num(preview!.Score)} → {Num(trial.Score)} points. {(Practicing ? "Place to apply." : "Place to apply, Esc to cancel.")}" :
            load != TestLoad.Normal ? BossHint(r) :
            S.Index == 4 && game.StageBoss.Round.Load == TestLoad.Breaker && r != null && !peek ?
                BreakerWarning(visible with { Board = r.Board }) :
            held != -1 ? PartTip(Rack.At(held)!) :
            triggers.Length > 0 ? TriggerHint(triggers) :
            r?.Events.Any(e => e.Kind == ActionKind.Burn) == true ? "Fuse burns for ×6. Live keeps it at ×2 or double Live at ×3." :
            r?.Events.Any(e => e.Kind == ActionKind.Hit && e.Part == Part.Fuse) == true ? "Live discharges to Plain. Fuse stays in the machine." :
            r?.Events.Any(e => e.Kind == ActionKind.Merge) == true ? "Bus joins arrivals. A single output restores Focus." :
            S.Index == 0 && !Rack.Board.Any(c => c?.Kind == Part.Fork)
            ? "After Gain, try Dynamo for Focus or Fork to score on both tracks." : "Flows left to right. Empty sockets pass signals through.";
        if (game.Playing && !playingBack && game.Current.Inspected && S.Used == 0 && trial == null)
            hint = r != null && game.Round.Filled(r, S.Hand[selected], partner is int k ? S.Hand[k] : null)
                ? "First shot passes inspection. Full score for meeting the order."
                : $"First shot inspection   /   Meet the order or earn half above {Num(game.Round.Quota / 2)}.";
        string order = S.Filled ? "ORDER FILLED   +$2" :
            load == TestLoad.Inspector ? "ORDER   +$2   /   Both outlets on one shot" : "ORDER   +$2   /   " + game.Round.Request;
        Text(40, 534, hint, 18, load == TestLoad.Normal && !(game.Current.Inspected && S.Used == 0) ? Milk : Amber, 635);
        Text(732, 534, order, 18, S.Filled ? Lime : Sky, 433);
        Register(new(717, 529, 447, 34), Cmd.Info, tip: "Meet this condition on any one shot, then clear this round for $2 extra. " + (S.Index switch { 0 => "44 includes Focus. Try a Plain 8 with Bias, Gain and Dynamo.", 5 => "The single pulse needs 200 before Focus or other bonuses.", 8 => "The last order is a final feat. Cash is shown in the run summary.", _ => "" }));
    }

    static bool IsRule(PulseEvent e) => e.Kind is ActionKind.Mod or ActionKind.Core or ActionKind.Etch or ActionKind.Fusion;
    static string TriggerName(PulseEvent e) => e.Kind == ActionKind.Fusion ? "Fusion" :
        e.Etch != Etch.None ? e.Etch.ToString() : e.Module != Core.None ? e.Module.Title() : Kits.All[e.Mod].Name;

    // Prefer the Resonance copy over its fee waiver. Show repeated core effects once.
    static string TriggerHint(PulseEvent[] triggers)
    {
        static string Describe(PulseEvent e)
        {
            if (e.Kind == ActionKind.Fusion) return $"Fusion   solo −{Cell.FusionCost}E";
            if (e.Kind == ActionKind.Etch) return e.Etch switch
            {
                Etch.Buffer => $"Buffer   +{e.After - e.Before}E",
                Etch.Surge => $"Surge   {SlotName(e.Slot)} repeats",
                Etch.Drain => $"Drain   {Num(e.Before)} → {Num(e.After)} at 0E",
                Etch.Ghost => "Ghost   starts as copy",
                _ => $"Jumper   link costs {e.Before - e.After}E"
            };
            if (e.Module != Core.None)
            {
                string action = e.Module switch
                {
                    Core.Exciter or Core.Flyback or Core.ThinFilm => $"+{e.After - e.Before}E",
                    Core.Tandem or Core.Bridge or Core.Mirror => $"copy {Num(e.After)}",
                    Core.Coupler => "free link",
                    Core.Latch => "keep lead",
                    _ => $"{Num(e.Before)} → {Num(e.After)}"
                };
                return $"{e.Module.Title()}   {action}";
            }
            string effect = e.Mod switch
            {
                Mod.Compressor => "×2 for 2E",
                Mod.Recall => $"{Num(e.After)} to A",
                Mod.Short => "extra hit",
                Mod.Reflow => "Fuse returns after shot",
                Mod.Inverter => $"{Num(e.Before)} → {Num(e.After)}",
                Mod.Resonance when e.Slot < 0 => "free link",
                Mod.Overclock => "×4 for +3E",
                _ => $"copy {Num(e.After)}"
            };
            return $"{SlotName(e.Slot)}   {Kits.All[e.Mod].Name}   {effect}";
        }
        var unique = triggers.OrderBy(e => e.Slot < 0).DistinctBy(e => (e.Mod, e.Module, e.Etch)).ToArray();
        return string.Join("    /    ", unique.Length > 2 ? unique.Select(TriggerName) : unique.Select(Describe));
    }

    void Readout(float x, float y, int slot, string value, Color color, PulseEvent[] triggers, bool firing = false)
    {
        int count = triggers.Count(e => e.Slot == slot);
        if (count == 0)
        {
            Mid(x - 40, y - (firing ? 15 : 22), 80, value, firing ? 26 : 34, color, mono);
            return;
        }
        string name = count > 1 ? $"{count} RULES" : TriggerName(triggers.First(e => e.Slot == slot)).ToUpperInvariant();
        Mid(x - 40, y - 23, 80, value, 23, color, mono);
        Box(x - 39, y + 5, 78, 16, firing ? Milk : Violet);
        Mid(x - 37, y + 4, 74, name, 14, Ink);
    }

    void Faceplate(float x, float y, Chip chip, int s, bool on, bool dry, Result? forecast, PulseEvent[] triggers)
    {
        var spec = Catalog.Parts[chip.Kind];
        if (chip.Tripped)
        {
            Bevel(new(x - 63, y - 61, 126, 122), Steel);
            Mid(x - 56, y - 52, 112, spec.Name.ToUpperInvariant(), 18, Milk);
            Box(x - 57, y - 21, 114, 42, Red);
            Mid(x - 55, y - 15, 110, "OFFLINE", 23, Ink, bold);
            Mid(x - 56, y + 29, 112, "PASS THRU", 15, Milk, mono);
            return;
        }
        Color tint = Face(chip.Kind);
        bool set = !settings.Reduced && !playingBack && dropped == s && time - placedAt < .23f;
        var r = new Rect2(x - 63, y - 61, 126, 122);
        if (set) Rim(r.Grow(4), Milk, 4);
        Bevel(r, Ivory);
        Box(x - 59, y - 57, 118, 26, tint);
        Mid(x - 51, y - 54, 102, spec.Name.ToUpperInvariant(), 18, Ink);
        Bevel(new(x - 43, y - 24, 86, 48), Black, true, 2);
        string mark = chip.Kind switch
        {
            Part.Bias when S.Plans.Contains(Plan.Legacy) => "+" + Catalog.BiasValue(S.Plans.Count),
            Part.Dice => PartMark(chip),
            Part.Dynamo when triggers.Any(e => e.Slot == s && e.Module == Core.Exciter) => "+6E",
            Part.Fuse when triggers.Any(e => e.Slot == s && e.Mod == Mod.Reflow) => "×6",
            Part.Fuse when forecast?.Events.Any(e => e.Slot == s && e.Kind == ActionKind.Burn) == true => "BURN",
            Part.Fuse when forecast?.Events.FirstOrDefault(e => e.Slot == s && e.Kind == ActionKind.Hit) is { IncomingLive: 4 } => "×3",
            Part.Fuse when forecast?.Events.Any(e => e.Slot == s && e.Kind == ActionKind.Hit) == true => "×2",
            Part.Tap when forecast?.Events.FirstOrDefault(e => e.Slot == s && e.Kind == ActionKind.Hit) is { LiveBonus: > 0 } hit => "+" + hit.LiveBonus,
            Part.Bus when forecast?.Events.Any(e => e.Slot == s && e.Kind == ActionKind.Merge) == true => "JOIN",
            Part.Coil => "+" + (chip.Hits + 1) * 3,
            Part.Delay or Part.Vault when chip.Hits > 0 => Num(chip.Memory),
            _ => spec.Mark
        };
        Readout(x, y, s, mark, tint, triggers);
        Jack(x - 62, y, on ? TrackColor(s & 1) : Pale);
        Jack(x + 62, y, tint, 14);
        string flow = chip.Kind == Part.Fork ? "A+B" : chip.Cross ? "X" : "OUT";
        Text(x + 22, y + 30, flow, 15, Ink, 35, mono);
        Lamp(x - 46, y + 40, dry ? Red : Orange, on);
        int cost = PartCost(chip) + (Heated(chip) ? 1 : 0);
        Text(x - 32, y + 30, $"{cost}E", 17, Heated(chip) ? new Color("9c3014") : Ink, 42, mono);
        if (dry)
        {
            Rim(r.Grow(2), Red, 3);
            float edge = S.HotSlot == s ? y + 55 : y - 75;
            Box(x - 26, edge, 52, 20, Red);
            Mid(x - 25, edge, 50, "DRY", 16, Ink, mono);
        }
    }

    static string SlotName(int slot) => slot switch
    {
        < 0 => "IN",
        >= 14 => "SUM",
        >= 12 => slot == 12 ? "OUT A" : "OUT B",
        _ => $"{(slot % 2 == 0 ? "A" : "B")}{slot / 2 + 1}"
    };

}
