using Godot;
using Circuit;

namespace Works;

public partial class Machine
{
    // Run on a real viewport using -- --audit. Never touch the user's run.
    async void Audit()
    {
        async Task Frame()
        {
            QueueRedraw();
            if (DisplayServer.GetName() == "headless")
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
            else await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
        async Task Snap(string name)
        {
            await Frame();
            if (DisplayServer.GetName() == "headless") return;
            using var image = GetViewport().GetTexture().GetImage();
            var err = image.SavePng($"res://.godot/{name}.png");
            if (err != Error.Ok) throw new IOException(err.ToString());
        }
        void Tap(int x, int y)
        {
            foreach (bool held in new[] { true, false })
            {
                using var button = new InputEventMouseButton { Position = new(x, y), Pressed = held, ButtonIndex = MouseButton.Left };
                GetViewport().PushInput(button, true);
            }
        }
        try
        {
            await Frame();
            await Snap("bay");
            Tap(911, 666);
            Tap(856, 280);
            if (Rack.Board[8]?.Kind != Part.Fork) throw new Exception("Placement");
            Tap(584, 288);
            if (Rack.Board[4]?.Cross != true) throw new Exception("Patch");
            KeyPress(Key.Z);
            if (Rack.Board[4]?.Cross != false) throw new Exception("Undo");
            await Snap("split");
            KeyPress(Key.P);
            await Snap("trace");
            KeyPress(Key.Escape);
            KeyPress(Key.F1);
            await Snap("guide");
            KeyPress(Key.Escape);
            await Frame();
            Tap(1380, 504);
            if (!playingBack) throw new Exception("Fire");
            playTime = 2.9f * beat;
            await Snap("fire");
            if (playingBack) FinishShot();
            speed = 3;
            while (game.Playing) KeyPress(Key.Space);
            if (!game.Shopping) throw new Exception("Shop");
            await Snap("supply");
            Tap(912, 426);
            if (S.Plans.Count != 1) throw new Exception("Purchase");
            KeyPress(Key.Enter);
            if (S.Index != 1 || S.Used != 0) throw new Exception("Next");
            await Snap("second");
            while (game.Playing || game.Shopping)
            {
                if (game.Shopping) KeyPress(Key.Enter);
                else KeyPress(Key.Space);
            }
            if (S.Phase != Phase.Lost) throw new Exception("Expected a loss");
            await Snap("end");
            KeyPress(Key.Enter);
            if (!game.Playing || S.Fired > 0) throw new Exception("Restart");
            Act(Cmd.Restart);
            KeyPress(Key.Key2);
            KeyPress(Key.Key7);
            Act(Cmd.Seeded);
            if (S.Seed != 27) throw new Exception("Seed entry");
            int[] purchases = [1, 3, 4, 3, 3, 2, 4, 2];
            for (int round = 0; round < 9; round++)
            {
                if (S.Index != round) throw new Exception("Progression");
                switch (round)
                {
                    case 0:
                        await Frame();
                        using (var button = new InputEventMouseButton { Position = new(911, 666), Pressed = true, ButtonIndex = MouseButton.Left })
                            GetViewport().PushInput(button, true);
                        using (var motion = new InputEventMouseMotion { Position = new(853, 288) })
                            GetViewport().PushInput(motion, true);
                        await Snap("fit");
                        if (trial?.Score != 52 || preview?.Score != 39 || Rack.Board[8] != null)
                            throw new Exception("Move preview changed the machine");
                        using (var button = new InputEventMouseButton { Position = new(853, 288), Pressed = false, ButtonIndex = MouseButton.Left })
                            GetViewport().PushInput(button, true);
                        if (Rack.Board[8]?.Kind != Part.Fork) throw new Exception("Drag");
                        break;
                    case 1: Move(12, 6); break;
                    case 2: Move(13, 2); break;
                    case 3: Move(2, 13); break;
                    case 6: Move(0, 2); Move(12, 0); break;
                    case 8: Move(12, 10); break;
                }
                while (game.Playing)
                {
                    int index = Enumerable.Range(0, S.Hand.Count).MaxBy(i => game.Preview(i).Score);
                    Act(Cmd.Pick, index);
                    if (S.Index == 8 && S.Used == 0) await Snap("complex");
                    KeyPress(Key.Enter);
                }
                if (S.Phase == Phase.Lost) throw new Exception($"Lost on {round + 1}");
                if (round == 8) break;
                Act(Cmd.Buy, purchases[round]);
                if (round == 5) Act(Cmd.Buy, 4);
                if (round == 6) Act(Cmd.Buy, 0);
                Act(Cmd.Next);
            }
            if (S.Phase != Phase.Won) throw new Exception("Victory");
            await Snap("victory");
            GD.Print($"Audit passed. {S.Total} points, {S.Fired} shots, {S.TotalHits} hits.");
            await ToSignal(GetTree().CreateTimer(1.1), SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch (Exception e) { GD.PrintErr(e); GetTree().Quit(1); }
    }
}
