using Circuit;
using Godot;
using ActionKind = Circuit.ActionKind;

namespace Works;

public partial class Machine
{
    void Summary()
    {
        bool won = S.Phase == Phase.Won;
        var accent = won ? Lime : Orange;
        Bevel(new(14, 148, 1572, 654), Case);
        Bevel(new(36, 169, 990, 499), Ink, true);
        Box(59, 193, 8, 64, accent);
        Text(83, 183, won ? "SHIFT COMPLETE" : "QUOTA MISSED", 66, accent, 470, bold);
        string station = game.Current.Site == Site.Core ? game.CoreAt(game.Current).Title() : game.Current.Name;
        Text(593, 193, $"R{S.Index + 1:00}   /   {station.ToUpperInvariant()}", 21, Milk, 409, mono);
        long margin = Math.Abs(S.Points - game.Round.Quota);
        Text(593, 224, won ? margin == 0 ? "EXACT QUOTA" : $"{Num(margin)} ABOVE QUOTA" :
            $"{Num(margin)} SHORT OF QUOTA", 24, accent, 409, mono);

        // The clips are optional. A run resumed from an older snapshot still has
        // accurate totals and its final round, even without the earlier traces.
        float age = settings.Reduced || speed == 3 ? 1f : time - finishedAt;
        ProductionChart(age);
        ShiftReceipt(won);
        Line(62, 588, 998, 588, Steel, 2);
        Text(63, 612, won ? "FINAL PAY" : "NEXT RUN", 20, accent, 132, mono);
        string note = won
            ? $"${S.LastReward}    /    Final order {(S.Filled ? "filled" : "missed")}    /    {Num(S.Points)} of {Num(game.Round.Quota)} required"
            : RetryTip();
        Text(201, 611, note, 21, Milk, 797);

        Button(38, 696, 354, 76, "REPLAY BEST   [H]", Cmd.Highlight,
            best == null ? "No recording for this shot." : $"Replay round {bestRound} for {Num(best.Score)} points.",
            color: Amber, size: 25, enabled: best != null);
        Button(409, 696, 260, 76, "REPLAY LAST   [V]", Cmd.Replay,
            last == null ? "No recording for this shot." : "Watch the final firing again.", size: 20, enabled: last != null);
        Button(686, 696, 242, 76, "LAST LOG   [L]", Cmd.Last, "Inspect each event from the last shot.", size: 20, enabled: last != null);
        Button(964, 696, 275, 76, "RETRY SEED", Cmd.Retry, $"Start seed {S.Seed:00000000} again on {S.Difficulty}.", size: 22);
        Button(1256, 696, 306, 76, "NEW RUN   [ENTER]", Cmd.New, color: Orange, size: 30);
    }

    void ProductionChart(float age)
    {
        Line(62, 278, 998, 278, Steel, 2);
        Text(62, 294, "OUTPUT  /  QUOTA", 19, Pale, 290, mono);
        if (history.Count != 0)
            Mid(261, 293, 456, "Click a round to replay its best shot.", 19, Amber);
        Lamp(755, 306, Sky);
        Text(774, 295, "ONE LAMP PER SHOT", 18, Pale, 225, mono);
        for (int i = 0; i <= 3; i++)
        {
            float y = 514 - 50 * i;
            var c = i == 2 ? Milk : Pale;
            Text(63, y - 11, i == 3 ? "150%+" : $"{i * 50}%", 18, c, 70, mono);
            Line(137, y, 999, y, i == 2 ? Pale : Steel, i == 2 ? 2 : 1);
        }

        for (int i = 0; i < Run.Rounds.Length; i++)
        {
            float x = 181 + i * 94 + i / 3 * 9;
            var stat = history.Find(row => row.Round == i + 1);
            bool known = stat != null || i == S.Index;
            long points = stat?.Points ?? S.Points;
            int quota = stat?.Quota ?? game.Round.Quota;
            int shots = stat?.Shots ?? S.Used;
            bool clear = stat?.Cleared ?? (i < S.Index || S.Phase == Phase.Won);
            double percent = 100d * points / quota;
            var color = !known ? Pale : clear ? Lime : Orange;
            var area = new Rect2(x - 44, 326, 88, 251);
            if (i <= S.Index)
            {
                var station = game.Grid.At(i, S.Path[i])!;
                string name = station.Site == Site.Core ? game.CoreAt(station).Title() : station.Name;
                string tip = $"Round {i + 1}  /  {name}   •   ";
                tip += known ? $"{Num(points)} of {Num(quota)} in {shots} {(shots == 1 ? "shot" : "shots")}." : "Cleared. Details unavailable.";
                if (stat != null) tip += $" Replay {Num(stat.Best)} points.";
                Register(area, stat != null ? Cmd.ReplayRound : Cmd.Info, i + 1, tip);
                if (Over(area))
                {
                    DrawRect(area, Alpha(Milk, .08f));
                    if (stat != null) Rim(area, Amber);
                }
            }
            string value = known ? Num((long)percent) + "%" : i < S.Index ? "PASS" : "—";
            Mid(x - 43, 330, 86, value, 19, color, mono);
            // Fill each ten-percent segment only to its measured level so
            // even a near miss never lights the bar above the quota line.
            float progress = Mathf.SmoothStep(0, .34f, age - i * .042f);
            float level = known ? (float)Math.Min(150, percent) * progress : 0;
            for (int j = 0; j < 15; j++)
            {
                float bottom = 513 - 10 * j;
                Box(x - 29, bottom - 8, 58, 8, known ? Case : Black);
                float h = .8f * Math.Clamp(level - j * 10, 0, 10);
                if (h > 0) Box(x - 29, bottom - h, 58, h, j >= 10 ? Amber : color);
            }
            Mid(x - 40, 525, 80, $"R{i + 1:00}", 19, i <= S.Index ? Milk : Pale, mono);
            for (int shot = 0; shot < Run.Shots; shot++)
                Lamp(x + (shot - 1) * 18, 562, Sky, known && shot < shots && progress > .15f * shot, 4);
        }
    }

    void ShiftReceipt(bool won)
    {
        // Feed a punched strip out of a recessed printer slot. Keep precise
        // output on paper, even when the header abbreviates large values.
        Bevel(new(1046, 169, 518, 32), Black, true);
        Box(1064, 188, 490, 483, Alpha(Black, .55f));
        Box(1060, 183, 490, 480, Ivory);
        Box(1060, 183, 490, 6, Ivory.Darkened(.2f));
        for (int i = 0; i < 18; i++)
        {
            Disc(1075, 202 + i * 26, 5, Ink);
            Disc(1535, 202 + i * 26, 5, Ink);
        }
        for (int x = 1098; x < 1510; x += 13)
        {
            Box(x, 321, 8, 2, Ink);
            Box(x, 427, 8, 2, Ink);
        }
        Text(1100, 211, "TOTAL OUTPUT", 20, Ink, 203, mono);
        var stamp = won ? new Color("3b592e") : new Color("a6381b");
        Rim(new(1330, 203, 180, 38), stamp, 2);
        Mid(1330, 211, 180, $"{S.Index + (won ? 1 : 0):00}/09 CLEARED", 19, stamp, mono);
        Text(1098, 241, S.Total.ToString("N0"), 58, Ink, 410, bold);
        Text(1100, 348, "BEST SHOT", 21, Ink, 132, mono);
        Mid(1239, 335, 268, S.Best.ToString("N0"), 36, Ink, mono);
        string detail = best is { } record
            ? $"R{bestRound:00}    /    {record.Hits} {(record.Hits == 1 ? "HIT" : "HITS")}    /    {record.Outputs} OUT"
            : "NO RECORDING";
        Text(1100, 387, detail, 19, Ink, 406, mono);
        void Row(int row, string title, string value)
        {
            float y = 451 + 39 * row;
            Text(1100, y, title, 20, Ink, 203, mono);
            for (float x = 1112 + title.Length * 11; x < 1426; x += 9) Box(x, y + 17, 2, 2, Steel);
            Text(1439, y, value, 20, Ink, 71, mono);
        }
        Row(0, "SHOTS FIRED", S.Fired.ToString());
        Row(1, "LINKED SHOTS", S.Linked.ToString());
        Row(2, "CELLS FIRED", (S.Fired + S.Linked).ToString());
        Row(3, "PART HITS", S.TotalHits.ToString());
        Row(4, "SPEED PAY", "$" + game.SpeedEarnings);
    }

    string RetryTip()
    {
        if (game.Round.Load == TestLoad.Tax && S.BossState.Bank > 0)
            return $"You left {Num(S.BossState.Bank)} banked. Switch IN and score to reclaim it.";
        if (game.Round.Load == TestLoad.Inspector && S.BossState.Tracks != 3)
            return "Score on A and B to lift the cap. Cross the last OUT jack between shots.";
        if (last?.Events.FirstOrDefault(e => e.Kind == ActionKind.Bypass) is { Part: Part p } dry)
            return $"{Catalog.Parts[p].Name} ran dry at {SlotName(dry.Slot)}. Try a Charged lead or a Dynamo upstream.";
        if (S.TotalHits == 0) return "No parts fired. Choose the IN switch beside your parts, then follow the bright wire.";
        if (game.Current.Site == Site.Boss) return BossPrep(game.Round.Load);
        if (game.Current.Inspected) return "Meet the order on shot one to avoid losing points at inspection.";
        if (game.Current.Site == Site.Overload) return "Overload raises the quota. Try a service route to improve your machine first.";
        if (S.Linked == 0) return "Right-click a matching cell to link it. Both cells feed the machine in one shot.";
        return "Put Bias before Gain to double its bonus. Leave 5 energy to double a single output.";
    }
}
