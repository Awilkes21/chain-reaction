using Circuit;
using Godot;
using ActionKind = Circuit.ActionKind;

namespace Works;

public partial class Machine
{
    const float TapeX = 417, TapeWidth = 680;

    void PlaybackLabel()
    {
        Bevel(new(1276, 29, 274, 85), Ink, true);
        var color = reviewing ? Sky : Orange;
        Lamp(1299, 53, color, !paused, 7);
        Text(1321, 40, reviewing ? "REPLAY" : "ON LINE", 22, color, 105, mono);
        Text(1445, 40, $"×{Rate}", 21, Milk, 92, mono);
        Text(1291, 77, $"R{clip.Round:00}   /   SHOT {clip.Shots:00}   /   {S.Seed:00000000}", 17, Pale, 244, mono);
    }

    void Transport()
    {
        targets.Clear();
        Bevel(new(14, 817, 1572, 68), Case);
        if (reviewing && cleanView)
        {
            Bevel(new(1226, 465, 338, 78), Ink, true);
            int copies = 0;
            long peak = 0;
            for (int i = 0; i < cursor; i++)
            {
                var e = film.Cues[i].Event;
                if (e.Kind == ActionKind.Copy) copies++;
                if (e.Kind is ActionKind.Input or ActionKind.Link or ActionKind.Hit)
                    peak = Math.Max(peak, Math.Abs(e.After));
            }
            Mid(1237, 475, 148, "PEAK SIGNAL", 17, Pale, mono);
            Mid(1409, 475, 140, "COPIES", 17, Pale, mono);
            Line(1397, 480, 1397, 528, Steel, 2);
            Mid(1237, 493, 148, Num(peak), 37, Amber, mono);
            Mid(1409, 493, 140, copies.ToString("00"), 37, Sky, mono);
            Bevel(new(14, 817, 1572, 68), Case);
            Lamp(53, 851, Sky, true, 9);
            Text(80, 837, $"REPLAY   /   {clipIndex + 1:00}", 22, Sky, 188, mono);
            var build = InstalledKits().Select(k => Kits.All[k].Name)
                .Concat(Enum.GetValues<Core>().Where(c => (game.Cores & c) != 0).Select(c => c.Title()))
                .Concat(S.Plans.Select(p => Catalog.Prints[p].Name));
            string names = string.Join("  +  ", build);
            Mid(293, 839, 1216, names.Length == 0 ? "STARTER CIRCUIT" : names.ToUpperInvariant(), 19, Milk, mono);
            Box(38, 877, 1524 * playTime / film.Duration, 3, Sky);
            targets.Clear();
            return;
        }
        Button(1226, 465, 338, 78, reviewing ? "RETURN   [ESC]" : "SKIP   [SPACE]", Cmd.Skip,
            color: reviewing ? Sky : Orange, size: 31);
        if (reviewing)
        {
            Button(34, 831, 81, 39, "PREV", Cmd.Cycle, id: -1, size: 16, enabled: clipIndex > 0);
            Mid(118, 840, 83, $"{clipIndex + 1:00}/{reel.Clips.Count:00}", 18, Milk, mono);
            Button(205, 831, 78, 39, "NEXT", Cmd.Cycle, id: 1, size: 16, enabled: clipIndex + 1 < reel.Clips.Count);
            Button(296, 831, 102, 39, paused ? playTime == film.Duration ? "AGAIN" : "PLAY" : "PAUSE", Cmd.Pause, color: Sky, size: 17);
            Register(new(TapeX - 6, 825, TapeWidth + 12, 51), Cmd.Scrub);
            Button(1226, 831, 104, 39, $"×{Rate}   [S]", Cmd.Rate, size: 17);
            Button(1341, 831, 99, 39, "LOOP [L]", Cmd.Loop, color: looping ? Amber : null, size: 16);
        }
        else
        {
            Lamp(48, 851, Orange, true, 7);
            Text(70, 839, "RECORDING", 21, Milk, 136, mono);
            Text(219, 839, "REPLAY WITH V", 19, Pale, 181, mono);
            Mid(1224, 838, 215, $"SHOT   {clip.Shots} / 3", 21, Milk, mono);
        }
        Button(1451, 831, 110, 39, synth.Muted ? "MUTED [M]" : "SOUND [M]", Cmd.Sound, size: 16);

        Bevel(new(TapeX, 835, TapeWidth, 30), Ink, true);
        float head = TapeX + TapeWidth * playTime / film.Duration;
        Box(TapeX, 847, TapeWidth, 5, Steel);
        Box(TapeX, 847, head - TapeX, 5, reviewing ? Sky : Amber);
        foreach (var c in film.Cues)
        {
            if (c.Event.Kind != ActionKind.Hit && c.Event.Points == 0) continue;
            float x = TapeX + TapeWidth * c.At / film.Duration;
            Box(x, 841, 3, 17, c.Event.Part is Part part ? Face(part) : Lime);
        }
        Box(head - 3, 831, 6, 39, Milk);
        Mid(1110, 840, 103, $"{playTime:0.00} s", 19, Milk, mono);
    }

    void HitTape()
    {
        Bevel(new(808, 580, 778, 222), Case);
        Text(832, 596, "SIGNAL LOG", 22, Milk);
        if (reviewing && !cleanView) Text(1004, 598, "↑↓ Shot   ←→ Step   Space Pause   C Clean view", 18, Pale, 551, mono);
        else Text(1019, 598, "SOURCE             SIGNAL              POWER      CREDIT", 16, Pale, 537, mono);
        Bevel(new(830, 632, 731, 153), Ink, true);
        int row = 0;
        for (int j = cursor - 1; j >= 0 && row < 4; j--)
        {
            var cue = film.Cues[j];
            var e = cue.Event;
            if (e.Kind == ActionKind.Travel) continue;
            float y = 641 + 36 * row;
            Color accent = e.Points != 0 ? e.Points < 0 ? Red : Lime :
                e.Kind is ActionKind.Bypass or ActionKind.Burn ? Red : e.Part is Part p ? Face(p) :
                e.Slot >= 12 ? Amber : TrackColor(e.Slot & 1);
            var text = row == 0 ? Milk : Pale;
            if (row == 0)
            {
                Box(837, y - 3, 717, 34, Alpha(accent, .13f));
                Box(837, y - 3, 4, 34, accent);
            }
            Text(853, y, $"{j + 1:00}", 19, Pale, 44, mono);
            Text(905, y, SlotName(e.Slot), 20, accent, 78, mono);
            Text(989, y, e.Kind == ActionKind.Output ? "OUTPUT" : CueName(e).ToUpperInvariant(), 19, text, 152, mono);
            string detail = e.Kind switch
            {
                ActionKind.Bypass => "DRY   /   PASS",
                ActionKind.Burn => "FUSE SPENT",
                ActionKind.Keep => "RETAIN CELL",
                ActionKind.Hit when e.Part == Part.Vault => (Rack.Board[e.Slot]!.Hits + cue.LocalHits) % 2 == 0 ? "RELEASE " + Num(e.After) : "STORE " + Num(e.Before),
                ActionKind.Focus or ActionKind.Bonus or ActionKind.Inspection => "SUBTOTAL " + Num(cue.Subtotal),
                _ => $"{Num(e.Before)} → {Num(e.After)}"
            };
            Text(1154, y, detail, 19, text, 180, mono);
            Mid(1340, y, 71, $"{e.Energy}E", 19, cue.EnergyDelta > 0 ? Lime : text, mono);
            Mid(1423, y, 119, e.Points == 0 ? "–" : $"{e.Points:+#,0;-#,0}", 19, e.Points == 0 ? Steel : accent, mono);
            row++;
        }
    }

    void LiveScope()
    {
        bool scoring = playTime >= film.Impact;
        Text(1227, 164, scoring ? "PRODUCTION" : "SIGNAL", 22, Milk);
        int outputs = 0, dry = 0, energy = game.Energy;
        ShotCue? latest = null, changed = null;
        var line = new Vector2[311];
        float lastPulse = -.2f;
        long signal = 0;
        int sample = 0;
        double peak = 1;
        for (int i = 0; i < cursor; i++)
        {
            var cue = film.Cues[i];
            var e = cue.Event;
            if (e.Kind == ActionKind.Output) outputs++;
            if (e.Kind == ActionKind.Bypass) dry++;
            if (cue.EnergyDelta != 0) changed = cue;
            energy = e.Energy;
            if (e.Kind is ActionKind.Input or ActionKind.Link or ActionKind.Hit or ActionKind.Travel or ActionKind.Output)
            {
                if (e.Kind != ActionKind.Travel || latest == null) latest = cue;
                signal = e.After;
                peak = Math.Max(peak, Math.Abs(signal));
            }
        }
        Text(1429, 163, $"{HitCount:00} HITS", 19, Amber, 104, mono);
        Lamp(1549, 177, Paid ? Lime : Orange, true, 6);
        Bevel(new(1225, 203, 340, 166), new("11191a"), true, 4);
        for (int i = 0; i < 19; i++) Box(1236 + i * 17.6f, 213, 1, 143, Alpha(Sky, .09f));
        for (int i = 0; i < 9; i++) Box(1236, 214 + i * 17.6f, 317, 1, Alpha(Sky, .09f));
        var tint = scoring ? Lime : Sky;
        Text(1241, 211, scoring ? "+" + Num(Displayed) : Num(signal), 45, tint, 198, mono);
        Text(1447, 229, $"{outputs} OUT", 18, Milk, 99, mono);
        signal = 0;
        for (int x = 0; x < line.Length; x++)
        {
            float t = playTime - (310 - x) * .005f;
            while (sample < cursor && film.Cues[sample].At <= t)
            {
                var c = film.Cues[sample++];
                if (c.Event.Kind is not (ActionKind.Input or ActionKind.Link or ActionKind.Hit or ActionKind.Output)) continue;
                signal = c.Event.After;
                lastPulse = c.At;
            }
            float u = (t - lastPulse) * 30;
            float value = u is < 0 or > 6 ? 0 : MathF.Sin(2.6f * u) * MathF.Exp(-u * .77f);
            float amp = 10 + 39 * (float)(signal / peak);
            line[x] = new(1240 + x, 300 - amp * value + MathF.Sin(84 * t));
        }
        DrawPolyline(line, Alpha(tint, .14f), 9, true);
        DrawPolyline(line, tint, 2.5f, true);
        Disc(line[^1].X, line[^1].Y, 4, Milk);
        string detail = Paid ? clip.Cleared ? "QUOTA MET" : $"{Num(game.Round.Quota - clip.Points)} TO QUOTA" :
            scoring ? "SETTLING OUTPUT" : latest is ShotCue hit ? $"{SlotName(hit.Event.Slot)}   /   {CueName(hit.Event).ToUpperInvariant()}" : "CONTACT";
        Mid(1235, 333, 317, detail, 18, Milk, mono);
        Text(1229, 380, "ENERGY", 18, Milk, 104);
        Text(1340, 378, $"{energy} LEFT", 20, Lime, 111, mono);
        if (dry > 0) Text(1482, 380, $"{dry} DRY", 17, Red, 80, mono);
        int count = Math.Max(10, Math.Max(game.Energy, film.Cues.Max(c => c.Event.Energy)));
        float step = 331f / count;
        for (int i = 0; i < count; i++)
        {
            Color bar = i < energy ? Lime : Ink;
            if (changed is ShotCue flow && playTime - flow.At < .29f &&
                (i < energy) != (i < energy - flow.EnergyDelta))
                bar = flow.EnergyDelta > 0 ? Milk : Orange;
            Box(1230 + i * step, 407, step - 4, 16, bar);
        }
        if (changed is ShotCue change)
        {
            var e = change.Event;
            string source = (uint)e.Slot < Rack.Board.Length && Rack.Board[e.Slot] is Chip part &&
                change.EnergyDelta < 0 ? Catalog.Parts[part.Kind].Name : CueName(e);
            Text(1229, 434, $"{SlotName(e.Slot)}   /   {change.EnergyDelta:+0;-0}E    {source}", 17, Pale, 328, mono);
        }
        else Text(1229, 434, "Supply connected", 17, Pale);
    }
}
