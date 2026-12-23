using Godot;
using Circuit;
using ActionKind = Circuit.ActionKind;

namespace Works;

public partial class Machine
{
    void Instrument()
    {
        Bevel(new(1204, 148, 382, 418), Case);
        var r = playingBack || peek ? last : trial ?? preview;
        var tint = playingBack ? Milk : trial != null ? Sky : Amber;
        string title = trial != null ? "TEST FIT" : playingBack ? "FIRING" : peek ? "ROUND CLEAR" : "SHOT PREVIEW";
        Text(1227, 164, title, 22, Milk, 232);
        Lamp(1548, 177, r?.Bypasses > 0 ? Red : Lime);
        var pay = !playingBack && game.Playing && r != null ? game.ForecastPayout(r, selected, partner) : default;
        if (!playingBack && game.Playing && r != null && pay.Total + r.Cash > 0)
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
            wave[j] = new(1236 + j, 301 - (5 + amp * 40) * value + 1.3f * MathF.Sin(j * .26f + time * 3));
        }
        DrawPolyline(wave, Alpha(Lime, .13f), 8, true);
        DrawPolyline(wave, Lime, 2.4f, true);
        int marker = (int)((playingBack ? Math.Min(playTime / beat / 7, 1) : (time / 4) % 1) * 317);
        Disc(wave[marker].X, wave[marker].Y, 3, Lime);
        if (r != null)
        {
            bool scoring = !playingBack || activeColumn >= 6;
            Text(1240, 216, scoring ? "+" + Num(r.Score) : $"{Math.Max(0, activeColumn + 1):00} / 06", 43, tint, 192, mono);
            Text(1443, 222, $"{r.Hits} HITS", 17, Pale, 108, mono);
            Text(1443, 244, $"{r.Outputs} OUT", 17, Pale, 108, mono);
            long raw = r.Events.Where(e => e.Kind == ActionKind.Output).Sum(e => e.Points);
            var bonus = r.Score - raw;
            bool focus = r.Events.Any(e => e.Kind == ActionKind.Focus);
            string breakdown = $"{Num(raw)} output" +
                (bonus == 0 ? "" : $"  +  {Num(bonus)} " + (focus && !r.Events.Any(e => e.Kind == ActionKind.Bonus) ? "Focus" : "bonus"));
            var inspection = r.Events.FirstOrDefault(e => e.Kind == ActionKind.Inspection || e.Boss == TestLoad.Switchback && e.Points < 0);
            if (inspection.Points < 0) breakdown = $"{Num(inspection.Before)}  −  {Num(-inspection.Points)} {(inspection.Boss == TestLoad.Switchback ? "Switchback" : "inspection")}";
            if (scoring) Mid(1235, 334, 317, breakdown, 17, inspection.Points < 0 ? Amber : Milk, mono);
            Register(new(1225, 203, 340, 166), peek ? Cmd.Last : Cmd.Trace,
                tip: "One output earns 50% extra Focus, or 100% with 5+ energy left. Click for the full breakdown.");
        }
        int start = peek ? S.Capacity : playingBack ? oldEnergy : game.Energy;
        var link = r?.Events.FirstOrDefault(e => e.Kind == ActionKind.Link);
        if (r?.Events[0] is PulseEvent input) start = link is { Kind: ActionKind.Link } pair ? pair.Energy : input.Energy;
        int left = r?.Energy ?? start;
        if (playingBack && activeColumn < 6)
            left = last!.Events.Last(e => e.Slot < 0 || e.Slot / 2 <= activeColumn).Energy;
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
            r?.Bypasses > 0 ? "Dry parts pass through unchanged." :
            peek ? "Round complete." : playingBack ? "Running left to right" :
            r != null && S.Used < Run.Shots - 1 && S.Points + r.Score < game.Round.Quota && r.Kept == HeldCell.Lead ? "Flywheel keeps this cell. No draw." :
            r != null && S.Used < Run.Shots - 1 && S.Points + r.Score < game.Round.Quota && r.Kept == HeldCell.Partner ? "Return path keeps the partner." :
            partner != null && (game.Cores & Core.Coupler) != 0 ? "Coupler   /   Free link, refill both if able" :
            partner is int otherIndex ? (new Feed(S.Hand[selected], S.Hand[otherIndex]).LinkCost > 0 ?
                "Mixed link   −3E   /   Spend two, draw one" : "Free link   /   Spend two, draw one") :
            r?.Events.Any(e => e.Kind == ActionKind.Focus) == true && S.Hand[selected].Trait == Trait.Plain
                ? "One output gets +50%, or +100% at 5E left." :
            S.Hand[selected].Trait.Describe();
        if (pay.Speed > 0) Text(1229, 434, $"Speed +${pay.Speed}", 17, Lime, 94);
        Text(pay.Speed > 0 ? 1330 : 1229, 434, note, 17, r?.Bypasses > 0 ? Red : Pale, pay.Speed > 0 ? 230 : 333);
        Button(1226, 465, 338, 78, peek ? "BACK TO SHOP" : playingBack ? "SKIP" : "FIRE", peek ? Cmd.Peek : Cmd.Fire,
            "Use the selected cell [Space]. Early clears pay $1 per unused shot.", color: Orange, size: 36);
        if (!peek && !playingBack)
        {
            for (int j = 0; j < 3; j++)
            {
                Line(1243 + j * 12, 514, 1254 + j * 12, 490, Ink, 5);
                Line(1510 + j * 12, 514, 1521 + j * 12, 490, Ink, 5);
            }
            Text(1441, 495, "[SPACE]", 16, Ink, 69, mono);
        }
    }
}
