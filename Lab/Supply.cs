using Circuit;
using static Circuit.Part;

// Purchasing is deliberately separate from the old fixed rankings. Only the
// displayed shelf, installed inventory, deck, grid and completed round matter.
internal static class Supply
{
    public static Station Route(Run g, Skill skill, Weights? weights = null,
        RoutePolicy? route = null, Action<string>? log = null)
    {
        var w = weights ?? Weights.Expert;
        var s = g.S;
        int Value(Station site)
        {
            if (site.Site == Site.Core)
            {
                int core = site.Core switch
                {
                    Core.Mirror => s.Cells.Count(c => c.Trait == Trait.Inverse) * 7,
                    Core.Flyback => s.Capacity < 9 ? 12 : 9,
                    Core.Crossover => Has(s, Relay) ? 15 : 10,
                    Core.Coupler => Math.Min(14, 4 + Deck.Pairs(s.Cells)),
                    Core.ThinFilm => Deck.ThinBonus(s.Cells.Count) * 4,
                    Core.WarmStart => 9,
                    _ => 0
                };
                return 3 * core + g.Grid.Exits(site).Max(Value);
            }
            return site.Site switch
            {
                Site.Foundry => 10,
                Site.Reclaimer => w.Reclaimer + (s.Cells.Count > 12 || (g.Cores & Core.ThinFilm) != 0 ? 4 : 0),
                Site.Archive => 10,
                Site.Overload when skill != Skill.Builder && s.Used == 1 && s.Points * 100 >= w.OverloadPercent * g.Round.Quota => 13,
                Site.Overload => 0,
                _ => 1
            };
        }
        if (route == null) return g.NextSites.MaxBy(Value)!;
        var exits = g.NextSites.ToArray();
        if (exits.Length == 1) return exits[0];
        var choice = RouteChoice.Read(g, exits, exits.Select(Value).ToArray());
        return exits[route(choice, log)];
    }

    static int Count(State s, Part p) => s.Rack.Board.Count(c => c?.Kind == p) + s.Rack.Bench.Count(c => c?.Kind == p);
    static bool Has(State s, Part p) => Count(s, p) > 0;
    static int Rank(Run g, Offer o, Weights w)
    {
        var s = g.S;
        bool HasPart(Part p) => Has(s, p);
        bool Lots(Trait t) => s.Cells.Count(c => c.Trait == t) >= 2;
        bool copies = HasPart(Fork) || Lots(Trait.Twin) || s.Plans.Contains(Plan.Tripwire);
        if (o.Part is Part p)
        {
            if (!s.Rack.Bench.Contains(null)) return -100;
            int value = p switch
            {
                Gain => w.Gain,
                Gate => w.Gate,
                Turbine => w.Turbine + (Lots(Trait.Charged) || s.Capacity >= 9 ? 5 : 0),
                Vault => w.Vault,
                Delay => w.Delay,
                Bias => s.Plans.Contains(Plan.Legacy) ? 14 : 9,
                Lens => s.Cells.Count(c => c.Value is > 0 and < 10) >= 4 ? 15 : 9,
                Relay when copies || (g.Cores & Core.Crossover) != 0 => w.RelayWithCopies,
                Part.Dice => 13,
                Dynamo => w.Dynamo + (HasPart(Turbine) ? 5 : 0),
                Tap => HasPart(Fuse) || Lots(Trait.Live) ? 13 : 9,
                Fuse => w.Fuse + (s.Plans.Contains(Plan.Salvage) || s.Index >= 6 ? 5 : 0),
                Rectifier => Lots(Trait.Inverse) ? 18 : 6,
                Bus => Lots(Trait.Twin) && HasPart(Relay) ? 15 : 8,
                Fork => w.Fork + (HasPart(Relay) ? 4 : 0),
                Coil => 12,
                _ => 6
            };
            return value - Count(s, p) * (p is Gain or Gate or Relay ? 2 : 6);
        }
        return o.Plan switch
        {
            Plan.Echo => w.Echo,
            Plan.Ground => w.Ground,
            Plan.Ramp => w.Ramp,
            Plan.Legacy => w.Legacy,
            Plan.Tripwire => w.Tripwire,
            Plan.Aftershock => copies ? 16 : 7,
            Plan.Return => Lots(Trait.Twin) ? 14 : 8,
            Plan.Chorus => copies ? 13 : 7,
            Plan.Flywheel => HasPart(Turbine) ? 15 : 10,
            Plan.Polarity => Lots(Trait.Inverse) ? 16 : 5,
            Plan.Salvage => HasPart(Fuse) ? 16 : 5,
            Plan.Dividend => s.Index <= 3 ? 12 : 5,
            _ => -100
        };
    }

    public static void Visit(Run g, Skill level, Study study, Action<string>? log,
        ExpertTrial trial = ExpertTrial.Full, Weights? weights = null, PurchasePolicy? purchase = null)
    {
        var w = weights ?? Weights.Expert;
        var s = g.S;
        study.Stock(g);
        bool Allowed(Offer offer) => trial switch
        {
            ExpertTrial.SkipVault => offer.Part != Vault,
            ExpertTrial.SkipStorage => offer.Part is not (Vault or Delay),
            ExpertTrial.SkipFuse => offer.Part != Fuse,
            _ => true
        };
        bool SupportsInverse() => Has(s, Rectifier) || s.Plans.Contains(Plan.Polarity) || (g.Cores & (Core.Mirror | Core.Polarizer)) != 0;
        bool WantsCopy() => Has(s, Relay) || s.Plans.Contains(Plan.Aftershock);
        bool WantsEnergy() => Has(s, Turbine);
        bool Protects() => Has(s, Fuse);
        int Value(Cell c) => Math.Abs(c.Value) + (c.Trait switch
        {
            Trait.Inverse => SupportsInverse() ? 16 : -7,
            Trait.Twin => w.TwinBonus + (WantsCopy() ? 8 : 0),
            Trait.Live => Protects() ? 12 : 6,
            Trait.Gold => s.Index < 5 ? 6 : 2,
            Trait.Charged => w.ChargedBonus + (WantsEnergy() ? 5 : 0),
            _ => 0
        });
        int Fit(Cell c, int slot) => Value(c) + Math.Min(6, Deck.Links(s.Cells, c, slot) * 2);
        int Weakest() => Enumerable.Range(0, s.Cells.Count).MinBy(i => Fit(s.Cells[i], i));
        void Check(bool ok, string message)
        {
            if (!ok) throw new InvalidOperationException(g.Error);
            log?.Invoke($"{message}, ${s.Cash} left");
        }
        void ServiceAt(Service service, int index)
        {
            Check(g.ServiceCell(service, index), $"{service} #{index + 1}");
            study.Service(service);
        }
        while (g.Price(Service.Trim) == 0)
        {
            int drop = Weakest();
            if (s.Cells.Count > Run.HandSize && (Value(s.Cells[drop]) < w.TrimBelow || (g.Cores & Core.ThinFilm) != 0 && s.Cells.Count > 6))
                ServiceAt(Service.Trim, drop);
            else
            {
                int at = Enumerable.Range(0, s.Cells.Count).Where(i => Math.Abs(s.Cells[i].Value) < 30)
                    .OrderByDescending(i => Fit(s.Cells[i], i)).FirstOrDefault(-1);
                if (at < 0) break;
                ServiceAt(Service.Boost, at);
            }
        }
        if (s.SpliceReady)
        {
            var best = (from k in Enumerable.Range(0, s.Draft.Length)
                        from i in Enumerable.Range(0, s.Cells.Count)
                        let old = s.Cells[i]
                        where old.Trait != s.Draft[k].Trait
                        let c = Deck.Splice(old, s.Draft[k].Trait)
                        let change = Fit(c, i) - Fit(old, i)
                        orderby change + Value(c) descending, change descending
                        select (k, i, c, change)).FirstOrDefault();
            if (best.change > 0)
            {
                log?.Invoke($"Splice {s.Cells[best.i]} to {best.c}");
                study.Splice(g, best.k, best.i);
            }
        }
        // Bounded shopping. Re-score after every purchase and every reroll.
        for (int step = 0; step < 7; step++)
        {
            int offer = Enumerable.Range(0, 5).Where(i => s.Stock[i] is Offer o && Allowed(o) && g.Price(o) <= s.Cash && Rank(g, o, w) > 0)
                .OrderByDescending(i => Rank(g, s.Stock[i]!, w) + (g.Price(s.Stock[i]!) == 0 ? 100 : 0))
                .FirstOrDefault(-1);
            var item = offer >= 0 ? s.Stock[offer] : null;
            int rank = item == null ? 0 : g.Price(item) == 0 ? 100 : Rank(g, item, w);
            if (s.Stock[5] is Offer draft && s.Cash >= draft.Price)
            {
                int drop = Weakest();
                int pick = Enumerable.Range(0, s.Draft.Length).MaxBy(i => Fit(s.Draft[i], drop));
                var c = s.Draft[pick];
                int gain = Fit(c, drop) - Fit(s.Cells[drop], drop);
                if (gain >= w.DraftGain && (rank < 12 || rank < 16 && s.Cash >= 8))
                {
                    Check(g.DraftCell(pick, drop), $"Replace #{drop + 1} with {c}");
                    study.Swapped(draft);
                    continue;
                }
            }
            if (rank <= w.ExpandAtRank && s.Capacity < 10 && s.Cash >= g.Price(Service.Expand))
            {
                ServiceAt(Service.Expand, 0);
                continue;
            }
            if (item != null && rank >= 10)
            {
                // Intervene once per visit, only when taking one offer rules out
                // another at the current price. Keep the free credit priority.
                if (purchase != null)
                {
                    int price = g.Price(item);
                    var options = new List<ShelfItem> { new(offer, item, Rank(g, item, w), price) };
                    for (int i = 0; i < 5; i++)
                    {
                        if (i == offer || s.Stock[i] is not Offer other || !Allowed(other)) continue;
                        int cost = g.Price(other);
                        if (cost > s.Cash || (cost == 0) != (price == 0) || price > 0 && price + cost <= s.Cash) continue;
                        int value = Rank(g, other, w);
                        if (value >= (price == 0 ? 1 : 8)) options.Add(new(i, other, value, cost));
                    }
                    if (options.Count > 1)
                    {
                        var choice = new ShelfChoice(ShopFeatures.Read(g), options.ToArray());
                        var selected = choice.Items[purchase(choice, log)];
                        (offer, item) = (selected.Slot, selected.Offer);
                        purchase = null;
                    }
                }
                Check(g.Buy(offer), $"Buy {item.Part?.ToString() ?? item.Plan?.ToString()}");
                study.Bought(item);
                continue;
            }
            if (level != Skill.Builder && s.Rerolls < 2 && g.RollCost + 4 <= s.Cash)
            {
                Check(g.Reroll(), "Reroll");
                study.Stock(g);
                continue;
            }
            if (s.Index >= 6 && s.Cash >= 3)
            {
                int target = Enumerable.Range(0, s.Cells.Count).Where(i => Math.Abs(s.Cells[i].Value) < 30).OrderByDescending(i => Fit(s.Cells[i], i)).FirstOrDefault(-1);
                if (target >= 0) { ServiceAt(Service.Boost, target); continue; }
            }
            break;
        }
    }
}
