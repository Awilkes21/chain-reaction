using Circuit;

namespace Circuit.Tests;

public class WiringStudyTests
{
    [Theory]
    [InlineData(1, 6)]
    [InlineData(4, 3)]
    public void SameStationBranchesUseOppositeExitsAndKeepTheExpertControl(int seed, int index)
    {
        var row = WiringStudy.Play((uint)seed, Difficulty.Classic);
        Assert.Equal(Trial.Play((uint)seed, Difficulty.Classic, null), row.Expert);
        Assert.Equal(index, row.Target.Index);
        Assert.True(row.Offered.HasFlag(row.Target.Core));
        var ordinary = Assert.IsType<WiringStudy.Branch>(row.Ordinary);
        var wired = Assert.IsType<WiringStudy.Branch>(row.Wired);
        Assert.Equal(row.Target.Core, ordinary.Core);
        Assert.Equal(row.Target.Core.Alternate(), wired.Core);
        var grid = new PowerGrid((uint)seed);
        Assert.Contains(ordinary.Service, grid.Exits(row.Target).Select(s => (Site?)s.Site));
        Assert.Equal(Assert.Single(grid.Exits(row.Target, true)).Site, wired.Service);
        Assert.NotEqual(ordinary.Service, wired.Service);
        Assert.InRange(wired.ActiveShots, 0, wired.Shots);
        Assert.Equal(row, WiringStudy.Play((uint)seed, Difficulty.Classic));
    }

    [Fact]
    public void CombinedKitAndWiringStudyReusesTheMatchedKitPolicy()
    {
        var row = WiringStudy.Play(27, Difficulty.Redline, kits: true);
        var kits = KitStudy.Play(27, Difficulty.Redline, KitStudy.Arm.Active);
        Assert.Equal(kits.Trial, row.Expert);
        Assert.Equal(row, WiringStudy.Play(27, Difficulty.Redline, kits: true));
        Assert.NotEqual(Mod.None, kits.Bought);
    }

    [Fact]
    public void AdaptiveChoiceUsesPublicStateOnBothCoreRounds()
    {
        var game = new Run(1);
        var study = new Study("expert");
        study.Begin();
        int decisions = 0;
        Pilot.Finish(game, Skill.Expert, study, wiring: (g, preferred) =>
        {
            decisions++;
            var first = WiringStudy.Choose(g, preferred);
            Assert.Contains(first.Target, g.NextSites);
            var seed = g.S.Seed;
            g.S.Seed++;
            g.S.Pile.Reverse();
            Assert.Equal(first, WiringStudy.Choose(g, preferred));
            g.S.Seed = seed;
            g.S.Pile.Reverse();
            return first;
        });
        Assert.Equal(2, decisions);
    }
}
