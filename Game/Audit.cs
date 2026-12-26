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
        Vector2I pixels = default;
        async Task Snap(string name)
        {
            await Frame();
            if (DisplayServer.GetName() == "headless") return;
            using var image = GetViewport().GetTexture().GetImage();
            pixels = image.GetSize();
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
            if (!synth.Muted) throw new Exception("Audit must run silently");
            CheckRecovery();
            if (OS.GetCmdlineUserArgs().Contains("--check-sizes") && DisplayServer.GetName() != "headless")
            {
                foreach (int h in new[] { 720, 1080, 1440 })
                {
                    // Windows may clamp a large launch window to the monitor's
                    // work area. Check the actual render target after resize.
                    var size = new Vector2I(h * 16 / 9, h);
                    GetWindow().Size = size;
                    await Frame();
                    await Snap($"bay-{h}");
                    if (pixels != size) throw new Exception($"Expected {size}, got {pixels}");
                    Tap(109,680);
                    if (selected != 0) throw new Exception($"Cell hit area at {size}");
                    ResetHand();
                    GD.Print($"Rendered and selected a cell at {size}.");
                }
            }
            await CheckFrontPanel(Frame, Snap, (x,y) => Tap(x,y));
            await Snap("bay");
            if (OS.GetCmdlineUserArgs().Contains("--panels-only"))
            {
                GD.Print("Panel audit passed.");
                GetTree().Quit();
                return;
            }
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
            Seek(film.Cues.Last(c => c.Event.Part == Part.Gain && c.Event.Kind == Circuit.ActionKind.Hit).At + .08f);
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
            var foundry = game.NextSites.Single(s => s.Site == Site.Foundry);
            Act(Cmd.Station, foundry.Id);
            await Snap("serviceStock");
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
            var settled = Saves.Encode(game);
            var saved = reel.Encode(game);
            if (OS.HasFeature("editor")) Saves.WriteEncoded(saved, ProjectSettings.GlobalizePath("res://.godot/audit-win.json"));
            if (history.Count != 9 || reel.Clips.Count != S.Fired || !reel.Restore(saved, game) ||
                best?.Score != S.Best || history.Count != 9 || Saves.Encode(Saves.Decode(saved)) != settled)
                throw new Exception("End reel restore");
            Tap(218, 735);
            if (!reviewing || clip.Result.Score != live.S.Best) throw new Exception("Best shot");
            Seek(film.Cues.Last(c => c.Event.Kind == Circuit.ActionKind.Hit).At + .07f);
            await Snap("replay");
            KeyPress(Key.C);
            await Snap("clean");
            KeyPress(Key.C);
            KeyPress(Key.Right);
            KeyPress(Key.Left);
            if (!paused) throw new Exception("Replay step");
            Seek(film.Settled + .04f);
            if (Displayed != clip.Result.Score) throw new Exception("Counter");
            await Snap("strike");
            Tap(707, 844);
            if (Paid || !paused) throw new Exception("Rewind scrub");
            KeyPress(Key.L);
            KeyPress(Key.Space);
            Animate(10);
            if (!playingBack || paused || playTime != 0) throw new Exception("Loop");
            KeyPress(Key.L);
            KeyPress(Key.Escape);
            await Frame();
            Tap(181, 445);
            if (!reviewing || clip.Round != 1 || clip.Result.Score != history[0].Best) throw new Exception("Round highlight");
            KeyPress(Key.Escape);
            KeyPress(Key.V);
            if (clipIndex != reel.Clips.Count - 1 || clip.Result.Score != last!.Score) throw new Exception("Replay latest");
            KeyPress(Key.Up);
            if (clipIndex != reel.Clips.Count - 2) throw new Exception("Replay browse");
            KeyPress(Key.Down);
            Animate(10);
            if (!paused || !Paid || Displayed != last.Score) throw new Exception("Playback end");
            KeyPress(Key.Enter);
            if (playingBack || settled != Saves.Encode(game) || reel.Encode(game) != saved) throw new Exception("Replay side effect");
            GD.Print("Full reel reload, best, last, round, browse, loop, step, scrub and save isolation verified.");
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
            KeyPress(Key.F);
            await Snap("forecastThermal");
            KeyPress(Key.Escape);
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
            uint bossSeed = S.Seed;
            game = Enumerable.Range(1, 100).Select(i =>
            {
                var g = new Run((uint)i);
                g.S.Points = g.S.Total = g.Round.Quota - 1;
                g.S.Hand[0] = new(8);
                g.Fire(0);
                return g;
            }).First(g => g.KitOffers.Contains(Mod.Resonance));
            last = null;
            ResetHand();
            int kitCash = S.Cash;
            int offerIndex = game.KitOffers.ToList().IndexOf(Mod.Resonance);
            await Snap("kitShop");
            Tap(1435, 184);
            await Snap("kits");
            if (sheet != Sheet.Kits || viewInstalled) throw new Exception("Open kits");
            Tap(410 + 390 * offerIndex, 714);
            if (sheet != Sheet.None || S.Mods != Mod.Resonance || S.Cash != kitCash - Kits.Price ||
                S.Rack.Bench[2]?.Kind != Part.Gate) throw new Exception("Kit purchase");
            KeyPress(Key.Enter);
            KeyPress(Key.Enter);
            S.Hand[0] = new(4);
            S.Hand[1] = new(4, Trait.Charged);
            ResetHand();
            await Frame();
            Tap(1270, 665);
            Tap(856, 280);
            KeyPress(Key.Key1);
            KeyPress(Key.Key2, true);
            await Snap("modPreview");
            if (preview?.Outputs != 2 || preview.Events.Count(e => e.Kind == Circuit.ActionKind.Mod) != 2)
                throw new Exception("Kit wiring or link preview");
            KeyPress(Key.P);
            await Snap("modTrace");
            KeyPress(Key.Escape);
            KeyPress(Key.Space);
            KeyPress(Key.K);
            await Snap("installed");
            if (sheet != Sheet.Kits || !viewInstalled || last?.Score != 96) throw new Exception("Installed kit");
            KeyPress(Key.Escape);
            Jump(3);
            S.Points = game.Round.Quota - 1;
            S.Total += S.Points;
            Act(Cmd.Pick, 0);
            KeyPress(Key.Space);
            if (!game.Shopping || game.KitOffers.Count != 3) throw new Exception("Second kit batch");
            KeyPress(Key.K);
            await Snap("secondKits");
            Tap(808, 120);
            if (!viewInstalled) throw new Exception("Inspect first mod");
            await Frame();
            Tap(808, 120);
            await Frame();
            var secondKit = game.KitOffers[0];
            Tap(410, 714);
            if (S.Mods != (Mod.Resonance | secondKit) || game.KitOffers.Count != 0) throw new Exception("Second mod");
            KeyPress(Key.K);
            await Snap("bothKits");
            KeyPress(Key.Escape);
            game = new Run(27, Difficulty.Standard);
            Jump(2);
            S.Points = game.Round.Quota - 1;
            S.Total = S.Points;
            Act(Cmd.Pick, 0);
            KeyPress(Key.Space);
            KeyPress(Key.Enter);
            KeyPress(Key.Key1);
            var mirror = game.Grid.Find(stationId)!;
            if (mirror.Core != Core.Mirror || hardwire) throw new Exception("Core selection");
            var forced = game.Grid.Exits(mirror, true).Single();
            string beforeWiring = Saves.Encode(game);
            await Snap("coreCompare");
            Tap(141, 739);
            if (!hardwire) throw new Exception("Click hardwire");
            await Snap("hardwire");
            KeyPress(Key.Left);
            if (hardwire) throw new Exception("Wiring reset");
            Tap(631, 322);
            if (!hardwire) throw new Exception("Core alternate name");
            Tap(631, 300);
            if (hardwire) throw new Exception("Core standard name");
            KeyPress(Key.H);
            if (!hardwire || beforeWiring != Saves.Encode(game)) throw new Exception("Speculative wiring");
            await Frame();
            Tap(1328, 699);
            if (!game.Playing || game.Cores != Core.Polarizer || game.DefaultExit != forced ||
                !S.Cells.Contains(new Cell(-9, Trait.Inverse))) throw new Exception("Hardwired core");
            game = Saves.Decode(Saves.Encode(game));
            S.Hand[0] = new(-9, Trait.Inverse);
            Act(Cmd.Pick, 0);
            await Snap("polarizer");
            if (!preview!.Events.Any(e => e.Module == Core.Polarizer && e.After == 27)) throw new Exception("Core trace");
            S.Points = game.Round.Quota - 1;
            S.Total += S.Points;
            KeyPress(Key.Space);
            await Snap("lockedShop");
            KeyPress(Key.G);
            if (stationId != forced.Id) throw new Exception("Wrong default service");
            await Snap("lockedRoute");
            var blocked = game.Grid.Exits(mirror).First();
            Act(Cmd.Station, blocked.Id);
            KeyPress(Key.Enter);
            if (S.Index != 3) throw new Exception("Escaped locked exit");
            KeyPress(Key.Key1);
            KeyPress(Key.Enter);
            if (game.Current != forced) throw new Exception("Forced exit");
            game = new Run(9);
            Jump(0);
            S.Points = game.Round.Quota - 1;
            S.Total = S.Points;
            KeyPress(Key.Space);
            if (!game.Shopping) throw new Exception("Press fixture");
            await Snap("pressStore");
            Tap(126, 500);
            if (sheet != Sheet.Press || operation != Press.Rare) throw new Exception("Missing rare");
            await Snap("rareCell");
            var unopened = Saves.Encode(game);
            KeyPress(Key.Key4);
            KeyPress(Key.X);
            if (!choosingLead) throw new Exception("Change lead");
            await Frame();
            Tap(261, 340);
            if (choosingLead || deckIndex != 0) throw new Exception("Pick lead");
            await Frame();
            Tap(1133, 344);
            await Snap("fusion");
            Tap(1248, 280);
            if (projection.Cells[projection.Selected] != new Cell(-10, Trait.Inverse, Bond: Trait.Live))
                throw new Exception("Swapped lead");
            KeyPress(Key.Escape);
            if (unopened != Saves.Encode(game)) throw new Exception("Preview spent cash");
            KeyPress(Key.C);
            KeyPress(Key.Key4);
            await Frame();
            Tap(261, 340);
            KeyPress(Key.X);
            await Frame();
            Tap(1167, 700);
            if (!S.PressUsed || S.Cells.Count != 9 || S.Cells[0] != new Cell(10, Trait.Live, Bond: Trait.Inverse))
                throw new Exception("Press purchase");
            game = Saves.Decode(Saves.Encode(game));
            KeyPress(Key.C);
            if (sheet != Sheet.None || !S.PressUsed || !S.SpliceReady) throw new Exception("Spent press");
            if (!game.Next()) throw new Exception("After press");
            S.Hand = [S.Cells[0], new(6, Etch: Etch.Jumper), new(7, Trait.Charged), new(5, Etch: Etch.Ghost), new(3, Trait.Live, Etch.Surge)];
            ResetHand();
            KeyPress(Key.Key1);
            await Snap("fusedHand");
            KeyPress(Key.Key2);
            KeyPress(Key.Key3, true);
            if (partner != 2 || !preview!.Events.Any(e => e.Etch == Etch.Jumper)) throw new Exception("Jumper preview");
            await Snap("etchHand");
            KeyPress(Key.P);
            await Snap("jumperTrace");
            KeyPress(Key.Escape);
            S.Points = game.Round.Quota - 1;
            S.Total += S.Points;
            KeyPress(Key.Space);
            KeyPress(Key.C);
            if (operation != Press.Jumper || !game.Shopping) throw new Exception("Second shop press");
            KeyPress(Key.Key5);
            await Snap("splitCell");
            KeyPress(Key.Enter);
            if (S.Cells.Count != 10 || S.Cells[^1] != new Cell(-5, Trait.Inverse)) throw new Exception("Press split");
            game = Saves.Decode(unopened);
            last = null;
            PrepareAdvice();
            ResetHand();
            deckIndex = 0;
            KeyPress(Key.C);
            var rare = game.RareCell;
            KeyPress(Key.Enter);
            if (!S.PressUsed || S.Cells[^1] != rare || !S.SpliceReady) throw new Exception("Rare purchase");
            game = Saves.Decode(unopened);
            deckIndex = 0;
            S.Cells.AddRange(Enumerable.Repeat(new Cell(8, Trait.Charged, Bond: Trait.Inverse), 13));
            S.Cells.Add(new Cell(-30, Trait.Inverse, Etch.Jumper));
            KeyPress(Key.C);
            await Snap("fullPress");
            KeyPress(Key.Enter);
            if (S.PressUsed || sheet != Sheet.Press) throw new Exception("Full deck allowed purchase");
            KeyPress(Key.Key3);
            KeyPress(Key.Right);
            await Snap("pressBuffer");
            KeyPress(Key.Enter);
            if (S.Cells[1].Etch != Etch.Buffer) throw new Exception("Etch target");
            await Snap("pressResult");
            game = Saves.Decode(unopened);
            KeyPress(Key.C);
            KeyPress(Key.Key1);
            KeyPress(Key.Enter);
            if (S.Cells.Count != 9 || !S.PressUsed) throw new Exception("Free trim");
            // Plan from the first round, then exercise each boss with a live
            // shot and a clean reload. Enter Breaker via the preceding shop.
            foreach (var (middle, final) in new[]
            {
                (TestLoad.Breaker, TestLoad.Tax),
                (TestLoad.Backpressure, TestLoad.Resonance),
                (TestLoad.PhaseShift, TestLoad.Inspector)
            })
            {
                var fixture = Enumerable.Range(1, 500).Select(i => new Run((uint)i, Difficulty.Standard))
                    .First(g => g.Grid.At(5, 1)!.Round.Load == middle && g.Grid.At(8, 1)!.Round.Load == final);
                game = fixture;
                last = null;
                ResetHand();
                await Frame();
                var initial = Saves.Encode(game);
                Tap(1160, 847);
                if (sheet != Sheet.Bosses || game.StageBoss.Index != 2) throw new Exception("Forecast");
                await Snap("forecast" + middle);
                KeyPress(Key.F);
                if (sheet != Sheet.None || initial != Saves.Encode(game)) throw new Exception("Forecast side effects");
                Jump(4);
                S.Points = game.Round.Quota - 1;
                S.Total = S.Points;
                KeyPress(Key.Space);
                if (!game.Shopping || game.StageBoss.Round.Load != middle) throw new Exception("Upcoming boss");
                await Snap("approach" + middle);
                KeyPress(Key.Enter);
                KeyPress(Key.Enter);
                if (game.Round.Load != middle || !game.Playing) throw new Exception("Boss entry");
                if (middle == TestLoad.Breaker && !Rack.Board.Any(c => c?.Tripped == true)) throw new Exception("Opening outage");
                if (middle == TestLoad.Backpressure)
                {
                    S.Rack.Board[2] = new(Part.Gain);
                    S.Rack.Board[6] = new(Part.Gain);
                }
                S.Hand[0] = new(7);
                Act(Cmd.Pick, 0);
                await Snap("boss" + middle);
                KeyPress(Key.Space);
                game = Saves.Decode(Saves.Encode(game));
                ResetHand();
                if (S.Used != 1 || S.BossState != last!.NextBoss) throw new Exception("Middle boss reload");
                game = new Run(fixture.S.Seed, Difficulty.Standard);
                Jump(8);
                KeyPress(Key.F);
                await Snap("upcoming" + final);
                KeyPress(Key.Escape);
                KeyPress(Key.Space);
                game = Saves.Decode(Saves.Encode(game));
                ResetHand();
                if (game.Round.Load != final || S.BossState != last!.NextBoss) throw new Exception("Final boss reload");
                S.Hand[0] = new(9);
                Act(Cmd.Pick, 0);
                await Snap("boss" + final);
                if (final == TestLoad.Tax) KeyPress(Key.B);
                if (final == TestLoad.Resonance) { S.Hand[1] = new(5, Trait.Gold); Act(Cmd.Pick, 1); }
                if (final == TestLoad.Inspector) Act(Cmd.Jack, 4);
                if (final == TestLoad.Inspector && preview!.NextBoss.Tracks != 3 ||
                    final == TestLoad.Tax && preview!.NextBoss.Inlet != 1 ||
                    final == TestLoad.Resonance && preview!.NextBoss.LastTrait != Trait.Gold)
                    throw new Exception("Final response");
                await Snap("counter" + final);
                var expected = preview!;
                KeyPress(Key.Space);
                if (!expected.Events.SequenceEqual(last!.Events) || S.BossState != expected.NextBoss)
                    throw new Exception("Boss preview");
            }
            GD.Print("Boss forecast, opening trip, six encounters, reloads and live counterplay verified.");
            // A repeat can both load and empty a Vault before the next socket.
            // Review the shot after an edit, with the live game set to instant.
            game = new(27);
            S.Rack.Board[0] = new(Part.Vault);
            S.Rack.Board[2] = new(Part.Dynamo);
            S.Plans.Add(Plan.Echo);
            S.Hand[0] = new(2, Trait.Plain);
            ResetHand();
            Act(Cmd.Pick, 0);
            KeyPress(Key.Space);
            if (!game.Playing || S.Rack.Board[0]?.Hits != 2) throw new Exception("Vault setup");
            Move(0, 5);
            var afterEdit = Saves.Encode(game);
            KeyPress(Key.V);
            var taps = film.Cues.Where(c => c.Event.Part == Part.Vault && c.Event.Kind == Circuit.ActionKind.Hit).ToArray();
            if (taps.Length != 2 || taps[0].Event.After != 2 || taps[1].Event.After != 6 || Rack.Board[0]?.Hits != 0)
                throw new Exception("Recorded Vault cycle");
            Seek(taps[0].At + .075f);
            await Snap("vaultLoad");
            Seek(taps[1].At + .1f);
            await Snap("vaultRelease");
            Seek(film.Cues.First(c => c.Event.Part == Part.Dynamo).At + .12f);
            await Snap("powerReturn");
            KeyPress(Key.Escape);
            if (Saves.Encode(game) != afterEdit || !game.CanUndo || !game.Undo() || S.Rack.Board[0]?.Hits != 2)
                throw new Exception("Replay disturbed live edit");
            GD.Print("Echo storage, energy recovery and editing across a replay verified.");
            GD.Print($"Audit passed. Cell press, fusion, split and Jumper verified. Hardwire, alternate rule and service lock verified. Mod shop, installation, linked Gate and trace verified. Standard menu, Redline retry and boss variants on seed {bossSeed}. {win} Grid, Reclaimer and both endings verified. Links, draft and splice verified on seed {linkSeed}, Jitter on {jitterSeed}.");
            await ToSignal(GetTree().CreateTimer(1.1), SceneTreeTimer.SignalName.Timeout);
            GetTree().Quit();
        }
        catch (Exception e) { GD.PrintErr(e); GetTree().Quit(1); }
    }
}
