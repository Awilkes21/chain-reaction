using Circuit;
using static Circuit.Part;

namespace Circuit.Tests;

public class HardwireEngineTests
{
    static Chip?[] Board(params (int Slot, Chip Chip)[] parts)
    {
        var board = new Chip?[Engine.Slots];
        foreach (var (slot, chip) in parts) board[slot] = chip;
        return board;
    }

    static PulseEvent Trigger(Result r, Core core) =>
        Assert.Single(r.Events, e => e.Kind == ActionKind.Core && e.Module == core);

    static long[] Outputs(Result r) =>
        r.Events.Where(e => e.Kind == ActionKind.Output).Select(e => e.Before).ToArray();

    [Fact]
    public void AlternateCannotStackWithItsOriginal()
    {
        foreach (var original in Enum.GetValues<Core>().Where(c => (c & CoreInfo.Standard) != 0))
        {
            var shot = new Shot(Board(), new(4), Cores: original | original.Alternate());
            Assert.Throws<ArgumentException>(() => Engine.Run(shot));
        }
    }

    [Theory]
    [InlineData(-6, 1)]
    [InlineData(-5, 2)]
    [InlineData(-1, 2)]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(5, 2)]
    [InlineData(6, 1)]
    public void TandemRequiresOneSmallNonzeroCell(int value, int count)
    {
        var shot = new Shot(Board(), new(value), Plans: [Plan.Flywheel], Cores: Core.Tandem);
        var r = Engine.Run(shot);
        Assert.Equal(count, r.Outputs);
        Assert.All(Outputs(r), output => Assert.Equal(value, output));
        Assert.Equal(count == 2 ? HeldCell.Lead : HeldCell.None, r.Kept);
        var linked = Engine.Run(shot with { Partner = new(value) });
        Assert.Equal(1, linked.Outputs);
        Assert.DoesNotContain(linked.Events, e => e.Module == Core.Tandem);
    }

    [Fact]
    public void TandemSendsTheCopyAfterTheOriginalOnBAndStillLaunchesTwinOnA()
    {
        var r = Engine.Run(new(Board((1, new(Relay))), new(5, Trait.Twin), Track: 1, Cores: Core.Tandem));
        var trigger = Trigger(r, Core.Tandem);
        Assert.Equal((-1, 5L, 5L, 1), (trigger.Slot, trigger.Before, trigger.After, trigger.Generation));
        Assert.Equal(new[] { (0, 1), (1, 0), (1, 1) },
            r.Events.Where(e => e.Kind == ActionKind.Travel && e.Slot < 2).Select(e => (e.Slot, e.Generation)));
        Assert.Equal(new long[] { 5, 7, 15 }, Outputs(r));
        Assert.Equal(5, r.Energy);
    }

    [Fact]
    public void LatchKeepsTheLeadAndChargesTheNormalLinkFee()
    {
        var shot = new Shot(Board(), new(4), Partner: new(-4, Trait.Inverse), Cores: Core.Latch);
        var r = Engine.Run(shot);
        Assert.Equal(4, r.Energy);
        Assert.Equal(HeldCell.Lead, r.Kept);
        Assert.Equal(4, Trigger(r, Core.Latch).After);
        var keep = Assert.Single(r.Events, e => e.Kind == ActionKind.Keep);
        Assert.Equal(Core.Latch, keep.Module);
        Assert.Null(keep.Plan);
        Assert.Equal(shot.Cell, keep.Cell);
        Assert.Throws<ArgumentException>(() => Engine.Run(shot with { Energy = 2 }));
        Assert.Equal(0, Engine.Run(shot with { Energy = 0, Mods = Mod.Resonance }).Energy);
        Assert.Equal(HeldCell.None, Engine.Run(shot with { Partner = null }).Kept);
    }

    [Fact]
    public void ReturnPathOnlyOverridesLatchWhenACopyActuallyRefundsEnergy()
    {
        var shot = new Shot(Board((1, new(Bias))), new(3), Partner: new(3, Trait.Twin),
            Plans: [Plan.Return], Cores: Core.Latch);
        var r = Engine.Run(shot);
        Assert.Equal(HeldCell.Partner, r.Kept);
        var keep = Assert.Single(r.Events, e => e.Kind == ActionKind.Keep);
        Assert.Equal(Plan.Return, keep.Plan);
        Assert.Equal(shot.Partner, keep.Cell);
        Assert.DoesNotContain(r.Events, e => e.Module == Core.Latch);
        Assert.Equal(HeldCell.Lead, Engine.Run(shot with { Energy = 3 }).Kept);
    }

    [Fact]
    public void PolarizerUsesTheCombinedLeadSignBeforeTwinCopies()
    {
        var shot = new Shot(Board(), new(-4, Trait.Inverse), Partner: new(4, Trait.Twin), Cores: Core.Polarizer);
        var r = Engine.Run(shot);
        var trigger = Trigger(r, Core.Polarizer);
        Assert.Equal((-8L, 24L, 4), (trigger.Before, trigger.After, trigger.Energy));
        Assert.Equal(new long[] { 24, 24 }, Outputs(r));
        Assert.Equal(48, r.Score);
        var reverse = Engine.Run(shot with { Cell = shot.Partner!.Value, Partner = shot.Cell });
        Assert.Equal(new long[] { 8, 8 }, Outputs(reverse));
        Assert.DoesNotContain(reverse.Events, e => e.Kind == ActionKind.Core);
    }

    [Fact]
    public void PolarizerConvertsNegativeValuesRegardlessOfTraitAndClampsAtLaunch()
    {
        var shot = new Shot(Board(), new(-5), Cores: Core.Polarizer);
        Assert.Equal(15, Outputs(Engine.Run(shot)).Single());
        var large = Engine.Run(shot with { Cell = new(int.MinValue, Trait.Inverse) });
        Assert.True(large.Limited);
        Assert.Equal(Engine.Ceiling, Trigger(large, Core.Polarizer).After);
        Assert.Equal(Engine.Ceiling, Outputs(large).Single());
    }

    [Fact]
    public void BridgeSkipsBypassesAndSendsAnInvertedHalfStraightFromB()
    {
        var board = Board((0, new(Part.Dice, Cross: true)), (3, new(Bias, Cross: true)));
        var r = Engine.Run(new(board, new(3), Energy: 4, Cores: Core.Bridge, Mods: Mod.Overclock | Mod.Inverter));
        Assert.Equal(1, r.Bypasses);
        var trigger = Trigger(r, Core.Bridge);
        Assert.Equal((3, -7L, -3L, 1), (trigger.Slot, trigger.Before, trigger.After, trigger.Generation));
        Assert.Equal(new long[] { -7, -3 }, Outputs(r));
        Assert.Contains(r.Events, e => e.Kind == ActionKind.Travel && e.From == 3 && e.Slot == 5 && e.Generation == 1);
    }

    [Fact]
    public void BridgeSharesForkRoundingAndCannotRetriggerOnEchoOrTheNextCrossing()
    {
        var board = Board((0, new(Bias, Cross: true)), (3, new(Bias, Cross: true)));
        var r = Engine.Run(new(board, new(-3), Plans: [Plan.Echo], Cores: Core.Bridge));
        Assert.Equal(1, Trigger(r, Core.Bridge).After);
        Assert.Equal(new long[] { 1, 9 }, Outputs(r));
    }

    [Fact]
    public void BridgeBranchesBeforeTripwireAndBothFeedRelay()
    {
        var board = Board((0, new(Bias, Cross: true)), (2, new(Relay)));
        var r = Engine.Run(new(board, new(36), Plans: [Plan.Tripwire], Cores: Core.Bridge));
        var copies = r.Events.Where(e => e.Kind == ActionKind.Copy).ToArray();
        Assert.Equal(2, copies.Length);
        Assert.Equal(Core.Bridge, copies[0].Module);
        Assert.Equal(Plan.Tripwire, copies[1].Plan);
        Assert.Equal(new long[] { 60, 120, 40 }, Outputs(r));
    }

    [Fact]
    public void ExciterSkipsADryDynamoAndOnlyChangesTheFirstPoweredHit()
    {
        var board = Board((0, new(Dynamo)), (2, new(Dynamo)), (4, new(Dynamo)));
        var r = Engine.Run(new(board, new(9), Energy: 0, Load: TestLoad.Friction, HotSlot: 0,
            Plans: [Plan.Echo], Cores: Core.Exciter));
        Assert.Equal(1, r.Bypasses);
        var trigger = Trigger(r, Core.Exciter);
        Assert.Equal((2, 0L, 6L, 6), (trigger.Slot, trigger.Before, trigger.After, trigger.Energy));
        Assert.Equal(new long[] { 9, 7, 5 }, r.Events.Where(e => e.Kind == ActionKind.Hit).Select(e => e.After));
        Assert.Equal(12, r.Energy);
        Assert.Equal(0, board[2]!.Hits);
    }

    [Fact]
    public void ExciterRespectsTheEnergyCapAndStillPreservesTheSignal()
    {
        var r = Engine.Run(new(Board((0, new(Dynamo))), new(8), Energy: 23, Cores: Core.Exciter));
        Assert.Equal(Engine.MaxEnergy, r.Energy);
        Assert.Equal(Engine.MaxEnergy, Trigger(r, Core.Exciter).After);
        Assert.Equal(8, Outputs(r).Single());
    }

    [Fact]
    public void CascadeDoublesOnlyTheFirstRepeatedSocketBeforeLive()
    {
        var board = Board((0, new(Bias, Hits: 1)), (2, new(Bias)));
        var shot = new Shot(board, new(4, Trait.Live), Cores: Core.Tandem | Core.Cascade);
        var r = Engine.Run(shot);
        Assert.Equal(new[] { (0, 8L, 16L) }, r.Events
            .Where(e => e.Kind == ActionKind.Core && e.Module == Core.Cascade)
            .Select(e => (e.Slot, e.Before, e.After)));
        Assert.Equal(new long[] { 16, 24 }, Outputs(r));
        var dry = Engine.Run(shot with { Energy = 1, Load = TestLoad.Friction, HotSlot = 0 });
        Assert.Equal(1, dry.Hits);
        Assert.DoesNotContain(dry.Events, e => e.Module == Core.Cascade);
    }

    [Fact]
    public void CascadeCountsEchoButLeavesTheThirdShortHitAlone()
    {
        var r = Engine.Run(new(Board((0, new(Gain))), new(4), Energy: 2, Cores: Core.Cascade,
            Plans: [Plan.Echo, Plan.Ramp], Mods: Mod.Short));
        Assert.Equal(32, Trigger(r, Core.Cascade).After);
        Assert.Equal(new long[] { 8, 33, 68 }, r.Events.Where(e => e.Kind == ActionKind.Hit).Select(e => e.After));
        Assert.Equal(0, r.Energy);
    }

    [Fact]
    public void TandemAndBridgeShareTheSignalBudgetWithForksAndBlueprints()
    {
        var board = Enumerable.Repeat<Chip?>(new Chip(Fork), Engine.Slots).ToArray();
        board[0] = new(Part.Dice, Cross: true);
        board[4] = board[5] = new(Dynamo);
        var shot = new Shot(board, new(4, Trait.Twin), Energy: Engine.MaxEnergy,
            Cores: Core.Tandem | Core.Bridge, Mods: Mod.Overclock,
            Plans: [Plan.Echo, Plan.Tripwire, Plan.Aftershock, Plan.Return]);
        var r = Engine.Run(shot);
        Assert.True(r.Limited);
        Assert.Equal(Engine.MaxSignals, r.Outputs);
        Assert.InRange(r.Hits, 1, Engine.MaxHits);
        Assert.Equal(r.Score, r.Events.Sum(e => e.Points));
        Assert.Equal(r.Events.ToArray(), Engine.Run(shot).Events.ToArray());
    }
}
