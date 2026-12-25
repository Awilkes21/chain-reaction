using Circuit;

// Recreate the finale from legal actions, without shipping bot code or a player's save.
internal static class Showcase
{
    public static void Record(string path = ".godot/showcase")
    {
        Directory.CreateDirectory(path);
        var study = new Study("expert");
        study.Begin();
        var end = Pilot.Finish(new Run(1, Difficulty.Redline), Skill.Expert, study, beforeFire: (g, input) =>
        {
            if (g.S.Index != 8) return;
            var result = g.Preview(input.Lead, partner: input.Partner);
            long expected = g.S.Used == 0 ? 2601 : 281568;
            if (result.Score != expected || input.Partner == null)
                throw new InvalidOperationException("The selected footage needs a new replay.");
            Saves.Write(g, $"{path}/shot{g.S.Used}.json");
            Console.WriteLine($"Finale {g.S.Used + 1}: {g.S.Hand[input.Lead]} + {g.S.Hand[input.Partner.Value]} = {result.Score}");
        });
        if (end.S.Phase != Phase.Won || end.S.Used != 2) throw new InvalidOperationException("Expected two-shot win.");
    }
}
