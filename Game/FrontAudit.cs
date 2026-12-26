using Circuit;
using Godot;

namespace Works;

public partial class Machine
{
    async Task CheckFrontPanel(Func<Task> frame, Func<string, Task> snap, Action<int,int> tap)
    {
        // Use real drawn rectangles and mouse events, even when the renderer is headless.
        async Task Press(Cmd cmd, int id = 0)
        {
            await frame();
            var rect = targets.LastOrDefault(t => t.Action == cmd && t.Id == id).Box;
            if (rect.Size.X == 0) throw new Exception($"Missing {cmd} {id} on {screen} / {sheet} in {(Practicing ? Step : null)}");
            var p = GetCanvasTransform() * rect.GetCenter();
            tap((int)p.X,(int)p.Y);
        }
        var saved = live;
        var savedRack = reel;
        var initial = Saves.Encode(live);
        var directory = Directory.CreateTempSubdirectory("ChainReaction-practice-");
        try
        {
            live = new Run(15, Difficulty.Standard);
            ResetHand();
            playtest = new PlaytestLog(directory.FullName, Notify);
            // No network pumping under --audit. Consent and queue files stay
            // in the disposable test profile regardless of host configuration.
            uploads = new(directory.FullName, "https://collector.example.invalid", Notify);
            SetPage(Page.Home);
            await snap("front");
            await Press(Cmd.Options);
            await snap("settings");
            await Press(Cmd.Adjust,(int)Dial.Zoom + 1);
            await Press(Cmd.Adjust,(int)Dial.Motion + 1);
            await Press(Cmd.Adjust,-((int)Dial.Master + 1));
            if (settings.Zoom != 110 || settings.Master != 70 || settings.Impact != 0 || !synth.Muted)
                throw new Exception("Preferences");
            KeyPress(Key.Escape);
            KeyPress(Key.Enter);
            await Press(Cmd.Pick,1);
            if (selected != 1 || ScaleFactor != 1.1f) throw new Exception("Zoomed input");
            pointer = new(800,450);
            await Press(Cmd.Menu);
            await Press(Cmd.Research);
            await snap("playtest-data");
            await Press(Cmd.Sharing);
            await snap("online-sharing");
            if (uploads.Enabled || uploads.Pending != 0) throw new Exception("Sharing defaults");
            await Press(Cmd.Share);
            if (!uploads.Enabled || settings.Logging || uploads.Log != null) throw new Exception("Separate consent");
            KeyPress(Key.Escape);
            await Press(Cmd.Adjust,(int)Dial.Logging+1);
            if (!settings.Logging || playtest.Count != 0) throw new Exception("Consent");
            KeyPress(Key.Escape);
            var attached = live;
            string before = Saves.Encode(attached);
            await Press(Cmd.Learn);
            KeyPress(Key.Space);
            KeyPress(Key.R);
            Move(12,5);
            if (Step != Lesson.Eight || S.Fired != 0 || S.Vent || Rack.Board[5] != null) throw new Exception("Practice gates");
            await snap("practice");
            await Press(Cmd.Pick,3);
            await Press(Cmd.Fire);
            if (Step != Lesson.Five || S.Points != 36 || playingBack) throw new Exception("Reduced motion or practice shot");
            await Press(Cmd.Pick,0);
            await Press(Cmd.Slot,13);
            await snap("practice-install");
            await Press(Cmd.Slot,6);
            if (preview?.Score != 32 || Step != Lesson.Link) throw new Exception("Practice placement");
            await snap("practice-link");
            await Press(Cmd.Link,3);
            if (preview?.Score != 39 || Step != Lesson.Clear) throw new Exception("Practice link");
            KeyPress(Key.Space);
            if (!game.Shopping || Step != Lesson.Buy) throw new Exception("Practice clear");
            await snap("practice-buy");
            await Press(Cmd.Buy,2);
            if (Step != Lesson.Map || !Rack.Bench.Any(c=>c?.Kind==Part.Relay)) throw new Exception("Practice purchase");
            await Press(Cmd.Grid);
            await snap("practice-grid");
            await Press(Cmd.Station, game.NextSites.Last().Id);
            await Press(Cmd.Next);
            if (Step != Lesson.Done) throw new Exception("Practice route");
            await Press(Cmd.EndPractice);
            if (screen != Page.Home || live != attached || reel != savedRack || Saves.Encode(live) != before ||
                selected != 1 || playtest.Count != 0 || uploads.Pending != 0 || !settings.Practiced)
                throw new Exception("Practice disturbed live state");
            KeyPress(Key.T);
            KeyPress(Key.Escape);
            if (Practicing || live != attached) throw new Exception("Practice skip");

            // A disposable shift exercises recording and the same JSON parser used by Lab.
            await Press(Cmd.Options);
            await Press(Cmd.Adjust,-((int)Dial.Zoom+1));
            KeyPress(Key.Escape);
            KeyPress(Key.N);
            KeyPress(Key.Key1);
            KeyPress(Key.Key5);
            KeyPress(Key.Enter);
            if (live.S.Seed != 15 || ScaleFactor != 1 || InMenu) throw new Exception("Seed launch");
            await frame();
            pressed = targets.Single(t=>t.Action==Cmd.Slot && t.Id==13);
            dragging = true;
            _Notification((int)NotificationWMWindowFocusOut);
            if (dragging || held != -1 || pressed != default) throw new Exception("Lost focus with a loose part");
            _Notification((int)NotificationWMWindowFocusIn);
            // Deliberately fire down the empty track. The last-shot warning
            // must leave the choice to the player and record the actual loss.
            KeyPress(Key.B);
            KeyPress(Key.Space);
            KeyPress(Key.Space);
            if (!live.Playing || S.Points + preview!.Score >= game.Round.Quota) throw new Exception("Last shot fixture");
            await snap("last-warning");
            KeyPress(Key.Space);
            if (playtest.Count != 1 || uploads.Pending != 1 || S.Phase != Phase.Lost) throw new Exception("Recording missing");
            await snap("recorded-loss");
            Act(Cmd.Menu);
            await Press(Cmd.Research);
            await Press(Cmd.ExportLog);
            string json = File.ReadAllText(Directory.GetFiles(Path.Combine(directory.FullName,"exports")).Single());
            if (PlaytestExport.Decode(json).Runs.Single() is not { Shots.Length: 3, Outcome: PlaytestOutcome.Lost }) throw new Exception("Invalid desktop export");
            if (OS.HasFeature("editor")) File.WriteAllText(ProjectSettings.GlobalizePath("res://.godot/demo-test-run.json"),json);
            await Press(Cmd.DeleteLog);
            await Press(Cmd.ConfirmDelete);
            if (playtest.Count != 0 || uploads.Pending != 1 || Directory.GetFiles(Path.Combine(directory.FullName,"exports")).Length != 1)
                throw new Exception("Clear should preserve downloads");
            await Press(Cmd.Sharing);
            await Press(Cmd.StopSharing);
            if (uploads.Pending != 0 || uploads.Enabled) throw new Exception("Stop should purge offline queue");
            await Press(Cmd.Erase);
            await snap("online-delete");
            await Press(Cmd.ConfirmErase);
            if (!uploads.Deleting) throw new Exception("Offline deletion");
            GD.Print("Separate online consent, offline queue and deletion verified without connecting.");
            if (Saves.Encode(saved) != initial) throw new Exception("Audit changed original state");
            GD.Print("Menu, zoomed input, reduced motion, consent, guided practice, route, export and clear verified.");
        }
        finally
        {
            playtest = null;
            uploads?.Dispose();
            uploads = null;
            directory.Delete(true);
            settings = synth.Levels = new();
            live = saved;
            reel = savedRack;
            reel.Clear();
            last = trace = null;
            started = false;
            finishedAt = -10;
            speed = 0;
            noticeTime = 0;
            ResetHand();
            SetPage(Page.Off);
            await frame();
        }
    }
}
