using Circuit;
using System.Text.Json.Nodes;

namespace Circuit.Tests;

public class HardwireTests
{
    // Isolate route decisions while still using the normal shot, shop and deal transitions.
    static void Clear(Run g)
    {
        g.S.Hand[0] = new(5);
        g.S.Points = g.Round.Quota - 1;
        g.S.Total += g.S.Points;
        g.Fire(0);
        Assert.True(g.Shopping);
    }

    static Run FirstCoreShop()
    {
        var g = new Run(27);
        Clear(g);
        while (g.S.Index < 2)
        {
            Assert.True(g.Next());
            Clear(g);
        }
        return g;
    }

    [Fact]
    public void PolarizerConvertsTheFirstLargestPlainAndPreservesPrimingAndSave()
    {
        var g = FirstCoreShop();
        var station = g.NextSites.Single(s => s.Core == Core.Mirror);
        g.S.Cells = [new(4), new(18, Trait.Charged), new(9), new(9), new(6), new(7)];
        g.S.Primed = 2;
        g.S.SpliceReady = false;
        Assert.Equal(2, g.PolarizerTarget);
        Assert.True(g.Next(station.Lane, true));
        var inverse = new Cell(-9, Trait.Inverse);
        Assert.Equal(inverse, g.S.Cells[2]);
        Assert.Equal(new Cell(9), g.S.Cells[3]);
        Assert.Contains(inverse, g.S.Hand);
        var restored = Saves.Decode(Saves.Encode(g));
        Assert.Equal(g.S.Cells, restored.S.Cells);
        Assert.Contains(restored.Preview(restored.S.Hand.IndexOf(inverse)).Events,
            e => e.Module == Core.Polarizer && e.After == 27);
        Clear(restored);
        Assert.True(restored.Next());
        Assert.Equal(g.S.Cells, restored.S.Cells);
    }

    [Fact]
    public void PolarizerLeavesSpecialCellsAloneWhenThereAreNoPlainCells()
    {
        var g = FirstCoreShop();
        var station = g.NextSites.Single(s => s.Core == Core.Mirror);
        g.S.Cells = [new(4, Trait.Twin), new(6, Trait.Gold), new(7, Trait.Live), new(8, Trait.Charged), new(-9, Trait.Inverse)];
        var before = g.S.Cells.ToArray();
        Assert.Equal(-1, g.PolarizerTarget);
        Assert.True(g.Next(station.Lane, true));
        Assert.Equal(before, g.S.Cells);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FoundryPreviewIncludesOnlyGuaranteedFreeChoicesEvenWhenAFuseBurns(bool burn)
    {
        bool sawUncertain = false;
        for (uint seed = 1; seed <= 30; seed++)
        {
            var g = RunTests.Clear(seed);
            g.S.Rack.Board[0] = new(Part.Fuse);
            var site = g.NextSites.Single(s => s.Site == Site.Foundry);
            string json = Saves.Encode(g);
            var offers = g.ServicePreview(site).ToArray();
            Assert.Equal(json, Saves.Encode(g));
            Assert.InRange(offers.Length, 2, 3);
            sawUncertain |= offers.Length == 2;
            Assert.True(g.Next(site.Lane));
            if (!burn) Assert.True(g.Swap(0, 12));
            Clear(g);
            Assert.All(offers, o =>
            {
                Assert.NotNull(o.Part);
                Assert.Contains(o, g.S.Stock);
                Assert.Equal(0, g.Price(o));
            });
        }
        Assert.True(sawUncertain);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArchivePreviewFollowsCurrentPrintOwnershipAndShowsOnlyReachableRewards(bool allPrints)
    {
        var g = FirstCoreShop();
        var core = g.NextSites.Single(s => g.Grid.Exits(s, true).Single().Site == Site.Archive);
        var archive = g.Grid.Exits(core, true).Single();
        Assert.Empty(g.ServicePreview(archive));
        Assert.True(g.Next(core.Lane, true));
        Assert.Empty(g.ServicePreview(archive));
        Clear(g);
        if (allPrints) g.S.Plans = Catalog.Prints.Keys.ToList();
        var offers = g.ServicePreview(archive).ToArray();
        Assert.NotEmpty(offers);
        Assert.True(g.Next());
        Clear(g);
        Assert.All(offers, o =>
        {
            Assert.Equal(allPrints, o.Part != null);
            Assert.Contains(o, g.S.Stock);
            Assert.Equal(0, g.Price(o));
        });
    }

    [Fact]
    public void LastInspectionPreviewsTheDeckAfterPolarizerInstallation()
    {
        var g = Enumerable.Range(1, 100).Select(i => new Run((uint)i))
            .First(run => run.Grid.Stations.Single(s => s.Core == Core.Mirror).Index == 6);
        while (g.S.Index < 5)
        {
            Clear(g);
            Assert.True(g.Next());
        }
        Clear(g);
        g.S.Cells = [new(1), new(2), new(3), new(4), new(5)];
        var mirror = g.NextSites.Single(s => s.Core == Core.Mirror);
        Assert.Equal(Order.Spare, g.RoundAt(mirror).Order);
        var preview = g.RoundAt(mirror, hardwire: true);
        Assert.Equal(Order.Risk, preview.Order);
        Assert.True(g.Next(mirror.Lane, true));
        Assert.Equal(preview, g.Round);
    }

    static Run WithLatch()
    {
        var g = FirstCoreShop();
        var coupler = g.NextSites.Single(s => s.Core == Core.Coupler);
        Assert.True(g.Next(coupler.Lane, hardwire: true));
        Assert.Equal(Core.Latch, g.Cores);
        return g;
    }

    [Theory]
    [InlineData(Core.ThinFilm, Core.Tandem)]
    [InlineData(Core.Coupler, Core.Latch)]
    [InlineData(Core.Mirror, Core.Polarizer)]
    [InlineData(Core.Crossover, Core.Bridge)]
    [InlineData(Core.Flyback, Core.Exciter)]
    [InlineData(Core.WarmStart, Core.Cascade)]
    public void EveryCoreOffersItsAlternateAndTheBlockedServiceOnly(Core original, Core alternate)
    {
        Assert.Equal(alternate, original.Alternate());
        for (uint seed = 1; seed <= 16; seed++)
        {
            var grid = new PowerGrid(seed);
            var core = grid.Stations.Single(s => s.Core == original);
            var normal = grid.Exits(core).ToArray();
            Assert.Equal(2, normal.Length);
            var locked = Assert.Single(grid.Exits(core, true));
            Assert.Equal(core.Index + 1, locked.Index);
            Assert.Equal(2 - core.Lane, locked.Lane);
            Assert.DoesNotContain(locked, normal);
            foreach (var target in grid.Stations)
            {
                Assert.Equal(normal.Contains(target), PowerGrid.Connects(core, target));
                Assert.Equal(locked == target, PowerGrid.Connects(core, target, true));
            }
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void EachCoreChoicePersistsButLocksOnlyItsOwnService(bool first, bool second)
    {
        var g = FirstCoreShop();
        Core selected = Core.None, effective = Core.None;
        foreach (bool hardwire in new[] { first, second })
        {
            var core = g.NextSites.Single(s => s.Lane == (g.S.Index == 2 ? 0 : 1));
            var normal = Saves.Decode(Saves.Encode(g));
            Assert.True(normal.Next(core.Lane));
            Assert.True(g.Next(core.Lane, hardwire));
            // Seed 27 has one Plain 9. Only Polarizer should change it, in place.
            Cell Expected(Cell c) => hardwire && core.Core == Core.Mirror && c == new Cell(9)
                ? new(-9, Trait.Inverse) : c;
            Assert.Equal(normal.S.Cells.Select(Expected), g.S.Cells);
            Assert.Equal(normal.S.Hand.Select(Expected), g.S.Hand);
            Assert.Equal(normal.S.Pile.Select(Expected), g.S.Pile);
            Assert.Equal(normal.S.Cash, g.S.Cash);
            Assert.Equal(normal.ShotSeed, g.ShotSeed);
            if (hardwire) selected |= core.Core;
            effective |= hardwire ? core.Core.Alternate() : core.Core;
            g = Saves.Decode(Saves.Encode(g));
            Assert.Equal(selected, g.S.Hardwired);
            Assert.Equal(effective, g.Cores);
            Assert.Equal(hardwire, g.Hardwired(g.Current));
            Assert.Equal(hardwire ? core.Core.Alternate() : core.Core, g.CoreAt(g.Current));
            Assert.Equal(g.Grid.Exits(core, hardwire), g.NextSites);

            Clear(g);
            g = Saves.Decode(Saves.Encode(g));
            var expected = hardwire ? Assert.Single(g.NextSites) : g.Grid.DefaultExit(core);
            Assert.Equal(expected, g.DefaultExit);
            Assert.True(g.CanEnter(expected));
            var before = Saves.Encode(g);
            foreach (var denied in g.Grid.Exits(core, !hardwire))
            {
                Assert.False(g.CanEnter(denied));
                Assert.False(g.Next(denied.Lane));
                Assert.Equal(before, Saves.Encode(g));
            }
            Assert.True(g.Next());
            Assert.Equal(expected, g.Current);
            Assert.Equal(effective, g.Cores);
            Assert.Equal(Site.Boss, Assert.Single(g.NextSites).Site);
            Clear(g);
            Assert.True(g.Next());
            g = Saves.Decode(Saves.Encode(g));
            Assert.Equal(effective, g.Cores);
            Assert.Equal(selected, g.S.Hardwired);
            if (g.S.Index == 5) Clear(g);
        }
        Assert.Equal(8, g.S.Index);
    }

    [Fact]
    public void InvalidHardwireRequestsDoNotChangeTheDealOrPath()
    {
        var g = new Run(27);
        var before = Saves.Encode(g);
        Assert.False(g.Next(hardwire: true));
        Assert.Equal(before, Saves.Encode(g));
        Clear(g);
        before = Saves.Encode(g);
        Assert.False(g.Next(g.NextSites.First().Lane, hardwire: true));
        Assert.Equal(before, Saves.Encode(g));

        g = FirstCoreShop();
        before = Saves.Encode(g);
        Assert.False(g.Next(3, hardwire: true));
        Assert.Equal(before, Saves.Encode(g));
        Assert.True(g.Next(hardwire: true));
        var only = Assert.Single(g.NextSites);
        Clear(g);
        before = Saves.Encode(g);
        Assert.False(g.Next(only.Lane, hardwire: true));
        Assert.Equal(before, Saves.Encode(g));
        Assert.True(g.Next(only.Lane));
        Assert.Equal(only, g.Current);
    }

    [Fact]
    public void SaveRequiresAcquiredOriginalFlagsAndMatchingServiceHistory()
    {
        var g = WithLatch();
        var other = g.Grid.Stations.First(s => s.Index == 3 && s.Core != Core.Coupler).Core;
        var future = g.Grid.Stations.First(s => s.Index == 6).Core;
        foreach (var invalid in new[] { Core.Latch, other, Core.Coupler | future, (Core)4096 })
        {
            g.S.Hardwired = invalid;
            Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
        }
        g.S.Hardwired = Core.Coupler;
        var ordinary = g.Grid.DefaultExit(g.Current);
        Clear(g);
        Assert.True(g.Next());
        g = Saves.Decode(Saves.Encode(g));
        g.S.Hardwired = Core.None;
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
        g.S.Hardwired = Core.Coupler;
        g.S.Path[^1] = ordinary.Lane;
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
    }

    [Fact]
    public void OlderSavesKeepOrdinaryRoutesAndDoNotGrantSkippedCores()
    {
        var g = FirstCoreShop();
        Assert.True(g.Next());
        var old = JsonNode.Parse(Saves.Encode(g))!.AsObject();
        Assert.True(old.Remove("Hardwired"));
        var restored = Saves.Decode(old.ToJsonString());
        Assert.Equal(Core.None, restored.S.Hardwired);
        Assert.Equal(g.Cores, restored.Cores);
        Assert.Equal(g.S.Path, restored.S.Path);
        Assert.Equal(2, restored.NextSites.Count());
        // With no service step yet, only GridStart can rule out a forged earlier core.
        old.Remove("Path");
        var migrated = Saves.Decode(old.ToJsonString());
        Assert.Equal(Core.None, migrated.Cores);
        migrated.S.Hardwired = g.Cores;
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(migrated)));
    }

    [Theory]
    [InlineData(0, 4, 2, false)]
    [InlineData(4, 0, 1, false)]
    [InlineData(0, 4, 0, false)]
    [InlineData(4, 0, 0, false)]
    [InlineData(0, 4, 2, true)]
    [InlineData(4, 0, 1, true)]
    [InlineData(0, 4, 0, true)]
    [InlineData(4, 0, 0, true)]
    public void LatchRetainsOnlyTheLeadUnlessReturnPathPaysForACopy(int lead, int partner, int reserve, bool paidCopy)
    {
        var g = WithLatch();
        g.S.Plans.Add(Plan.Return);
        // The Twin copy takes track B. Only moving Bias to that track activates Return Path.
        if (paidCopy) Assert.True(g.Swap(0, 1));
        g.S.Hand = [new(1), new(2), new(3), new(5), new(6)];
        g.S.Hand[lead] = new(4, Trait.Twin);
        g.S.Hand[partner] = new(4, Trait.Gold);
        g.S.Pile = Enumerable.Range(8, reserve).Select(i => new Cell(i)).ToList();
        g.S.Cells = [.. g.S.Hand, .. g.S.Pile];
        var expected = g.S.Hand.ToList();
        var pile = g.S.Pile.ToList();
        int spent = paidCopy ? lead : partner;
        if (pile.Count == 0) expected.RemoveAt(spent);
        else { expected[spent] = pile[0]; pile.RemoveAt(0); }

        var before = Saves.Encode(g);
        Assert.True(g.CanLink(lead, partner));
        var preview = g.Preview(lead, partner: partner);
        Assert.Equal(before, Saves.Encode(g));
        Assert.Equal(paidCopy ? HeldCell.Partner : HeldCell.Lead, preview.Kept);
        var keep = Assert.Single(preview.Events, e => e.Kind == ActionKind.Keep);
        Assert.Equal(g.S.Hand[paidCopy ? partner : lead], keep.Cell);
        Assert.Equal(paidCopy ? Core.None : Core.Latch, keep.Module);
        Assert.Equal(g.Energy - 3, preview.Events.Single(e => e.Kind == ActionKind.Link).Energy);
        g = Saves.Decode(before);
        var fired = g.Fire(lead, partner);
        Assert.Equal(preview.Events, fired.Events);
        Assert.Equal(preview.Kept, fired.Kept);
        Assert.True(g.Playing);
        Assert.Equal(1, g.S.Linked);
        Assert.Equal(expected, g.S.Hand);
        Assert.Equal(pile, g.S.Pile);
        Assert.Equal(Saves.Encode(g), Saves.Encode(Saves.Decode(Saves.Encode(g))));
    }

    [Fact]
    public void LatchDoesNotRetainSinglesOrCarryAHeldCellIntoTheNextDeal()
    {
        var g = WithLatch();
        g.S.Hand[0] = new(1);
        var draw = g.S.Pile[0];
        Assert.Equal(HeldCell.None, g.Fire(0).Kept);
        Assert.Equal(draw, g.S.Hand[0]);
        g.S.Hand[0] = g.S.Hand[1] = g.S.Pile[0] = new(19);
        g.S.Total += g.Round.Quota - 1 - g.S.Points;
        g.S.Points = g.Round.Quota - 1;
        Assert.Equal(HeldCell.Lead, g.Fire(0, 1).Kept);
        Assert.True(g.Shopping);
        Assert.True(g.S.Hand[0].LinksWith(g.S.Hand[1]));
        Assert.False(g.CanLink(0, 1));
        Assert.Throws<InvalidOperationException>(() => g.Preview(0, partner: 1));
        Assert.Throws<InvalidOperationException>(() => g.Fire(0, 1));
        Assert.Equal(HeldCell.Lead, g.TestCell(new(5), partner: new(5)).Kept);
        Assert.True(g.Next());
        Assert.Equal(Core.Latch, g.Cores);
        Assert.Equal(Run.HandSize, g.S.Hand.Count);
        Assert.DoesNotContain(g.S.Hand, c => c.Value == 19);
    }
}
