using Circuit;
using static Circuit.Part;

namespace Circuit.Tests;

public class ModEngineTests
{
    static Chip?[] Board(params (int Slot, Chip Chip)[] parts)
    {
        var board = new Chip?[Engine.Slots];
        foreach (var (slot, chip) in parts) board[slot] = chip;
        return board;
    }

    static PulseEvent Trigger(Result result, Mod mod) =>
        Assert.Single(result.Events, e => e.Kind == ActionKind.Mod && e.Mod == mod);

    static long[] Outputs(Result result) =>
        result.Events.Where(e => e.Kind == ActionKind.Output).Select(e => e.Before).ToArray();

    [Fact]
    public void InvalidModsFailBeforeExecution()
    {
        var shot = new Shot(Board(), new(4));
        Assert.Throws<ArgumentException>(() => Engine.Run(shot with { Mods = (Mod)256 }));
        Assert.Throws<ArgumentException>(() => Engine.Run(shot with { Mods = Mod.Recall | Mod.Reflow | Mod.Short }));
    }

    [Fact]
    public void SidebandCopiesFirstRelayResultOppositeTheCrossedOutputBeforeEcho()
    {
        var board = Board((1, new(Relay, Cross: true)));
        var result = Engine.Run(new(board, new(5, Trait.Twin), Plans: [Plan.Echo], Mods: Mod.Sideband));
        var trigger = Trigger(result, Mod.Sideband);
        Assert.Equal((1, 15L, 15L, 6), (trigger.Slot, trigger.Before, trigger.After, trigger.Energy));
        Assert.Equal(new long[] { 5, 45, 15 }, Outputs(result));
        Assert.Contains(result.Events, e => e.Kind == ActionKind.Travel && e.From == 1 && e.Slot == 3 &&
            e.Generation == 2 && e.After == 15);
        Assert.Equal(65, result.Score);
    }

    [Fact]
    public void SidebandTestsTheIncomingCopyBeforeCrossover()
    {
        var board = Board((0, new(Relay, Cross: true)), (3, new(Relay)));
        var result = Engine.Run(new(board, new(4), Cores: Core.Crossover, Mods: Mod.Sideband));
        Assert.Equal(3, Trigger(result, Mod.Sideband).Slot);
        Assert.Equal(new long[] { 33, 33 }, Outputs(result));
    }

    [Theory]
    [InlineData(0, 0, 2, 0)]
    [InlineData(1, 0, 1, 14)]
    [InlineData(2, 1, 1, 14)]
    [InlineData(3, 0, 1, 28)]
    public void CompressorPaysOnlyOnAnAffordableMerge(int energy, int left, int outputs, int merged)
    {
        var r = Engine.Run(new(Board((0, new(Bus))), new(4, Trait.Twin), Energy: energy, Mods: Mod.Compressor));
        Assert.Equal(left, r.Energy);
        Assert.Equal(outputs, r.Outputs);
        if (merged > 0) Assert.Equal(merged, Outputs(r).Single());
        if (energy < 3) Assert.DoesNotContain(r.Events, e => e.Kind == ActionKind.Mod);
        else
        {
            var trigger = Trigger(r, Mod.Compressor);
            Assert.Equal((14L, 28L, 0), (trigger.Before, trigger.After, trigger.Energy));
            Assert.Equal(28, r.Events.Single(e => e.Kind == ActionKind.Hit).Before);
        }
    }

    [Fact]
    public void CompressorSkipsSingleInputsAndOnlyDoublesOneMerge()
    {
        var board = Board((0, new(Bus)), (2, new(Fork)), (4, new(Bus)), (6, new(Fork)), (8, new(Bus)));
        var result = Engine.Run(new(board, new(4), Energy: 12, Mods: Mod.Compressor));
        Assert.Equal(4, Trigger(result, Mod.Compressor).Slot);
        Assert.Equal(3, result.Energy);
        Assert.Equal(42, Outputs(result).Single()); // (4 + 2 + 6) × 2, then 24 + 12 + 6.
    }

    [Theory]
    [InlineData(Delay, 0, -2)]
    [InlineData(Vault, 1, -9)]
    public void RecallCopiesSignedMemoryOnlyOnceToA(Part kind, int hits, int expected)
    {
        var board = Board((1, new(kind, Hits: hits, Memory: -7)), (3, new(Delay, Memory: 9)));
        var result = Engine.Run(new(board, new(5), Track: 1, Plans: [Plan.Polarity], Mods: Mod.Recall));
        var trigger = Trigger(result, Mod.Recall);
        Assert.Equal((1, (long)expected, -7L), (trigger.Slot, trigger.Before, trigger.After));
        Assert.Contains(result.Events, e => e.Kind == ActionKind.Travel && e.From == 1 && e.Slot == 2 &&
            e.Generation == 1 && e.After == -7);
        Assert.Equal(14 + expected + 9, result.Score);
        Assert.Equal(-7, board[1]!.Memory);
    }

    [Fact]
    public void RecallIgnoresLaneAAndStorageButCanReleaseOnAFreeRepeat()
    {
        var board = Board((0, new(Delay, Memory: 8)), (1, new(Vault)));
        var shot = new Shot(board, new(3, Trait.Twin), Mods: Mod.Recall);
        Assert.DoesNotContain(Engine.Run(shot).Events, e => e.Kind == ActionKind.Mod);
        var echo = Engine.Run(shot with { Track = 1, Cell = new(3), Plans = [Plan.Echo] });
        Assert.Equal(3, Trigger(echo, Mod.Recall).After);
        Assert.Equal(new long[] { 3, 9 }, Outputs(echo));
    }

    [Fact]
    public void ShortStacksAfterEchoWithoutRepayingOrAddingLiveAgain()
    {
        var result = Engine.Run(new(Board((0, new(Gain))), new(4, Trait.Live), Energy: 2,
            Plans: [Plan.Echo], Mods: Mod.Short));
        var trigger = Trigger(result, Mod.Short);
        Assert.Equal((20L, 20L, 0), (trigger.Before, trigger.After, trigger.Energy));
        Assert.Equal(new long[] { 10, 20, 40 }, result.Events.Where(e => e.Kind == ActionKind.Hit).Select(e => e.After));
        Assert.Equal(60, result.Score);
    }

    [Fact]
    public void ShortChecksPaymentBeforeRefundAndFiresOnlyOnce()
    {
        var board = Board((1, new(Relay)), (3, new(Relay)));
        var result = Engine.Run(new(board, new(2, Trait.Twin), Energy: 1, Plans: [Plan.Return], Mods: Mod.Short));
        Assert.Equal(1, Trigger(result, Mod.Short).Slot);
        Assert.Equal(1, result.Energy);
        Assert.Equal(3, result.Hits);
        Assert.Equal(new long[] { 2, 54 }, Outputs(result));
    }

    [Fact]
    public void ShortNeverRepeatsAFreeHitOrASurchargedFuse()
    {
        var shot = new Shot(Board((0, new(Fuse))), new(3), Energy: 2, Load: TestLoad.Friction,
            HotSlot: 0, Mods: Mod.Short);
        var burned = Engine.Run(shot);
        Assert.Equal(1, burned.Hits);
        Assert.Equal(0, burned.Energy);
        Assert.Null(burned.Board[0]);
        var free = Engine.Run(new(Board((0, new(Dynamo))), new(4), Energy: 0, Mods: Mod.Short));
        Assert.Equal(1, free.Hits);
        Assert.Equal(3, free.Energy);
        var hot = Engine.Run(shot with { Board = Board((0, new(Dynamo))) });
        Assert.Equal(2, hot.Hits);
        Assert.Equal(6, hot.Energy);
    }

    [Fact]
    public void ReflowRestoresOnlyTheFirstBurnAfterAllArrivalsAndSalvage()
    {
        var board = Board((1, new(Fuse, Cross: true)), (2, new(Fuse)));
        var shot = new Shot(board, new(8, Trait.Twin),
            Plans: [Plan.Salvage], Mods: Mod.Reflow);
        var result = Engine.Run(shot);
        Assert.Equal(2, result.Hits);
        Assert.Equal(2, result.Events.Count(e => e.Kind == ActionKind.Burn));
        Assert.Equal(6, result.Cash);
        Assert.Equal(new long[] { 48, 48 }, Outputs(result));
        Assert.Equal(1, Trigger(result, Mod.Reflow).Slot);
        Assert.Equal(new Chip(Fuse, Cross: true, Hits: 1), result.Board[1]);
        Assert.Null(result.Board[2]);
        Assert.Equal(0, board[1]!.Hits);
        Assert.NotNull(board[2]);
        Assert.Null(Engine.Run(shot with { Partner = new(8, Trait.Twin) }).Board[1]);
    }

    [Theory]
    [InlineData(2, 13)]
    [InlineData(-15, -4)]
    public void InverterNegatesEitherSignOnceAfterLiveAndCrossover(int input, int expected)
    {
        var board = Board((0, new(Bias, Cross: true)), (3, new(Bias, Cross: true)));
        var r = Engine.Run(new(board, new(input, Trait.Live), Cores: Core.Crossover, Mods: Mod.Inverter));
        var trigger = Trigger(r, Mod.Inverter);
        Assert.Equal((0, (long)expected, -(long)expected), (trigger.Slot, trigger.Before, trigger.After));
        Assert.Equal(6 - expected, Outputs(r).Single());
    }

    [Fact]
    public void BypassedOverclockDoesNotSpendInverterAndStillRoutesAcross()
    {
        var board = Board((0, new(Part.Dice, Cross: true)), (3, new(Bias, Cross: true)));
        var r = Engine.Run(new(board, new(3), Energy: 4, Mods: Mod.Inverter | Mod.Overclock));
        Assert.Equal(1, r.Bypasses);
        Assert.Equal(3, r.Energy);
        Assert.Equal(3, Trigger(r, Mod.Inverter).Slot);
        Assert.DoesNotContain(r.Events, e => e.Mod == Mod.Overclock);
        Assert.Equal(-7, Outputs(r).Single());
    }

    [Fact]
    public void ResonanceWaivesMixedFeeAndCopiesFirstWorkingGateOppositeItsOutput()
    {
        var board = Board((0, new(Gate, Cross: true)), (3, new(Gate)));
        var shot = new Shot(board, new(6), Energy: 2, Partner: new(-6, Trait.Inverse), Mods: Mod.Resonance);
        Assert.Throws<ArgumentException>(() => Engine.Run(shot with { Mods = Mod.None }));
        var result = Engine.Run(shot);
        var events = result.Events.Where(e => e.Kind == ActionKind.Mod).ToArray();
        Assert.Equal(new[] { (-2, 3L, 0L, 2), (0, 24L, 24L, 1) },
            events.Select(e => (e.Slot, e.Before, e.After, e.Energy)));
        Assert.All(events, e => Assert.Equal(Mod.Resonance, e.Mod));
        Assert.Equal(new long[] { 24, 48 }, Outputs(result));
        var coupled = Engine.Run(shot with { Cores = Core.Coupler });
        Assert.Equal(0, Trigger(coupled, Mod.Resonance).Slot);
        Assert.Equal(Outputs(result), Outputs(coupled));
    }

    [Fact]
    public void ResonanceRequiresEqualMagnitudeAndAPoweredGateToCopy()
    {
        var shot = new Shot(Board((0, new(Gate))), new(4, Trait.Gold), Partner: new(5, Trait.Gold), Mods: Mod.Resonance);
        Assert.Equal(1, Engine.Run(shot).Outputs);
        shot = shot with { Partner = new(4, Trait.Gold) };
        Assert.Equal(2, Engine.Run(shot).Outputs);
        Assert.Equal(1, Engine.Run(shot with { Energy = 0 }).Outputs);
    }

    [Fact]
    public void ResonanceFeedsSidebandAndSwitchbackSettlesTheNewOutputs()
    {
        var board = Board((0, new(Gate)), (3, new(Relay)));
        var r = Engine.Run(new(board, new(3), Partner: new(3), Load: TestLoad.Switchback,
            Mods: Mod.Resonance | Mod.Sideband));
        Assert.Equal(new long[] { 12, 36, 36 }, Outputs(r));
        Assert.Equal(new[] { Mod.Resonance, Mod.Sideband },
            r.Events.Where(e => e.Kind == ActionKind.Mod).Select(e => e.Mod));
        Assert.Equal(56, r.Score);
        Assert.Equal(r.Score, r.Events.Sum(e => e.Points));
    }

    [Fact]
    public void OverclockChangesOnlyPoweredCrossedJitterAndIncludesFreeHits()
    {
        var shot = new Shot(Board((0, new(Part.Dice, Cross: true))), new(3), Energy: 5,
            Plans: [Plan.Echo], Mods: Mod.Overclock);
        var bypass = Engine.Run(shot with { Energy = 4 });
        Assert.Equal(1, bypass.Bypasses);
        Assert.Equal(4, bypass.Energy);
        Assert.DoesNotContain(bypass.Events, e => e.Kind == ActionKind.Mod);
        for (uint seed = 0; seed < 8; seed++)
        {
            var r = Engine.Run(shot with { Seed = seed });
            Assert.Equal(0, r.Energy);
            Assert.Equal(48, Outputs(r).Single());
            Assert.Equal(2, r.Events.Count(e => e.Kind == ActionKind.Mod && e.Mod == Mod.Overclock));
            var straight = shot with { Seed = seed, Board = Board((0, new(Part.Dice))) };
            Assert.Equal(Engine.Run(straight with { Mods = Mod.None }).Events.ToArray(),
                Engine.Run(straight).Events.ToArray());
        }
    }

    [Fact]
    public void ReturnedFuseCannotBurnAgainFromALaterArrivalInTheSameShot()
    {
        // A runs first, so Fork's 4 reaches the Fuse before Twin's 8.
        var shot = new Shot(Board((0, new(Fork)), (3, new(Fuse))), new(8, Trait.Twin),
            Plans: [Plan.Salvage], Mods: Mod.Reflow);
        var r = Engine.Run(shot);
        Assert.Equal(3, r.Cash);
        Assert.Single(r.Events, e => e.Kind == ActionKind.Burn);
        Assert.Equal(1, r.Board[3]!.Hits);
        Assert.Equal(new long[] { 8, 24, 8 }, Outputs(r));
    }

    [Fact]
    public void AllKitPairsRespectBudgetsAndEventTotalsUnderEveryLoad()
    {
        foreach (var a in Kits.All.Keys)
        foreach (var b in Kits.All.Keys.Where(m => m > a))
        foreach (var load in Enum.GetValues<TestLoad>())
        {
            var board = Board((0, new(Gate)), (1, new(Relay)), (2, new(Bus)),
                (4, new(Part.Dice, Cross: true)), (7, new(Delay, Hits: 1, Memory: -9)),
                (8, new(Rectifier)), (9, new(Coil)), (10, new(Fuse)), (11, new(Fuse)));
            var shot = new Shot(board, new(8, Trait.Twin), Energy: 12, Mods: a | b,
                Load: load, Plans: Enum.GetValues<Plan>(), Partner: a == Mod.Reflow || b == Mod.Reflow ? null : new Cell(8));
            var r = Engine.Run(shot);
            Assert.InRange(r.Hits, 0, Engine.MaxHits);
            Assert.InRange(r.Outputs, 1, Engine.MaxSignals);
            Assert.Equal(r.Score, r.Events.Sum(e => e.Points));
            Assert.All(r.Events, e => Assert.InRange(e.Energy, 0, Engine.MaxEnergy));
            Assert.All(r.Events.Where(e => e.Kind == ActionKind.Mod), e => Assert.True(e.Mod == a || e.Mod == b));
            Assert.Equal(r.Events.ToArray(), Engine.Run(shot).Events.ToArray());
        }
    }

    [Fact]
    public void ModCopiesRespectSignalHitAndNumericLimitsAndReplayExactly()
    {
        var board = Enumerable.Repeat<Chip?>(new Chip(Fork), Engine.Slots).ToArray();
        board[0] = new(Gate);
        board[4] = board[5] = new(Dynamo);
        board[8] = board[9] = board[10] = board[11] = new(Tap);
        var shot = new Shot(board, new(int.MaxValue, Trait.Twin), Energy: Engine.MaxEnergy,
            Partner: new(int.MaxValue, Trait.Twin), Mods: Mod.Resonance | Mod.Short,
            Plans: [Plan.Echo, Plan.Tripwire, Plan.Aftershock, Plan.Return]);
        var r = Engine.Run(shot);
        Assert.True(r.Limited);
        Assert.Equal(Engine.MaxSignals, r.Outputs);
        Assert.Equal(Engine.MaxHits, r.Hits);
        Assert.Equal(0, Trigger(r, Mod.Resonance).Slot);
        Assert.All(Outputs(r), v => Assert.InRange(v, -Engine.Ceiling, Engine.Ceiling));
        Assert.Equal(r.Score, r.Events.Sum(e => e.Points));
        Assert.Equal(r.Events.ToArray(), Engine.Run(shot).Events.ToArray());
    }
}
