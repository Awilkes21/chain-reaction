using Circuit;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Works;

internal sealed record RoundStat(int Round, long Points, int Quota, int Shots, long Best, bool Cleared);

// The JSON snapshot is always the plain simulation save, before firing. Never nest the reel.
internal sealed record Recording(string Snapshot, int Lead, int? Partner, string Fingerprint)
{
    internal static string Identify(Result result) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(result)));
}

internal sealed record Clip(Recording Record, Run Source, Result Result)
{
    public int Round => Source.S.Index + 1;
    public long Points => Source.S.Points + Result.Score;
    public bool Cleared => Points >= Source.Round.Quota;
    public int Shots => Source.S.Used + 1;
    public int Reward => Source.ForecastPayout(Result, Record.Lead, Record.Partner).Total;
}

internal sealed class ShotReel
{
    readonly List<Clip> clips = [];
    public IReadOnlyList<Clip> Clips => clips;
    public Clip? Peak { get; private set; }
    public List<RoundStat> History { get; } = [];

    public Clip Capture(string snapshot, int lead, int? partner, Result actual)
    {
        var data = new Recording(snapshot, lead, partner, Recording.Identify(actual));
        return Append(new(data, Saves.Decode(snapshot), actual));
    }

    Clip Append(Clip clip)
    {
        if (clip.Source.S.Fired == 0) Clear();
        clips.Add(clip);
        if (Peak == null || clip.Result.Score > Peak.Result.Score) Peak = clip;
        if (clip.Cleared || clip.Shots == Run.Shots)
            History.Add(new(clip.Round, clip.Points, clip.Source.Round.Quota, clip.Shots,
                clips.Where(c => c.Round == clip.Round).Max(c => c.Result.Score), clip.Cleared));
        return clip;
    }

    public void Clear()
    {
        clips.Clear();
        History.Clear();
        Peak = null;
    }

    public string Encode(Run live)
    {
        var save = JsonNode.Parse(Saves.Encode(live))!;
        if (clips.Count > 0) save["Reel"] = JsonSerializer.SerializeToNode(clips.Select(c => c.Record));
        return save.ToJsonString();
    }

    // Restore only from validated starting positions. A balance patch can change events
    // even at identical scores. Discard incompatible footage without losing the run.
    public bool Restore(string json, Run live)
    {
        Clear();
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("Reel", out var list)) return true;
            var s = live.S;
            if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() > s.Fired) return false;
            int number = s.Fired - list.GetArrayLength();
            long? total = null;
            foreach (var item in list.EnumerateArray())
            {
                var data = item.Deserialize<Recording>() ?? throw new InvalidDataException();
                if (data.Snapshot is not { Length: > 0 and <= 65536 }) throw new InvalidDataException();
                var source = Saves.Decode(data.Snapshot);
                var before = source.S;
                if (!source.Playing || before.Seed != s.Seed || before.Difficulty != s.Difficulty ||
                    before.Fired != number++ || before.Index > s.Index || total.HasValue && before.Total != total)
                    throw new InvalidDataException();
                var result = source.Preview(data.Lead, partner: data.Partner);
                if (Recording.Identify(result) != data.Fingerprint) throw new InvalidDataException();
                Append(new(data, source, result));
                total = before.Total + result.Score;
            }
            if (total.HasValue && s.Total != total) throw new InvalidDataException();
            return true;
        }
        catch (Exception e) when (e is JsonException or InvalidDataException or InvalidOperationException
            or ArgumentException or OverflowException or IndexOutOfRangeException or KeyNotFoundException)
        {
            Clear();
            return false;
        }
    }
}
