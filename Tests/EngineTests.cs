using Circuit;
using static Circuit.Part;

namespace Circuit.Tests;

public class EngineTests
{
    static Chip?[] Line(params Part[] parts)
    {
        var board = new Chip?[Engine.Slots];
        for (int i = 0; i < parts.Length; i++) board[i * 2] = new(parts[i]);
        return board;
    }

    [Theory]
    [InlineData(Bias, 5, 9)]
    [InlineData(Gain, 7, 14)]
    [InlineData(Lens, 9, 27)]
    [InlineData(Lens, 10, 11)]
    [InlineData(Gate, 4, 8)]
    [InlineData(Gate, 3, 4)]
    [InlineData(Rectifier, -6, 18)]
    [InlineData(Turbine, 6, 12)]
    [InlineData(Relay, 6, 8)]
    [InlineData(Tap, 3, 3)]
    public void Parts(Part part, int input, long output) =>
        Assert.Equal(output, Engine.Run(new(Line(part), new(input))).Score);

    [Fact]
    public void RoutingIsColumnMajorAndMergeChargesOnce()
    {
        var board = Line(Fork, Bias, Bus, Gain);
        board[3] = new(Relay, Cross: true);
        var r = Engine.Run(new(board, new(5)));
        Assert.Equal((9 + 15 + 6) * 2, r.Score);
        Assert.Equal(0, r.Energy);
        Assert.Equal(1, r.Outputs);
        Assert.Equal(new[] { 0, 2, 3, 4, 6 }, r.Events.Where(e => e.Kind == ActionKind.Hit).Select(e => e.Slot));
        Assert.Contains(r.Events, e => e.Kind == ActionKind.Merge && e.Before == 24 && e.After == 30);
        Assert.Equal(0, board[0]!.Hits);
    }

    [Fact]
    public void DryBusDoesNotMergeAndStillCrosses()
    {
        var board = Line(Fork, Tap, Bus);
        board[3] = new(Tap, true);
        board[4] = new(Bus, true);
        var r = Engine.Run(new(board, new(4), Energy: 2));
        Assert.Equal(2, r.Bypasses);
        Assert.Equal(8, r.Score);
        Assert.Equal(2, r.Outputs);
        Assert.All(r.Events.Where(e => e.Kind == ActionKind.Output), e => Assert.Equal(13, e.Slot));
    }

    [Fact]
    public void FirstLaneHasPriorityAndGenerationCanRestart()
    {
        var board = Line(Fork, Gain, Dynamo, Bias);
        board[3] = new(Gain);
        var r = Engine.Run(new(board, new(3), Energy: 4));
        Assert.Equal(6 - 2 + 4 + 3, r.Score);
        Assert.Equal(1, r.Bypasses);
        Assert.Equal(2, r.Energy);
    }

    [Fact]
    public void ReturnsNewStateAndThreadsItThroughShots()
    {
        var a = Engine.Run(new(Line(Coil, Delay, Vault), new(2)));
        var b = Engine.Run(new(a.Board, new(3)));
        Assert.Equal(5, a.Score);
        Assert.Equal(3 + 6 + 5 + 10, b.Score);
        Assert.Equal(5, a.Board[4]!.Memory);
        Assert.Equal(0, b.Board[4]!.Memory);
        Assert.Equal(2, b.Board[0]!.Hits);
    }

    [Fact]
    public void FreeEchoAndScoreOrder()
    {
        var r = Engine.Run(new(Line(Bias), new(2, Trait.Twin), Energy: 1, Plans: [Plan.Echo, Plan.Chorus, Plan.Ground]));
        Assert.Equal(2, r.Hits);
        Assert.Equal((10 + 2 + 20) * 3 / 2, r.Score);
        Assert.Equal(r.Score, r.Events.Sum(e => e.Points));
        Assert.Equal(0, r.Energy);
    }

    [Fact]
    public void BurnDoesNotRepeat()
    {
        var r = Engine.Run(new(Line(Fuse, Gain), new(4), Energy: 0, Plans: [Plan.Echo, Plan.Salvage]));
        Assert.Null(r.Board[0]);
        Assert.Equal(3, r.Cash);
        Assert.Equal(4 * 6 * 4, r.Score);
        Assert.Equal(2, r.Energy);
    }

    [Fact]
    public void AftershockAndTripwireOnlyRetriggerOnce()
    {
        var r = Engine.Run(new(Line(Gain, Tap, Tap), new(18), Plans: [Plan.Tripwire, Plan.Aftershock]));
        // The copy needs a part on the bottom track.
        Assert.Equal(2, r.Outputs);
        var b = Line(Gain, Tap, Tap);
        b[3] = b[5] = new(Tap);
        r = Engine.Run(new(b, new(18), Plans: [Plan.Tripwire, Plan.Aftershock]));
        Assert.Equal(3, r.Outputs);
        Assert.Equal(108, r.Score);
    }

    [Fact]
    public void HardStopsAndStableReplay()
    {
        var b = Enumerable.Repeat<Chip?>(new Chip(Fork), Engine.Slots).ToArray();
        Shot s = new(b, new(int.MaxValue, Trait.Twin), Energy: Engine.MaxEnergy,
            Plans: [Plan.Echo, Plan.Tripwire, Plan.Aftershock, Plan.Return]);
        var r = Engine.Run(s);
        Assert.True(r.Limited);
        Assert.True(r.Outputs <= Engine.MaxSignals);
        Assert.True(r.Hits <= Engine.MaxHits);
        Assert.Equal(r.Events.ToArray(), Engine.Run(s).Events.ToArray());
        Assert.True(r.Score <= Engine.Ceiling * Engine.MaxSignals);
    }

    [Fact]
    public void InvalidBoardsRejected()
    {
        Assert.Throws<ArgumentException>(() => Engine.Run(new([], new(1))));
        Assert.Throws<ArgumentException>(() => Engine.Run(new(Line(), new(1), Track: 3)));
        Assert.Throws<ArgumentException>(() => Engine.Run(new(Line((Part)500), new(1))));
        Assert.Throws<ArgumentException>(() => Engine.Run(new(Line(), new(1), Plans: [Plan.Echo, Plan.Echo])));
    }
}
