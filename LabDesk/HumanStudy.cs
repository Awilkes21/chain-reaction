using System.Text;
using Circuit;

namespace LabDesk;

internal sealed record MatchedResult(bool Won, int Clears, int Shots, int Linked, int DryShots, Part[] Active);
internal sealed record HumanPair(PlaytestRun Recording, string? Excluded, MatchedResult? Player, MatchedResult? Bot);

internal static class HumanStudy
{
    public static async Task<PlaytestExport> Read(HttpRequest request, CancellationToken token)
    {
        if (!request.HasJsonContentType() || request.ContentLength is > PlaytestExport.MaxBytes)
            throw new ArgumentException("Choose a playtest JSON export within the file limit.");
        using var input = new StreamReader(request.Body, new UTF8Encoding(false, true), false, leaveOpen: true);
        try
        {
            // Use exactly the same schema and bounds as the desktop reader. Never
            // include the file contents or an untrusted field in a browser error.
            return PlaytestExport.Decode(await input.ReadToEndAsync(token));
        }
        catch (Exception e) when (e is InvalidDataException or DecoderFallbackException)
        {
            throw new ArgumentException("Invalid or incompatible playtest export. Choose a JSON file from Playtest data.");
        }
    }

    public static IEnumerable<HumanPair> Compare(PlaytestExport export, string bot, CancellationToken token)
    {
        if (!Observation.Bots.Contains(bot)) throw new ArgumentException("Select a built-in bot profile.");
        // Count attempts separately. A retry on an identical seed and difficulty
        // gets exactly the same bot outcome regardless of order within the file.
        Dictionary<(uint, Difficulty), MatchedResult> cache = [];
        foreach (var run in export.Runs)
        {
            token.ThrowIfCancellationRequested();
            string? reason = run switch
            {
                { Partial: true } => "Partial recording",
                { Legacy: true } => "Legacy rules",
                { Version: not ReleaseInfo.Version } => "Different build",
                { Outcome: PlaytestOutcome.Active } => "In progress",
                { Outcome: PlaytestOutcome.Abandoned } => "Abandoned",
                _ => null
            };
            if (reason != null)
            {
                yield return new(run, reason, null, null);
                continue;
            }

            var key = (run.Seed, run.Mode);
            if (!cache.TryGetValue(key, out var rival))
            {
                rival = RunBot(run.Seed, run.Mode, bot, token);
                cache.Add(key, rival);
            }
            HashSet<Part> active = [];
            foreach (var shot in run.Shots)
                for (int i = 0; i < shot.Activations.Length; i++)
                    if (shot.Activations[i] > 0 && shot.Rack.Board[i] is Chip chip) active.Add(chip.Kind);
            var player = new MatchedResult(run.Outcome == PlaytestOutcome.Won, run.Shots.Count(s => s.Cleared),
                run.Shots.Length, run.Shots.Count(s => s.Partner != null), run.Shots.Count(s => s.Dry > 0), [.. active]);
            yield return new(run, null, player, rival);
        }
    }

    static MatchedResult RunBot(uint seed, Difficulty mode, string bot, CancellationToken token)
    {
        int clears = 0, dry = 0;
        HashSet<Part> active = [];
        var end = Observation.Play(seed, mode, bot, frame =>
        {
            if (frame.Phase is Phase.Shopping or Phase.Won) clears++;
            if (frame.Result.Bypasses > 0) dry++;
            foreach (var e in frame.Result.Events)
                if (e is { Kind: ActionKind.Hit, Part: Part part }) active.Add(part);
        }, token);
        return new(end.S.Phase == Phase.Won, clears, end.S.Fired, end.S.Linked, dry, [.. active]);
    }
}
