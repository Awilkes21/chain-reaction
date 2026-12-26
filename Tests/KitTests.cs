using System.Text.Json.Nodes;
using Circuit;

namespace Circuit.Tests;

public class KitTests
{
    // Reach specific shops independently of which challenge this seed drew.
    static void Advance(Run g)
    {
        Assert.True(g.Next());
        g.S.Hand[0] = new(9);
        g.S.Points = g.Round.Quota - 1;
        g.S.Total += g.S.Points;
        g.Fire(0);
        Assert.True(g.Shopping);
    }

    static Run Offering(Mod mod) => Enumerable.Range(1, 100).Select(i => RunTests.Clear((uint)i))
        .First(g => g.KitOffers.Contains(mod));

    [Fact]
    public void TwoDisjointWindowsKeepTheirOffersAndDoNotConsumeRegularRandomness()
    {
        var seen = new HashSet<Mod>();
        for (uint seed = 1; seed <= 12; seed++)
        {
            var g = RunTests.Clear(seed);
            var control = RunTests.Clear(seed);
            var first = g.KitOffers.ToArray();
            Assert.Equal(3, first.Length);
            Assert.Equal(first, Saves.Decode(Saves.Encode(g)).KitOffers.ToArray());
            Assert.True(g.Reroll());
            Assert.True(control.Reroll());
            Assert.Equal(first, g.KitOffers.ToArray());
            Assert.Equal(Saves.Encode(control), Saves.Encode(g));
            Advance(g);
            Advance(g);
            Assert.Equal(first, g.KitOffers.ToArray());
            Advance(g);
            var second = g.KitOffers.ToArray();
            Assert.Equal(3, second.Length);
            Assert.Equal(6, first.Concat(second).Distinct().Count());
            seen.UnionWith(first.Concat(second));
            Assert.False(g.Install(first[0]));
            while (g.S.Index < 7) Advance(g);
            Assert.Equal(second, g.KitOffers.ToArray());
            Assert.True(g.Install(second[0]));
            Assert.Equal(second[0], Saves.Decode(Saves.Encode(g)).S.Mods);
        }
        Assert.True(seen.SetEquals(Kits.All.Keys));
    }

    [Fact]
    public void OneChoicePerBatchPersistsEvenAfterSellingItsPart()
    {
        var g = Offering(Mod.Overclock);
        int cash = g.S.Cash;
        var stock = g.S.Stock.ToArray();
        int bench = Array.IndexOf(g.S.Rack.Bench, null);
        var other = g.KitOffers.First(k => k != Mod.Overclock);
        Assert.True(g.Install(Mod.Overclock));
        Assert.Equal(cash - Kits.Price, g.S.Cash);
        Assert.Equal(stock, g.S.Stock);
        Assert.True(g.S.SpliceReady);
        Assert.Equal(new Chip(Part.Dice, JitterId: 1), g.S.Rack.Bench[bench]);
        Assert.False(g.Install(other));
        Assert.True(g.Sell(bench));
        g = Saves.Decode(Saves.Encode(g));
        Assert.Equal(Mod.Overclock, g.S.Mods);
        Assert.Empty(g.KitOffers);
        Advance(g);
        Assert.Empty(g.KitOffers);
        Advance(g);
        Assert.Empty(g.KitOffers);
        Advance(g);
        Assert.Equal(3, g.KitOffers.Count);
        var choice = g.KitOffers[0];
        int credits = g.S.Credits;
        Assert.True(g.Install(choice));
        Assert.Equal(credits, g.S.Credits);
        Assert.True(g.Next());
        Assert.Equal(Mod.Overclock | choice, Saves.Decode(Saves.Encode(g)).S.Mods);
        Assert.Empty(g.KitOffers);
    }

    [Fact]
    public void InvalidPurchasesAreAtomic()
    {
        var g = Offering(Mod.Overclock);
        void Reject(Mod mod)
        {
            string json = Saves.Encode(g);
            Assert.False(g.Install(mod));
            Assert.Equal(json, Saves.Encode(g));
        }
        Reject(Mod.None);
        Reject(g.KitOffers[0] | g.KitOffers[1]);
        Reject(Kits.All.Keys.First(k => !g.KitOffers.Contains(k)));
        g.S.Cash = Kits.Price - 1;
        Reject(Mod.Overclock);
        g.S.Cash = Kits.Price;
        Array.Fill(g.S.Rack.Bench, new Chip(Part.Gain));
        Reject(Mod.Overclock);
        g.S.Rack.Bench[0] = null;
        Assert.True(g.Install(Mod.Overclock));
        Assert.Equal(0, g.S.Cash);
        Assert.True(g.Next());
        Reject(Mod.Overclock);
    }

    [Fact]
    public void OldSavesLoadAndImpossibleInstallationsFail()
    {
        var g = RunTests.Clear();
        var legacy = JsonNode.Parse(Saves.Encode(g))!.AsObject();
        Assert.True(legacy.Remove("Mods"));
        var loaded = Saves.Decode(legacy.ToJsonString());
        Assert.Equal(Mod.None, loaded.S.Mods);
        Assert.Equal(g.KitOffers.ToArray(), loaded.KitOffers.ToArray());
        foreach (var mod in new[] { g.KitOffers[0] | g.KitOffers[1],
            Kits.All.Keys.First(k => !g.KitOffers.Contains(k)), (Mod)256 })
        {
            g.S.Mods = mod;
            Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(g)));
            g.S.Mods = Mod.None;
        }
        var early = new Run(g.S.Seed);
        early.S.Mods = g.KitOffers[0];
        Assert.Throws<InvalidDataException>(() => Saves.Decode(Saves.Encode(early)));
    }

    [Fact]
    public void ReflowWorksAcrossPreviewFireShopReplayAndReload()
    {
        var g = Offering(Mod.Reflow);
        int bench = Array.IndexOf(g.S.Rack.Bench, null);
        Assert.True(g.Install(Mod.Reflow));
        Assert.True(g.Next());
        Assert.True(g.Swap(12 + bench, 0));
        g.S.Hand[0] = new(9);
        g.S.Points = g.Round.Quota - 1;
        g.S.Total += g.S.Points;
        string json = Saves.Encode(g);
        var preview = g.Preview(0);
        Assert.Equal(json, Saves.Encode(g));
        Assert.Equal(preview.Events.ToArray(), Saves.Decode(json).Fire(0).Events.ToArray());
        Assert.Equal(preview.Events.ToArray(), g.Fire(0).Events.ToArray());
        Assert.True(g.Shopping);
        Assert.Equal(Part.Fuse, g.S.Rack.Board[0]!.Kind);
        Assert.Contains(g.PreviewUpgrade()!.Events, e => e.Mod == Mod.Reflow);
        Assert.Contains(Saves.Decode(Saves.Encode(g)).TestCell(new(4)).Events, e => e.Mod == Mod.Reflow);
    }
}
