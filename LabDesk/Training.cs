using System.Text.Json;
using Circuit;

namespace LabDesk;

internal sealed record TrainingOptions(Difficulty Mode, uint Seed, int Population, int Batch,
    int Validation, int Generations)
{
    public void Validate()
    {
        if (Population is < 4 or > 16 || Batch is < 1 or > 32 || Validation is < 1 or > 64 || Generations is < 1 or > 20)
            throw new ArgumentException("Use 4–16 candidates, 1–32 batch seeds, 1–64 validation seeds and 1–20 generations.");
        TrainingCheckpoint.CheckSettings(Mode, Seed, Population, Batch, Validation);
    }
}

internal sealed record TrainingCandidate(int Id, int[] Parents, bool Carried, int Wins, long Progress,
    int Speed, string Changes);

internal sealed record TrainingFrame(int Generation, uint BatchStart, uint ValidationStart,
    int LeaderId, int ChampionId, bool Promoted, Fitness Training, Fitness Validation,
    TrainingCandidate[] Candidates, string Checkpoint);

internal static class Training
{
    public static IEnumerable<TrainingFrame> Stream(TrainingOptions options, CancellationToken token)
    {
        options.Validate();
        token.ThrowIfCancellationRequested();
        // Each rendered node is an observed candidate in one evaluated batch.
        // The initial population grows from Expert (node 1). Later edges come
        // exclusively from the preceding batch, including any retained champion.
        Queue<(int[] Parents, bool Carried)> births = new();
        TrainingCheckpoint? prior = null;
        int ParentId(Weights w)
        {
            if (prior == null) return 1;
            int i = Array.IndexOf(prior.Population, w);
            if (i < 0) throw new InvalidOperationException("Parent missing from the evaluated population.");
            return prior.Generation * options.Population + i + 1;
        }
        void Observe(Weights a, Weights? b)
        {
            int first = ParentId(a);
            if (prior == null && b == null) births.Enqueue(([], false)); // Expert
            else if (b == null) births.Enqueue(([first], true));
            else births.Enqueue((a == b ? [first] : [first, ParentId(b)], false));
        }

        prior = Evolution.Start(options.Mode, options.Seed, options.Population, options.Batch,
            options.Validation, Observe);
        int workers = Math.Min(4, Environment.ProcessorCount);
        foreach (var step in Evolution.Generations(prior, options.Generations, workers, Observe, token))
        {
            token.ThrowIfCancellationRequested();
            // The observer has already queued the *next* population. Keep its
            // parent IDs for the next iteration and report only scored models.
            int start = prior.Generation * options.Population + 1;
            var candidates = new TrainingCandidate[options.Population];
            for (int i = 0; i < candidates.Length; i++)
            {
                var (parents, carried) = births.Dequeue();
                var score = step.Scores[i];
                candidates[i] = new(start + i, parents, carried, score.Wins, score.Progress,
                    score.Speed, prior.Population[i].ChangesFromExpert());
            }
            var frame = new TrainingFrame(step.Next.Generation, prior.NextStart, prior.ValidationStart,
                start + step.Leader, ParentId(step.Next.Champion), step.Promoted,
                step.Scores[step.Leader], step.Validation, candidates,
                JsonSerializer.Serialize(step.Next, TrainingCheckpoint.Json));
            prior = step.Next;
            yield return frame;
        }
    }
}
