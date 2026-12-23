using Circuit;
using static Circuit.Part;

namespace Circuit.Tests;

public class PilotTests
{
    [Theory]
    [InlineData("builder")]
    [InlineData("planner")]
    [InlineData("expert")]
    public void WholeRunsAreRepeatableAndUseLegalActions(string name)
    {
        static string Play(uint seed, string name)
        {
            var study = new Study(name);
            study.Begin();
            var end = Simulation.Play(seed, "bench", false, (g, r) =>
            {
                Assert.Equal(r.Score, r.Events.Sum(e => e.Points));
                Assert.True(g.S.Cash >= 0);
                Assert.InRange(r.Energy, 0, Engine.MaxEnergy);
            }, study);
            Assert.True(end.Grid.Valid(end.S.Path));
            Assert.InRange(end.S.Fired, 1, 27);
            Assert.True(end.S.Phase is Phase.Lost or Phase.Won);
            return Saves.Encode(end);
        }
        Assert.Equal(Play(42, name), Play(42, name));
    }

    [Fact]
    public void PlanningDoesNotChangeTheRunOrReadFutureDraws()
    {
        var g = new Run(27);
        string before = Saves.Encode(g);
        var first = Tactics.Choose(g, Skill.Expert);
        Assert.Equal(before, Saves.Encode(g));
        g.S.Pile.Reverse(1, g.S.Pile.Count - 1);
        var other = Tactics.Choose(g, Skill.Expert);
        Assert.Equal(first.Input, other.Input);
        Assert.Equal(first.Rack.Board, other.Rack.Board);
        Assert.Equal(first.Shot.Events, other.Shot.Events);
        Assert.True(g.Edit(first.Rack));
        Assert.Equal(first.Shot.Events, g.Fire(first.Input.Lead, first.Input.Partner).Events);
    }

    [Fact]
    public void GeneratorCrossingFindsTheTwinClear()
    {
        var g = new Run(9);
        var action = Tactics.Choose(g, Skill.Planner);
        Assert.True(action.Shot.Score >= 65);
        Assert.NotNull(action.Input.Partner);
        Assert.True(g.Edit(action.Rack));
        g.Fire(action.Input.Lead, action.Input.Partner);
        Assert.True(g.Shopping);
    }

    [Fact]
    public void SpentStoresMoveUpstreamAndAvoidDrySockets()
    {
        var g = new Run(1);
        var s = g.S;
        s.Rack.Board[6] = new(Vault, Hits: 1, Memory: 48);
        s.Rack.Board[2] = new(Gain);
        s.Hand = [new(9), new(6), new(5)];
        s.Used = 2;
        var action = Tactics.Choose(g, Skill.Expert, true);
        Assert.True(action.Shot.Score >= 654);
        Assert.True(g.Edit(action.Rack));
    }

    [Fact]
    public void EmptyMachineAndFullBenchBothRespectBoundedSearch()
    {
        var g = new Run(8);
        g.S.Rack = new Layout(new Chip?[12], new Chip?[8], 0);
        Assert.InRange(Tactics.Choose(g, Skill.Expert).Probes, 1, 2000);
        Array.Fill(g.S.Rack.Bench, new Chip(Bias));
        Array.Fill(g.S.Rack.Board, new Chip(Tap));
        var choice = Tactics.Choose(g, Skill.Expert);
        Assert.InRange(choice.Probes, 1, 2000);
        Assert.True(g.Edit(choice.Rack));
    }

    [Fact]
    public void LastShotNeverSacrificesAClearToChargeStorage()
    {
        var g = new Run(1);
        g.S.Hand = [new(8), new(9), new(6)];
        g.S.Used = 2;
        g.S.Points = 26;
        g.S.Rack.Bench[2] = new(Vault);
        var answer = Tactics.Choose(g, Skill.Expert);
        Assert.True(g.Edit(answer.Rack));
        g.Fire(answer.Input.Lead, answer.Input.Partner);
        Assert.True(g.Shopping);
    }
}
