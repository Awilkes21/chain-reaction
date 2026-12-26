using Circuit;
using Godot;

namespace Works;

public partial class Machine
{
    // Retain the actual run, including its undo stack. The lesson uses an ordinary
    // seed, two legal shots and the real shop. It never enters Save or the recorder.
    sealed record Parked(Run Game, ShotReel Reel, int Lead, int? Partner, int DeckIndex, Result? Last);
    Parked? parked;
    bool Practicing => parked != null;
    bool picked, routed;
    enum Lesson { Eight, Fire, Five, Install, Link, Clear, Buy, Map, Route, Connect, Done }

    Lesson Step => S.Index > 0 ? Lesson.Done :
        sheet == Sheet.Grid ? routed ? Lesson.Connect : Lesson.Route :
        game.Shopping ? S.Stock[2] == null ? Lesson.Map : Lesson.Buy :
        S.Used == 0 ? picked ? Lesson.Fire : Lesson.Eight :
        !picked ? Lesson.Five :
        Rack.Board[6] == null ? Lesson.Install :
        partner == null ? Lesson.Link : Lesson.Clear;

    void StartPractice()
    {
        parked = new(live, reel, selected, partner, deckIndex, last);
        live = new(15, Difficulty.Standard);
        reel = new();
        picked = routed = false;
        last = trace = null;
        dropped = -1;
        deckIndex = 0;
        ResetHand();
        selected = 2;
        Refresh();
        SetPage(Page.Off);
    }

    void EndPractice()
    {
        if (parked is not { } old) return;
        bool finished = Step == Lesson.Done;
        (live, reel, selected, partner, deckIndex, last) = (old.Game, old.Reel, old.Lead, old.Partner, old.DeckIndex, old.Last);
        parked = null;
        dropped = -1;
        finishedAt = -10;
        draftScores.Clear();
        pairs.Clear();
        if (live.Shopping) PrepareAdvice();
        Refresh();
        SetPage(Page.Home);
        if (finished) ChangePreferences(settings with { Practiced = true });
    }

    bool PracticeMove(int a, int b) => Step == Lesson.Install && a == 13 && b == 6;

    bool PracticeAllows(Cmd cmd, int id)
    {
        if (cmd is Cmd.EndPractice or Cmd.Sound or Cmd.Speed) return true;
        if (cmd == Cmd.Menu) { EndPractice(); return false; }
        return Step switch
        {
            Lesson.Eight => cmd == Cmd.Pick && id == 3,
            Lesson.Fire or Lesson.Clear => cmd == Cmd.Fire,
            Lesson.Five => cmd == Cmd.Pick && id == 0,
            Lesson.Install => cmd == Cmd.Slot && (id == 13 || id == 6 && held == 13),
            Lesson.Link => cmd == Cmd.Link && id == 3,
            Lesson.Buy => cmd == Cmd.Buy && id == 2,
            Lesson.Map => cmd == Cmd.Grid,
            Lesson.Route or Lesson.Connect => cmd == Cmd.Station && game.NextSites.Any(x => x.Id == id) ||
                Step == Lesson.Connect && cmd == Cmd.Next,
            _ => false
        };
    }

    void PracticeBanner()
    {
        var step = Step;
        var (task, note) = step switch
        {
            Lesson.Eight => ("Select Plain 8 in the input tray.", "Reach 65 points in three shots. Follow the highlighted controls. Your own run stays safe."),
            Lesson.Fire => ("Fire your first cell. Click FIRE or press Space.", "Bias adds 4, Gain doubles 12 to 24, and one output earns another 12 from Focus."),
            Lesson.Five => ("Select Plain 5. Look for the score preview on the right.", "36 points banked. Energy refills with every shot. Now try changing the machine."),
            Lesson.Install when held == 13 || dragging => ("Fit Dynamo into A4, just after Gain.", "Hover over A4 to see the preview jump from 27 to 32. Click or release to install."),
            Lesson.Install => ("Pick up Dynamo on your bench and put it in A4.", "Drag it or click twice. The highlighted socket sits on the top track, just after Gain."),
            Lesson.Link => ("Right-click Gold 5 to link it to Plain 5. Or press Shift + 4.", "Dynamo raised Focus. You could clear now, but combining the two 5s earns $2 from Gold."),
            Lesson.Clear => ("Fire the linked pair to finish the round.", "Two 5s make 10. Linking different traits costs 3 energy. Each unused shot pays an extra $1."),
            Lesson.Buy => ("Buy Relay from the third slot.", "The new part goes to your bench. Try it on the lower branch after Fork in a future run."),
            Lesson.Map => ("Open Route Grid to choose the next job.", "You keep unspent cash. Future shops also let you upgrade cells, trim your deck and install kits."),
            Lesson.Route => ("Select any lit destination in column 02.", "Follow the amber wires. Compare the reward for each route before you commit."),
            Lesson.Connect => ($"Connect to {game.Grid.Find(stationId)!.Name} to complete practice.", "The station below shows your new quota and reward. Pick another lit station to compare."),
            _ => ("Practice complete. You cleared the quota in two shots.", "A full run has nine rounds. Use F to plan for bosses and F1 for the operator guide.")
        };
        // Bind the lesson to the controls actually drawn. Ignore unrelated edits
        // including click-and-drag, shortcuts and right-click removal.
        bool Focus(Target t) => step switch
        {
            Lesson.Install => t.Action == Cmd.Slot && (t.Id == 6 || held == -1 && !dragging && t.Id == 13),
            Lesson.Link => t.Action == Cmd.Pick && t.Id == 3,
            Lesson.Connect => t.Action == Cmd.Next,
            _ => t.Action is not (Cmd.Menu or Cmd.EndPractice or Cmd.Sound or Cmd.Speed) && PracticeAllows(t.Action, t.Id)
        };
        foreach (var t in targets)
        {
            if (t.Action == Cmd.Trace && t.Box.Size.Y > 100) continue; // keep the preview display legible
            if (Focus(t) || t.Action is Cmd.Menu or Cmd.Sound or Cmd.Speed ||
                PracticeAllows(t.Action,t.Id)) continue;
            if (t.Action == Cmd.Pick && (t.Id == selected || t.Id == partner)) continue;
            if ((t.Action == Cmd.Slot && t.Id >= 12 && Rack.At(t.Id) != null) || t.Action is Cmd.Buy or Cmd.Draft or Cmd.Deck or Cmd.Press or Cmd.Service or Cmd.Kits or
                Cmd.Pick or Cmd.Reroll or Cmd.Peek or Cmd.Sell or Cmd.Redraw or Cmd.Link or Cmd.Pile or
                Cmd.Trace or Cmd.Help or Cmd.Replay or Cmd.Last or Cmd.Undo or Cmd.Fire or Cmd.Next or Cmd.Grid)
                DrawRect(t.Box,Alpha(Black,.55f));
        }
        foreach (var t in targets.Where(Focus))
        {
            var r = t.Box.Grow(4);
            Rim(r, Black, 6);
            Rim(r, Lime, 4);
            float x = r.Position.X, y = r.Position.Y;
            Box(x-2,y-2,22,7,Milk);
            Box(x-2,y-2,7,22,Milk);
        }
        targets.RemoveAll(t => !(t.Action is Cmd.Menu or Cmd.Sound or Cmd.Speed ||
            PracticeAllows(t.Action,t.Id) || Focus(t)));
        Bevel(new(14,813,1572,78),new("233637"));
        Box(23,820,6,63,Lime);
        Text(46,825,"PRACTICE",19,Lime,134,mono);
        Text(46,851,$"{Math.Min(10,(int)step+1):00} / 10",20,Milk,134,mono);
        Text(198,820,task,25,Milk,1127);
        Text(198,854,note,19,new Color("c9d6da"),1127);
        Button(1352,827,210,48,step == Lesson.Done ? "FINISH   [ENTER]" : "SKIP   [ESC]",Cmd.EndPractice,
            color:step == Lesson.Done ? Lime : null,size:19);
    }
}
