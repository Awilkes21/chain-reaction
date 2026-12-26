using Circuit;
using Godot;

namespace Works;

public partial class Machine
{
    enum Page { Off, Home, Options, Data, ConfirmClear, Sharing, ConfirmErase }
    enum Dial { Master, Effects, Speed, Mode, Motion, Shake, Zoom, Logging }
    Page screen;
    bool InMenu => screen != Page.Off;
    bool started, focused = true;
    Preferences settings = new();
    string configFile = "";
    PlaytestLog? playtest;
    RunUploads? uploads;

    void BootConsole()
    {
        configFile = ProjectSettings.GlobalizePath("user://preferences.json");
        var prefs = Preferences.Load(configFile, out bool recovered);
        ChangePreferences(prefs, false);
        if (recovered && noticeTime <= 0) Notify("Preferences reset. Local recording is off.");
        string folder = ProjectSettings.GlobalizePath("user://");
        playtest = new PlaytestLog(folder, Notify);
        playtest.SetEnabled(settings.Logging, live);
        uploads = new(folder, RunUploads.ConfiguredEndpoint(Path.GetDirectoryName(OS.GetExecutablePath())!), Notify);
        if (started) uploads.Resume(live);
        screen = Page.Home;
    }

    public override void _ExitTree()
    {
        uploads?.Dispose();
        DetachDiagnostics();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMWindowFocusOut)
        {
            focused = false;
            pressed = default;
            dragging = false;
            held = -1;
        }
        else if (what == NotificationWMWindowFocusIn) focused = true;
    }

    void ChangePreferences(Preferences next, bool persist = true)
    {
        next = next.Bounded();
        if (persist && !audit && !capture && !next.Store(configFile))
        {
            // Never start a session with an opt-in that couldn't be saved.
            if (!settings.Logging && next.Logging) { Notify("Cannot save consent. Recording stays off."); return; }
            Notify("Could not save preferences. This change lasts until you quit.");
        }
        if (settings.Reduced != next.Reduced) shake = 0;
        if (next.Logging != settings.Logging) playtest?.SetEnabled(next.Logging, live);
        if (!audit && !capture && next.Fullscreen != settings.Fullscreen)
            DisplayServer.WindowSetMode(next.Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
        if (settings.Master != next.Master || settings.Effects != next.Effects) synth.Stop();
        settings = synth.Levels = next;
        speed = settings.Speed;
        synth.Muted = audit || settings.Muted;
    }

    void ToggleMute() => ChangePreferences(settings with { Muted = !settings.Muted });

    void Adjust(int code)
    {
        var dial = (Dial)(Math.Abs(code) - 1);
        int step = Math.Sign(code);
        ChangePreferences(dial switch
        {
            Dial.Master => settings with { Master = settings.Master + step * 10 },
            Dial.Effects => settings with { Effects = settings.Effects + step * 10 },
            Dial.Speed => settings with { Speed = (speed + Rates.Length + step) % Rates.Length },
            Dial.Mode => settings with { Fullscreen = !settings.Fullscreen },
            Dial.Motion => settings with { Reduced = !settings.Reduced },
            Dial.Shake => settings with { Shake = settings.Shake + step * 10 },
            Dial.Zoom => settings with { Zoom = settings.Zoom + step * 10 },
            Dial.Logging => settings with { Logging = !settings.Logging },
            _ => settings
        });
        synth.Play(dial == Dial.Effects ? Synth.Tone.Add : Synth.Tone.Switch);
    }

    void SetPage(Page next)
    {
        screen = next;
        sheet = Sheet.None;
        peek = dragging = false;
        held = -1;
        pressed = default;
        proposed = null;
        trial = null;
        targets.Clear();
        SetPanelScale();
        QueueRedraw();
    }

    void MenuKey(Key key)
    {
        if (key == Key.M) { Act(Cmd.Sound); return; }
        if (key == Key.Escape)
        {
            if (screen != Page.Home) Act(Cmd.Menu);
            else if (started) Act(Cmd.Resume);
            return;
        }
        if (screen != Page.Home) return;
        switch (key)
        {
            case Key.Enter: Act(Cmd.Resume); break;
            case Key.N: Act(Cmd.Restart); break;
            case Key.T: Act(Cmd.Learn); break;
            case Key.F1: Act(Cmd.Help); break;
            case Key.O: Act(Cmd.Options); break;
            case Key.D: Act(Cmd.Research); break;
        }
    }

    bool ConsoleAction(Cmd cmd, int id)
    {
        switch (cmd)
        {
            case Cmd.Menu:
                SetPage(screen switch
                {
                    Page.ConfirmClear or Page.Sharing => Page.Data,
                    Page.ConfirmErase => Page.Sharing,
                    _ => Page.Home
                });
                break;
            case Cmd.Adjust: Adjust(id); return true;
            case Cmd.Resume:
                SetPage(Page.Off);
                if (!started)
                {
                    started = true;
                    uploads?.NewRun(live, false);
                    Save();
                }
                break;
            case Cmd.Learn: StartPractice(); break;
            case Cmd.EndPractice: EndPractice(); break;
            case Cmd.Options: SetPage(Page.Options); break;
            case Cmd.Research: SetPage(Page.Data); break;
            case Cmd.Sharing: SetPage(Page.Sharing); break;
            case Cmd.Share:
                if (uploads?.Enable() == true) Notify("Online sharing on. Start a new run to contribute.");
                break;
            case Cmd.StopSharing:
                uploads?.Stop();
                break;
            case Cmd.Erase: SetPage(Page.ConfirmErase); break;
            case Cmd.ConfirmErase:
                uploads?.Delete();
                SetPage(Page.Sharing);
                break;
            case Cmd.DeleteLog: SetPage(Page.ConfirmClear); break;
            case Cmd.ConfirmDelete: playtest?.Clear(live); SetPage(Page.Data); break;
            case Cmd.ExportLog: playtest?.Export(); break;
            case Cmd.Diagnostics: ExportDiagnostics(); break;
            case Cmd.OpenFolder:
                if (audit || capture) break;
                try
                {
                    string path = Directory.CreateDirectory(ProjectSettings.GlobalizePath("user://exports")).FullName;
                    if (OS.ShellOpen(path) != Error.Ok) Notify("Open the exports folder in the game user data directory.");
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Notify("Cannot open the exports folder."); }
                break;
            case Cmd.Quit: if (!audit) GetTree().Quit(); break;
            default: return false;
        }
        synth.Play(Synth.Tone.Click);
        return true;
    }

    // Zoom operates on the instrument, leaving the settings controls accessible.
    // Godot first maps window coordinates to the 1600x900 design surface. The
    // same inverse canvas transform then serves hover, drop and scrub targets.
    Vector2 pointer = new(800, 450), pan;
    static readonly Vector2 PanelSize = new(1600, 900);
    float ScaleFactor => InMenu || Practicing ? 1 : settings.Zoom / 100f;
    Rect2 VisiblePanel => new(pan, PanelSize / ScaleFactor);

    void SetPanelScale()
    {
        pan = (PanelSize - PanelSize / ScaleFactor) * .5f;
        UpdateTransform();
    }

    void UpdateTransform()
    {
        float k = ScaleFactor;
        GetViewport().CanvasTransform = new(new(k, 0), new(0, k), -pan * k);
        mouse = (pointer / k) + pan;
    }

    void PanViewport(float dt)
    {
        if (ScaleFactor <= 1 || !focused || pressed.Action != Cmd.None && !dragging) return;
        static float Edge(float p, float length) => p < -1 || p > length + 1 ? 0 :
            Math.Clamp((p - length + 70) / 55, 0, 1) - Math.Clamp((70 - p) / 55, 0, 1);
        var direction = new Vector2(Edge(pointer.X, PanelSize.X), Edge(pointer.Y, PanelSize.Y));
        if (direction == Vector2.Zero) return;
        var moved = (pan + direction * 770 * Math.Min(dt, .05f)).Clamp(Vector2.Zero, PanelSize - PanelSize / ScaleFactor);
        if (moved == pan) return;
        pan = moved;
        UpdateTransform();
        QueueRedraw();
    }
}
