using Circuit;

namespace Works;

internal readonly record struct ShotCue(PulseEvent Event, float Launch, float At, int Hits, int LocalHits,
    int EnergyDelta, long Subtotal);

// Seconds on the recording, independent of wall clock and playback rate.
// Travel can overlap across tracks. Contacts and score changes keep engine order.
internal sealed class ShotTimeline
{
    public ShotCue[] Cues { get; }
    public int[] FinalContact { get; } = new int[Engine.Slots];
    public float Duration { get; }
    public float Impact { get; }
    public float Settled { get; }
    readonly int[] scoring;

    public ShotTimeline(Result result, int initialEnergy)
    {
        Array.Fill(FinalContact, -1);
        var events = result.Events;
        Cues = new ShotCue[events.Count];
        int hits = 0, energy = initialEnergy, column = -1;
        var counts = new int[Engine.Slots];
        float t = .04f, launch = 0;
        long total = 0;
        int contacts = result.Hits + result.Bypasses;
        float spacing = Math.Min(.105f, 1.05f / Math.Max(1, contacts));
        float outputSpacing = Math.Min(.17f, .64f / Math.Max(1, result.Outputs));
        List<int> steps = [];
        int outputs = 0;
        for (int i = 0; i < events.Count; i++)
        {
            var e = events[i];
            int slot = e.Slot;
            if (e.Kind == ActionKind.Travel && slot / 2 > column)
            {
                column = slot / 2;
                launch = t;
                // Let the chain accelerate, then hold briefly on the outlet.
                t += column == Engine.Columns ? .26f : .22f - .014f * column;
            }
            if (e.Kind is ActionKind.Hit or ActionKind.Bypass)
            {
                if (e.Kind == ActionKind.Hit) { hits++; counts[slot]++; }
                FinalContact[slot] = i;
                t += spacing;
            }
            if (e.Kind == ActionKind.Output)
            {
                if (outputs++ == 0) Impact = t;
                else t += outputSpacing;
            }
            else if (e.Points != 0) t += .235f;
            total += e.Points;
            if (e.Points != 0) steps.Add(i);
            int local = (uint)slot < counts.Length ? counts[slot] : 0;
            Cues[i] = new(e, e.Kind == ActionKind.Travel ? launch : t, t, hits, local, e.Energy - energy, total);
            energy = e.Energy;
        }
        if (outputs == 0) Impact = t;
        scoring = steps.ToArray();
        Settled = t + .19f;
        Duration = Settled + (result.Score >= 500 || hits >= 8 ? .55f : .36f);
    }

    public int Cursor(float seconds)
    {
        int lo = 0, hi = Cues.Length;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (Cues[mid].At <= seconds) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    public (long Value, ShotCue? Step) Counter(float seconds)
    {
        for (int n = scoring.Length - 1; n >= 0; n--)
        {
            var step = Cues[scoring[n]];
            if (seconds < step.At) continue;
            float next = n + 1 == scoring.Length ? Settled : Cues[scoring[n + 1]].At;
            double remaining = 1 - Math.Clamp((seconds - step.At) / Math.Min(.19f, next - step.At), 0, 1);
            return (step.Subtotal - (long)Math.Round(step.Event.Points * remaining * remaining), step);
        }
        return (0, null);
    }
}
