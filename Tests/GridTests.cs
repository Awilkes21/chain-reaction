using Circuit;

namespace Circuit.Tests;

public class GridTests
{
    // Start near the quota to isolate a station or shop. ShiftTests covers a full run.
    static void ClearHere(Run game)
    {
        game.S.Points = game.Round.Quota - 1;
        game.S.Total += game.S.Points;
        game.S.Hand[0] = new(5);
        game.Fire(0);
        Assert.True(game.Shopping);
    }

    static Run At(int index, Site? destination = null)
    {
        var game = new Run(27);
        while (game.S.Index < index)
        {
            ClearHere(game);
            int? lane = null;
            if (game.S.Index + 2 == index && destination != null)
                lane = game.NextSites.First(s => game.Grid.Exits(s).Any(t => t.Site == destination)).Lane;
            if (game.S.Index + 1 == index && destination != null)
                lane = game.NextSites.Single(s => s.Site == destination).Lane;
            Assert.True(game.Next(lane));
        }
        return game;
    }

    [Fact]
    public void EveryStationIsReachableAndCoresConstrainRoutes()
    {
        for (uint seed = 0; seed < 100; seed++)
        {
            var grid = new PowerGrid(seed);
            var all = grid.Stations.ToArray();
            Assert.Equal(all, new PowerGrid(seed).Stations.ToArray());
            Assert.Equal(19, all.Length);
            Assert.Equal(6, all.Where(s => s.Site == Site.Core).Select(s => s.Core).Distinct().Count());
            Assert.Equal(3, all.Count(s => s.Site == Site.Boss));
            foreach (var node in all)
            {
                if (node.Index > 0) Assert.Contains(all, from => PowerGrid.Connects(from, node));
                if (node.Index == 8) Assert.Empty(grid.Exits(node));
                else Assert.Contains(grid.DefaultExit(node), grid.Exits(node));
                if (node.Site == Site.Core) Assert.Equal(2, grid.Exits(node).Count());
            }
        }
        Assert.NotEqual(new PowerGrid(27).Stations.ToArray(), new PowerGrid(28).Stations.ToArray());
    }

    [Fact]
    public void UnreachablePathsAreRejectedWithoutSpendingOrDealing()
    {
        var g = At(3);
        ClearHere(g);
        Assert.Equal(Core.Coupler, g.Cores);
        var before = Saves.Encode(g);
        Assert.False(g.Next(1));
        Assert.False(g.Next(-1));
        Assert.False(g.Next(3));
        Assert.Equal(before, Saves.Encode(g));
        Assert.True(g.Next(0));
        g.S.Path[^1] = 1;
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
    }

    [Fact]
    public void TruncatedShopIsRejectedBeforeLegacyDraftMigration()
    {
        var g = RunTests.Clear();
        g.S.Path.Clear();
        g.S.Draft = [];
        g.S.Stock = [];
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
    }

    [Fact]
    public void PreviousSavesRetainQuotaAndSkipPastCores()
    {
        var g = At(5);
        ClearHere(g);
        g.S.Points = 470;
        g.S.Path.Clear();
        var restored = Saves.Decode(Saves.Encode(g));
        Assert.Equal(470, restored.Round.Quota);
        Assert.Equal(Core.None, restored.Cores);
        Assert.True(restored.Next());
        Assert.Equal(Core.Crossover, restored.Cores);
        Assert.Equal(850, restored.Round.Quota);
        Assert.Equal(Saves.Encode(restored), Saves.Encode(Saves.Decode(Saves.Encode(restored))));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(3, 0)]
    public void EachUnusedShotPaysOneOnTopOfOrder(int shots, int speed)
    {
        var g = new Run(1);
        Assert.True(g.Swap(12, 8));
        for (int i = 1; i < shots; i++)
        {
            g.S.Hand[0] = new(1);
            g.Fire(0);
            Assert.Equal(0, g.S.Cash);
        }
        g.S.Hand[0] = new(18);
        g.Fire(0);
        Assert.True(g.Shopping);
        Assert.Equal(new Payout(5, speed, 2, 0), g.Reward);
        Assert.Equal(g.Reward.Total, g.S.LastReward);
        Assert.Equal(7 + speed, g.S.Cash);
    }

    [Fact]
    public void OverloadChangesQuotaAndPayoutButNotDraw()
    {
        var g = At(1, Site.Overload);
        var regular = At(1, Site.Foundry);
        Assert.Equal(144, g.Round.Quota);
        Assert.Equal(regular.S.Hand, g.S.Hand);
        Assert.Equal(regular.S.Pile, g.S.Pile);
        g.S.Total += g.S.Points = 120;
        Assert.Equal(144, Saves.Decode(Saves.Encode(g)).Round.Quota);
        int cash = g.S.Cash;
        ClearHere(g);
        Assert.Equal(8, g.Reward.Contract);
        Assert.Equal(cash + g.Reward.Total, g.S.Cash);
        Assert.Equal(g.S.Stock, Saves.Decode(Saves.Encode(g)).S.Stock);
    }

    [Fact]
    public void ReclaimerAllowsTwoCutsOrBoostsWithNoCreditLossOnFailure()
    {
        var g = At(1, Site.Reclaimer);
        ClearHere(g);
        Assert.Equal(2, g.S.Credits);
        Assert.True(g.Reroll());
        Assert.Equal(0, g.Price(Service.Trim));
        Assert.Equal(0, g.Price(Service.Boost));
        Assert.Equal(3, g.Price(Service.Clone));
        int cash = g.S.Cash;
        Assert.True(g.ServiceCell(Service.Trim, 0));
        g = Saves.Decode(Saves.Encode(g));
        Assert.Equal(1, g.S.Credits);
        g.S.Cells.RemoveRange(5, 4);
        Assert.False(g.ServiceCell(Service.Trim, 0));
        Assert.Equal(1, g.S.Credits);
        Assert.True(g.ServiceCell(Service.Boost, 0));
        Assert.Equal(cash, g.S.Cash);
        Assert.Equal(2, g.Price(Service.Trim));
        Assert.True(g.Next());
        Assert.Empty(g.S.Pile);
        Assert.Equal(5, g.S.Hand.Count);
    }

    [Theory]
    [InlineData(1, Site.Foundry, 0, 3)]
    [InlineData(7, Site.Archive, 3, 0)]
    public void FreeStockIsLimitedToOneEligiblePurchase(int index, Site station, int pick, int other)
    {
        var g = At(index, station);
        ClearHere(g);
        int cash = g.S.Cash;
        Assert.Equal(0, g.Price(g.S.Stock[pick]!));
        Assert.True(g.Price(g.S.Stock[other]!) > 0);
        Assert.True(g.Buy(pick));
        Assert.Equal(cash, g.S.Cash);
        Assert.Equal(0, g.S.Credits);
        Assert.True(g.Price(g.S.Stock[pick + 1]!) > 0);
        Assert.False(g.Buy(pick));
    }

    [Fact]
    public void UnspentCreditExpiresAndCannotBeForged()
    {
        var g = At(1, Site.Foundry);
        ClearHere(g);
        Assert.True(g.Next());
        Assert.Equal(0, g.S.Credits);
        g.S.Credits = 1;
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
    }

    [Fact]
    public void BrownoutRestoresOnlyTheNextShotAfterDrainingEnergy()
    {
        var g = At(2);
        Assert.True(g.Swap(12, 8));
        Assert.Equal(5, g.Energy);
        g.S.Hand[0] = new(3);
        Assert.Equal(0, g.Fire(0).Energy);
        g = Saves.Decode(Saves.Encode(g));
        Assert.Equal(7, g.Energy);
        g.S.Hand[0] = new(3);
        Assert.Equal(2, g.Fire(0).Energy);
        Assert.Equal(5, g.Energy);
    }

    [Fact]
    public void RatchetHeatsTheSocketAndLetsPlayersMoveAway()
    {
        var g = At(5);
        g.S.Hand[0] = new(3);
        g.Fire(0);
        g = Saves.Decode(Saves.Encode(g));
        Assert.Equal(0, g.S.HotSlot);
        g.S.Hand[0] = new(3);
        var hot = g.Preview(0);
        Assert.Contains(hot.Events, e => e.Kind == ActionKind.Boss && e.Slot == 0 && e.After - e.Before == 2);
        Assert.True(g.Swap(0, 2));
        Assert.Equal(hot.Energy + 2, g.Fire(0).Energy);
        Assert.Equal(2, g.S.HotSlot);
    }

    [Fact]
    public void GovernorBypassDependsOnLastActualFeedEvenAfterReload()
    {
        var g = At(8);
        g.S.Rack.Board[2] = new(Part.Gain);
        g.S.Hand[0] = new(21);
        Assert.False(g.BypassLimiter(true));
        Assert.Contains(g.Fire(0).Events, e => e.Kind == ActionKind.Boss && e.Before == 100 && e.After == 85);
        g = Saves.Decode(Saves.Encode(g));
        g.S.Hand[0] = g.S.Hand[1] = new(21);
        Assert.True(g.BypassLimiter(true));
        Assert.False(g.BypassLimiter(false));
        var pair = g.Preview(0, partner: 1);
        Assert.Contains(pair.Events, e => e.Kind == ActionKind.Output && e.Points == 184);
        Assert.Equal(pair.Events, g.Fire(0, 1).Events);
        Assert.True(g.BypassLimiter(false));
        Assert.False(g.BypassLimiter(true));
    }

    [Fact]
    public void GovernorRewardsOneEfficientOutputForOneShotEvenWithoutSwitching()
    {
        var g = At(8);
        g.S.Rack.Board[2] = new(Part.Gain);
        g.S.Hand[0] = new(21, Trait.Charged);
        var charged = g.Fire(0);
        Assert.Equal(5, charged.Energy);
        Assert.Contains(charged.Events, e => e.Kind == ActionKind.Output && e.Points == 85);
        g = Saves.Decode(Saves.Encode(g));
        Assert.True(g.BypassLimiter(false));
        g.S.Hand[0] = new(21);
        Assert.Contains(g.Fire(0).Events, e => e.Kind == ActionKind.Output && e.Points == 100);
        Assert.False(g.BypassLimiter(false));
        Assert.True(g.BypassLimiter(true));
    }

    [Fact]
    public void TwoOutputsDoNotBankGovernorBypassEvenAtFullCapacity()
    {
        var g = At(8);
        g.S.Capacity = 10;
        g.S.Hand[0] = new(5, Trait.Twin);
        var shot = g.Fire(0);
        Assert.Equal(2, shot.Outputs);
        Assert.True(shot.Energy >= 5);
        Assert.False(g.BypassLimiter(false));
    }

    [Fact]
    public void SeventhOrderTracksWorkshopCutsAndRewardsAnActualMixedLink()
    {
        var g = At(5);
        ClearHere(g);
        var next = g.NextSites.First();
        Assert.Equal(Order.Risk, g.RoundAt(next).Order);
        Assert.True(g.ServiceCell(Service.Trim, g.S.Cells.FindIndex(c => c.Trait == Trait.Inverse)));
        Assert.Equal(Order.Mixed, g.RoundAt(next).Order);
        Assert.True(g.Next());
        g.S.Hand[0] = g.S.Hand[1] = new(5);
        g.Fire(0, 1);
        Assert.False(g.S.Filled);
        g.S.Hand[0] = new(5, Trait.Gold);
        g.S.Hand[1] = new(5);
        g.Fire(0, 1);
        Assert.True(g.S.Filled);

        var singles = At(6);
        singles.S.Cells = [new(1), new(2), new(3), new(4), new(5)];
        Assert.Equal(Order.Spare, singles.Round.Order);
    }

    [Fact]
    public void OldActiveOverloadAndUnnumberedJittersMigrateOnce()
    {
        var g = At(1, Site.Overload);
        Assert.Equal(144, g.Round.Quota);
        Assert.Equal(20, g.Current.Premium);
        Assert.Equal(507, new Station(4, 0, Site.Overload).Round.Quota);
        Assert.Equal(1560, new Station(7, 0, Site.Overload).Round.Quota);
        g.S.Version = 1;
        g.S.Points = 145;
        g.S.Total += 145;
        g.S.Used = 1;
        g.S.Fired++;
        g.S.Rack.Board[2] = new(Part.Dice);
        g.S.Rack.Bench[3] = new(Part.Dice);
        var old = Saves.Encode(g).Replace(",\"JitterId\":0", "").Replace(",\"JittersIssued\":0", "");
        var migrated = Saves.Decode(old);
        Assert.Equal(2, migrated.S.Version);
        Assert.True(migrated.Playing);
        Assert.Equal(156, migrated.Round.Quota);
        Assert.Equal(30, migrated.Current.Premium);
        Assert.Equal(1, migrated.S.Rack.Board[2]!.JitterId);
        Assert.Equal(2, migrated.S.Rack.Bench[3]!.JitterId);
        var save = Saves.Encode(migrated);
        Assert.Equal(save, Saves.Encode(Saves.Decode(save)));
    }

    [Fact]
    public void CouplerDrawsTwoAndWaivesMixedLinkEnergy()
    {
        var g = At(3);
        g.S.Hand[0] = new(4);
        g.S.Hand[1] = new(4, Trait.Twin);
        var result = g.Fire(1, 0);
        Assert.Contains(result.Events, e => e.Module == Core.Coupler && e.Before == 3 && e.After == 0);
        Assert.Equal(5, g.S.Hand.Count);
        Assert.Equal(3, g.S.Pile.Count);
        g.S.Pile.RemoveRange(0, 2);
        g.S.Hand[0] = g.S.Hand[1] = new(5);
        g.Fire(0, 1);
        Assert.Equal(4, g.S.Hand.Count);
        Assert.Empty(g.S.Pile);
    }

    [Fact]
    public void ThinFilmScalesWithDeckSizeOnSinglesOnly()
    {
        var shot = new Shot(new Chip?[12], new(5), Cores: Core.ThinFilm, DeckSize: 8);
        Assert.Equal(9, Engine.Run(shot).Energy);
        Assert.Equal(11, Engine.Run(shot with { DeckSize = 5 }).Energy);
        Assert.Equal(7, Engine.Run(shot with { Partner = new(5) }).Energy);
        Assert.Equal(7, Engine.Run(shot with { DeckSize = 11 }).Energy);
    }

    [Fact]
    public void MirrorAndCrossoverFeedCopySensitiveComponents()
    {
        var board = new Chip?[12];
        board[3] = new(Part.Relay);
        var mirror = Engine.Run(new(board, new(-7, Trait.Inverse), Cores: Core.Mirror));
        Assert.Equal(2, mirror.Outputs);
        Assert.Equal(42, mirror.Score);
        board[0] = new(Part.Bias, true);
        var crossing = Engine.Run(new(board, new(2), Cores: Core.Crossover));
        Assert.Contains(crossing.Events, e => e.Kind == ActionKind.Hit && e.Part == Part.Relay && e.After == 33);
    }

    [Fact]
    public void CrossoverNeverStacksOnACopy()
    {
        var board = new Chip?[12];
        board[0] = board[3] = new(Part.Bias, true);
        var r = Engine.Run(new(board, new(1), Cores: Core.Crossover));
        Assert.Single(r.Events, e => e.Module == Core.Crossover);
        Assert.Contains(r.Events, e => e.Kind == ActionKind.Output && e.After == 14 && e.Generation == 1);
    }

    [Fact]
    public void ExhaustedArchiveOffersAFreePartInstead()
    {
        var g = At(7, Site.Archive);
        g.S.Plans.AddRange(Catalog.Prints.Keys);
        ClearHere(g);
        Assert.True(g.FreePart);
        Assert.Equal(0, g.Price(g.S.Stock[0]!));
        Assert.True(g.Buy(0));
        Assert.Equal(0, g.S.Credits);
    }

    [Fact]
    public void InvalidCoreAndSocketMetadataAreRejected()
    {
        var s = new Shot(new Chip?[12], new(5));
        Assert.Throws<ArgumentException>(() => Engine.Run(s with { Cores = (Core)4096 }));
        Assert.Throws<ArgumentException>(() => Engine.Run(s with { Cores = Core.Coupler | Core.Latch }));
        Assert.Throws<ArgumentException>(() => Engine.Run(s with { HotSlot = 12 }));
        Assert.Throws<ArgumentException>(() => Engine.Run(s with { DeckSize = 4 }));
    }

    [Fact]
    public void FlybackPaysOneShortfallAndWarmStartNeedsAnEarlierShot()
    {
        var board = new Chip?[12];
        board[0] = board[2] = new(Part.Gain);
        var shot = new Shot(board, new(3), Energy: 0, Cores: Core.Flyback | Core.WarmStart, Plans: [Plan.Echo]);
        var first = Engine.Run(shot);
        Assert.Equal(2, first.Hits);
        Assert.Equal(1, first.Bypasses);
        Assert.Single(first.Events, e => e.Module == Core.Flyback);
        Assert.DoesNotContain(first.Events, e => e.Module == Core.WarmStart);
        var second = Engine.Run(shot with { Board = first.Board });
        Assert.Equal(2, second.Events.Count(e => e.Module == Core.WarmStart));
        Assert.Equal(0, second.Energy);
    }
}
