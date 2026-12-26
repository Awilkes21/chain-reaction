using Circuit;
using static Circuit.Part;

namespace Circuit.Tests;

public class CellEngineTests
{
    static Chip?[] Line(params Part[] parts)
    {
        var board = new Chip?[Engine.Slots];
        for (int i = 0; i < parts.Length; i++) board[2 * i] = new(parts[i]);
        return board;
    }

    static PulseEvent Trigger(Result r, Etch etch) =>
        Assert.Single(r.Events, e => e.Kind == ActionKind.Etch && e.Etch == etch);

    static long[] Outputs(Result r) =>
        r.Events.Where(e => e.Kind == ActionKind.Output).Select(e => e.Before).ToArray();

    [Fact]
    public void RejectInvalidMarksOnEitherCellWithoutRestrictingSignalValues()
    {
        var bad = new Cell[]
        {
            new(3, (Trait)99), new(3, Etch: (Etch)99), new(3, Bond: (Trait)99),
            new(3, Trait.Gold, Etch.Surge, Trait.Live), new(1, Bond: Trait.Live)
        };
        foreach (var cell in bad)
        {
            Assert.Throws<ArgumentException>(() => Engine.Run(new(Line(), cell)));
            Assert.Throws<ArgumentException>(() => Engine.Run(new(Line(), new(cell.Value), Partner: cell)));
        }
        var huge = Engine.Run(new(Line(), new(int.MinValue, Etch: Etch.Drain)));
        Assert.True(huge.Limited);
        Assert.Equal(-Engine.Ceiling, Outputs(huge).Single());
    }

    [Fact]
    public void FusionIsASingleCellThatPaysAfterChargeAndUsesItsBond()
    {
        var cell = new Cell(4, Trait.Live, Bond: Trait.Charged);
        var shot = new Shot(Line(Bias), cell, Energy: 0, Cores: Core.Coupler, Mods: Mod.Resonance);
        var r = Engine.Run(shot);
        var ignition = Assert.Single(r.Events, e => e.Kind == ActionKind.Fusion);
        Assert.Equal((3L, 1L, 1), (ignition.Before, ignition.After, ignition.Energy));
        Assert.Equal(cell, ignition.Cell);
        Assert.DoesNotContain(r.Events, e => e.Kind == ActionKind.Link);
        Assert.Equal(10, Outputs(r).Single());
        Assert.Equal(0, r.Energy);
        Assert.Throws<ArgumentException>(() => Engine.Run(shot with { Partner = new(4) }));
        Assert.Throws<ArgumentException>(() => Engine.Run(shot with { Cell = new(4), Partner = cell }));
        Assert.Throws<ArgumentException>(() => Engine.Run(shot with { Cell = new(4, Bond: Trait.Live), Energy = 1 }));
    }

    [Fact]
    public void FusedTraitsStackAndRemainEligibleForSingleCellBenefits()
    {
        var shot = new Shot(Line(), new(5, Trait.Gold, Bond: Trait.Gold), Energy: 3,
            Plans: [Plan.Flywheel], Cores: Core.ThinFilm, DeckSize: 8);
        var gold = Engine.Run(shot);
        Assert.Equal(4, gold.Cash);
        Assert.Equal(3, gold.Energy);
        Assert.Equal(HeldCell.Lead, gold.Kept);
        var twins = Engine.Run(shot with { Cell = new(5, Trait.Twin, Bond: Trait.Twin), Cores = Core.Tandem });
        Assert.Equal(4, twins.Outputs);
        Assert.Equal(1, twins.Energy);
        Assert.Equal(20, twins.Score);
    }

    [Fact]
    public void FusedLiveFlowsThroughTheSignalAndCanBeDischarged()
    {
        var r = Engine.Run(new(Line(Bias, Fuse, Bias), new(4, Trait.Live, Bond: Trait.Live)));
        Assert.Equal(new long[] { 12, 36, 40 }, r.Events.Where(e => e.Kind == ActionKind.Hit).Select(e => e.After));
        Assert.NotNull(r.Board[2]);
        Assert.Equal(3, r.Energy);
    }

    [Fact]
    public void JumperPaysOneOnAdjacentMagnitudesInEitherOrderAndRespectsCoupler()
    {
        var shot = new Shot(Line(), new(4), Energy: 1, Partner: new(-5, Trait.Inverse, Etch.Jumper));
        var r = Engine.Run(shot);
        var fee = Trigger(r, Etch.Jumper);
        Assert.Equal((1L, 0L, 0), (fee.Before, fee.After, fee.Energy));
        Assert.Equal(9, Outputs(r).Single());
        var reversed = Engine.Run(shot with { Cell = shot.Partner!.Value, Partner = shot.Cell });
        Assert.Equal(-9, Outputs(reversed).Single());
        Assert.Equal(0, reversed.Energy);
        Assert.Throws<ArgumentException>(() => Engine.Run(shot with { Energy = 0 }));
        var free = Engine.Run(shot with { Cores = Core.Coupler });
        Assert.Equal(1, free.Energy);
        Assert.Equal(1, Trigger(free, Etch.Jumper).After);
        Assert.Contains(free.Events, e => e.Module == Core.Coupler && e.Before == 1 && e.After == 0);
    }

    [Fact]
    public void NormalLinkRulesTakePrecedenceOverAnUnusedJumper()
    {
        var shot = new Shot(Line(), new(4, Trait.Gold, Etch.Jumper), Partner: new(5, Trait.Gold));
        var sameTrait = Engine.Run(shot);
        Assert.Equal(7, sameTrait.Energy);
        Assert.DoesNotContain(sameTrait.Events, e => e.Kind == ActionKind.Etch);
        var mixed = Engine.Run(shot with { Partner = new(4) });
        Assert.Equal(4, mixed.Energy);
        Assert.DoesNotContain(mixed.Events, e => e.Kind == ActionKind.Etch);
    }

    [Fact]
    public void GhostOnPartnerPowersRelayAndReturnWithoutAnExtraSignal()
    {
        var r = Engine.Run(new(Line(Relay), new(3), Partner: new(3, Etch: Etch.Ghost), Energy: 1,
            Plans: [Plan.Return], Cores: Core.Latch));
        Assert.Equal(1, Trigger(r, Etch.Ghost).Generation);
        Assert.Equal(18, Outputs(r).Single());
        Assert.Equal(HeldCell.Partner, r.Kept);
        Assert.Equal(1, r.Energy);
    }

    [Fact]
    public void GhostAndTwinLaunchAtGenerationOneAndOnlyNewBranchesAdvance()
    {
        var r = Engine.Run(new(Line(Relay), new(4, Trait.Twin, Etch.Ghost), Mods: Mod.Sideband));
        Assert.Equal(new[] { 1, 1 }, r.Events.Where(e => e.Kind == ActionKind.Travel && e.Slot < 2)
            .Select(e => e.Generation));
        var branch = Assert.Single(r.Events, e => e.Kind == ActionKind.Copy);
        Assert.Equal(2, branch.Generation);
        Assert.Equal(Mod.Sideband, branch.Mod);
        Assert.Equal(new long[] { 12, 12, 4 }, Outputs(r));
    }

    [Fact]
    public void DrainUsesThePaidLinkedValueOnceThenPermitsNewGeneration()
    {
        var r = Engine.Run(new(Line(Gain, Dynamo, Gain), new(-4, Trait.Inverse, Etch.Drain),
            Partner: new(4, Trait.Charged, Etch.Drain), Energy: 2, Cores: Core.Polarizer));
        Assert.Equal(2, r.Events.Single(e => e.Kind == ActionKind.Link).Energy);
        var drain = Trigger(r, Etch.Drain);
        Assert.Equal((24L, 72L, 0), (drain.Before, drain.After, drain.Energy));
        Assert.Equal(1, r.Bypasses);
        Assert.Equal(140, Outputs(r).Single());
        Assert.Equal(1, r.Energy);
    }

    [Fact]
    public void DrainDischargesThinFilmAndChargeBeforeCopiesLaunch()
    {
        var shot = new Shot(Line(), new(-5, Trait.Charged, Etch.Drain), Energy: 0,
            DeckSize: 6, Cores: Core.ThinFilm);
        var r = Engine.Run(shot);
        Assert.Equal(7, r.Events.Single(e => e.Module == Core.ThinFilm).Energy);
        Assert.Equal(0, r.Energy);
        Assert.Equal(-15, Outputs(r).Single());
        var twins = Engine.Run(shot with { Cell = new(4, Trait.Twin, Etch.Drain) });
        Assert.Equal(new long[] { 12, 12 }, Outputs(twins));
    }

    [Fact]
    public void BufferFollowsThePaidHitWithoutBoostingThatTurbine()
    {
        var shot = new Shot(Line(Turbine, Gain), new(3, Etch: Etch.Buffer), Energy: 3,
            Partner: new(3, Etch: Etch.Buffer));
        var r = Engine.Run(shot);
        var refund = Trigger(r, Etch.Buffer);
        Assert.Equal((0, 1L, 3L), (refund.Slot, refund.Before, refund.After));
        Assert.Equal(new long[] { 6, 12 }, r.Events.Where(e => e.Kind == ActionKind.Hit).Select(e => e.After));
        Assert.Equal(1, r.Energy);
        var capped = Engine.Run(shot with { Board = Line(Bias), Energy = Engine.MaxEnergy });
        Assert.Equal(Engine.MaxEnergy, capped.Energy);
    }

    [Fact]
    public void BufferAndSurgeWaitThroughBypassAndFreeGeneration()
    {
        var r = Engine.Run(new(Line(Gain, Dynamo, Bias), new(4, Etch: Etch.Surge),
            Partner: new(4, Etch: Etch.Buffer), Energy: 0));
        Assert.Equal(1, r.Bypasses);
        Assert.Equal(4, Trigger(r, Etch.Buffer).Slot);
        Assert.Equal(4, Trigger(r, Etch.Surge).Slot);
        Assert.Equal(4, r.Energy);
        Assert.Equal(14, Outputs(r).Single());
    }

    [Fact]
    public void BufferPreservesDeadShortAndSurgeStacksAfterEchoAndShort()
    {
        var shot = new Shot(Line(Gain), new(2, Trait.Live, Etch.Buffer), Energy: 2,
            Partner: new(2, Trait.Live, Etch.Surge), Plans: [Plan.Echo], Mods: Mod.Short);
        var r = Engine.Run(shot);
        Assert.Equal(4, r.Hits);
        Assert.Equal(2, r.Energy);
        Assert.Equal(new long[] { 12, 24, 48, 96 }, r.Events.Where(e => e.Kind == ActionKind.Hit).Select(e => e.After));
        Assert.Equal(24, r.Events.Single(e => e.Kind == ActionKind.Mod && e.Mod == Mod.Short).After);
        Assert.Equal(48, Trigger(r, Etch.Surge).After);
        Assert.Equal(144, r.Score);
        Assert.Equal(r.Score, r.Events.Sum(e => e.Points));
        Assert.Equal(r.Events.ToArray(), Engine.Run(shot).Events.ToArray());
        Assert.Equal(0, shot.Board[0]!.Hits);
    }

    [Fact]
    public void TwoSurgesDoNotStackOrRepeatAPaidFuse()
    {
        var r = Engine.Run(new(Line(Fuse, Dynamo, Gain, Bias), new(3, Etch: Etch.Surge),
            Partner: new(3, Etch: Etch.Surge), Energy: 2, Load: TestLoad.Friction, HotSlot: 0));
        Assert.Null(r.Board[0]);
        Assert.Single(r.Events, e => e.Kind == ActionKind.Burn);
        Assert.Equal(4, Trigger(r, Etch.Surge).Slot);
        Assert.Equal(5, r.Hits);
        Assert.Equal(140, Outputs(r).Single());
        Assert.Equal(0, r.Energy);
    }

    [Fact]
    public void SurgeAndGhostStillRespectCopyAndHitLimits()
    {
        var board = Enumerable.Repeat<Chip?>(new Chip(Fork), Engine.Slots).ToArray();
        board[4] = board[5] = new(Dynamo);
        var shot = new Shot(board, new(50, Trait.Twin, Etch.Surge), Partner: new(50, Trait.Twin, Etch.Ghost),
            Energy: Engine.MaxEnergy, Plans: [Plan.Echo, Plan.Tripwire, Plan.Aftershock, Plan.Return]);
        var r = Engine.Run(shot);
        Assert.True(r.Limited);
        Assert.Equal(Engine.MaxSignals, r.Outputs);
        Assert.InRange(r.Hits, 1, Engine.MaxHits);
        Assert.Equal(r.Score, r.Events.Sum(e => e.Points));
    }
}
