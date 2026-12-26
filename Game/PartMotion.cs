using Circuit;
using Godot;
using ActionKind = Circuit.ActionKind;

namespace Works;

public partial class Machine
{
    // A local clock makes every pose reproducible while scrubbing. The face
    // underneath still describes the part as it was before the first hit.
    void PartMotion(int slot, Chip chip, PulseEvent e, float age, int hitCount, int energyDelta, Chip? settled)
    {
        var center = Center(slot);
        float x = center.X, y = center.Y;
        bool dry = e.Kind == ActionKind.Bypass;
        Color tint = dry ? Red : Face(chip.Kind);
        bool burnt = chip.Kind == Part.Fuse && !dry && e.IncomingLive == 0;
        if (age >= 1)
        {
            bool storage = chip.Kind is Part.Vault or Part.Delay;
            if (burnt && settled == null)
            {
                Box(x - 42, y - 23, 83, 44, Ink);
                Mid(x - 40, y - 13, 80, "SPENT", 21, Pale, mono);
                Lamp(x - 46, y + 40, Red, false);
            }
            else if (hitCount > 0 && settled != null && (storage || chip.Kind == Part.Coil))
            {
                bool empty = chip.Kind == Part.Vault && settled.Hits % 2 == 0;
                string value = empty ? "EMPTY" : storage ? Num(settled.Memory) : $"+{3 * (settled.Hits + 1)}";
                Box(x - 42, y - 23, 83, 44, Ink);
                Mid(x - 39, y - 19, 78, value, 22, Amber, mono);
                Mid(x - 39, y + 4, 78, storage ? "MEMORY" : "NEXT", 13, Pale, mono);
            }
            return;
        }

        // The socket shoulders kick out, then settle. Keep the release on
        // the outside edge of each row so the two tracks can fire together.
        float kick = MathF.Sin(age * 13) * MathF.Exp(-5 * age);
        float press = MathF.Min(1, age * 4);
        float fade = MathF.Min(1, (1 - age) * 5);
        float outside = (slot & 1) == 0 ? -1 : 1;
        for (int side = -1; side <= 1; side += 2)
        {
            float u = x + side * (67 + 14 * kick);
            var edge = Alpha(tint, fade);
            for (int end = -1; end <= 1; end += 2)
            {
                float v = y + end * (outside == end ? 66 + 10 * kick : 53);
                Line(u, v, u, v - end * 28, edge, 4);
                if (outside == end) Line(u, v, u - side * 27, v, edge, 4);
            }
            float intensity = side < 0 ? 1 - press : press * fade;
            Disc(x + 62 * side, y, 7, Alpha(tint, intensity));
            Disc(x + 62 * side, y, 4, Alpha(Milk, intensity));
        }

        // Show actual log values even on a short repeat. Let the shutter
        // move instead of interpolating through invented intermediate values.
        Color front = fade < .6f ? Ink : tint.Lerp(Milk, .3f * (1 - press));
        Box(x - 41, y - 22, 81, 43, front);
        Mid(x - 38, y - 19 + 5 * kick, 76, dry ? "DRY" : Num(e.After), 32,
            fade < .6f ? tint : Black, mono);
        if (age < .25f) Box(x - 41, y - 22 + 40 * press, 81, 2, Alpha(Milk, 1 - press));

        // A narrow inspection window slides over the normal price and jack
        // labels. Motion inside it reflects the mechanism of the active part.
        float v0 = y + 40;
        Bevel(new(x - 56, v0 - 13, 112, 26), Ink, true, 2);
        if (dry)
        {
            Mid(x - 50, v0 - 10, 100, "PASS THRU", 16, Red, mono);
            return;
        }
        DrawMechanism(x, v0, chip, e, age, hitCount, energyDelta, burnt);
    }

    void DrawMechanism(float x, float v0, Chip chip, PulseEvent e, float age, int hitCount, int energyDelta, bool burnt)
    {
        var tint = Face(chip.Kind);
        float stroke = 1 - (1 - age) * (1 - age);
        switch (chip.Kind)
        {
            case Part.Vault:
            case Part.Delay:
                bool release = chip.Kind == Part.Vault && (chip.Hits + hitCount) % 2 == 0;
                float latch = 30 + 18 * (release ? stroke : 1 - stroke);
                for (int side = -1; side <= 1; side += 2)
                    Box(x + side * latch - 4, v0 - 8, 8, 16, tint);
                Mid(x - latch + 6, v0 - 10, 2 * latch - 12,
                    release ? "RELEASE" : $"IN {Num(e.Before)}", 16, Milk, mono);
                break;
            case Part.Fork:
            case Part.Bus:
                bool split = chip.Kind == Part.Fork;
                float d = split ? stroke : 1 - stroke;
                for (int side = -1; side <= 1; side += 2)
                {
                    float offset = side * 7;
                    Line(x, v0, x + (split ? 44 : -44), v0 + offset, tint, 3);
                    Disc(x + (split ? 44 : -44) * d, v0 + d * offset, 4, Milk);
                }
                Line(x, v0, x + (split ? -44 : 44), v0, tint, 4);
                break;
            case Part.Dynamo:
            case Part.Turbine:
                for (int i = 0; i < 5; i++)
                {
                    var n = Vector2.FromAngle(MathF.Tau * (stroke * .75f + i / 5f));
                    var hub = new Vector2(x - 35, v0);
                    DrawLine(hub + n * 2, hub + n * 9 + n.Orthogonal() * 3, tint, 4, true);
                }
                Disc(x - 35, v0, 3, Milk);
                if (chip.Kind == Part.Dynamo)
                    Mid(x - 16, v0 - 11, 62, $"{energyDelta:+0;-0;0}E", 18, Lime, mono);
                else
                    for (int i = 0; i < 8; i++)
                        Box(x - 16 + 8 * i, v0 + 3 - i * 1.5f, 5, 5 + i * 1.5f, i < stroke * 8 ? Lime : Steel);
                break;
            case Part.Fuse:
            case Part.Tap:
                float gap = burnt ? 38 * stroke : 0;
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(x + side * 44 - 5, v0 - 8, 10, 16, Amber);
                    var tip = new Vector2(x + side * gap, v0);
                    var mid = new Vector2(x + side * (gap + 40) / 2, v0 + side * 6 * MathF.Sin(43 * age));
                    DrawLine(new(x + side * 40, v0), mid, Orange, 3);
                    DrawLine(mid, tip, Orange, 3);
                    Disc(tip.X, tip.Y, 3 + 3 * (1 - age), Milk);
                }
                if (!burnt)
                {
                    Box(x - 17, v0 - 10, 34, 20, Ink);
                    string effect = chip.Kind == Part.Tap ? $"+{e.LiveBonus}" : e.IncomingLive == 4 ? "×3" : "×2";
                    Mid(x - 17, v0 - 10, 34, effect, 17, Milk, mono);
                }
                break;
            case Part.Gate:
            case Part.Lens:
                float opening = 3 + 36 * MathF.Sin(MathF.PI * stroke);
                for (int side = -1; side <= 1; side += 2)
                {
                    Line(x - 47, v0 + side * 8, x - opening, v0, tint, 2);
                    Line(x + 47, v0 + side * (chip.Kind == Part.Lens ? 8 : 0), x + opening, v0, tint, 2);
                    Box(x + side * opening - 3, v0 - 8, 6, 16, Milk);
                }
                Line(x - opening, v0, x + opening, v0, tint, 4);
                break;
            case Part.Rectifier:
                for (int i = 0; i < 24; i++)
                {
                    float signal = MathF.Sin(i * MathF.PI / 6 - stroke * 7);
                    float amplitude = i < 12 ? signal : MathF.Abs(signal);
                    Box(x - 47 + 4 * i, v0 - 8 * amplitude - 1, 4, 3, i < 12 ? tint : Milk);
                }
                break;
            case Part.Dice:
                for (int i = 0; i < 10; i++)
                {
                    float u = x - 49 + 10 * i + (stroke * 40 % 10);
                    if (Math.Abs(u - x) > 20) Box(u, v0 - 7, 4, 14, tint);
                }
                Mid(x - 18, v0 - 10, 36, PartMark(chip), 17, Milk, mono);
                break;
            case Part.Relay:
                float press = MathF.Min(1, age * 4);
                Line(x - 37, v0 + 6, x + 37, v0 + 6 - 15 * (1 - press), tint, 4);
                Disc(x - 37, v0 + 6, 5, Milk);
                Disc(x + 37, v0 + 6, 5, press < 1 ? Steel : Milk);
                break;
            case Part.Coil:
                float pitch = 7 - 4 * MathF.Sin(age * 13) * MathF.Exp(-5 * age);
                for (int i = 0; i < 12; i++)
                {
                    float a = (i - 6) * pitch, b = a + pitch;
                    float h = i % 2 == 0 ? 7 : -7;
                    Line(x + a, v0 - h, x + b, v0 + h, i < stroke * 12 ? tint : Steel, 3);
                }
                break;
            case Part.Gain:
            case Part.Bias:
                for (int i = 0; i < 10; i++)
                {
                    float height = chip.Kind == Part.Gain ? 4 + 1.4f * i : 14;
                    Box(x - 48 + 10 * i, v0 + 8 - height, 6, height, i < stroke * 10 ? tint : Steel);
                }
                break;
        }
    }
}
