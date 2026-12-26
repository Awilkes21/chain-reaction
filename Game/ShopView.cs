using Circuit;
using Godot;

namespace Works;

public partial class Machine
{
    static string Partners(int count) => count == 1 ? "1 partner" : $"{count} partners";

    void Storefront()
    {
        Bevel(new(14, 148, 1572, 654), Case);
        Text(41, 168, "SUPPLY COUNTER", 35, Milk, 360, bold);
        var payout = game.Reward;
        string contract = payout.Contract > 0 ? $"   +   ${payout.Contract} risk" : "";
        Text(343, 161, $"${payout.Base} base   +   ${payout.Speed} speed   +   ${payout.Order} order{contract}    =    ${S.LastReward}", 21, Lime, 622);
        string bonus = S.Credits == 0 ? "Clear early for $1 per unused shot." : game.Current.Site switch
        {
            Site.Reclaimer => $"Reclaimer   /   {S.Credits} free {(S.Credits == 1 ? "action" : "actions")} left. Remove or boost a cell.",
            Site.Foundry => "Foundry   /   Take one part free.",
            _ when game.FreePart => "Archive   /   All blueprints owned. Take one part free.",
            _ => "Archive   /   Take one blueprint free."
        };
        if (S.SpliceReady) bonus = "Free splice available. Your first draft starts in the next hand.";
        else if (S.Primed is int at) bonus = $"Next hand guaranteed   /   {CellName(S.Cells[at])}";
        Text(344, 191, bonus, 18, S.Credits > 0 || S.SpliceReady || S.Primed != null ? Amber : Pale, 618);
        bool kits = game.KitOffers.Count > 0;
        Button(993, 164, kits ? 161 : 240, 45, "VIEW CIRCUIT", Cmd.Peek, "Inspect your layout before buying.");
        Button(kits ? 1166 : 1252, 164, kits ? 149 : 298, 45, "REROLL   $" + game.RollCost, Cmd.Reroll, "Replace unsold stock. Cost increases by $1 each time.", enabled: S.Cash >= game.RollCost);
        if (kits)
            Button(1327, 164, 223, 45, $"MOD KITS   ${Kits.Price}   [K]", Cmd.Kits,
                "Choose one part with a permanent rule. Rerolling stock leaves kits unchanged.", color: Orange);
        for (int i = 0; i < 6; i++)
        {
            float x = 41 + 255 * i;
            var o = S.Stock[i];
            Bevel(new(x, 228, 236, 231), Ink, true);
            if (o == null) { Mid(x + 7, 323, 222, "SOLD", 29, Steel, bold); continue; }
            string type, name, detail;
            Color color;
            if (o.Part is Part p)
            {
                var spec = Catalog.Parts[p];
                type = $"PART     /     {PartCost(p)} E";
                name = spec.Name;
                detail = PartTip(p);
                color = Face(p);
            }
            else if (o.Plan is Plan plan)
            {
                type = "BLUEPRINT";
                var print = Catalog.Prints[plan];
                name = print.Name;
                detail = print.Detail;
                color = Sky;
            }
            else
            {
                type = "CELL DRAFT";
                name = S.SpliceReady ? "Free splice" : "Choose one";
                detail = "";
                color = Lime;
                for (int j = 0; j < S.Draft.Length; j++)
                {
                    Cell c = S.Draft[j];
                    Box(x + 15, 312 + j * 27, 206, 23, Tint(c.Trait));
                    Text(x + 24, 314 + j * 27, $"{c.Value,3}   {c.Trait.ToString().ToUpperInvariant()}", 16, Ink, 184, mono);
                }
            }
            Box(x + 6, 234, 224, 29, color);
            Text(x + 17, 239, type, 16, Ink, 195, mono);
            Text(x + 16, 270, name.ToUpperInvariant(), 28, Milk, 207, bold);
            if (o.Cell != null)
            {
                Button(x + 14, 403, 206, 41, S.SpliceReady ? "DRAFT  /  SPLICE" : "OPEN DRAFT", Cmd.Draft,
                    S.SpliceReady ? "Add or swap for $3, or splice a trait for free. Your pick starts in the next hand. Use it before leaving." : "Choose one of three cells to add or swap. Only the purchase costs cash.", color: Lime);
                continue;
            }
            var advice = OfferAdvice(o);
            float bottom = Wrap(x + 16, 308, 203, detail, 17, Pale);
            if (advice.Label != "" && bottom <= 378) Text(x + 16, 377, advice.Label, 16, Amber, 203);
            Register(new(x + 6, 234, 224, 166), Cmd.Info, tip: advice.Tip);
            int price = game.Price(o);
            bool full = o.Part != null && !Rack.Bench.Contains(null);
            bool shortCash = S.Cash < price;
            string buy = full ? "BENCH FULL" : shortCash ? $"NEED ${price - S.Cash} MORE" :
                price == 0 ? "TAKE FREE" : "BUY    $" + price;
            string purchaseTip = full ? $"Sell a spare to make room. Price ${price}. " :
                shortCash ? $"Costs ${price}. Sell spares for $1 each. " : "";
            Button(x + 14, 403, 206, 41, buy, Cmd.Buy, purchaseTip + advice.Tip, i,
                price == 0 ? Lime : Ivory, 19, !shortCash && !full);
        }
        Bevel(new(40, 477, 950, 229), Ink, true);
        string pressLabel = S.PressUsed ? "PRESS USED" : game.RareCell != null ? "PRESS  •  RARE  [C]" : "CELL PRESS  [C]";
        Button(57, 484, 182, 33, pressLabel, Cmd.Press,
            S.PressUsed ? "The press resets at the next shop." : "Once per shop. Trim for free, etch, fuse, split or take a rare cell. Separate from the draft.",
            color: game.RareCell != null ? Violet : Amber, size: 17, enabled: !S.PressUsed);
        int n = S.Cells.Count;
        string Chance(int count)
        {
            int reserved = S.Primed != null && (count == n || deckIndex != S.Primed) ? 1 : 0;
            return $"{(Run.HandSize - reserved) * 100d / (count - reserved):0}%";
        }
        bool cut = n > Run.HandSize && Over(new(426, 641, 174, 46));
        Text(253, 492, cut ? $"Remove   /   {n} → {n - 1} cells    •    {Chance(n)} → {Chance(n - 1)} opening draw" :
            S.Primed != null ? $"{n} cells   /   1 guaranteed   /   {Chance(n)} per other cell" : $"{n} cells   /   {Chance(n)} opening draw per cell", 17, cut ? Lime : Pale, 409);
        Register(new(249, 484, 414, 34), Cmd.Info, tip: S.Primed != null ? "The marked cell always starts in hand. Other cells compete for the remaining four places." : "Each individual cell has this chance to be in your five-cell starting hand. Removing weak cells raises it for every cell you keep.");
        var chosen = S.Cells[deckIndex];
        int links = Deck.Links(S.Cells, chosen, deckIndex);
        string reserve = cut ? $"−{links} links   /   {n - 1 - Run.HandSize} reserve" : $"{Partners(links)}   /   {n - Run.HandSize} reserve";
        Text(682, 492, reserve, 17, Sky, 282);
        for (int i = 0; i < S.Cells.Count; i++)
        {
            float x = 60 + i % 12 * 76, y = 526 + i / 12 * 54;
            var cell = S.Cells[i];
            var box = new Rect2(x, y, 65, 45);
            CellTile(box, cell, Cmd.Deck, i, i == S.Primed);
            if (i == deckIndex) Rim(box.Grow(3), Orange, 3);
            else if (S.Cells[deckIndex].LinksWith(cell)) Rim(box.Grow(3), Sky, 2);
        }
        string[] verbs = ["+3 VALUE", "COPY", "REMOVE", "CHARGE", "+1 ENERGY"];

        for (int i = 0; i < verbs.Length; i++)
        {
            var service = (Service)i;
            int cost = game.Price(service);
            bool possible = service switch
            {
                Service.Trim => n > Run.HandSize,
                Service.Clone => n < Shop.MaxDeck,
                Service.Boost => Math.Abs(S.Cells[deckIndex].Value) < 30,
                Service.Charge => S.Cells[deckIndex].Trait != Trait.Charged,
                _ => S.Capacity < Shop.MaxCapacity
            };
            string fee = cost == 0 ? "FREE" : "$" + cost;
            string tip = Over(new(58 + 184 * i, 641, 174, 46)) ? EditAdvice(service, chosen, links) : "";
            Button(58 + 184 * i, 641, 174, 46, $"{verbs[i]}  {fee}", Cmd.Service, tip, i,
                cost == 0 ? Amber : i == 4 ? Lime : null, 17, cost <= S.Cash && possible);
        }
        Bevel(new(1008, 477, 541, 229), Ink, true);
        Text(1025, 490, "SPARE PARTS", 20, Milk);
        Text(1199, 493, "Click a spare to sell for $1", 17, Pale, 315);
        for (int i = 0; i < 8; i++)
        {
            float x = 1027 + i % 4 * 127, y = 531 + i / 4 * 77;
            var chip = S.Rack.Bench[i];
            if (chip == null) { Bevel(new(x, y, 113, 64), Case, true); continue; }
            Button(x, y, 113, 64, Catalog.Parts[chip.Kind].Name, Cmd.Sell, "Sell this spare for $1. " + PartTip(chip.Kind), i, Face(chip.Kind), 17);
        }
        var next = game.NextSites.First();
        string feature = next.Site switch
        {
            Site.Boss => $"BOSS   /   {next.Name.ToUpperInvariant()}",
            Site.Core => "CHOOSE CORE WIRING",
            _ when game.Hardwired(game.Current) => $"LOCKED   /   {next.Name.ToUpperInvariant()}",
            _ => $"CHOOSE A ROUTE   /   {game.NextSites.Count()} EXITS"
        };
        Text(45, 720, feature, 23, Milk, 370, mono);
        Text(45, 754, "Order  /  " + game.RoundAt(next).Request, 17, Sky, 374);
        if (next.Site == Site.Boss)
        {
            string hint = next.Round.Load == TestLoad.Limiter && Deck.Pairs(S.Cells) == 0
                ? "No link pairs. End on one output with 5+ energy for full power next shot, or make a pair in the workshop." : next.Rule;
            if (next.Round.Load == TestLoad.Breaker)
            {
                Text(439, 720, BossPrep(next.Round.Load), 19, Amber, 685);
                Text(439, 754, "Then the busiest part each shot trips for one shot. Keep a spare.", 17, Milk, 682);
            }
            else Wrap(439, 719, 683, hint, 18, Amber);
        }
        else if (game.Hardwired(game.Current))
        {
            Text(439, 720, $"{game.CoreAt(game.Current).Title()}   /   Next quota {Num(next.Round.Quota)}", 20, Amber, 672);
            Text(439, 754, next.Rule, 17, Milk, 682);
        }
        else if (next.Site == Site.Core)
        {
            Text(439, 720, "Standard keeps two exits. Hardwire swaps the rule and locks the route.", 19, Amber, 685);
            Text(439, 754, string.Join("     /     ", game.NextSites.Select(s => $"{s.Name} or {s.Core.Alternate().Title()}")), 17, Milk, 682);
        }
        else
        {
            Text(439, next.Inspected ? 720 : 739, string.Join("    /    ", game.NextSites.Select(s => s.Name)), 20, Amber, 672);
            if (next.Inspected) Text(439, 754, "Shot one   /   Meet the order for full credit past 50% of quota.", 17, Milk, 682);
        }
        Button(1162, 722, 387, 60, "ROUTE GRID   [ENTER]", Cmd.Grid, "Inspect stations and choose a route. Cash carries over.", color: Orange, size: 25);
    }

    // Moving the pointer redraws the panel. Reuse results while this draft is open.
    readonly Dictionary<(Cell, bool), long> draftScores = [];
    long Solo(Cell cell, bool add = false)
    {
        var key = (cell, add);
        if (!draftScores.TryGetValue(key, out var score)) draftScores[key] = score = game.TestCell(cell, add).Score;
        return score;
    }

    readonly Dictionary<(Cell, int?), PairTest?> pairs = [];
    void DrawPair(int x, Cell candidate, int? replace = null)
    {
        var key = (candidate, replace);
        if (!pairs.TryGetValue(key, out var best)) pairs[key] = best = game.BestLink(candidate, replace);
        string line = best is PairTest link ?
            $"Pair {Num(link.Score)}   /   {link.Lead.Trait} {link.Lead.Value} + {link.Partner.Trait} {link.Partner.Value}" : "No compatible pair";
        Text(x, 666, line, 16, best == null ? Pale : Amber, 356);
    }
    void DraftSheet()
    {
        int price = S.Stock[5]!.Price;
        bool splice = S.SpliceReady;
        Text(234, 186, splice ? "Pick one. Add or replace at full value, or splice the trait onto a cell below." :
            "Pick one cell to add to your deck or replace a cell below.", 22, Milk, 1122);
        Text(234, 214, splice ? "Splice lowers the target’s magnitude by 2 (minimum 1). Any pick starts in the next hand." :
            "Compare partners before replacing a cell. Blue outlines mark matches.", 18, splice ? Amber : Pale, 1122);
        for (int i = 0; i < S.Draft.Length; i++)
        {
            Cell choice = S.Draft[i];
            float x = 236 + i * 382;
            Rect2 card = new(x, 246, 359, 167);
            Bevel(card, Over(card) ? Steel : Case);
            if (draftIndex == i) Rim(card.Grow(4), Orange, 3);
            Box(x + 7, 253, 345, 51, Tint(choice.Trait));
            Text(x + 20, 265, $"[{i + 1}]   {choice.Trait.ToString().ToUpperInvariant()}", 22, Ink, 241, mono);
            Mid(x + 264, 257, 77, choice.Value.ToString(), 32, Ink, bold);
            Wrap(x + 17, 317, 326, choice.Trait.Describe(), 17, Milk);
            Text(x + 17, 358, Partners(Deck.Links(S.Cells, choice)) + "   /   Solo " + Num(Solo(choice)), 17, Sky, 321);
            Text(x + 17, 382, CellFit(choice), 16, Amber, 323);
            Register(card, Cmd.Offer, i);
        }
        Text(234, 445, $"YOUR DECK    /    {S.Cells.Count} CELLS", 19, Milk, 338, mono);
        var pick = S.Draft[draftIndex];
        // Compare on hover. Only a click changes the slot used at checkout.
        static Rect2 TargetBox(int i) => new(235 + i % 12 * 95, 489 + i / 12 * 70, 81, 55);
        int target = deckIndex;
        for (int i = 0; i < S.Cells.Count; i++)
            if (Over(TargetBox(i))) { target = i; break; }
        bool preview = target != deckIndex;
        var old = S.Cells[target];
        int before = Deck.Links(S.Cells, old, target);
        var tuned = Deck.Splice(old, pick.Trait);
        bool checkingSplice = splice && old.Trait != pick.Trait && (preview || Over(new(1000, 621, 362, 140)));
        string instruction = preview ? $"Previewing {CellName(old)}. Click to select." : "Hover to compare. Click to select.";
        Text(560, 445, instruction + (checkingSplice ? " Blue matches the splice." : " Blue matches the draft."), 18, Sky, 804);
        for (int i = 0; i < S.Cells.Count; i++)
        {
            var c = S.Cells[i];
            var box = TargetBox(i);
            CellTile(box, c, Cmd.Deck, i);
            if (i == target) Rim(box.Grow(4), preview ? Milk : Orange, 3);
            else if ((checkingSplice ? tuned : pick).LinksWith(c)) Rim(box.Grow(4), Sky, 3);
        }
        int keep = Deck.Links(S.Cells, pick, target);
        bool losesInverse = old.Has(Trait.Inverse) && pick.Trait != Trait.Inverse && S.Cells.Count(c => c.Has(Trait.Inverse)) == 1;
        Text(236, 620, S.Cells.Count >= Shop.MaxDeck ? "Deck full" : $"{S.Cells.Count + 1} cells    /    {S.Cells.Count + 1 - Run.HandSize} reserve", 18, Pale, 353);
        if (S.Cells.Count < Shop.MaxDeck) Text(236, 643, $"Solo {Num(Solo(pick, true))}    /    {Partners(Deck.Links(S.Cells, pick))}", 18, Sky, 353);
        if (S.Cells.Count < Shop.MaxDeck) DrawPair(236, pick);
        Text(618, 620, $"{CellName(old)}   →   {pick.Trait} {pick.Value}", 18, Milk, 350);
        DrawPair(618, pick, target);
        Text(618, 643, $"Solo {Num(Solo(old))} → {Num(Solo(pick))}   /   Links {before} → {keep}", 18, Sky, 350);
        Button(236, 691, 360, 64, $"ADD   ${price}", Cmd.Add, color: Ivory, size: 23, enabled: S.Cash >= price && S.Cells.Count < Shop.MaxDeck);
        Button(618, 691, 360, 64, $"REPLACE   ${price}", Cmd.Replace, "Replaces the whole cell, including any etch or bond.", color: Ivory, size: 23, enabled: S.Cash >= price && old != pick);
        if (splice)
        {
            bool valid = old.Trait != pick.Trait;
            if (valid) DrawPair(1000, tuned, target);
            Text(1000, 620, valid ? $"{CellName(old)}   →   {CellName(tuned)}" : "Already this trait", 18, Milk, 360);
            Text(1000, 643, valid ? $"Solo {Num(Solo(old))} → {Num(Solo(tuned))}   /   Links {before} → {Deck.Links(S.Cells, tuned, target)}" : "Select a different target", 18, Sky, 360);
            Button(1000, 691, 360, 64, "SPLICE   FREE", Cmd.Splice, valid ? "Change the lead trait. Keep etch or bond. Lose 2 magnitude, down to 2 if fused or 1 otherwise." : "Choose a cell with a different trait.", color: Lime, size: 23, enabled: valid);
        }
        else Wrap(1000, 637, 357, "Free splices after Intake, Brownout and Ratchet.", 19, Pale);
        Text(236, 763, "Fresh circuit and current cores. Best pair shown lead first. Station rules excluded.", 16, Pale, losesInverse ? 550 : 1090);
        if (losesInverse) Text(803, 763, old.Bond == Trait.Inverse ? "Replacing loses the last Inverse. Splicing keeps the bond." : "Last Inverse. Mirror loses its target.", 16, Amber, 563);
    }
}
