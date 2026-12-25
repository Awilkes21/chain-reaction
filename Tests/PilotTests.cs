using Circuit;
using static Circuit.Part;

namespace Circuit.Tests;

public class PilotTests
{
    [Fact]
    public void ShowcaseSnapshotsReplayTheFinaleWithOnlyALegalRewire()
    {
        var folder = Directory.CreateTempSubdirectory("chain-showcase-");
        try
        {
            Showcase.Record(folder.FullName);
            Run Load(int i) => Saves.Decode(File.ReadAllText(Path.Combine(folder.FullName, $"shot{i}.json")));
            var game = Load(0);
            Assert.Equal(2601, game.Fire(4, 2).Score);
            Assert.Equal(320, game.S.Rack.At(6)?.Memory);
            var next = Load(1);
            Assert.True(game.Edit(next.S.Rack));
            Assert.Equal(Saves.Encode(next), Saves.Encode(game));
            Assert.Equal(281568, game.Fire(1, 3).Score);
            Assert.Equal(Phase.Won, game.S.Phase);
        }
        finally { folder.Delete(recursive: true); }
    }

    [Fact]
    public void PlanningSearchReachesTheExhaustiveOpeningOptimum()
    {
        var results = OpeningCheck.Evaluate();
        foreach (var skill in new[] { Skill.Planner, Skill.Expert })
            Assert.Equal(new OpeningCheck.Accuracy(252, 56, 0), results[skill]);
    }

    [Fact]
    public void PressureRepeatsTheSameOutcomesAcrossPairedSeeds()
    {
        foreach (string name in Pressure.Profiles)
        {
            var a = Pressure.Play(29, name, Difficulty.Classic);
            var b = Pressure.Play(29, name, Difficulty.Redline);
            Assert.Equal(a.Rounds.Take(3), b.Rounds.Take(3));
            Assert.Equal(b.Rounds, Pressure.Play(29, name, Difficulty.Redline).Rounds);
        }
    }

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

    [Theory]
    [InlineData(Difficulty.Standard)]
    [InlineData(Difficulty.Overtime)]
    [InlineData(Difficulty.Redline)]
    public void ExpertCanWinAndResumeAtARealShop(Difficulty level)
    {
        string? checkpoint = null;
        var play = new Study("expert");
        play.Begin();
        var won = Pilot.Finish(new Run(1, level), Skill.Expert, play, (run, result) =>
        {
            if (run.Shopping && run.S.Index == 5) checkpoint = Saves.Encode(run);
        });
        Assert.Equal(Phase.Won, won.S.Phase);
        Assert.NotNull(checkpoint);
        var resumed = Pilot.Finish(Saves.Decode(checkpoint), Skill.Expert, new Study("expert"));
        Assert.Equal(Saves.Encode(won), Saves.Encode(resumed));
    }

    [Fact]
    public void ARedrawCannotConsumeTheChosenPairOrDependOnTheHiddenPile()
    {
        var game = new Run(9);
        var s = game.S;
        s.Hand = [new(4, Trait.Charged), new(4, Trait.Twin), new(1)];
        s.Pile = [new(10), new(2), new(3)];
        var action = new Decision(s.Rack, new Pick(0, 1), game.Preview(0, partner: 1), 0);
        Assert.Equal(2, Pilot.Discard(game, action));
        s.Pile.Reverse(1, 2);
        Assert.Equal(2, Pilot.Discard(game, action));
        Assert.True(game.Discard(2));
        Assert.Equal(-1, Pilot.Discard(game, action));
        Assert.Equal(action.Shot.Events, game.Fire(0, 1).Events);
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
    public void ExpertControlMatchesNormalPlayAndRestrictionsActuallyBind()
    {
        var sample = Pressure.Play(1, "expert", Difficulty.Redline);
        foreach (var trial in Enum.GetValues<ExpertTrial>())
        {
            var study = new Study("expert");
            study.Begin();
            var end = Pilot.Finish(new Run(1, Difficulty.Redline), Skill.Expert, study, (g, r) =>
            {
                var inventory = g.S.Rack.Board.Concat(g.S.Rack.Bench).OfType<Chip>().Select(c => c.Kind);
                if (trial is ExpertTrial.SkipVault or ExpertTrial.SkipStorage) Assert.DoesNotContain(Vault, inventory);
                if (trial == ExpertTrial.SkipStorage) Assert.DoesNotContain(Delay, inventory);
                if (trial == ExpertTrial.SkipFuse)
                {
                    Assert.DoesNotContain(Fuse, inventory);
                    Assert.DoesNotContain(r.Events, e => e.Part == Fuse);
                }
            }, trial: trial);
            if (trial == ExpertTrial.Full)
            {
                Assert.Equal(sample.Peak, end.S.Best);
                Assert.Equal(sample.Win, end.S.Phase == Phase.Won);
            }
            if (trial == ExpertTrial.Singles) Assert.Equal(0, end.S.Linked);
            Assert.True(end.S.Phase is Phase.Won or Phase.Lost);
        }
    }

    [Fact]
    public void LockedFollowUpCanSwitchInputsButCannotMoveALoadedPart()
    {
        var g = new Run(1);
        g.S.Rack.Board[10] = new(Vault, Hits: 1, Memory: 80);
        g.S.Used = 1;
        var answer = Tactics.Choose(g, Skill.Expert, trial: ExpertTrial.LockWiring);
        Assert.Equal(g.S.Rack.Board, answer.Rack.Board);
        Assert.Equal(g.S.Rack.Bench, answer.Rack.Bench);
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
