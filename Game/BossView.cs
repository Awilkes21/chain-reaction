using Circuit;
using Godot;
using ActionKind = Circuit.ActionKind;

namespace Works;

public partial class Machine
{
    static Color BossTint(TestLoad load) => load switch
    {
        TestLoad.Tax or TestLoad.Sag => Amber,
        TestLoad.Inspector or TestLoad.PhaseShift => Sky,
        TestLoad.Resonance or TestLoad.Switchback => Violet,
        TestLoad.Limiter or TestLoad.Backpressure => Orange,
        _ => Red
    };

    // Show something actionable with the player's current deck and installed hardware.
    string BossPrep(TestLoad load)
    {
        bool Own(Part p) => S.Rack.Board.Concat(S.Rack.Bench).Any(c => c?.Kind == p);
        bool branch = Own(Part.Fork) || S.Cells.Any(c => c.Has(Trait.Twin));
        return load switch
        {
            TestLoad.Sag => "Use a Charged cell for +3E or put Dynamo before your expensive parts.",
            TestLoad.Breaker when S.Index == 4 && game.Shopping => BreakerWarning(S.Rack),
            TestLoad.Breaker => Own(Part.Coil) || Own(Part.Delay) || Own(Part.Vault)
                ? "In round five protect your multiplier by feeding a spare more often. Hits on benched parts count."
                : "Keep a spare multiplier. The part with the most hits in round five starts offline.",
            TestLoad.Backpressure => "Favor free parts and single pulses. Refunds restore energy. They don’t erase spending.",
            TestLoad.PhaseShift => "Aim at B first. Click the last part’s OUT jack to switch outlets without moving the chain.",
            TestLoad.Thermal => "Keep a cold spare for later shots. Heat follows the part to the bench.",
            TestLoad.Friction => "Leave room to move your first part. The penalty stays on the socket.",
            TestLoad.Tax => "Leave a gap at the start of your chain. Cross a part from the other inlet to collect.",
            TestLoad.Resonance => S.Cells.Select(c => c.Trait).Distinct().Count() < 2
                ? "Only one lead trait. Splice a different trait or add a cell before the fight."
                : "Save a second lead trait. A link partner, bond or etch cannot change the lead trait.",
            TestLoad.Inspector => branch
                ? "Use a Twin or Fork for both stamps. Keep the two outputs separate until you pass."
                : "Cross your last part between shots. A positive score on each outlet earns both stamps.",
            TestLoad.Switchback => branch
                ? "Open with one pulse. Save a Twin or bench the Fork for the next shot."
                : "Bring a Fork or Twin for the second shot. A Bus can merge the signals again.",
            TestLoad.Limiter => Deck.Pairs(S.Cells) == 0
                ? "No pairs in the deck. Make a link in the press or finish on one output with 5E."
                : "Save a pair to switch feeds. One output with 5E left also restores full power.",
            _ => ""
        };
    }

    static string BreakerWarning(Layout rack)
    {
        int slot = Run.BreakerTarget(rack);
        if (slot < 0) return "No surviving part has worked yet. No opening outage.";
        var chip = rack.At(slot)!;
        string location = slot < Circuit.Engine.Slots ? SlotName(slot) : $"spare {slot - Circuit.Engine.Slots + 1}";
        return $"Breaker target   /   {Catalog.Parts[chip.Kind].Name} at {location}   •   {chip.Hits} {(chip.Hits == 1 ? "hit" : "hits")}. Offline on the first shot.";
    }

    int BossShot => S.Used;
    BossState Memory => S.BossState;

    string BossHint(Result? r)
    {
        var load = game.Round.Load;
        if (r == null || peek) return load.Describe();
        int slot = Array.FindIndex(r.Board, c => c?.Tripped == true);
        bool more = BossShot < Run.Shots - 1 && S.Points + r.Score < game.Round.Quota;
        return load switch
        {
            TestLoad.Breaker when !more => "Final firing. A trip cannot affect the next round.",
            TestLoad.Breaker when slot >= 0 => $"Next outage   /   {SlotName(slot)}   {Catalog.Parts[r.Board[slot]!.Kind].Name}. Keep a spare ready or change hit order.",
            TestLoad.Breaker => "No part trips. Any disabled part returns after firing.",
            TestLoad.Backpressure => $"Parts spend {r.Spent}E   /   {Memory.SafeSpend()}E safe. " +
                (r.NextBoss.Pressure == 0 ? "No penalty." : $"−{Memory.Excess(r.Spent) * 10}% on this shot.") +
                (more ? $" Next budget {r.NextBoss.SafeSpend()}E." : ""),
            TestLoad.PhaseShift => $"Aim your strongest output at {(BossShot == 1 ? "A" : "B")}. Click the last OUT jack to swap tracks.",
            TestLoad.Tax => TaxHint(r, more),
            TestLoad.Resonance => $"{r.NextBoss.LastTrait} lead   /   " + (Memory.LastTrait == r.NextBoss.LastTrait ? "Repeat earns 60%." :
                Memory.LastTrait != null ? "New trait earns 125%." : r.NextBoss.LastTrait == Trait.Plain ? "Plain earns 60%." : "Full credit.") +
                (more ? " Save a different lead." : ""),
            TestLoad.Inspector when Memory.Tracks == 3 => "Both stamps secured. Full production credited.",
            TestLoad.Inspector when r.NextBoss.Tracks == 3 => "This shot completes the inspection and earns full credit.",
            TestLoad.Inspector => $"Cap {Num(BossState.StampLimit(game.Round.Quota))}   /   Still need positive output on " +
                (r.NextBoss.Tracks == 0 ? "A and B." : r.NextBoss.Tracks == 1 ? "B. Try crossing the last part." : "A. Try crossing the last part."),
            TestLoad.Sag => "Spend every last unit of energy to recover full power.",
            TestLoad.Thermal => "Red costs include heat. Bench swaps keep heat on the part.",
            TestLoad.Switchback when r.Events.Any(e => e.Kind == ActionKind.Boss) => "Mismatch. Change the output count or take two-thirds credit.",
            TestLoad.Switchback => "Full credit. Next shot, switch between one and multiple outputs.",
            TestLoad.Friction => "The first working socket heats up. Move its part before firing again.",
            _ => "Switch single ↔ linked, or finish on one output with 5E for full power next shot."
        };
    }

    string TaxHint(Result r, bool more)
    {
        bool paid = Memory.Bank > 0 && Memory.Inlet != r.NextBoss.Inlet;
        string collected = paid ? $"Recover {Num(Memory.Bank)}. " : "";
        if (r.NextBoss.Bank == 0) return collected + "No outstanding balance.";
        return collected + (more
            ? $"Bank {Num(r.NextBoss.Bank)}. Next, score from inlet {(r.NextBoss.Inlet == 0 ? "B" : "A")} to collect."
            : $"{Num(r.NextBoss.Bank)} left in the bank when this round ends.");
    }

    void BossStrip()
    {
        var boss = game.StageBoss;
        bool active = boss == game.Current && !game.Shopping;
        Color tint = BossTint(boss.Round.Load);
        var box = new Rect2(1053, 825, 277, 52);
        Bevel(box, Ink, true);
        Box(1057, 829, 5, 44, tint);
        string status = S.Phase switch
        {
            Phase.Won => "ALL CLEAR",
            Phase.Lost => "LAST STAGE",
            _ when active => "BOSS ACTIVE",
            _ => $"BOSS    R{boss.Index + 1:00}"
        };
        Text(1075, 829, status, 15, tint, 174, mono);
        Text(1074, 846, boss.Name.ToUpperInvariant(), 21, Milk, 198, bold);
        Mid(1274, 838, 48, "[F]", 19, tint, mono);
        if (Over(box)) Rim(box, tint);
        Register(box, Cmd.Bosses, tip: boss.Rule + " " + BossPrep(boss.Round.Load) + " Click to see all three bosses.");
    }

    void BossForecast()
    {
        Text(615, 110, "PLAN YOUR CIRCUIT    /    THREE STAGES", 19, Pale, 563, mono);
        for (int stage = 0; stage < 3; stage++)
        {
            var boss = game.Grid.At(stage * 3 + 2, 1)!;
            var load = boss.Round.Load;
            bool current = game.StageBoss == boss;
            bool cleared = boss.Index < S.Index || boss == game.Current && (game.Shopping || S.Phase == Phase.Won);
            var tint = BossTint(load);
            float x = 222 + stage * 392;
            var box = new Rect2(x, 190, 370, 578);
            Bevel(box, Case);
            if (current && !cleared) Rim(box.Grow(4), tint, 3);
            string state = cleared ? "CLEARED" : boss == game.Current ? S.Phase == Phase.Lost ? "MISSED" : "ACTIVE" :
                current ? "UP NEXT" : "AHEAD";
            Text(x + 19, 205, $"R{boss.Index + 1:00}   /   {Num(boss.Round.Quota)} PTS", 18, Milk, 191, mono);
            Lamp(x + 239, 215, cleared ? Lime : tint, current || cleared, 5);
            Text(x + 254, 205, state, 17, cleared ? Lime : current ? tint : Pale, 104, mono);
            Bevel(new(x + 16, 243, 338, 176), Black, true);
            DrawBossPanel(x + 185, 331, load, tint);
            Text(x + 19, 438, boss.Name.ToUpperInvariant(), 36, tint, 333, bold);
            Wrap(x + 20, 496, 327, boss.Rule, 19, Milk);
            Box(x + 19, 622, 332, 2, Steel);
            Text(x + 19, 640, "PREPARE", 17, tint, 278, mono);
            Wrap(x + 20, 675, 327, BossPrep(load), 18, Milk);
        }
    }

    // Silkscreened mechanisms on the same rack. The diagrams illustrate the actual boss rule.
    void DrawBossPanel(float x, float y, TestLoad load, Color tint)
    {
        for (int j = -3; j <= 3; j++) Line(x - 157, y + j * 21, x + 157, y + j * 21, Ink);
        foreach (int side in new[] { -1, 1 })
        {
            Screw(x + 151 * side, y - 71);
            Screw(x + 151 * side, y + 71);
        }
        void Rail(int offset, string label, int end, Color color)
        {
            float v = y + offset;
            Mid(x - 144, v - 14, 48, label, 22, color, mono);
            Line(x - 76, v, x + 76, v, Steel, 6);
            Line(x - 76, v, x + 76, v, color, 2);
            Jack(x - 76, v, color);
            Jack(x + 76, v, color);
            Mid(x + 90, v - 12, 60, end + "%", 19, color, mono);
        }
        switch (load)
        {
            case TestLoad.Breaker:
                for (int i = -1; i <= 1; i++)
                {
                    float u = x + 82 * i;
                    Bevel(new(u - 30, y - 65, 60, 130), Steel);
                    Bevel(new(u - 21, y - 40, 42, 84), Black, true);
                    Lamp(u, y - 53, i == 0 ? Red : Lime);
                    float v = y + (i == 0 ? 21 : -21);
                    Bevel(new(u - 26, v - 17, 52, 34), i == 0 ? Red : Ivory);
                    Mid(u - 25, v - 11, 50, i == 0 ? "OFF" : "ON", 18, Ink, mono);
                }
                break;
            case TestLoad.Switchback:
                Jack(x - 109, y, Amber, 24);
                Jack(x + 109, y - 36, Sky, 20);
                Jack(x + 109, y + 36, Sky, 20);
                foreach (int direction in new[] { -1, 1 })
                {
                    float v = y + direction * 36;
                    Line(x - 66, v, x + 66, v, tint, 5);
                    Line(x + direction * 66, v, x + direction * 48, v - 14, tint, 5);
                    Line(x + direction * 66, v, x + direction * 48, v + 14, tint, 5);
                }
                Mid(x - 62, y - 14, 124, "1 ↔ 2+", 23, Milk, mono);
                break;
            case TestLoad.PhaseShift:
                Rail(-35, "A", 60, Amber);
                Rail(35, "B", 125, Sky);
                Line(x - 39, y - 35, x + 39, y + 35, Milk, 5);
                Line(x - 39, y + 35, x + 39, y - 35, Milk, 5);
                break;
            case TestLoad.Tax:
                Bevel(new(x - 116, y - 65, 232, 130), Steel);
                Bevel(new(x - 98, y - 50, 196, 100), Ink, true);
                Disc(x - 32, y, 44, Ivory);
                Disc(x - 32, y, 39, Case);
                for (int i = 0; i < 12; i++)
                {
                    var v = Vector2.FromAngle(i * MathF.Tau / 12);
                    var p = new Vector2(x - 32, y);
                    DrawLine(p + v * 29, p + v * 36, Amber, 3);
                }
                Mid(x - 66, y - 12, 68, "40%", 20, Milk, mono);
                Bevel(new(x + 39, y - 29, 17, 58), Amber);
                break;
            case TestLoad.Inspector:
                for (int i = -1; i <= 1; i += 2)
                {
                    float u = x + i * 59;
                    Disc(u, y, 56, Steel);
                    Disc(u, y, 50, Ink);
                    Disc(u, y, 39, i == 1 ? Sky : Amber);
                    Disc(u, y, 33, Black);
                    Mid(u - 28, y - 24, 56, i == 1 ? "B" : "A", 40, Milk, bold);
                    Lamp(u, y + 47, Lime);
                }
                break;
            case TestLoad.Resonance:
                for (int i = 0; i < 29; i++)
                {
                    float h = 5 + 55 * MathF.Abs(MathF.Sin(i * .44f)) * (.6f + .4f * MathF.Cos(i * .46f));
                    Box(x - 129 + i * 9, y - h, 5, h * 2, i < 14 ? Sky : tint);
                }
                break;
            case TestLoad.Thermal:
                for (int i = -4; i <= 4; i++)
                {
                    Bevel(new(x - 11 + i * 29, y - 54, 22, 108), Case, true);
                    Box(x - 5 + i * 29, y - 44, 10, 88, Math.Abs(i) < 3 ? Orange : Red);
                    Box(x - 3 + i * 29, y - 36, 6, 72, Math.Abs(i) < 2 ? Milk : Amber);
                }
                break;
            case TestLoad.Friction:
                for (int i = 0; i < 12; i++)
                {
                    Vector2 dir = Vector2.FromAngle(i * MathF.Tau / 12), center = new(x, y);
                    DrawLine(center + dir * 40, center + dir * 66, tint, 17);
                }
                Disc(x, y, 54, tint);
                Disc(x, y, 40, Case);
                Jack(x, y, Ivory, 20);
                break;
            default:
                Bevel(new(x - 122, y - 62, 244, 124), Ivory);
                for (int i = 0; i <= 24; i++)
                {
                    float theta = -2.44f + i * .072f;
                    var dir = Vector2.FromAngle(theta);
                    var center = new Vector2(x, y + 61);
                    DrawLine(center + dir * (i % 4 == 0 ? 76 : 88), center + dir * 104, i >= 18 ? Red : Ink, 3);
                }
                Line(x, y + 46, x + (load == TestLoad.Sag ? -63 : 63), y - 14, new("bc3026"), 5);
                Mid(x - 44, y - 7, 88, load == TestLoad.Sag ? "−2E" : load == TestLoad.Limiter ? "70" : "6E", 22, Ink, mono);
                Disc(x, y + 46, 11, Ink);
                break;
        }
    }
}
