using Circuit;
using Godot;
using ActionKind = Circuit.ActionKind;

namespace Works;

public partial class Machine
{
    readonly Dictionary<Plan, Result> replays = [];
    Result? extraEnergy;

    void PrepareAdvice()
    {
        replays.Clear();
        extraEnergy = game.PreviewUpgrade();
    }

    string CoreFit(Core core) => core switch
    {
        Core.ThinFilm when S.Mods.HasFlag(Mod.Reflow) =>
            $"Reflow recovers a burned Fuse on singles   /   +{Deck.ThinBonus(S.Cells.Count)}E",
        Core.Coupler when S.Mods.HasFlag(Mod.Resonance) => "Coupler also waives Jumper fees and adds refills.",
        Core.Latch when S.Mods.HasFlag(Mod.Resonance) => "Resonance waives equal-number fees. Reuse a lead with another match.",
        Core.Bridge when S.Mods.HasFlag(Mod.Sideband) => "Put a Relay on the straight branch to trigger Sideband.",
        Core.Bridge when S.Mods.HasFlag(Mod.Compressor) => "Pull both branches into a Bus with 3E for Compressor.",
        Core.Exciter when S.Mods.HasFlag(Mod.Overclock) => "Power a crossed Jitter with Dynamo’s 6E.",
        Core.Cascade when S.Mods.HasFlag(Mod.Short) => "Dead short can supply the second hit for free.",
        Core.ThinFilm => $"Deck {S.Cells.Count}   /   +{Deck.ThinBonus(S.Cells.Count)}E on singles",
        Core.Mirror => $"Inverse cells in deck   /   {S.Cells.Count(c => c.Has(Trait.Inverse))}",
        Core.Coupler => $"{Deck.Pairs(S.Cells)} link pairs   /   {(S.Cells.Count - Run.HandSize) / 2} full refills from reserve",
        Core.Crossover => $"{S.Rack.Board.Count(c => c?.Cross == true)} crossed parts on board",
        Core.WarmStart => "Starts on shot two",
        Core.Flyback => "Covers the first shortfall per shot",
        Core.Tandem => $"{S.Cells.Count(c => Math.Abs(c.Value) <= 5)} eligible singles in your deck of {S.Cells.Count}",
        Core.Latch => $"{Deck.Pairs(S.Cells)} pairs   /   {S.Cells.Count - Run.HandSize} reserve cells",
        Core.Polarizer => $"{S.Cells.Count(c => c.Value < 0)} negative leads available",
        Core.Bridge => $"{S.Rack.Board.Count(c => c?.Cross == true)} crossed now   /   Click OUT to cross a part",
        Core.Exciter => $"{S.Rack.Board.Count(c => c?.Kind == Part.Dynamo)} Dynamos wired   /   {S.Rack.Bench.Count(c => c?.Kind == Part.Dynamo)} on bench",
        Core.Cascade => S.Plans.Contains(Plan.Echo) ? "Echo can trigger the double on its free hit" :
            $"Twin cells {S.Cells.Count(c => c.Has(Trait.Twin))}   /   Cross two paths into one socket",
        _ => ""
    };

    // Historical comparisons use precisely the winning inputs and original rack.
    // Bought parts, workshop edits and rerolls cannot change the reference shot.
    (string Label, string Tip) OfferAdvice(Offer stock)
    {
        if (stock.Part is Part p)
        {
            var related = InstalledKits().FirstOrDefault(m => Kits.All[m].Part == p || (m, p) is
                (Mod.Sideband or Mod.Compressor, Part.Fork) or (Mod.Recall, Part.Vault) or (Mod.Resonance, Part.Relay));
            if (related != Mod.None)
            {
                var kit = Kits.All[related];
                return (kit.Name + " installed", kit.Detail + " " + kit.Hint);
            }
            if (p == Part.Dynamo && game.Cores.HasFlag(Core.Exciter))
                return ("Exciter installed", Core.Exciter.Description());
            var tip = p switch
            {
                Part.Bus => "Leave the opposite socket empty to pull the other lane in. Try Twin or Fork. One output restores Focus.",
                Part.Relay => "Try this on the new branch after a Fork, Twin or Crossover.",
                Part.Dice => "The number on the part shows this shot's roll, even on the bench. Moving it keeps that roll.",
                Part.Fork => "The straight path keeps full value. The new branch rounds half toward zero, keeping ±1 intact.",
                Part.Dynamo => "After Gain this can restore the five energy needed for full Focus.",
                Part.Fuse => "One or two Live layers discharge to Plain for ×2 or ×3. The Fuse stays intact. Other signals burn it for ×6. A burn triggers Salvage.",
                Part.Tap => "Try a low cell or a Live signal for +4 per later paid hit. Live also protects Fuse.",
                Part.Rectifier when (game.Cores & Core.Polarizer) != 0 => "Polarizer already converts negative inputs. Inverter can create another negative later.",
                Part.Rectifier => $"{CoreFit(Core.Mirror)}. Lead a pair with the negative cell to keep its sign.",
                _ => "Fit this part from the bench next round."
            };
            return ("", tip);
        }
        if (stock.Plan is not Plan plan) return ("", "");
        bool hasFuse = S.Rack.Board.Concat(S.Rack.Bench).Any(c => c?.Kind == Part.Fuse);
        string support = plan switch
        {
            Plan.Salvage when !hasFuse => "Needs a Fuse",
            Plan.Polarity when (S.Mods & Mod.Inverter) != 0 => "Pairs with Inverter",
            Plan.Polarity when S.Cells.All(c => c.Trait != Trait.Inverse) => "No negative leads",
            Plan.Return or Plan.Aftershock when last != null && !last.Events.Any(e => e.Kind == ActionKind.Hit && e.Generation > 0) => "Needs a copy hit",
            _ => ""
        };
        if (last == null || extraEnergy == null) return (support, "Passive for the rest of this run. Replay comparisons resume after your next clear.");
        if (!replays.TryGetValue(plan, out var replay))
        {
            replay = game.PreviewUpgrade(plan)!;
            replays[plan] = replay;
        }
        var difference = replay.Score - last.Score;
        var cash = replay.Cash - last.Cash;
        string detail = $"Replay of the clearing shot with this print alone added. Score {Num(last.Score)} → {Num(replay.Score)}, energy left {last.Energy} → {replay.Energy}, shot cash ${last.Cash} → ${replay.Cash}.";
        string info = difference != 0 ? $"Last shot  {difference:+#,0;-#,0}" :
            cash != 0 ? $"Last shot  {cash:+$0;-$0}" :
            replay.Energy != last.Energy ? $"Last shot  {replay.Energy - last.Energy:+0;-0}E" :
            "Last shot unchanged";
        if (plan == Plan.Flywheel) { info = $"Carry potential  {Math.Min(4, last.Energy)}E"; detail += " Single cells of magnitude 1–5 also stay in hand at 3E or more. Both effects end at the next deal."; }
        if (support != "") detail = support + ". " + detail;
        return (support != "" ? support : info, detail);
    }

    string CellFit(Cell cell)
    {
        bool Has(Part part) => S.Rack.Board.Concat(S.Rack.Bench).Any(c => c?.Kind == part);
        return cell.Trait switch
        {
            Trait.Twin when (S.Mods & Mod.Sideband) != 0 && Has(Part.Relay) => "Route the copy to Relay for Sideband.",
            Trait.Twin when (S.Mods & Mod.Compressor) != 0 && Has(Part.Bus) => "Merge at Bus with 3E for Compressor.",
            Trait.Live when (S.Mods & Mod.Reflow) != 0 && Has(Part.Fuse) => "Live prevents the ×6 burn.",
            Trait.Charged when (S.Mods & Mod.Overclock) != 0 && Has(Part.Dice) => "Covers the 3E Overclock surcharge.",
            _ when (S.Mods & Mod.Resonance) != 0 && S.Cells.Any(c => Kits.Resonant(new Feed(c, cell), S.Mods)) => "Matches a number for Resonance.",
            Trait.Charged when Has(Part.Turbine) => "Turbine can use the extra 3E.",
            Trait.Live when Has(Part.Fuse) => "Link two Live for a reusable ×3.",
            Trait.Live when Has(Part.Tap) => "Tap gives +4 per paid hit.",
            Trait.Live when Has(Part.Gain) => "Add Live hits before Gain.",
            Trait.Inverse when (game.Cores & Core.Polarizer) != 0 => "Lead negative for Polarizer ×3.",
            _ when Math.Abs(cell.Value) <= 5 && (game.Cores & Core.Tandem) != 0 => "Tandem doubles up this solo input.",
            Trait.Inverse when Has(Part.Rectifier) => "Lead negative into Rectifier.",
            Trait.Inverse when (game.Cores & Core.Mirror) != 0 => "Mirror adds a positive copy.",
            Trait.Twin when Has(Part.Bus) => "Merge both tracks at Bus.",
            Trait.Twin when Has(Part.Relay) => "Send the Twin copy to Relay.",
            Trait.Gold => "Two Gold cells pay $4 together.",
            _ when cell.Value is >= 1 and < 10 && Has(Part.Lens) => "In Lens range before other hits.",
            _ when cell.Trait == Trait.Inverse => "Link behind a positive lead.",
            _ when cell.Trait == Trait.Charged && ((S.Mods & Mod.Resonance) != 0 || (game.Cores & Core.Coupler) != 0) => "Adds 3E before link fees.",
            _ when cell.Trait == Trait.Charged => "Pays a mixed link's 3E.",
            _ when cell.Trait == Trait.Live => "Stack with another Live for +4.",
            _ => "Try routing both tracks into Bus."
        };
    }

    string EnergyAdvice()
    {
        int next = S.Capacity + 1;
        if (next > Shop.MaxCapacity) return "Maximum starting energy reached.";
        int deficit = game.NextSites.First().Round.Load == TestLoad.Sag ? 2 : 0;
        string note = $"Capacity {S.Capacity} → {next}E. Next round starts with {next - deficit}E before cell and core effects.";
        if (last == null || extraEnergy == null) return note;
        var paid = extraEnergy.Events.Where(e => e.Kind == ActionKind.Hit).Select(e => e.Slot).ToList();
        foreach (var hit in last.Events.Where(e => e.Kind == ActionKind.Hit)) paid.Remove(hit.Slot);
        var additions = paid.Distinct().Select(SlotName).ToArray();
        return note + $" Replaying the original clear with +1E gives {Num(last.Score)} → {Num(extraEnergy.Score)} points. " +
            (additions.Length == 0 ? "No extra part hits." : "Extra hits at " + string.Join(", ", additions) + ".");
    }

    string EditAdvice(Service service, Cell cell, int links)
    {
        if (service == Service.Expand) return EnergyAdvice();
        int delta = service == Service.Trim ? -1 : service == Service.Clone ? 1 : 0;
        int count = S.Cells.Count + delta;
        if (count < Run.HandSize) return "Keep at least five cells.";
        if (count > Shop.MaxDeck) return "Deck full. Replace a cell in the draft instead.";
        Cell after = service switch { Service.Boost => Deck.Boost(cell), Service.Charge => Deck.Charge(cell), _ => cell };
        int pairs = Deck.Pairs(S.Cells);
        int nextPairs = pairs + (service switch
        {
            Service.Trim => -links,
            Service.Clone => links + (cell.LinksWith(cell) ? 1 : 0),
            _ => Deck.Links(S.Cells, after, deckIndex) - links
        });
        string change = delta == 0 ? $"{cell.Trait} {cell.Value} → {after.Trait} {after.Value}. " : "";
        string risk = cell.Has(Trait.Inverse) && (service == Service.Trim || service == Service.Charge && !after.Has(Trait.Inverse)) &&
            S.Cells.Count(c => c.Has(Trait.Inverse)) == 1 ? "Last Inverse cell. Check Mirror or Polarizer before spending it. " : "";
        if (service == Service.Trim && S.Primed == deckIndex) risk += "Removes your guaranteed draw. ";
        if (service == Service.Boost && cell.Value is >= 7 and <= 9) risk += "Boosting loses the Lens triple. ";
        if ((game.Cores & Core.Tandem) != 0 && Math.Abs(cell.Value) <= 5 && Math.Abs(after.Value) > 5)
            risk += "Boosting loses the Tandem copy. ";
        if (count == Run.HandSize) risk += "No reserve for redraws. ";
        if ((game.Cores & Core.ThinFilm) != 0 || delta != 0) change += $"Thin Film would grant {Deck.ThinBonus(count)}E. ";
        if ((S.Mods & Mod.Resonance) != 0)
        {
            int ResonantPartners(Cell c) => S.Cells.Where((other, i) => i != deckIndex && Kits.Resonant(new Feed(c, other), S.Mods)).Count();
            int deltaMatches = service switch
            {
                Service.Clone => ResonantPartners(cell) + (cell.LinksWith(cell) ? 1 : 0),
                Service.Trim => -ResonantPartners(cell),
                _ => ResonantPartners(after) - ResonantPartners(cell)
            };
            if (deltaMatches != 0) change += $"Resonance pairs {deltaMatches:+0;-0}. ";
        }
        return risk + change + $"Deck pairs {pairs} → {nextPairs}. Reserve after dealing {count - Run.HandSize}.";
    }
}
