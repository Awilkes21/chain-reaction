using Godot;
using Circuit;
using ActionKind = Circuit.ActionKind;

namespace Works;

public partial class Machine
{
    void Instrument()
    {
        Bevel(new(1204, 148, 382, 418), Case);
        if (playingBack) { LiveScope(); return; }
        var r = peek ? last : trial ?? preview;
        var tint = trial != null ? Sky : Amber;
        string title = trial != null ? "TEST FIT" : peek ? "ROUND CLEAR" : "SHOT PREVIEW";
        Text(1227, 164, title, 22, Milk, 232);
        Lamp(1548, 177, r?.Bypasses > 0 ? Red : Lime);
        var pay = game.Playing && r != null ? game.ForecastPayout(r, selected, partner) : default;
        if (game.Playing && r != null && pay.Total + r.Cash > 0)
        {
            bool clear = pay.Total > 0;
            Box(1398, 161, 131, 31, clear ? Lime : Amber);
            Mid(1401, 166, 125, $"{(clear ? "CLEAR" : "SHOT")} +${pay.Total + r.Cash}", 17, Ink, mono);
            string tip = $"Shot income ${r.Cash}. ";
            if (clear) tip += $"Base ${pay.Base}, speed ${pay.Speed}, order ${pay.Order}, contract ${pay.Contract}. Each spare shot pays $1.";
            Register(new(1398, 161, 131, 31), Cmd.Info, tip: tip);
        }
        Bevel(new(1225, 203, 340, 166), new("121915"), true, 4);
        for (int i = 0; i < 19; i++)
            Box(1236 + i * 17.6f, 213, 1, 143, Alpha(Lime, .09f));
        for (int i = 0; i < 9; i++)
            Box(1236, 214 + i * 17.6f, 317, 1, Alpha(Lime, .09f));
        var marks = new long[8];
        if (r != null)
            foreach (var e in r.Events)
                if (e.Kind is ActionKind.Input or ActionKind.Link or ActionKind.Travel or ActionKind.Hit or ActionKind.Output)
                {
                    int i = e.Slot < 0 ? 0 : e.Slot / 2 + 1;
                    marks[i] = Math.Max(marks[i], Math.Abs(e.After));
                }
        long max = Math.Max(1, marks.Max());
        var wave = new Vector2[318];
        for (int j = 0; j < wave.Length; j++)
        {
            int i = Math.Min(j / 40, 7);
            float f = j % 40 / 40f;
            float amp = (float)marks[i] / max;
            float value = MathF.Sin(6.28f * f) * MathF.Exp(-MathF.Pow((f - .45f) * 4, 2));
            wave[j] = new(1236 + j, 301 - (5 + amp * 40) * value + 1.3f * MathF.Sin(j * .26f + (settings.Reduced ? 0 : time * 3)));
        }
        DrawPolyline(wave, Alpha(Lime, .13f), 8, true);
        DrawPolyline(wave, Lime, 2.4f, true);
        int marker = (int)(((time / 4) % 1) * 317);
        if (!settings.Reduced) Disc(wave[marker].X, wave[marker].Y, 3, Lime);
        if (r != null)
        {
            Text(1240, 216, "+" + Num(r.Score), 43, tint, 192, mono);
            var rules = r.Events.Where(IsRule).Select(TriggerName).Distinct().ToArray();
            Text(1443, rules.Length == 0 ? 222 : 211, $"{r.Hits} HITS", 17, Pale, 108, mono);
            Text(1443, rules.Length == 0 ? 244 : 229, $"{r.Outputs} OUT", 17, Pale, 108, mono);
            if (rules.Length > 0)
                Text(1443, 247, rules.Length == 1 ? "1 RULE" : $"{rules.Length} RULES", 17, Violet, 108, mono);
            long raw = r.Events.Where(e => e.Kind == ActionKind.Output).Sum(e => e.Points);
            var bonus = r.Score - raw;
            bool focus = r.Events.Any(e => e.Kind == ActionKind.Focus);
            string breakdown = $"{Num(raw)} output" +
                (bonus == 0 ? "" : $"  +  {Num(bonus)} " + (focus && !r.Events.Any(e => e.Kind == ActionKind.Bonus) ? "Focus" : "bonus"));
            var adjustment = r.Events.FirstOrDefault(e => e.Kind is ActionKind.Inspection or ActionKind.Boss && e.Points != 0);
            if (adjustment.Points != 0)
            {
                string label = adjustment.Kind == ActionKind.Inspection ? "inspection" : adjustment.Boss.Title();
                breakdown = $"{Num(adjustment.Before)}  {(adjustment.Points < 0 ? "−" : "+")}  {Num(Math.Abs(adjustment.Points))} {label}";
            }
            Mid(1235, 334, 317, breakdown, 17, adjustment.Points < 0 ? Amber : adjustment.Points > 0 ? Lime : Milk, mono);
            string triggerTip = rules.Length == 0 ? "" : $"Triggered this shot — {string.Join(", ", rules)}. ";
            Register(new(1225, 203, 340, 166), peek ? Cmd.Last : Cmd.Trace,
                tip: triggerTip + "One output earns 50% extra Focus, or 100% with 5+ energy left. Click for the full breakdown.");
        }
        int start = peek ? S.Capacity : game.Energy;
        if (r != null)
            start = r.Events.Last(e => e.Kind is ActionKind.Input or ActionKind.Link or ActionKind.Fusion || e.Etch == Etch.Drain).Energy;
        int left = r?.Energy ?? start;
        Text(1229, 380, $"ENERGY   {start}", 18, Milk, 124);
        Text(1360, 378, $"{left} LEFT", 20, Lime, 111, mono);
        if (r?.Bypasses > 0) Text(1482, 380, $"{r.Bypasses} DRY", 17, Red, 80, mono);
        int count = Math.Max(10, Math.Max(start, left));
        float step = 331f / count;
        for (int i = 0; i < count; i++)
            Box(1230 + i * step, 407, step - 4, 16, i < left ? Lime : i < start ? Steel.Lightened(.22f) : Ink);
        var meter = new Rect2(1224, 373, 340, 55);
        string energyTip = "Energy refills each shot. Light bars show leftover energy.";
        if (Over(meter) && r != null)
        {
            if (r.Bypasses > 0)
            {
                var dry = r.Events.Where(e => e.Kind == ActionKind.Bypass).Select(e => SlotName(e.Slot)).Distinct();
                energyTip = $"Dry at {string.Join(", ", dry)}. Unpowered hits pass through unchanged. Check the log for each arrival.";
            }
            if (r.Events.Any(e => e.Kind == ActionKind.Bonus && e.Plan == Plan.Ground))
                energyTip += " Ending at zero triggers Ground for +50%.";
        }
        Register(meter, Cmd.Info, tip: energyTip);
        string note = r?.Limited == true ? "Safety limit reached. Inspect the log." :
            r?.Bypasses > 0 ? $"DRY at {SlotName(r.Events.First(e => e.Kind == ActionKind.Bypass).Slot)}   /   Signal passes unchanged." :
            peek ? "Round complete." :
            r?.Hits == 0 ? "No hits. Check the IN switch." :
            r != null && S.Used < Run.Shots - 1 && S.Points + r.Score < game.Round.Quota && r.Kept == HeldCell.Lead ?
                partner == null ? "Flywheel keeps this cell. No draw." : S.Pile.Count > 0 ? "Latch keeps the lead. Draw one." : "Latch keeps the lead. Pile empty." :
            r != null && S.Used < Run.Shots - 1 && S.Points + r.Score < game.Round.Quota && r.Kept == HeldCell.Partner ? "Return path keeps the partner." :
            partner != null && (game.Cores & Core.Coupler) != 0 ? "Coupler   /   Free link, refill both if able" :
            r?.Events.Any(e => e.Module == Core.Polarizer) == true ? "Polarizer   /   Negative lead becomes ×3" :
            r?.Events.Any(e => e.Module == Core.Tandem) == true ? "Tandem   /   Same-track copy" :
            partner is int otherIndex ? LinkNote(new Feed(S.Hand[selected], S.Hand[otherIndex])) :
            r?.Events.Any(e => e.Kind == ActionKind.Focus) == true && S.Hand[selected].Trait == Trait.Plain
                ? left >= 5 ? "Focus ×2 at 5E or more" : "Focus ×1.5 below 5E" :
            S.Hand[selected].Trait.Describe();
        if (pay.Speed > 0 && r?.Bypasses == 0) Text(1229, 434, $"Speed +${pay.Speed}", 17, Lime, 94);
        Text(pay.Speed > 0 && r?.Bypasses == 0 ? 1330 : 1229, 434, note, 17, r?.Bypasses > 0 ? Red : Pale, pay.Speed > 0 && r?.Bypasses == 0 ? 230 : 333);
        long deficit = game.Round.Quota - S.Points - (r?.Score ?? 0);
        bool finalMiss = !peek && S.Used == Run.Shots - 1 && deficit > 0;
        Button(1226, 465, 338, 78, peek ? "BACK TO SHOP" : "", peek ? Cmd.Peek : Cmd.Fire,
            finalMiss ? "This is the last shot. Try a link, redraw or change the layout before firing." :
            "Use the selected cell [Space]. Early clears pay $1 per unused shot.", color: finalMiss ? Red : Orange, size: 36);
        if (!peek)
        {
            for (int j = 0; j < 3; j++)
            {
                Line(1243 + j * 12, 514, 1254 + j * 12, 490, Ink, 5);
                Line(1510 + j * 12, 514, 1521 + j * 12, 490, Ink, 5);
            }
            Mid(1295, 470, 200, "FIRE", 32, Ink, bold);
            Text(1441, 481, "[SPACE]", 16, Ink, 69, mono);
            string projection = finalMiss ? $"LAST SHOT   /   {Num(deficit)} SHORT" :
                deficit > 0 ? $"{Num(deficit)} STILL NEEDED" : "CLEARS QUOTA";
            Mid(1285, 510, 220, projection, 17, Ink, mono);
        }
    }

    string LinkNote(Feed feed)
    {
        int cost = Kits.LinkCost(feed, S.Mods);
        if (feed.DrainLink) return "Drain   /   Total 10, launch at 0E";
        if (feed.JumperLink) return $"Jumper   −{cost}E   /   Spend two, draw one";
        if (cost > 0) return $"Mixed link   −{cost}E   /   Spend two, draw one";
        return feed.LinkCost > 0 ? "Resonance   /   Free link, draw one" : "Free link   /   Spend two, draw one";
    }
}
