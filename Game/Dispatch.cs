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
        bool canEnter = game.Shopping && PowerGrid.Connects(current, focus);
        bool Visited(Station node) => node.Index <= S.Index && S.Path[node.Index] == node.Lane;
        Bevel(new(14, 148, 1572, 654), Case);
        Text(41, 161, "GRID DISPATCH", 35, Milk, 265, bold);
        Lamp(329, 184, Amber, true, 7);
        Text(349, 172, game.Shopping ? "Pick a lit station with the mouse or ↑ ↓. Inspect any other station to plan ahead." :
            "Inspect any station. Choose your route at the supply counter after each clear.", 20, Milk, 921);
        Button(1332, 163, 220, 42, game.Shopping && !peek ? "SHOP   [ESC]" : "BACK   [ESC]", Cmd.Close);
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
                    from dest in game.Grid.Exits(node)
                    let path = Visited(node) && Visited(dest)
                    let next = node == current && (game.Playing || game.Shopping)
                    let ahead = node == focus && focus.Index > S.Index
                    orderby path || next || ahead, dest == focus
                    select (node, dest, path, next, ahead);
        foreach (var (node, dest, path, next, ahead) in wires)
        {
            var a = Terminal(node) + new Vector2(59, 0);
            var b = Terminal(dest) - new Vector2(59, 0);
            var c = path ? Lime : next ? Amber : ahead ? Sky : Steel;
            bool active = next && dest == focus;
            Vector2[] trace = [a, a + new Vector2(10, 0), b - new Vector2(10, 0), b];
            DrawPolyline(trace, Black, 10, true);
            DrawPolyline(trace, c, active ? 6 : 3, true);
            if (active || ahead)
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
                Site.Overload => "RISK",
                Site.Intake => "START",
                _ => "SERVICE"
            };
            Mid(x + 4, y + 5, 110, next && s.Site != Site.Boss ? $"[{route + 1}] {kind}" : kind, 15, Ink, mono);
            Mid(x + 10, y + 28, 98, s.Name.ToUpperInvariant(), 20, chosen ? Ink : Milk, bold);
            Mid(x + 7, y + 56, 104, Num(s.Round.Quota), 18, chosen ? Steel : Pale, mono);
            if (s.Index > 0) Jack(x, y + 42, next ? Amber : Visited(s) ? Lime : Steel, 7);
            if (s.Index < 8) Jack(x + 118, y + 42, Visited(s) ? Lime : Steel, 7);
            if (faded && !chosen && !Over(panel)) Box(x - 7, y - 5, 132, 94, Alpha(Ink, .62f));
            if (chosen || Over(panel) || next || Visited(s))
                Rim(panel.Grow(5), Over(panel) ? Milk : next ? Amber : chosen ? band : Lime, chosen ? 4 : 2);
            Register(panel.Grow(5), Cmd.Station, s.Id);
        }

        Bevel(new(33, 610, 1534, 174), Ink, true);
        Color tint = Band(focus.Site);
        Box(42, 620, 7, 153, tint);
        Text(66, 631, $"ROUND {focus.Index + 1:00}   /   QUOTA {Num(focus.Round.Quota)}", 18, Pale, 294, mono);
        Text(65, 662, focus.Name.ToUpperInvariant(), 41, tint, 290, bold);
        string effect = focus.Site switch
        {
            Site.Core => "INSTALL FOR THE RUN",
            Site.Boss => "BOSS RULE",
            Site.Overload => "OVERLOAD CONTRACT",
            Site.Intake => "STARTING STATION",
            _ => "ON CLEAR"
        };
        Text(67, 729, effect, 18, tint, 297, mono);
        Wrap(374, 631, 735, focus.Rule, focus.Inspected ? 17 : 22, Milk);
        var exits = game.Grid.Exits(focus).Select(s => s.Name);
        if (focus.Site == Site.Core) Text(374, 701, CoreFit(focus.Core), 18, Violet, 726);
        if (focus.Inspected) Text(374, 680, $"Shot one   /   Meet the order or earn half above {Num(focus.Round.Quota / 2)}.", 17, Amber, 732);
        string routeInfo = focus.Index == 8 ? "Final station" : "Feeds   /   " + string.Join("   •   ", exits);
        Text(374, 731, routeInfo + "     /     Order   " + game.RoundAt(focus).Request, 18, Sky, 726);
        if (game.Shopping)
        {
            Button(1142, 636, 393, 70, "CONNECT   [ENTER]", Cmd.Next,
                canEnter ? "Begin this round. All unspent cash carries over." : "Only lit traces conduct.", color: Orange, size: 29, enabled: canEnter);
            Mid(1139, 727, 399, !canEnter ? "Choose a station on a lit trace." : S.Credits > 0 ?
                $"Leaving now forfeits {S.Credits} free {(S.Credits == 1 ? "action" : "actions")}." : S.SpliceReady ? "Unused free splice. Esc returns to shop." : "Esc returns to the shop.", 18, S.Credits > 0 ? Amber : Pale);
        }
        else Button(1142, 661, 393, 70, "BACK   [G]", Cmd.Close, color: Ivory, size: 26);
    }
}
