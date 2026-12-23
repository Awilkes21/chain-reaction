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
        async Task Inspect(int x, int y, string name)
        {
            using var motion = new InputEventMouseMotion { Position = new(x, y) };
            GetViewport().PushInput(motion, true);
            hoverTime = .5f;
            await Snap(name);
        }
        void Tap(int x, int y, MouseButton which = MouseButton.Left)
        {
            foreach (bool held in new[] { true, false })
            {
                using var button = new InputEventMouseButton { Position = new(x, y), Pressed = held, ButtonIndex = which };
                GetViewport().PushInput(button, true);
            }
        }
        try
        {
            await Frame();
            await Snap("bay");
            KeyPress(Key.G);
            await Frame();
            Tap(1476, 414);
            KeyPress(Key.Enter);
            if (sheet != Sheet.Grid || stationId != 25 || S.Index != 0 || S.Used != 0) throw new Exception("Inspect future boss");
            KeyPress(Key.G);
            await Frame();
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
            if (sheet != Sheet.Grid) throw new Exception("Expected dispatch");
            await Snap("grid");
            KeyPress(Key.Down);
            if (stationId != game.NextSites.ElementAt(1).Id) throw new Exception("Grid arrows");
            KeyPress(Key.Key3);
            if (stationId != game.NextSites.Last().Id) throw new Exception("Grid number keys");
            Tap(462, 414);
            await Frame();
            Tap(1337, 670);
            if (S.Index != 0 || sheet != Sheet.Grid) throw new Exception("Locked boss");
            KeyPress(Key.Escape);
            KeyPress(Key.G);
            await Frame();
            var cut = game.NextSites.Single(s => s.Site == Site.Reclaimer);
            Tap(293, 300 + 114 * cut.Lane);
            await Frame();
            Tap(1337, 670);
            if (game.Current != cut || S.Used != 0 || sheet != Sheet.None) throw new Exception("Next");
            await Snap("second");
            while (game.Playing && S.Used < 3) KeyPress(Key.Space);
            if (!game.Shopping) throw new Exception("Lost before Reclaimer");
            if (S.Credits != 2) throw new Exception("Reclaimer payout");
            await Snap("reclaim");
            await Inspect(855, 663, "energyAdvice");
            await Inspect(925, 317, "printAdvice");
            Tap(767, 550);
            await Inspect(509, 662, "cutAdvice");
            Tap(80, 550);
            await Frame();
            int cash = S.Cash;
            Tap(476, 660);
            await Frame();
            Tap(108, 660);
            if (S.Credits != 0 || S.Cash != cash || S.Cells.Count != 9) throw new Exception("Free services");
            for (int step = 0; step < 50 && (game.Playing || game.Shopping); step++)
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
                        if (trial?.Score != 39 || trial.Outputs != 2 || preview?.Outputs != 1 || preview.Score != 39 || Rack.Board[8] != null)
                            throw new Exception("Move preview changed the machine");
                        using (var button = new InputEventMouseButton { Position = new(853, 288), Pressed = false, ButtonIndex = MouseButton.Left })
                            GetViewport().PushInput(button, true);
                        if (Rack.Board[8]?.Kind != Part.Fork) throw new Exception("Drag");
                        break;
                    case 1: Move(12, 6); break;
                    case 2: Move(13, 2); break;
                    case 3: Move(2, 13); break;
                    case 4: Move(12, 11); break;
                    case 6: Move(0, 2); Move(12, 0); break;
                    case 8:
                        Move(12, 10);
                        Act(Cmd.Jack, 4);
                        Move(6, 7);
                        Act(Cmd.Jack, 7);
                        break;
                }
                while (game.Playing)
                {
                    int index = Enumerable.Range(0, S.Hand.Count).MaxBy(i => game.Preview(i).Score);
                    int? mate = null;
                    long score = game.Preview(index).Score;
                    if (round >= 1)
                        for (int i = 0; i < S.Hand.Count; i++)
                            for (int j = 0; j < S.Hand.Count; j++)
                                if (game.CanLink(i, j) && game.Preview(i, partner: j).Score > score)
                                    (index, mate, score) = (i, j, game.Preview(i, partner: j).Score);
                    Act(Cmd.Pick, index);
                    if (mate is int link) Act(Cmd.Link, link);
                    if (S.Index == 8 && S.Used == 0)
                    {
                        await Snap("complex");
                        await Inspect(1435, 394, "dry");
                    }
                    if (S.Index is 6 or 7 && S.Used == 0) await Snap("inspection" + S.Index);
                    if (S.Index == 5 && S.Used == 1) await Snap("ratchet");
                    if (round == 1 && S.Used == 1) { await Snap("speed"); await Inspect(1444, 174, "payout"); }
                    if (round == 8 && S.Used > 0 && game.BypassLimiter(mate.HasValue)) await Snap("bypass");
                    KeyPress(Key.Enter);
                }
                if (S.Phase == Phase.Lost) throw new Exception($"Lost on {round + 1}");
                if (round == 8) break;
                Act(Cmd.Buy, purchases[round]);
                if (round == 3) Act(Cmd.Buy, 0);
                if (round == 5) Act(Cmd.Buy, 4);
                if (round == 6) Act(Cmd.Buy, 0);
                Act(Cmd.Grid);
                if (round == 2) await Snap("cores");
                if (round == 3) await Snap("branches");
                Act(Cmd.Next);
            }
            if (S.Phase != Phase.Won) throw new Exception("Victory");
            await Snap("victory");
            string win = $"{S.Total} points, {S.Fired} shots, {S.TotalHits} hits.";
            game = Enumerable.Range(1, 100).Select(i => new Run((uint)i))
                .First(g => g.S.Hand.Count(c => c.Value == 4) == 2);
            last = null;
            ResetHand();
            int a = S.Hand.FindIndex(c => c.Trait == Trait.Charged);
            int b = S.Hand.FindIndex(c => c.Trait == Trait.Twin);
            await Frame();
            Tap(94 + 149 * a, 703);
            await Snap("matches");
            Tap(94 + 149 * b, 703, MouseButton.Right);
            await Snap("linked");
            if (partner != b || preview!.Outputs != 2 || preview.Score != 32 || preview.Energy != 4) throw new Exception("Link");
            KeyPress(Key.Escape);
            if (partner != null) throw new Exception("Unlink");
            KeyPress((Key)((int)Key.Key1 + b), true);
            KeyPress(Key.Space);
            if (S.Linked != 1 || S.Hand.Count != 4 || S.Used != 1 || S.Points != 32) throw new Exception("Linked shot");
            await Snap("spent");
            Tap(498, 610);
            if (!showPile || sheet != Sheet.Book) throw new Exception("Draw pile");
            await Snap("pile");
            KeyPress(Key.Escape);
            Move(12, 8);
            while (game.Playing) KeyPress(Key.Space);
            if (!game.Shopping) throw new Exception("Second shop audit");
            await Frame();
            Tap(1434, 417);
            if (sheet != Sheet.Draft) throw new Exception("Draft sheet");
            await Frame();
            Tap(752, 288);
            await Frame();
            Tap(372, 505);
            await Snap("draft");
            int balance = S.Cash;
            var take = S.Draft[1];
            Tap(800, 715);
            if (sheet != Sheet.None || S.Stock[5] != null || S.Cash != balance - 3 || S.Cells.Count != 10 ||
                S.Cells[1] != take) throw new Exception("Draft replacement");
            if (S.Primed != 1) throw new Exception("Paid opening draw");
            uint linkSeed = S.Seed;
            // Exercise an actual free splice on the same shelf and resume the save.
            game = new Run(linkSeed);
            last = null;
            ResetHand();
            while (game.Playing) KeyPress(Key.Space);
            await Frame();
            Tap(1434, 417);
            await Frame();
            Tap(1035, 505); // Plain 9
            await Frame();
            Tap(368, 288);
            await Snap("draftCompare");
            await Inspect(1127, 505, "draftHover");
            if (deckIndex != 8 || S.Primed != null) throw new Exception("Hover changed draft selection");
            await Inspect(1178, 717, "splice");
            var spliced = Deck.Splice(S.Cells[8], S.Draft[0].Trait);
            balance = S.Cash;
            Tap(1178, 717);
            if (sheet != Sheet.None || S.Primed != 8 || S.Cells[8] != spliced || S.Cash != balance) throw new Exception("Splice");
            await Snap("primed");
            game = Saves.Decode(Saves.Encode(game));
            if (!game.Next() || !S.Hand.Contains(spliced)) throw new Exception("Guaranteed draw");
            ResetHand();
            var nextCard = S.Pile[0];
            KeyPress(Key.R);
            if (S.Hand[selected] != nextCard) throw new Exception("Forecast redraw");
            await Snap("nextCard");
            // Exercise the actual shop and the bench display independently of the winning route.
            game = Enumerable.Range(1, 100).Select(seed =>
            {
                var run = new Run((uint)seed);
                run.Swap(12, 8);
                while (run.Playing) run.Fire(Enumerable.Range(0, run.S.Hand.Count).MaxBy(i => run.Preview(i).Score));
                return run;
            }).First(run => run.S.Stock.Any(o => o?.Part == Part.Dice));
            if (!game.Buy(Array.FindIndex(S.Stock, o => o?.Part == Part.Dice)) || !game.Next()) throw new Exception("Jitter purchase");
            last = null;
            ResetHand();
            var mark = PartMark(S.Rack.Bench[0]!);
            Move(12, 2);
            if (mark != PartMark(S.Rack.Board[2]!)) throw new Exception("Jitter rerolled on move");
            await Snap("jitter");
            Act(Cmd.Undo);
            if (mark != PartMark(S.Rack.Bench[0]!)) throw new Exception("Jitter rerolled on undo");
            uint jitterSeed = S.Seed;
            // Isolated layout fixture for the new faces and retained-cell preview.
            game = new Run(9);
            last = null;
            S.Path.Add(game.NextSites.First().Lane);
            S.Index = 1;
            S.Hand[0] = new(4, Trait.Twin);
            S.Hand[1] = new(4, Trait.Charged);
            S.Plans.Add(Plan.Return);
            S.Rack.Board[0] = new(Part.Tap);
            S.Rack.Board[1] = new(Part.Bias);
            S.Rack.Board[2] = new(Part.Fuse);
            S.Rack.Board[4] = new(Part.Bus);
            ResetHand();
            Act(Cmd.Pick, 0);
            Act(Cmd.Link, 1);
            if (preview?.Kept != HeldCell.Partner || preview.Board[2] == null || preview.Outputs != 1) throw new Exception("Protected Fuse or Bus");
            await Snap("junction");
            KeyPress(Key.Space);
            if (!S.Hand.Contains(new Cell(4, Trait.Charged)) || S.Pile.Count != 4) throw new Exception("Return path");
            // Change modes with actual menu input. One seed must expose both
            // alternate loads and keep the same layout in Classic.
            Act(Cmd.Restart);
            await Frame();
            Tap(664, 270);
            if (pendingLevel != Difficulty.Standard || S.Difficulty != Difficulty.Classic) throw new Exception("Difficulty selection mutated current run");
            await Snap("difficulty");
            Tap(949, 525);
            if (S.Difficulty != Difficulty.Standard) throw new Exception("New run difficulty");
            Act(Cmd.Restart);
            KeyPress(Key.Right);
            if (pendingLevel != Difficulty.Overtime) throw new Exception("Overtime navigation");
            KeyPress(Key.Right);
            Act(Cmd.Retry);
            if (S.Difficulty != Difficulty.Redline) throw new Exception("Retry difficulty");
            game = Enumerable.Range(1, 100).Select(i => new Run((uint)i, Difficulty.Standard)).First(g =>
                g.Grid.At(5, 1)!.Round.Load == TestLoad.Thermal && g.Grid.At(8, 1)!.Round.Load == TestLoad.Switchback);
            last = null;
            ResetHand();
            Act(Cmd.Grid);
            stationId = 25;
            await Snap("variantGrid");
            Act(Cmd.Close);
            void Jump(int index)
            {
                while (S.Index < index)
                {
                    S.Path.Add(game.Grid.DefaultExit(game.Current).Lane);
                    S.Index++;
                }
                S.Used = 0;
                S.Points = 0;
                S.Hand = [new(9), new(4, Trait.Twin), new(4, Trait.Charged), new(6), new(5)];
                S.Pile = [];
                last = null;
                ResetHand();
            }
            Jump(5);
            Act(Cmd.Pick, 0);
            KeyPress(Key.Space);
            if (!game.Playing || S.Used != 1 || !game.Preview(0).Events.Any(e => e.Boss == TestLoad.Thermal)) throw new Exception("Heat surcharge");
            await Snap("thermal");
            Jump(8);
            Act(Cmd.Pick, 1);
            if (!game.Preview(1).Events.Any(e => e.Boss == TestLoad.Switchback && e.Points < 0)) throw new Exception("Switchback reduction");
            await Snap("switchback");
            Act(Cmd.Pick, 0);
            KeyPress(Key.Space);
            if (!S.LastSingleOutput) throw new Exception("Alternating output state");
            await Snap("switchNext");
            GD.Print($"Audit passed. Standard menu, Redline retry and boss variants on seed {S.Seed}. {win} Grid, Reclaimer and both endings verified. Links, draft and splice verified on seed {linkSeed}, Jitter on {jitterSeed}.");
            await ToSignal(GetTree().CreateTimer(1.1), SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch (Exception e) { GD.PrintErr(e); GetTree().Quit(1); }
    }
}
