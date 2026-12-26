using System.Text.Json;

namespace Works;

// Preferences are device-local. A run, a restored backup or a practice shift
// must never opt someone in to logging or change their display settings.
internal sealed record Preferences
{
    public int Master { get; init; } = 80;
    public int Effects { get; init; } = 100;
    public int Speed { get; init; }
    public int Shake { get; init; } = 60;
    public int Zoom { get; init; } = 100;
    public bool Reduced { get; init; }
    public bool Muted { get; init; }
    public bool Fullscreen { get; init; }
    public bool Logging { get; init; }
    public bool Practiced { get; init; }

    public float Impact => Reduced ? 0 : Shake / 100f;
    public float Gain(bool control) => Muted ? 0 : Master / 100f * (control ? 1 : Effects / 100f);

    public Preferences Bounded() => this with
    {
        Master = Math.Clamp(Master, 0, 100),
        Effects = Math.Clamp(Effects, 0, 100),
        Speed = Math.Clamp(Speed, 0, 3),
        Shake = Math.Clamp(Shake, 0, 100),
        Zoom = Math.Clamp(Zoom, 100, 150)
    };

    public static Preferences Load(string path, out bool recovered)
    {
        recovered = false;
        if (!File.Exists(path)) return new();
        try
        {
            if (new FileInfo(path).Length > 4096) throw new JsonException();
            return JsonSerializer.Deserialize<Preferences>(File.ReadAllText(path))?.Bounded() ?? throw new JsonException();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            recovered = true;
            return new();
        }
    }

    public bool Store(string path)
    {
        try
        {
            Circuit.Saves.WriteEncoded(JsonSerializer.Serialize(Bounded()), path);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }
}
