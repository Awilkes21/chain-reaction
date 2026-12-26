using Circuit;
using Engine = Circuit.Engine;
using Godot;
using static Works.Synth;
using ActionKind = Circuit.ActionKind;

namespace Works;

public partial class Machine : Node2D
{
    enum Sheet { None, Guide, Book, Trace, Restart, Draft, Grid, Kits, Press, Bosses }
    enum Cmd
    {
        None, Menu, Resume, Learn, Options, Research, Quit, Adjust, ExportLog, OpenFolder, DeleteLog, ConfirmDelete, Diagnostics, EndPractice,
        Sharing, Share, StopSharing, Erase, ConfirmErase,
        Info, Help, Close, Book, Trace, Last, Restart, New, Retry, Seeded, Level, Speed, Sound,
        Pick, Slot, Jack, Inlet, Undo, Fire, Redraw, Next, Buy, Reroll, Service, Deck,
        Sell, Peek, Page, Skip, Link, Draft, Offer, Add, Replace, Splice, Pile, Grid, Station, Alternate, Wiring, Kits, Installed, Install,
        Press, Operation, Material, Reverse, CommitPress, Bosses, Replay, ReplayRound, Highlight, Pause, Scrub, Cycle, Loop, Rate, Rewind
    }

    readonly record struct Target(Rect2 Box, Cmd Action, int Id, string Tip);
    readonly List<Target> targets = [];
    Vector2 mouse, down;
    Target pressed;
    bool dragging, peek, audit;
    int? partner;
    int draftIndex, stationId;
    bool hardwire;
    bool showPile;
    int selected, held = -1, deckIndex, speed, page, dropped = -1;
    float time, hoverTime, noticeTime, placedAt;
    string notice = "", file = "", seedEntry = "";
    Sheet sheet;
    Run live = null!;
    Run game
    {
        get => playingBack ? clip.Source : live;
        set => live = value;
    }
    State S => game.S;
    Synth synth = null!;
    Result? preview, last, trace;
    float playTime, shake, finishedAt = -10;
    bool playingBack;
    Difficulty pendingLevel;
    static readonly string[] Rates = ["1×", "2×", "FAST", "SKIP"];
    bool Workbench => game.Playing || peek || playingBack;
    Layout Rack => S.Rack;

    public override void _Ready()
    {
        audit = OS.GetCmdlineUserArgs().Contains("--audit");
        file = ProjectSettings.GlobalizePath("user://shift-v1.json");
        var args = OS.GetCmdlineUserArgs();
        captureDemo = args.Contains("--capture-demo");
        capture = !audit && (captureDemo || args.Contains("--capture-best"));
        if (capture && (Godot.Engine.GetWriteMoviePath().Length == 0 || AudioServer.GetDriverName() != "Dummy"))
        {
            GD.PrintErr("Capture requires --write-movie and --audio-driver Dummy.");
            GetTree().Quit(1);
            return;
        }
        if (capture && captureDemo) file = ProjectSettings.GlobalizePath("res://.godot/audit-win.json");
        Grain();
        synth = new(this) { Muted = audit };
        RestoreShift();
        started = live != null;
        live ??= audit ? new Run(27, Difficulty.Classic) : new Run(FreshSeed(), Difficulty.Standard);
        if (!audit && !capture) BootConsole();
        if (live.Shopping) PrepareAdvice();
        ResetHand();
        if (capture)
        {
            if (best == null) { GD.PrintErr("No compatible highlight in this run."); GetTree().Quit(1); return; }
            cleanView = true;
            Replay(Cmd.Highlight, 0);
        }
        if (audit) Audit();
    }

    static uint FreshSeed() => (uint)Random.Shared.Next(1, 100_000_000);

    void Save()
    {
        if (capture || Practicing) return;
        playtest?.Observe(live);
        uploads?.Log?.Observe(live);
        if (audit) return;
        started = true;
        PersistShift();
    }

    void Notify(string s) { notice = s; noticeTime = 2.8f; }
    void Refresh() => preview = game.Playing ? game.Preview(selected, partner: partner) : null;
    void ResetHand()
    {
        partner = null;
        selected = S.Hand.Count == 0 ? 0 : Enumerable.Range(0, S.Hand.Count).MaxBy(i => S.Hand[i].Value);
        held = -1;
        Refresh();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        time += dt;
        bool active = focused && !playingBack && !InMenu && !Practicing;
        playtest?.Tick(dt, active);
        uploads?.Log?.Tick(dt, active);
        if (!audit && !capture) uploads?.Pump();
        PanViewport(dt);
        hoverTime += dt;
        noticeTime -= dt;
        shake = Math.Max(0, shake - 22 * dt);
        if (playingBack) Animate(dt);
        else if (capture && time - finishedAt > 2) GetTree().Quit();
        if (playingBack || wasAnimating || time - lastPaint > .05f)
        {
            lastPaint = time;
            wasAnimating = playingBack;
            QueueRedraw();
        }
    }

    bool wasAnimating;
    float lastPaint;

    void Register(Rect2 box, Cmd cmd, int i = 0, string tip = "") => targets.Add(new(box, cmd, i, tip));
    Target At(Vector2 p) => targets.FindLast(t => t.Box.HasPoint(p));
    bool Over(Rect2 box) => box.HasPoint(mouse) && !playingBack;
    public override void _Input(InputEvent input)
    {
        if (capture) return;
        if (input is InputEventKey { Pressed: true, Echo: false } key)
        {
            RecordActivity();
            KeyPress(key.Keycode, key.ShiftPressed);
            QueueRedraw();
        }
        if (input is InputEventMouse m)
        {
            pointer = m.Position;
            mouse = GetCanvasTransform().AffineInverse() * pointer;
            if (input is InputEventMouseButton { Pressed: true }) RecordActivity();
            hoverTime = 0;
            if (playingBack && pressed.Action == Cmd.Scrub && input is InputEventMouseMotion) Scrub(mouse.X);
            if (input is InputEventMouseMotion && pressed.Action == Cmd.Slot &&
                mouse.DistanceTo(down) > 9 && pressed.Id >= 0 && Rack.At(pressed.Id) != null)
                dragging = true;
            if (input is InputEventMouseButton b) Click(b.ButtonIndex, b.Pressed);
            QueueRedraw();
        }
    }

    void RecordActivity()
    {
        if (InMenu || Practicing) return;
        playtest?.Activity();
        uploads?.Log?.Activity();
    }

    void Click(MouseButton button, bool press)
    {
        var hit = At(mouse);
        if (Practicing && press && button == MouseButton.Right)
        {
            if (!playingBack && hit.Action is Cmd.Pick or Cmd.Link) Act(Cmd.Link, hit.Id);
            return;
        }
        if (InMenu && press && button == MouseButton.Right) { KeyPress(Key.Escape); return; }
        if (playingBack && button != MouseButton.Left) return;
        if (press && button == MouseButton.Right)
        {
            if (sheet != Sheet.None) { sheet = Sheet.None; return; }
            if (dragging || held != -1) { dragging = false; pressed = default; held = -1; return; }
            if (hit.Action is Cmd.Pick or Cmd.Link) { Act(Cmd.Link, hit.Id); return; }
            if (game.Playing && !playingBack && hit.Action == Cmd.Slot && hit.Id < 12 && Rack.At(hit.Id) != null)
            {
                int free = Array.IndexOf(Rack.Bench, null);
                if (free != -1) Move(hit.Id, free);
                else Notify("Bench full. Swap parts or sell a spare at the shop.");
            }
            held = -1;
            return;
        }
        if (press && button is MouseButton.WheelUp or MouseButton.WheelDown && sheet == Sheet.Trace)
            Act(Cmd.Page, button == MouseButton.WheelUp ? -1 : 1);
        if (button != MouseButton.Left) return;
        if (press)
        {
            pressed = hit;
            down = mouse;
            if (playingBack && hit.Action == Cmd.Scrub) Scrub(mouse.X);
        }
        else
        {
            var source = pressed;
            pressed = default;
            if (dragging)
            {
                dragging = false;
                if (hit.Action is Cmd.Slot or Cmd.Jack && source.Id != hit.Id && game.Playing && !playingBack)
                    Move(source.Id, hit.Id);
                else held = -1;
            }
            else if (hit.Action == source.Action && hit.Id == source.Id) Act(hit.Action, hit.Id);
        }
    }

    void KeyPress(Key key, bool shift = false)
    {
        if (key == Key.F11) { ChangePreferences(settings with { Fullscreen = !settings.Fullscreen }); return; }
        if (playingBack)
        {
            PlaybackKey(key);
            return;
        }
        if (Practicing && (key == Key.Escape || key == Key.Enter && Step == Lesson.Done)) { EndPractice(); return; }
        if (InMenu && sheet == Sheet.None) { MenuKey(key); return; }
        if (key == Key.Escape)
        {
            if (sheet != Sheet.None) sheet = Sheet.None;
            else if (peek) peek = false;
            else if (held != -1 || dragging) { held = -1; dragging = false; pressed = default; }
            else if (partner != null) { partner = null; Refresh(); }
            else Act(Cmd.Menu);
            return;
        }
        if (sheet is Sheet.None or Sheet.Trace && key is Key.V or Key.H)
        {
            Act(key == Key.V ? Cmd.Replay : Cmd.Highlight);
            return;
        }
        if (key == Key.F && sheet is Sheet.None or Sheet.Grid or Sheet.Bosses)
        {
            Act(sheet == Sheet.Bosses ? Cmd.Close : Cmd.Bosses);
            return;
        }
        if (game.Shopping && !peek && key == Key.C && sheet is Sheet.None or Sheet.Press)
        {
            Act(sheet == Sheet.Press ? Cmd.Close : Cmd.Press);
            return;
        }
        if (sheet == Sheet.Press)
        {
            PressKey(key);
            return;
        }
        if (key == Key.K && sheet is Sheet.None or Sheet.Grid or Sheet.Book or Sheet.Kits)
        {
            Act(sheet == Sheet.Kits ? Cmd.Close : Cmd.Kits);
            return;
        }
        if (sheet != Sheet.None)
        {
            if (sheet == Sheet.Grid)
            {
                if (key == Key.G && !Practicing) sheet = Sheet.None;
                else if (key is Key.Left or Key.Right or Key.H)
                    Act(Cmd.Wiring, key == Key.Right || key == Key.H && !hardwire ? 1 : 0);
                else if (key == Key.Tab) Act(Cmd.Book);
                else if (key == Key.F1) Act(Cmd.Help);
                else if (key == Key.L) Act(Cmd.Last);
                else if (key == Key.M) Act(Cmd.Sound);
                else if (key == Key.S) Act(Cmd.Speed);
                else if (key == Key.Enter && game.Shopping) Act(Cmd.Next);
                else if (game.Shopping && key is Key.Up or Key.Down or >= Key.Key1 and <= Key.Key3)
                {
                    var choices = game.NextSites.ToArray();
                    int at = Array.FindIndex(choices, n => n.Id == stationId);
                    int index = key switch
                    {
                        Key.Up => at <= 0 ? choices.Length - 1 : at - 1,
                        Key.Down => (at + 1) % choices.Length,
                        _ => (int)(key - Key.Key1)
                    };
                    if (index < choices.Length) Act(Cmd.Station, choices[index].Id);
                }
                return;
            }
            if (sheet == Sheet.Restart)
            {
                if (key is >= Key.Key0 and <= Key.Key9 && seedEntry.Length < 8) seedEntry += (int)(key - Key.Key0);
                if (key == Key.Enter) Act(seedEntry.Length == 0 ? Cmd.New : Cmd.Seeded);
                if (key == Key.Backspace && seedEntry.Length > 0) seedEntry = seedEntry[..^1];
                if (key is Key.Left or Key.Right)
                {
                    int count = Enum.GetValues<Difficulty>().Length;
                    Act(Cmd.Level, ((int)pendingLevel + (key == Key.Left ? count - 1 : 1)) % count);
                }
                return;
            }
            if (sheet == Sheet.Draft && key is >= Key.Key1 and <= Key.Key3) Act(Cmd.Offer, (int)(key - Key.Key1));
            if (sheet == Sheet.Trace && key is Key.Left or Key.Right) Act(Cmd.Page, key == Key.Left ? -1 : 1);
            if (key is Key.F1 or Key.Enter) sheet = Sheet.None;
            return;
        }
        if (key == Key.G) Act(Cmd.Grid);
        if (key == Key.F1) Act(Cmd.Help);
        if (key == Key.M) Act(Cmd.Sound);
        if (key == Key.S) Act(Cmd.Speed);
        if (key == Key.L) Act(Cmd.Last);
        if (key == Key.Tab) Act(Cmd.Book);
        if (game.Shopping && key == Key.Enter) { Act(peek ? Cmd.Peek : Cmd.Grid); return; }
        if (S.Phase is Phase.Lost or Phase.Won && key == Key.Enter) { Act(Cmd.New); return; }
        if (game.Playing)
        {
            if (key is >= Key.Key1 and <= Key.Key5) Act(shift ? Cmd.Link : Cmd.Pick, (int)(key - Key.Key1));
            if (key is Key.Space or Key.Enter) Act(Cmd.Fire);
            if (key == Key.R) Act(Cmd.Redraw);
            if (key == Key.Z) Act(Cmd.Undo);
            if (key == Key.P) Act(Cmd.Trace);
            if (key == Key.A || key == Key.B) Act(Cmd.Inlet, key == Key.A ? 0 : 1);
        }
    }

    bool Change(bool ok, Tone tone = Tone.Click)
    {
        if (!ok) { Notify(game.Error); synth.Play(Tone.Dry); return false; }
        synth.Play(tone);
        Refresh();
        Save();
        return true;
    }

    void Move(int a, int b)
    {
        if (Practicing && !PracticeMove(a, b)) { held = -1; return; }
        if (Change(game.Swap(a, b), Tone.Seat))
        {
            held = -1;
            dropped = b;
            placedAt = time;
        }
    }

    void Act(Cmd action, int id = 0)
    {
        hoverTime = 0;
        noticeTime = 0;
        if (playingBack)
        {
            PlaybackCommand(action, id);
            return;
        }
        if (Practicing && !PracticeAllows(action, id)) return;
        if (ConsoleAction(action, id)) return;
        if (peek && action is Cmd.Slot or Cmd.Jack or Cmd.Inlet) { Notify("Rewire at the start of the next round."); return; }
        switch (action)
        {
            case Cmd.Replay or Cmd.Highlight or Cmd.ReplayRound:
                Replay(action, id);
                return;
            case Cmd.Level:
                if (sheet == Sheet.Restart && Enum.IsDefined((Difficulty)id)) pendingLevel = (Difficulty)id;
                break;
            case Cmd.New:
            case Cmd.Retry:
            case Cmd.Seeded:
                game = new(action == Cmd.Retry ? S.Seed : action == Cmd.Seeded ? uint.Parse(seedEntry) : FreshSeed(), sheet == Sheet.Restart ? pendingLevel : S.Difficulty);
                SetPage(Page.Off);
                started = true;
                playtest?.NewRun(live, action == Cmd.Retry);
                uploads?.NewRun(live, action == Cmd.Retry);
                finishedAt = -10;
                sheet = Sheet.None;
                reel.Clear();
                last = trace = null;
                peek = false;
                ResetHand();
                Save();
                break;
            case Cmd.Restart: pendingLevel = S.Difficulty; seedEntry = ""; sheet = Sheet.Restart; break;
            case Cmd.Bosses:
                held = -1;
                dragging = false;
                pressed = default;
                sheet = Sheet.Bosses;
                break;
            case Cmd.Help: sheet = Sheet.Guide; break;
            case Cmd.Book: showPile = false; sheet = Sheet.Book; break;
            case Cmd.Pile: showPile = sheet != Sheet.Book || !showPile; sheet = Sheet.Book; break;
            case Cmd.Close: sheet = Sheet.None; break;
            case Cmd.Peek: peek = !peek; break;
            case Cmd.Trace:
            case Cmd.Last:
                trace = action == Cmd.Last ? last : trial ?? preview;
                if (trace == null) { Notify("Fire a cell to record a shot."); return; }
                page = 0;
                sheet = Sheet.Trace;
                break;
            case Cmd.Page: page = Math.Clamp(page + id, 0, TracePages - 1); break;
            case Cmd.Speed: ChangePreferences(settings with { Speed = (speed + 1) % Rates.Length }); break;
            case Cmd.Sound when !audit: ToggleMute(); break;
            case Cmd.Link when game.Playing && id < S.Hand.Count:
                held = -1;
                if (partner == id || (partner != null && selected == id)) partner = null;
                else if (game.CanLink(selected, id)) partner = id;
                else
                {
                    Notify(S.Hand[selected].Bond != null || S.Hand[id].Bond != null ? "Fused cells fire solo. Split one in the press to link again." :
                        "Match magnitude or a special trait. Jumper links neighbors. Drain links totals of 10.");
                    synth.Play(Tone.Dry);
                    return;
                }
                Refresh();
                synth.Play(Tone.Switch);
                return;
            case Cmd.Pick when game.Playing && id < S.Hand.Count:
                partner = null;
                held = -1;
                selected = id;
                if (Practicing) picked = true;
                Refresh();
                break;
            case Cmd.Slot when game.Playing:
                if (held == id) held = -1;
                else if (held >= 0) { Move(held, id); return; }
                else if (Rack.At(id) != null) held = id;
                else Notify("Pick up a part first. Empty sockets pass signals through.");
                break;
            case Cmd.Inlet when game.Playing:
                held = -1;
                if (id != Rack.Track) Change(game.Edit(Rack with { Track = id }), Tone.Switch);
                return;
            case Cmd.Jack when game.Playing && held != -1 && held != id: Move(held, id); return;
            case Cmd.Jack when game.Playing: held = -1; Change(game.Toggle(id), Tone.Switch); return;
            case Cmd.Undo: held = -1; Change(game.Undo()); return;
            case Cmd.Redraw:
                bool discarded = game.Discard(selected);
                if (discarded) partner = null;
                Change(discarded, Tone.Switch);
                return;
            case Cmd.Fire when game.Playing:
                if (held != -1 || dragging) { Notify("Place the part or press Esc first."); return; }
                StartShot(); return;
            case Cmd.Press or Cmd.Operation or Cmd.Material or Cmd.Reverse or Cmd.CommitPress when game.Shopping && !peek:
                PressAction(action, id);
                return;
            case Cmd.Draft when game.Shopping && S.Draft.Length > 0:
                draftScores.Clear();
                pairs.Clear();
                sheet = Sheet.Draft;
                draftIndex = 0;
                if (S.SpliceReady && S.Cells[deckIndex].Trait == S.Draft[0].Trait) draftIndex = 1;
                break;
            case Cmd.Offer when sheet == Sheet.Draft: draftIndex = id; break;
            case Cmd.Splice when sheet == Sheet.Draft:
                if (Change(game.Splice(draftIndex, deckIndex), Tone.Cash))
                {
                    sheet = Sheet.None;
                    var cell = S.Cells[deckIndex];
                    Notify($"{cell.Trait} {cell.Value} will be in the next hand.");
                }
                return;
            case Cmd.Add or Cmd.Replace when sheet == Sheet.Draft:
                if (Change(game.DraftCell(draftIndex, action == Cmd.Add ? null : deckIndex), Tone.Cash))
                {
                    if (action == Cmd.Add) deckIndex = S.Cells.Count - 1;
                    sheet = Sheet.None;
                }
                return;
            case Cmd.Kits or Cmd.Installed:
                if (game.KitOffers.Count == 0 && S.Mods == Mod.None)
                {
                    Notify(game.Playing ? "Mod kits are available in the supply counter after a clear." : "No mod kits installed.");
                    return;
                }
                viewInstalled = action == Cmd.Installed || game.KitOffers.Count == 0;
                held = -1;
                dragging = false;
                pressed = default;
                sheet = Sheet.Kits;
                break;
            case Cmd.Install when sheet == Sheet.Kits && game.Shopping && !viewInstalled:
                if (Change(game.Install((Mod)id), Tone.Cash))
                {
                    var kit = Kits.All[(Mod)id];
                    sheet = Sheet.None;
                    Notify($"{kit.Name} installed. Find {Catalog.Parts[kit.Part].Name} on your bench.");
                }
                return;
            case Cmd.Buy: Change(game.Buy(id), Tone.Cash); return;
            case Cmd.Reroll: Change(game.Reroll(), Tone.Switch); return;
            case Cmd.Sell: Change(game.Sell(id), Tone.Cash); return;
            case Cmd.Deck: deckIndex = id; break;
            case Cmd.Service:
                Change(game.ServiceCell((Service)id, deckIndex), Tone.Cash);
                deckIndex = Math.Min(deckIndex, S.Cells.Count - 1);
                return;
            case Cmd.Grid:
                held = -1;
                dragging = false;
                pressed = default;
                hardwire = false;
                stationId = (game.Shopping ? game.DefaultExit : game.Current).Id;
                sheet = Sheet.Grid;
                break;
            case Cmd.Station or Cmd.Alternate when sheet == Sheet.Grid:
                hardwire = action == Cmd.Alternate;
                stationId = id;
                if (Practicing) routed = true;
                break;
            case Cmd.Wiring when sheet == Sheet.Grid:
                if (game.Grid.Find(stationId) is not { Site: Site.Core } focus || focus.Index <= S.Index) return;
                hardwire = id == 1;
                synth.Play(Tone.Switch);
                return;
            case Cmd.Next when game.Shopping && sheet == Sheet.Grid:
                if (game.Grid.Find(stationId) is not Station site || !game.CanEnter(site))
                { Notify("Select a station on a lit trace."); return; }
                if (game.Next(site.Lane, hardwire))
                {
                    peek = false;
                    sheet = Sheet.None;
                    finishedAt = -10;
                    ResetHand();
                    Save();
                    synth.Play(site.Site == Site.Boss ? Tone.Burn : Tone.Switch);
                }
                return;
            default: return;
        }
        synth.Play(Tone.Click);
    }
}
