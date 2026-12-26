using System.Text.Json.Nodes;
using Works;

namespace Circuit.Tests;

public sealed class PlaytestTests : IDisposable
{
    readonly string folder = Directory.CreateTempSubdirectory("playtest-").FullName;
    readonly List<string> notices = [];
    string FilePath => Path.Combine(folder, "playtests-v1.json");
    public void Dispose() => Directory.Delete(folder, true);

    PlaytestLog Create(Run game, bool active = true)
    {
        var log = new PlaytestLog(folder, notices.Add);
        log.SetEnabled(active, game);
        return log;
    }

    static Result Shoot(PlaytestLog log, Run game, int i = 0, int? partner = null)
    {
        var snapshot = Saves.Decode(Saves.Encode(game));
        var shot = game.Fire(i, partner);
        log.Shot(game, snapshot, i, partner, shot);
        log.Observe(game);
        return shot;
    }

    PlaytestRun[] Read() => PlaytestExport.Decode(File.ReadAllText(FilePath)).Runs;

    [Fact]
    public void OptInPersistsOnlySettledDecisionsAndClearRespectsExportedFiles()
    {
        var g = new Run(1);
        var log = Create(g, false);
        Shoot(log, g);
        Assert.Equal(0, log.Count);
        Assert.Null(log.Export());
        Assert.Empty(Directory.EnumerateFileSystemEntries(folder));

        log.SetEnabled(true, g);
        Assert.True(g.Swap(12, 6));
        log.Observe(g);
        Assert.False(File.Exists(FilePath));
        Shoot(log, new Run(1)); // unrelated practice or replay
        Assert.Equal(0, log.Count);
        Shoot(log, g);
        Assert.True(Assert.Single(Read()).Partial);
        var original = File.ReadAllText(FilePath);
        log.SetEnabled(false, g);
        log.NewRun(new Run(2), false);
        Assert.Equal(original, File.ReadAllText(FilePath));

        var file = log.Export();
        Assert.NotNull(file);
        log.Clear(g);
        Assert.False(File.Exists(FilePath));
        Assert.Equal(0, log.Count);
        Assert.Equal(original, File.ReadAllText(file));
        Assert.DoesNotContain(folder, original);
        Assert.DoesNotContain("timestamp", original, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OptOutAndResumeCannotTurnAnIncompleteHistoryIntoACompleteRun()
    {
        var g = new Run(5);
        Assert.True(g.Edit(g.S.Rack with { Track = 1 }));
        var log = Create(g);
        Shoot(log, g);
        log.SetEnabled(false, g);
        Assert.True(Assert.Single(Read()).Partial);
        Shoot(log, g);
        Assert.Single(Assert.Single(Read()).Shots);
        g = Saves.Decode(Saves.Encode(g));
        log = Create(g, false);
        log.SetEnabled(true, g);
        Shoot(log, g);
        var records = Read();
        Assert.Equal(2, records.Length);
        Assert.All(records, run => Assert.True(run.Partial));
        Assert.Equal(2, records[1].StartedAfter);
        Assert.Equal(3, Assert.Single(records[1].Shots).Shot);
        Assert.Equal(PlaytestOutcome.Lost, records[1].Outcome);
    }

    [Fact]
    public void ShotCapturesPreFireRackLinkedCellsAndSettledUsageWhileExcludingIdleTime()
    {
        var g = new Run(7, Difficulty.Standard);
        Assert.True(g.Swap(12, 6));
        g.S.Hand[0] = new(4, Trait.Twin);
        g.S.Hand[1] = new(4, Trait.Charged);
        var log = Create(g);
        log.Tick(300, false);
        log.Tick(300, true);
        log.Activity();
        log.Tick(8, true);
        var original = Saves.Decode(Saves.Encode(g));
        var result = Shoot(log, g, 0, 1);
        Assert.Equal(original.Fire(0, 1).Score, result.Score);
        Assert.Equal(Saves.Encode(original), Saves.Encode(g));
        var record = Assert.Single(Read());
        Assert.False(record.Partial);
        Assert.Equal(Difficulty.Standard, record.Mode);
        var shot = Assert.Single(record.Shots);
        Assert.Equal(68, shot.Seconds);
        Assert.Equal(Trait.Twin, shot.Lead.Trait);
        Assert.Equal(Trait.Charged, shot.Partner?.Trait);
        Assert.Equal(result.Spent, shot.Spent);
        Assert.Equal(result.Energy, shot.Remaining);
        Assert.Equal(result.Bypasses, shot.Dry);
        Assert.Equal(0, shot.Rack.Board[6]!.Hits);
        Assert.Equal(result.Hits, shot.Activations.Sum());
        Assert.Equal(result.Score, shot.Points);
        Assert.Empty(record.Decisions);
    }

    [Fact]
    public void ShopLogsDistinctActionsAndDoesNotConfuseRepeatedCells()
    {
        var g = RunTests.Clear();
        g.S.Cash = 100;
        var log = Create(g);
        void Track(bool success)
        {
            Assert.True(success);
            log.Tick(4, true);
            log.Observe(g);
            log.Observe(g); // a redundant save must not add another purchase
        }
        var kit = g.KitOffers[0];
        var cell = g.S.Cells[0];
        Track(g.ServiceCell(Service.Clone, 0));
        Track(g.ServiceCell(Service.Boost, 0));
        Track(g.ServiceCell(Service.Charge, 0));
        Track(g.ServiceCell(Service.Trim, 0));
        Track(g.ServiceCell(Service.Expand, 0));
        Track(g.Install(kit));
        Track(g.Buy(0));
        Track(g.Buy(3));
        Track(g.Sell(1));
        Track(g.Splice(0, g.S.Cells.FindIndex(c => c.Trait != g.S.Draft[0].Trait)));
        Track(g.Reroll());
        Track(g.DraftCell(0));
        Track(g.Reroll());
        Track(g.DraftCell(0, g.S.Cells.FindIndex(c => c != g.S.Draft[0])));
        Track(g.Next());
        Track(g.Discard(0));
        var decisions = Assert.Single(Read()).Decisions;
        Assert.Equal(new[] { "Clone", "Boost", "Charge", "Trim", "Expand", "Install", "Buy",
            "Blueprint", "Sell", "Splice", "Reroll", "Draft", "Reroll", "Replace", "Route", "Redraw" },
            decisions.Select(d => d.Action));
        Assert.Equal(cell, Assert.Single(decisions[0].Added));
        Assert.Equal(cell, Assert.Single(decisions[1].Removed));
        Assert.Equal(kit, decisions[5].Mod);
        Assert.NotNull(decisions[5].Part);
        Assert.NotNull(decisions[7].Plan);
        Assert.Equal(2, decisions[^2].Round);
        Assert.Equal(g.Current.Lane, decisions[^2].Lane);
        Assert.Equal(g.S.Cash - 100, decisions.Sum(d => d.CashDelta));
        Assert.All(decisions, d => Assert.Equal(4, d.Seconds));
    }

    [Theory]
    [InlineData(Press.Rare)]
    [InlineData(Press.Trim)]
    [InlineData(Press.Buffer)]
    [InlineData(Press.Jumper)]
    [InlineData(Press.Fuse)]
    [InlineData(Press.Split)]
    public void CapturesPressIngredientsAndResult(Press press)
    {
        var g = RunTests.Clear();
        var deck = g.S.Cells.ToList();
        var log = Create(g);
        Assert.True(g.ApplyPress(press, 0, 1));
        log.Observe(g);
        var d = Assert.Single(Assert.Single(Read()).Decisions);
        Assert.Equal("Press" + press, d.Action);
        foreach (var cell in d.Removed) Assert.True(deck.Remove(cell));
        deck.AddRange(d.Added);
        Assert.Equivalent(deck, g.S.Cells);
    }

    [Fact]
    public void ResumeAfterSaveKeepsOneAttemptAndReplacingItMarksAbandonment()
    {
        var g = new Run(12);
        var log = Create(g);
        Shoot(log, g);
        g = Saves.Decode(Saves.Encode(g));
        log = Create(g);
        Shoot(log, g);
        Assert.Equal(2, Assert.Single(Read()).Shots.Length);
        g = new Run(12);
        log.NewRun(g, true);
        var previous = Assert.Single(Read());
        Assert.Equal(PlaytestOutcome.Abandoned, previous.Outcome);
        Assert.False(previous.Retry);
        // Skip all parts so the starter hand cannot clear.
        Assert.True(g.Edit(g.S.Rack with { Track = 1 }));
        while (g.Playing) Shoot(log, g);
        var records = Read();
        Assert.Equal(2, records.Length);
        Assert.Equal(PlaytestOutcome.Lost, records[1].Outcome);
        Assert.True(records[1].Retry);
        Assert.Equal(3, records[1].Shots.Length);
        log.NewRun(new Run(5), false);
        Assert.Equal(PlaytestOutcome.Lost, Read()[1].Outcome);
    }

    [Fact]
    public async Task RecordedLossImportsIntoLabWithTheOriginalSeedAndDifficulty()
    {
        var g = new Run(79, Difficulty.Overtime);
        var log = Create(g);
        Assert.True(g.Edit(g.S.Rack with { Track = 1 }));
        while (g.Playing) Shoot(log, g);
        var request = new Microsoft.AspNetCore.Http.DefaultHttpContext().Request;
        request.ContentType = "application/json";
        await using var body = File.OpenRead(log.Export()!);
        request.Body = body;
        var export = await LabDesk.HumanStudy.Read(request, default);
        var pair = Assert.Single(LabDesk.HumanStudy.Compare(export, "standard", default));
        Assert.False(pair.Player!.Won);
        Assert.Equal(g.S.Fired, pair.Player.Shots);
        Assert.Equal(g.S.Seed, pair.Recording.Seed);
        Assert.Equal(g.S.Difficulty, pair.Recording.Mode);
        Assert.NotNull(pair.Bot);
    }

    [Fact]
    public void TrialEndToEndUsesTheSameRecordForEachRestart()
    {
        var game = new Run(42, Difficulty.Standard);
        var log = Create(game);
        // Use real shop and firing operations while keeping a strong controlled machine.
        while (game.Playing)
        {
            game.S.Hand[0] = new Cell(9);
            game.S.Rack = Layout.Starter() with
            {
                Board = Enumerable.Range(0, 12).Select(i => i % 2 == 0 ? new Chip(Part.Fuse) : null).ToArray()
            };
            Shoot(log, game);
            if (!game.Shopping) break;
            var next = game.DefaultExit;
            Assert.True(game.Next(next.Lane, next.Site == Site.Core));
            log.Observe(game);
            game = Saves.Decode(Saves.Encode(game));
            log = Create(game);
        }
        var record = Assert.Single(Read());
        Assert.Equal(PlaytestOutcome.Won, record.Outcome);
        Assert.Equal(9, record.Shots.Length);
        Assert.Equal(2, record.Decisions.Count(d => d.Action == "Hardwire" && d.Core != null));
    }

    [Fact]
    public void BoundedHistoryDiscardsOldestAndLeavesExplicitExportsAlone()
    {
        var game = new Run(1);
        var log = Create(game);
        for (uint seed = 1; seed <= PlaytestExport.MaxRuns + 2; ++seed)
        {
            game = new Run(seed);
            log.NewRun(game, false);
            Shoot(log, game);
        }
        var records = Read();
        Assert.Equal(PlaytestExport.MaxRuns, records.Length);
        Assert.Equal(3u, records[0].Seed);
    }

    [Fact]
    public void InvalidHistoryIsPreservedUntilExplicitClear()
    {
        File.WriteAllText(FilePath, "truncated");
        var g = new Run(3);
        var log = Create(g);
        Assert.True(log.Blocked);
        Shoot(log, g);
        Assert.Equal("truncated", File.ReadAllText(FilePath));
        Assert.NotEmpty(notices);
        log.Clear(g);
        Assert.False(log.Blocked);
        Shoot(log, g);
        Assert.True(Assert.Single(Read()).Partial);
    }

    [Fact]
    public void ImportRejectsUnknownFieldsBadStructuresAndContradictoryMetrics()
    {
        var g = new Run(3);
        var log = Create(g);
        Shoot(log, g);
        var json = File.ReadAllText(FilePath);
        void Reject(Action<JsonNode> tamper)
        {
            var doc = JsonNode.Parse(json)!;
            tamper(doc);
            Assert.Throws<InvalidDataException>(() => PlaytestExport.Decode(doc.ToJsonString()));
        }
        Reject(n => n["schema"] = 100);
        Reject(n => n["filename"] = "sensitive");
        Reject(n => n["runs"] = null);
        Reject(n => n["runs"]![0] = null);
        Reject(n => n["runs"]![0]!["mode"] = "Unsupported");
        Reject(n => n["runs"]![0]!["version"] = "<script>");
        Reject(n => n["runs"]![0]!["shots"]![0] = null);
        Reject(n => n["runs"]![0]!["shots"]![0]!["activations"] = null);
        Reject(n => n["runs"]![0]!["shots"]![0]!["rack"]!["board"] = null);
        Reject(n => n["runs"]![0]!["shots"]![0]!["hits"] = 999999);
        Reject(n => n["runs"]![0]!["shots"]![0]!["points"] = 80000);
        Reject(n => n["runs"]![0]!["shots"]![0]!["shot"] = 3);
        Assert.Throws<InvalidDataException>(() => PlaytestExport.Decode(new string('x', PlaytestExport.MaxBytes + 1)));
    }
}
