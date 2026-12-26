using System.Numerics;
using Circuit;

namespace Circuit.Tests;

public class KitStudyTests
{
    [Fact]
    public void ControlKeepsExpertsBaselineAndHardwareReceivesTheSameFirstOfferWithoutTriggers()
    {
        const uint seed = 1;
        var expert = KitStudy.Play(seed, Difficulty.Standard, KitStudy.Arm.Expert);
        Assert.Equal(Trial.Play(seed, Difficulty.Standard, null), expert.Trial);
        Assert.Equal(Mod.None, expert.Bought);
        Assert.Empty(expert.Triggers);

        var hardware = KitStudy.Play(seed, Difficulty.Standard, KitStudy.Arm.Hardware);
        var active = KitStudy.Play(seed, Difficulty.Standard, KitStudy.Arm.Active);
        var first = RunTests.Clear(seed).KitOffers.Aggregate(Mod.None, (mask, mod) => mask | mod);
        Assert.Equal(first, first & active.Offered);
        Assert.Equal(1, BitOperations.PopCount((uint)(active.Bought & first)));
        Assert.Equal(active.Bought & first, hardware.Bought & first);
        Assert.Empty(hardware.Triggers);
        foreach (var sample in new[] { active, hardware })
        {
            Assert.Equal(sample.Bought, sample.Bought & sample.Offered);
            Assert.InRange(BitOperations.PopCount((uint)sample.Bought), 1, 2);
        }
        foreach (var (mod, count) in active.Triggers)
        {
            Assert.NotEqual(Mod.None, mod);
            Assert.Equal(mod, mod & active.Bought);
            Assert.True(count > 0);
        }
        foreach (var rule in Kits.All.Keys.Where(k => (active.Bought & k) != 0))
        {
            var without = KitStudy.Play(seed, Difficulty.Standard, KitStudy.Arm.Active, rule);
            Assert.Equal(active.Bought, without.Bought);
            Assert.DoesNotContain(rule, without.Triggers.Keys);
        }
        var replay = KitStudy.Play(seed, Difficulty.Standard, KitStudy.Arm.Active);
        Assert.Equal(active.Trial, replay.Trial);
        Assert.Equal(active.Bought, replay.Bought);
        Assert.Equal(active.Triggers, replay.Triggers);
        Assert.Equal(active.Outputs, replay.Outputs);
    }
}
