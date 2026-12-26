using Circuit;

namespace Circuit.Tests;

public class EvolvedProfileTests
{
    [Fact]
    public void EvolvedIsOptInAndCannotChangeOtherProfiles()
    {
        Assert.True(Study.Valid("evolved"));
        Assert.DoesNotContain("evolved", Study.Policies);
        Assert.DoesNotContain("evolved", Pressure.Profiles);
        Assert.Throws<ArgumentException>(() => new Study("evolved"));
        var model = Weights.FromGenes(Weights.Minimum);
        var evolved = new Study("evolved", model);
        Assert.Equal(Skill.Expert, evolved.Level);
        Assert.Same(model, evolved.Model);
        Assert.Null(new Study("expert", model).Model);
        Assert.Null(new Study("adaptive", model).Level);
        Assert.Null(new Study("adaptive", model).Model);
    }

    [Fact]
    public void StudyRunsTheLoadedPolicyThroughTheExpertPilot()
    {
        var model = Weights.FromGenes(Weights.Maximum);
        var study = new Study("evolved", model);
        study.Begin();
        var end = Simulation.Play(9, "bench", false, study: study, game: new Run(9, Difficulty.Redline));
        study.End(end);
        var expected = Pilot.Finish(new Run(9, Difficulty.Redline), Skill.Expert, new Study("expert"), weights: model);
        Assert.Equal(Saves.Encode(expected), Saves.Encode(end));
    }

    [Fact]
    public void PressurePreservesControlAndOpeningAcrossDifficultySettings()
    {
        var model = Weights.FromGenes(Weights.Minimum);
        var classic = Pressure.Play(29, "evolved", Difficulty.Classic, model);
        var redline = Pressure.Play(29, "evolved", Difficulty.Redline, model);
        Assert.Equal(classic.Rounds.Take(3), redline.Rounds.Take(3));
        var expert = Pressure.Play(29, "expert", Difficulty.Redline, model);
        Assert.Equal(Pressure.Play(29, "expert", Difficulty.Redline).Rounds, expert.Rounds);
        Assert.Equal(Pressure.Play(29, "evolved", Difficulty.Redline, new Weights()).Rounds, expert.Rounds);
    }
}
