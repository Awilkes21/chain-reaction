using Circuit;
using Godot;
using ActionKind = Circuit.ActionKind;
using Engine = Circuit.Engine;

namespace Works;

public partial class Machine
{
    long OutletTotal(int slot)
    {
        long total = 0;
        for (int i = 0; i < cursor; i++)
            if (film.Cues[i].Event is { Kind: ActionKind.Output } e && e.Slot == slot) total += e.Points;
        return total;
    }

    void PulseRail()
    {
        int col = -1;
        for (int i = 0; i < cursor; i++)
            if (film.Cues[i].Event is { Kind: ActionKind.Travel } e) col = e.Slot / 2;
        Text(781, 163, "IN", 18, Amber, 31, mono);
        for (int n = 0; n < 6; n++)
        {
            float x = 819 + n * 48;
            Bevel(new(x, 157, 40, 31), n <= col ? n == col ? Milk : Amber : Ink, true, 2);
            Mid(x, 161, 40, $"0{n + 1}", 18, n <= col ? Ink : Steel, mono);
        }
        Text(1118, 163, "OUT", 18, col == 6 ? Lime : Pale, 45, mono);
    }

    void Flight()
    {
        // Resolve each face from its latest contact, even after a backward seek.
        Span<int> latest = stackalloc int[Engine.Slots];
        latest.Fill(-1);
        int power = -1;
        for (int i = 0; i < cursor; i++)
        {
            var cue = film.Cues[i];
            if (cue.Event.Kind is ActionKind.Hit or ActionKind.Bypass) latest[cue.Event.Slot] = i;
            if (cue.EnergyDelta != 0) power = i;
        }
        for (int s = 0; s < latest.Length; s++)
        {
            int i = latest[s];
            if (i < 0 || Rack.Board[s] is not Chip chip) continue;
            var cue = film.Cues[i];
            float age = Math.Clamp((playTime - cue.At) / .43f, 0, 1);
            int delta = cue.EnergyDelta;
            for (int j = i - 1; j >= 0 && film.Cues[j].Event.Slot == s; j--)
            {
                var prior = film.Cues[j];
                if (prior.Event.Kind is ActionKind.Hit or ActionKind.Bypass or ActionKind.Travel) break;
                if (prior.Event.Module == Core.Exciter) delta += prior.EnergyDelta;
            }
            PartMotion(s, chip, cue.Event, age, cue.LocalHits, delta, film.FinalContact[s] == i ? clip.Result.Board[s] : null);
        }
        // Several copies can share a single cable. Draw one head per physical path.
        var paths = new HashSet<(int, int)>();
        foreach (var cue in film.Cues)
        {
            var e = cue.Event;
            if (e.Kind != ActionKind.Travel || playTime < cue.Launch || playTime > cue.At + .06f ||
                !paths.Add((e.From, e.Slot))) continue;
            float t = (playTime - cue.Launch) / (cue.At - cue.Launch);
            var color = TrackColor(e.Slot & 1);
            int radius = 8 + Math.Min(6, (int)Math.Log10(Math.Abs(e.After) + 1) * 2);
            Vector2 PositionOnWire(float u)
            {
                if (u < .82f || e.Slot >= 12) return Cable(e.From, e.Slot, Math.Min(1, u / .82f));
                return Port(e.Slot, false).Lerp(Port(e.Slot, true), Math.Min(1, (u - .82f) / .18f));
            }
            for (int n = 12; n >= 0; n--)
            {
                float u = t - .032f * n;
                if (u < 0 || u > 1) continue;
                var v = PositionOnWire(u);
                Disc(v.X, v.Y, radius * (1 - n / 15f), n == 0 ? Milk : Alpha(color, .96f - .062f * n));
                if (n > 0) continue;
                Disc(v.X, v.Y, radius * 1.8f, Alpha(color, .21f));
                Disc(v.X, v.Y, radius * 2.4f, Alpha(color, .1f));
                Disc(v.X, v.Y, radius * .66f, White);
            }
        }

        // A common power bus below the sockets. A debit travels toward a part,
        // a refund returns to the meter. Keep the last reading until it changes.
        var flow = power < 0 ? default : film.Cues[power];
        float elapsed = playTime - flow.At;
        int change = flow.EnergyDelta;
        Color tint = change > 0 ? Lime : Amber;
        float node = Math.Clamp(Center(flow.Event.Slot).X, 74, 1134);
        string label = power < 0 ? "POWER BUS" : $"{SlotName(flow.Event.Slot)}   {change:+0;-0;0}E";
        Box(32, 534, 130, 24, power < 0 ? Steel : tint);
        Mid(34, 536, 126, label, 17, power < 0 ? Milk : Ink, mono);
        Line(175, 546, 1160, 546, Ink, 8);
        for (int j = 0; j < 6; j++) Disc(Center(j * 2).X, 546, 5, Steel);
        if (power >= 0)
        {
            node = Math.Max(175, node);
            Line(node, 546, 1160, 546, tint.Darkened(.54f), 3);
            if (elapsed < .38f)
            {
                float p = Math.Min(1, elapsed / .34f);
                for (int j = 0; j < 14; j++)
                {
                    float u = p - j * .015f;
                    if (u < 0) continue;
                    float x = Mathf.Lerp(node, 1160, change > 0 ? u : 1 - u);
                    Box(x - 7, 541, 14, 10, Alpha(j == 0 ? Milk : tint, 1 - j / 14f));
                }
            }
            Disc(node, 546, 7, tint);
        }
        if (playTime >= film.Impact) Strike();
        else ShowSplit();
    }

    // Give the secondary signal a tag in the strip between the two tracks.
    // A burst of many copies on one socket shares a single indicator.
    void ShowSplit()
    {
        for (int i = cursor - 1; i >= 0; i--)
        {
            var cue = film.Cues[i];
            float age = (playTime - cue.At) / .43f;
            if (age > 1) break;
            if (cue.Event is not { Kind: ActionKind.Copy } e) continue;
            float x = Center(e.Slot).X;
            float width = 55 + Math.Clamp(age * 16, 0, 1) * 11;
            Bevel(new(x - width, 353, width * 2, 27), Ink);
            Box(x - width, 353, 4, 27, Sky);
            Mid(x - width + 6, 355, width * 2 - 10, $"COPY  {Num(e.After)}", 17, Sky, mono);
            return;
        }
    }

    void Strike()
    {
        var (value, step) = film.Counter(playTime);
        float age = playTime - film.Impact;
        float kick = Math.Max(0, 1 - (playTime - (step?.At ?? film.Impact)) * 6);
        bool record = clip.Result.Score > S.Best && S.Fired > 0;
        Color color = Paid ? clip.Cleared ? Lime : Amber : step?.Event.Points < 0 ? Red : Milk;
        if (Paid && clip.Cleared) kick = Math.Max(kick, 1 - (playTime - film.Settled) * 7);
        float y = 367 - 8 * kick;
        float scale = Math.Min(1, age * 7);
        for (int d = -1; d <= 1; d += 2)
        {
            float x = 604 + d * 201;
            for (int j = 0; j < 13; j++)
            {
                float a = (j - 6) * .087f;
                float life = Math.Clamp(age * (1.25f + j % 4 * .35f), 0, 1);
                float run = (1 - (1 - life) * (1 - life)) * (175 + j * 37 % 107);
                var vector = new Vector2(d * MathF.Cos(a), MathF.Sin(a));
                var from = new Vector2(x, y) + vector * run;
                DrawLine(from, from + vector * (46 - 40 * life), Alpha(j % 2 == 0 ? color : Orange, 1 - life), 3, true);
            }
            for (int j = 0; j < 5; j++)
            {
                float u = x + d * (15 + j * 16);
                float height = (33 - 5 * j) * scale;
                Line(u, y - height, u + 10 * d, y, color, 5);
                Line(u, y + height, u + 10 * d, y, color, 5);
            }
        }
        Bevel(new(398, y - 61, 412, 122), Black);
        Rim(new(404, y - 55, 400, 110), color, 2);
        string title = Paid ? (clip.Cleared ? "QUOTA MET" : "SHOT TOTAL") + (record ? "   /   NEW BEST" : "") :
            step is ShotCue cue ? $"{CueName(cue.Event)}   {cue.Event.Points:+#,0;-#,0;0}" : "OUTPUT";
        Mid(418, y - 48, 372, title.ToUpperInvariant(), 19, color, mono);
        Mid(420, y - 31, 368, "+" + Num(value), 65 + (int)(kick * 6), Milk, bold);
    }

    static string CueName(PulseEvent e) => e.Kind switch
    {
        ActionKind.Output => SlotName(e.Slot),
        ActionKind.Hit or ActionKind.Bypass => Catalog.Parts[e.Part!.Value].Name,
        ActionKind.Bonus or ActionKind.Blueprint when e.Plan is Plan p => Catalog.Prints[p].Name,
        ActionKind.Boss => e.Boss.Title(),
        ActionKind.Core or ActionKind.Mod or ActionKind.Etch or ActionKind.Fusion => TriggerName(e),
        _ => e.Kind.ToString()
    };
}
