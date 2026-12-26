using Circuit;
using Godot;

namespace Works;

public partial class Machine
{
    static Vector2 Terminal(Station s) => new(124 + s.Index * 169, 300 + s.Lane * 114);
    static Color Band(Site site) => site switch
    {
        Site.Core => Violet,
        Site.Boss => Red,
        Site.Overload => Amber,
        Site.Reclaimer => Lime,
        Site.Intake => Ivory,
        _ => Sky
    };

    void Dispatch()
    {
        var focus = game.Grid.Find(stationId)!;
        var current = game.Current;
        var options = game.NextSites.ToArray();
        bool canEnter = game.CanEnter(focus);
        bool compare = focus.Site == Site.Core && focus.Index > S.Index;
        bool Locked(Station node) => node == focus && compare ? hardwire : game.Hardwired(node);
        var previewExits = compare ? game.Grid.Exits(focus, hardwire).ToArray() : [];
        bool Visited(Station node) => node.Index <= S.Index && S.Path[node.Index] == node.Lane;
        Bevel(new(14, 148, 1572, 654), Case);
        Text(41, 161, compare ? "CORE WIRING" : "GRID DISPATCH", 35, Milk, 265, bold);
        Lamp(329, 184, Amber, true, 7);
        Text(349, 172, compare ? "Select either core name or a circuit below. Hardwiring locks the next job.   [H] Swap" :
            Practicing ? "Select a station in column 02. Compare quotas and rewards below." :
            game.Shopping ? "Pick a lit station with the mouse or ↑ ↓. Inspect any other station to plan ahead." :
            "Inspect any station. Choose your route at the supply counter after each clear.", 20, Milk, 921);
        if (!Practicing) Button(1332, 163, 220, 42, game.Shopping && !peek ? "SHOP   [ESC]" : "BACK   [ESC]", Cmd.Close);
        Bevel(new(32, 218, 1536, 378), new("101922"), true);
        for (int i = 0; i < 76; i++)
            for (int j = 0; j < 18; j++) Box(49 + i * 20, 236 + j * 20, 2, 2, new("26313a"));
        for (int i = 0; i < 9; i++)
        {
            float x = 124 + i * 169;
            bool here = i == S.Index;
            var col = here ? Amber : i < S.Index ? Lime : Pale;
            Line(x - 68, 237, x - 38, 237, Steel, 2);
            Line(x + 38, 237, x + 68, 237, Steel, 2);
            Mid(x - 40, 227, 80, here ? "HERE" : $"{i + 1:00}", 16, col, mono);
        }

        // Overdraw live traces last, keeping crossings visually separate.
        var wires = from node in game.Grid.Stations
                    from dest in game.Grid.Exits(node, Locked(node))
                    let path = Visited(node) && Visited(dest)
                    let next = node == current && (game.Playing || game.Shopping)
                    let ahead = node == focus && focus.Index > S.Index
                    orderby path || next || ahead, dest == focus
                    select (node, dest, path, next, ahead);
        foreach (var (node, dest, path, next, ahead) in wires)
        {
            var a = Terminal(node) + new Vector2(59, 0);
            var b = Terminal(dest) - new Vector2(59, 0);
            var c = path ? Lime : next ? Amber : ahead ? Locked(node) ? Orange : Sky : Steel;
            bool active = next && dest == focus;
            Vector2[] trace = [a, a + new Vector2(10, 0), b - new Vector2(10, 0), b];
            DrawPolyline(trace, Black, 10, true);
            DrawPolyline(trace, c, active ? 6 : 3, true);
            if ((active || ahead) && !settings.Reduced)
            {
                var v = trace[1].Lerp(trace[2], time * 1.25f % 1f);
                Disc(v.X, v.Y, 6, c);
                Disc(v.X, v.Y, 3, Milk);
            }
        }

        foreach (var s in game.Grid.Stations)
        {
            var pos = Terminal(s);
            float x = pos.X - 59, y = pos.Y - 42;
            Rect2 panel = new(x, y, 118, 84);
            int route = Array.IndexOf(options, s);
            bool next = route >= 0 && game.Shopping;
            bool faded = s.Index <= S.Index && !Visited(s) || s.Index == S.Index + 1 && route < 0;
            bool chosen = focus == s;
            bool downstream = previewExits.Contains(s);
            if (compare && s.Index == focus.Index + 1 && !downstream) faded = true;
            var band = Band(s.Site);
            if (s.Site == Site.Core)
                for (int k = 0; k < 6; k++)
                {
                    Box(x + 11 + k * 18, y - 5, 6, 5, Steel);
                    Box(x + 11 + k * 18, y + 84, 6, 6, Steel);
                }
            Bevel(panel, chosen ? Ivory : Case);
            Box(x + 4, y + 4, 110, 21, band);
            if (s.Site == Site.Boss)
                for (int k = 0; k < 2; k++)
                    foreach (int offset in new[] { 0, 82 }) Line(x + 8 + offset + k * 10, y + 23, x + 16 + offset + k * 10, y + 6, Ink, 5);
            string kind = s.Site switch
            {
                Site.Boss => "BOSS",
                Site.Core => "CORE",
                Site.Overload => $"+${PowerGrid.ContractBonus}",
                Site.Foundry => "FREE PART",
                Site.Archive => "FREE PICK",
                Site.Reclaimer => "2 EDITS",
                Site.Intake => "START",
                _ => "SERVICE"
            };
            Mid(x + 4, y + 5, 110, next && s.Site != Site.Boss ? $"[{route + 1}] {kind}" : kind, 15, Ink, mono);
            if (s.Site == Site.Core && s.Index > S.Index)
            {
                if (chosen) Box(x + 7, y + (hardwire ? 52 : 27), 104, 25, hardwire ? Orange : Violet);
                Mid(x + 8, y + 29, 102, s.Core.Title().ToUpperInvariant(), 18, chosen ? Ink : Milk, bold);
                Mid(x + 8, y + 54, 102, s.Core.Alternate().Title().ToUpperInvariant(), 18, chosen ? Ink : Amber, bold);
            }
            else
            {
                string name = s.Site == Site.Core ? game.CoreAt(s).Title() : s.Name;
                Mid(x + 10, y + 28, 98, name.ToUpperInvariant(), 20, chosen ? Ink : Milk, bold);
                Mid(x + 7, y + 56, 104, Num(s.Round.Quota), 18, chosen ? Steel : Pale, mono);
            }
            if (s.Index > 0) Jack(x, y + 42, next ? Amber : Visited(s) ? Lime : Steel, 7);
            if (s.Index < 8) Jack(x + 118, y + 42, Visited(s) ? Lime : Steel, 7);
            if (faded && !chosen && !Over(panel)) Box(x - 7, y - 5, 132, 94, Alpha(Ink, .62f));
            if (downstream) Rim(panel.Grow(5), hardwire ? Orange : Sky, 3);
            if (chosen || Over(panel) || next || Visited(s))
                Rim(panel.Grow(5), Over(panel) ? Milk : next ? Amber : chosen ? band : Lime, chosen ? 4 : 2);
            Register(panel.Grow(5), Cmd.Station, s.Id, s.Site == Site.Core ? "" : s.Rule);
            if (s.Site == Site.Core && s.Index > S.Index)
                Register(new(x - 5, y + 52, 128, 37), Cmd.Alternate, s.Id);
        }

        Bevel(new(33, 610, 1534, 174), Ink, true);
        if (compare)
        {
            CoreWiring(focus, canEnter);
            return;
        }
        Color tint = Band(focus.Site);
        Box(42, 620, 7, 153, tint);
        Text(66, 631, $"ROUND {focus.Index + 1:00}   /   QUOTA {Num(focus.Round.Quota)}", 18, Pale, 294, mono);
        var core = game.CoreAt(focus);
        string label = focus.Site == Site.Core ? core.Title() : focus.Name;
        Text(65, 662, label.ToUpperInvariant(), 41, tint, 290, bold);
        string effect = focus.Site switch
        {
            Site.Core when game.Hardwired(focus) => "HARDWIRED",
            Site.Core when Visited(focus) && focus.Index >= S.GridStart => "INSTALLED",
            Site.Core => "OFFLINE",
            Site.Boss => "BOSS RULE",
            Site.Overload => "OVERLOAD CONTRACT",
            Site.Intake => "STARTING STATION",
            _ => "ON CLEAR"
        };
        Text(67, 729, effect, 18, tint, 297, mono);
        Wrap(374, 626, 735, focus.Site == Site.Core ? core.Description() : focus.Rule, focus.Inspected || focus.Site == Site.Boss ? 17 : 20, Milk);
        var exits = game.Grid.Exits(focus, game.Hardwired(focus)).Select(s => s.Name);
        if (focus.Site == Site.Core) Text(374, 701, CoreFit(core), 18, Violet, 726);
        else if (canEnter && focus.Site is Site.Foundry or Site.Archive)
        {
            var offers = game.ServicePreview(focus).ToArray();
            var names = offers.Select(o => o.Part is Part p ? Catalog.Parts[p].Name : Catalog.Prints[o.Plan!.Value].Name);
            Text(374, 701, "Opening stock   /   " + string.Join("    •    ", names), 18, Lime, 726);
            Register(new(369, 699, 736, 28), Cmd.Info, tip: "Guaranteed options before rerolling. " +
                string.Join(" ", offers.Select(o => o.Part is Part p ? Catalog.Parts[p].Detail : Catalog.Prints[o.Plan!.Value].Detail)));
        }
        else Text(374, 701, ServiceFit(focus), 18, Lime, 726);
        if (focus.Inspected) Text(374, 680, $"Shot one   /   Meet the order or earn half above {Num(focus.Round.Quota / 2)}.", 17, Amber, 732);
        string routeInfo = focus.Index == 8 ? "Final station" : (game.Hardwired(focus) ? "Locked   /   " : "Feeds   /   ") + string.Join("   •   ", exits);
        Text(374, 731, routeInfo + "     /     Order   " + game.RoundAt(focus).Request, 18, Sky, 726);
        if (game.Shopping)
        {
            Button(1142, 636, 393, 70, "CONNECT   [ENTER]", Cmd.Next,
                canEnter ? "Begin this round. All unspent cash carries over." : "Only lit traces conduct.", color: Orange, size: 29, enabled: canEnter);
            if (!Practicing) LeaveNotice(canEnter, 727);
        }
        else Button(1142, 661, 393, 70, "BACK   [G]", Cmd.Close, color: Ivory, size: 26);
    }

    void LeaveNotice(bool canEnter, float y)
    {
        string text = !canEnter ? "Choose a station on a lit trace." :
            LastKitShop && game.KitOffers.Count > 0 ? "Last chance for this batch of mod kits [K]." :
            S.Credits > 0 ? $"Leaving now forfeits {S.Credits} free {(S.Credits == 1 ? "action" : "actions")}." :
            S.SpliceReady ? "Unused free splice. Esc returns to shop." : "Esc returns to the shop.";
        Mid(1139, y, 399, text, 18, S.Credits > 0 || LastKitShop && game.KitOffers.Count > 0 ? Amber : Pale);
    }

    string ServiceFit(Station s) => s.Site switch
    {
        Site.Boss => BossPrep(s.Round.Load),
        Site.Reclaimer => $"{S.Cells.Count} cells   /   {Deck.Pairs(S.Cells)} pairs   /   Room to cut {Math.Min(2, S.Cells.Count - Run.HandSize)}",
        Site.Foundry => $"{S.Rack.Bench.Count(c => c == null)} spare bench slots   /   A full bench needs a sale",
        Site.Archive => $"{Catalog.Prints.Count - S.Plans.Count} unowned blueprints   /   Rerolls keep the credit",
        Site.Overload => $"Extra output needed   +{Num(s.Round.Quota - s.BaseQuota)}   /   Current best shot   {Num(S.Best)}",
        _ => ""
    };

    void CoreWiring(Station node, bool canEnter)
    {
        // Compare both rules and the jobs they lead to before committing a lane.
        for (int i = 0; i < 2; i++)
        {
            bool locked = i == 1, selectedMode = locked == hardwire;
            Core core = locked ? node.Core.Alternate() : node.Core;
            var jobs = game.Grid.Exits(node, locked).ToArray();
            float y = 619 + i * 81;
            var row = new Rect2(44, y, 1072, 74);
            Color accent = locked ? Orange : Violet;
            Bevel(row, selectedMode ? Case : Ink, !selectedMode, 2);
            if (Over(row) || selectedMode) Rim(row, Over(row) ? Milk : accent, 2);
            Lamp(66, y + 37, accent, selectedMode, 7);
            Text(86, y + 8, locked ? "HARDWIRE" : "STANDARD", 16, accent, 137, mono);
            Text(85, y + 28, core.Title().ToUpperInvariant(), 29, Milk, 141, bold);
            Wrap(243, y + 5, 557, core.Description(), 17, Milk);
            string fit = CoreFit(core);
            if (core == Core.Polarizer)
            {
                int target = game.PolarizerTarget;
                fit = target < 0 ? "No Plain cells to convert. " + fit :
                    $"Cell {target + 1}   /   Plain {S.Cells[target].Value} → Inverse −{S.Cells[target].Value} for this run";
            }
            Text(243, y + 49, fit, 16, Sky, 557);
            Box(814, y + 9, 2, 55, Steel);
            Text(834, y + 10, locked ? $"R{node.Index + 2}   LOCKED" : $"R{node.Index + 2}   CHOOSE LATER", 16, accent, 262, mono);
            string names = string.Join("   /   ", jobs.Select(s => s.Name));
            if (locked) names += $"   •   {Num(jobs[0].Round.Quota)} quota";
            Text(834, y + 35, names, 20, Milk, 264);
            Register(row, Cmd.Wiring, i, string.Join(" ", jobs.Select(s => $"{s.Name} — {s.Rule}")));
        }

        Mid(1137, 619, 406, $"ROUND {node.Index + 1:00}   /   QUOTA {Num(node.Round.Quota)}", 19, Milk, mono);
        string order = (node.Inspected ? "Shot one inspection" : "Order") + "   /   " + game.RoundAt(node, hardwire).Request;
        Mid(1137, 643, 406, order, 17, node.Inspected ? Amber : Pale);
        if (canEnter)
        {
            string name = (hardwire ? node.Core.Alternate() : node.Core).Title().ToUpperInvariant();
            Button(1142, 670, 393, 62, $"INSTALL {name}   [ENTER]", Cmd.Next,
                hardwire ? "Replace the standard rule and commit to the single orange exit." :
                "Install the standard rule. Pick either blue exit after clearing.", color: Orange, size: 30);
            LeaveNotice(true, 747);
        }
        else
        {
            Button(1142, 670, 393, 62, "BACK   [ESC]", Cmd.Close, color: Ivory, size: 25);
            Mid(1137, 747, 406, $"Inspect only. Choose after round {node.Index}.", 17, Pale);
        }
    }
}
