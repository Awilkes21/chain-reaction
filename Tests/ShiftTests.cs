using Circuit;

namespace Circuit.Tests;

public class ShiftTests
{
    [Fact]
    public void NineRoundWinThroughLegalActionsSurvivesReloads()
    {
        var g = new Run(27);
        // First spare slot is always the one that was just vacated.
        int[] purchases = [1, 3, 4, 3, 3, 2, 4, 2];
        for (int round = 0; round < 9; round++)
        {
            Assert.Equal(round, g.S.Index);
            switch (round)
            {
                case 0: Assert.True(g.Swap(12, 8)); break;
                case 1: Assert.True(g.Swap(12, 6)); break;
                case 2: Assert.True(g.Swap(13, 2)); break;
                case 3: Assert.True(g.Swap(2, 13)); break;
                case 6: Assert.True(g.Swap(0, 2)); Assert.True(g.Swap(12, 0)); break;
                case 8: Assert.True(g.Swap(12, 10)); break;
            }
            while (g.Playing)
            {
                int i = Enumerable.Range(0, g.S.Hand.Count).MaxBy(i => g.Preview(i).Score);
                var before = g.Preview(i);
                g = Saves.Decode(Saves.Encode(g));
                Assert.Equal(before.Events.ToArray(), g.Fire(i).Events.ToArray());
            }
            Assert.True(g.S.Phase != Phase.Lost, $"Lost round {round + 1} at {g.S.Points}");
            if (round < 8)
            {
                g = Saves.Decode(Saves.Encode(g));
                Assert.True(g.Buy(purchases[round]), g.Error);
                if (round == 5) Assert.True(g.Buy(4), g.Error);
                if (round == 6) Assert.True(g.Buy(0), g.Error);
                Assert.True(g.Next());
            }
        }
        Assert.Equal(Phase.Won, g.S.Phase);
        Assert.False(g.Next());
        Assert.True(g.S.Total > 4000);
        Assert.Equal(Phase.Won, Saves.Decode(Saves.Encode(g)).S.Phase);
    }
}
