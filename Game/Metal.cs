using Godot;
using Circuit;

namespace Works;

public partial class Machine
{
    static readonly Color Ink = new("11161b"), Black = new("090e11"), Case = new("303942"),
        Steel = new("46505a"), Pale = new("aab8bf"), Milk = new("f6f0dc"), Ivory = new("e5dec9"),
        Amber = new("ffb447"), Orange = new("ff7137"), Sky = new("78beea"), Red = new("ff7159"),
        Lime = new("d8e681"), Violet = new("c3a2e5");
    readonly Font label = new SystemFont { FontNames = ["Bahnschrift", "Arial", "DejaVu Sans"], FontWeight = 600 };
    readonly Font bold = new SystemFont { FontNames = ["Impact", "Arial Black", "DejaVu Sans"], FontWeight = 800 };
    readonly Font mono = new SystemFont { FontNames = ["Consolas", "Courier New", "DejaVu Sans Mono"], FontWeight = 700 };
    Texture2D grain = null!;
    static readonly Color White = Colors.White;
    static Color Alpha(Color c, float a) => new(c, a);
    static Color TrackColor(int lane) => lane == 0 ? Amber : Sky;
    static Color Tint(Trait kind) => kind switch
    {
        Trait.Charged => Lime,
        Trait.Gold => Amber,
        Trait.Inverse => Violet,
        Trait.Live => Orange,
        Trait.Twin => Sky,
        _ => Ivory
    };
    static Color Face(Part part) => part switch
    {
        Part.Bias or Part.Coil or Part.Delay or Part.Vault => Amber,
        Part.Fork or Part.Bus or Part.Relay => Sky,
        Part.Gate or Part.Lens or Part.Dice or Part.Rectifier => Violet,
        Part.Tap or Part.Turbine or Part.Dynamo => Lime,
        _ => Orange
    };
    static string Num(long n) => n switch
    {
        >= 1_000_000_000 => $"{n / 1e9:0.##}B",
        >= 1_000_000 => $"{n / 1e6:0.##}M",
        _ => n.ToString("N0")
    };

    void Grain()
    {
        const int size = 256;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        var rng = new Random(3);
        for (int y = 0; y < size; y++)
        {
            float brush = rng.NextSingle() * .012f;
            for (int x = 0; x < size; x++)
                img.SetPixel(x, y, Alpha(rng.Next(2) == 1 ? White : Colors.Black, rng.NextSingle() * .047f + brush));
        }
        grain = ImageTexture.CreateFromImage(img);
    }

    void Box(float x, float y, float w, float h, Color c) => DrawRect(new(x, y, w, h), c);
    void Line(float x, float y, float u, float v, Color c, float w = 1) =>
        DrawLine(new(x, y), new(u, v), c, w, true);
    void Disc(float x, float y, float r, Color c) => DrawCircle(new(x, y), r, c, true, -1, true);
    void Rim(Rect2 r, Color c, float w = 2) => DrawRect(r, c, false, w);
    void Text(float x, float y, string str, int size, Color c, float width = 0, Font? font = null, bool center = false)
    {
        font ??= label;
        int orig = size;
        if (width > 0)
        {
            float measure = font.GetStringSize(str, fontSize: size).X;
            if (measure > width) size = Math.Max(10, (int)(size * width / measure));
        }
        DrawString(font, new(MathF.Round(x), MathF.Round(y + (orig - size) * .5f + font.GetAscent(size))),
            str, center ? HorizontalAlignment.Center : HorizontalAlignment.Left,
            width > 0 ? width : -1, size, c);
    }
    void Mid(float x, float y, float w, string str, int size, Color c, Font? f = null) =>
        Text(x, y, str, size, c, w, f, true);

    float Wrap(float x, float y, float w, string str, int size, Color c)
    {
        string row = "";
        foreach (var word in str.Split(' '))
        {
            var test = row.Length == 0 ? word : row + " " + word;
            if (label.GetStringSize(test, fontSize: size).X > w && row.Length > 0)
            {
                Text(x, y, row, size, c, w);
                row = word;
                y += size + 4;
            }
            else row = test;
        }
        Text(x, y, row, size, c, w);
        return y + size + 4;
    }

    void Bevel(Rect2 r, Color c, bool inset = false, int depth = 3)
    {
        var (x, y) = (r.Position.X, r.Position.Y);
        var (w, h) = (r.Size.X, r.Size.Y);
        if (!inset) Box(x, y + 4, w, h, Alpha(Black, .7f));
        DrawRect(r.Grow(1), Black);
        DrawRect(r, c);
        Box(x, y, w, depth, inset ? Black : c.Lightened(.21f));
        Box(x, y, depth, h, inset ? Black : c.Lightened(.1f));
        Box(x, y + h - depth, w, depth, inset ? Steel : c.Darkened(.5f));
        Box(x + w - depth, y, depth, h, inset ? Steel.Darkened(.12f) : c.Darkened(.32f));
    }

    void Screw(float x, float y)
    {
        Disc(x, y + 1, 7, Steel.Lightened(.16f));
        Disc(x, y, 7, Black);
        Disc(x, y, 5.3f, Steel);
        float d = (x + y) % 3 > 1 ? 3 : -3;
        Line(x - 3, y - d + 1, x + 3, y + d + 1, Pale, 1);
        Line(x - 3, y - d, x + 3, y + d, Ink, 2);
    }

    void Jack(float x, float y, Color c, float r = 12)
    {
        Disc(x, y + 2, r + 2, Black);
        Disc(x, y, r, c.Darkened(.45f));
        Disc(x, y - 1, r - 1, c);
        Disc(x, y, r * .62f, Ink);
        Disc(x, y + 1, r * .35f, Black);
    }

    void Lamp(float x, float y, Color c, bool on = true, float r = 5)
    {
        Disc(x, y, r + 2, Black);
        if (on)
        {
            Disc(x, y, r + 5, Alpha(c, .1f));
            Disc(x, y, r, c);
            Disc(x - 1, y - 1, r * .46f, c.Lightened(.6f));
        }
        else Disc(x, y, r, c.Darkened(.73f));
    }

    void Digits(float left, float top, int span, long n, Color color)
    {
        string value = n.ToString().PadLeft(4);
        float h = Math.Min(52, span / (value.Length * .76f)), dx = .74f * h;
        int[] masks = [63, 6, 91, 79, 102, 109, 125, 7, 127, 111];
        for (int i = 0; i < value.Length; i++)
        {
            int mask = value[i] == ' ' ? 0 : masks[value[i] - '0'];
            float x = left + dx * i, y = top + (52 - h) / 2;
            void Segment(int k, float a, float b, float c, float d)
            {
                var u = new Vector2(x + a * h, y + b * h);
                var v = new Vector2(x + c * h, y + d * h);
                var t = (v - u).Normalized() * h * .055f;
                var p = t.Orthogonal();
                bool lit = (mask & (1 << k)) > 0;
                if (lit) DrawLine(u, v, Alpha(color, .09f), .21f * h, true);
                DrawColoredPolygon([u, u + t + p, v - t + p, v, v - t - p, u + t - p], lit ? color : Alpha(color, .09f));
            }
            Segment(0, .035f, 0, .515f, 0);
            Segment(1, .55f, .035f, .55f, .465f);
            Segment(2, .55f, .535f, .55f, .965f);
            Segment(3, .035f, 1, .515f, 1);
            Segment(4, 0, .535f, 0, .965f);
            Segment(5, 0, .035f, 0, .465f);
            Segment(6, .035f, .5f, .515f, .5f);
        }
    }
}
