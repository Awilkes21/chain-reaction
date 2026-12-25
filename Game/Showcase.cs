#if TOOLS
using Godot;
using Circuit;

namespace Works;

// A 30 fps replay for Godot Movie Maker. Run in the editor build only.
// The caption strip and pointer are drawn over the regular game viewport.
public partial class Machine
{
    bool showcase;
    int tick;
    Run? second;
    int clickAt = -100;
    Vector2 clickPos;

    void BeginShowcase()
    {
        showcase = true;
        game = new Run(9, Difficulty.Standard);
        mouse = new(172, 693);
        ResetHand();
    }

    void ShowcaseFrame()
    {
        try
        {
            tick++;
            QueueRedraw();
            hoverTime = 0;
            if (tick < 215) OpeningGestures();
            switch (tick)
            {
                case 221:
                    if (preview?.Score != 66) throw new InvalidOperationException("Opening changed.");
                    Act(Cmd.Fire);
                    break;
                case 320: Act(Cmd.Draft); break;
                case 391: Act(Cmd.Close); Act(Cmd.Grid); break;
                case 404: Act(Cmd.Station, 25); break;
                case 457:
                    Run Load(int i) => Saves.Decode(File.ReadAllText(
                        ProjectSettings.GlobalizePath($"res://.godot/showcase/shot{i}.json")));
                    game = Load(0);
                    second = Load(1);
                    last = null;
                    sheet = Sheet.None;
                    ResetHand();
                    Act(Cmd.Pick, 4);
                    Act(Cmd.Link, 2);
                    break;
                case 493:
                    if (preview?.Score != 2601) throw new InvalidOperationException("First boss shot changed.");
                    Act(Cmd.Fire);
                    break;
                case 582:
                    if (S.Rack.At(6)?.Memory != 320) throw new InvalidOperationException("Vault did not charge.");
                    Move(6, 0);
                    break;
                case 608:
                    // Commit the rest of the bot's rearrangement using exactly the parts on hand.
                    if (!Change(game.Edit(second!.S.Rack), Synth.Tone.Seat)) throw new InvalidOperationException(game.Error);
                    Act(Cmd.Pick, 1);
                    Act(Cmd.Link, 3);
                    break;
                case 655:
                    if (preview?.Score != 281568) throw new InvalidOperationException("Finale changed.");
                    Act(Cmd.Fire);
                    break;
                case 810:
                    if (S.Phase != Phase.Won) throw new InvalidOperationException("Missing victory.");
                    GD.Print($"Showcase complete. Final shot {last!.Score}, total {S.Total}.");
                    GetTree().Quit();
                    break;
            }
        }
        catch (Exception e) { GD.PrintErr(e); showcase = false; GetTree().Quit(1); }
    }

    void OpeningGestures()
    {
        // Drive the same hit targets as a player. Move with smooth acceleration
        // so that a viewer can follow even the diagonal drags from the bench.
        void Glide(int from, int to, Vector2 a, Vector2 b)
        {
            if (tick < from || tick > to) return;
            mouse = a.Lerp(b, Mathf.SmoothStep(from, to, tick));
            if (pressed.Action == Cmd.Slot && mouse.DistanceTo(down) > 9) dragging = true;
        }
        void Gesture(int frame, MouseButton button = MouseButton.Left)
        {
            if (tick == frame)
            {
                clickAt = tick;
                clickPos = mouse;
                Click(button, true);
            }
            if (tick == frame + 3) Click(button, false);
        }
        void Drag(int frame, int end, Vector2 source, int destination)
        {
            if (tick == frame) Click(MouseButton.Left, true);
            Glide(frame + 1, end, source, Center(destination));
            if (tick == end + 2) Click(MouseButton.Left, false);
        }

        Vector2 lead = new(251, 698), twin = new(700, 698), generator = new(1100, 670);
        Vector2 jack = new(251, 446), fork = new(913, 670);
        Glide(1, 12, new(172, 693), lead);
        Gesture(13);
        Glide(18, 35, lead, twin);
        Gesture(36, MouseButton.Right);
        Glide(47, 65, twin, Center(0));
        Drag(66, 80, Center(0), 2);
        Glide(84, 100, Center(2), generator);
        Drag(101, 123, generator, 1);
        Glide(127, 133, Center(1), jack);
        Gesture(134);
        Glide(143, 160, jack, fork);
        Drag(161, 180, fork, 6);
        Glide(190, 213, Center(6), new(1370, 502));
    }

    void ShowcaseOverlay()
    {
        var (labelText, caption) = tick switch
        {
            < 54 => ("01   /   LINK", "Link two 4s to feed both tracks."),
            < 142 => ("02   /   ROUTE", "Cross the lower track to double both signals."),
            < 221 => ("03   /   SPLIT", "Add a Fork. The preview climbs from 32 to 66."),
            < 320 => ("04   /   FIRE", "Beat a quota of 65 in one shot."),
            < 391 => ("05   /   DRAFT", "Choose a new cell for the next hand."),
            < 457 => ("06   /   GRID", "Plan a route through nine rounds."),
            < 575 => ("REDLINE   /   SEED 1", "Final boss. Store a pulse in the Vault."),
            < 655 => ("REDLINE   /   REWIRE", "Move the charged Vault ahead of the multipliers."),
            < 725 => ("REDLINE   /   FIRE", "Watch the second shot clear 23,500."),
            _ => ("CHAIN REACTION", "281,568 points in one shot.")
        };
        Box(14, 817, 1572, 68, Black);
        Box(14, 817, 9, 68, Orange);
        Text(47, 834, labelText, 27, Amber, 392, mono);
        Text(467, 831, caption, 32, Milk, 1080);
        Box(14, 883, 1572 * tick / 810f, 3, Orange);
        if (tick < 221)
        {
            if (tick - clickAt < 10) DrawArc(clickPos, 10 + (tick - clickAt) * 2, 0, Mathf.Tau, 36, Amber, 3, true);
            Disc(mouse.X, mouse.Y, 11, Black);
            Disc(mouse.X, mouse.Y, 8, Milk);
            Disc(mouse.X, mouse.Y, 5, Orange);
        }
        float fade = Math.Max(1 - Math.Abs(tick - 457) / 9f, (tick - 797) / 13f);
        if (fade > 0) Box(-10, -10, 1620, 920, Alpha(Black, fade));
    }
}
#endif
