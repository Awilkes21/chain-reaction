using LabDesk;
using Microsoft.AspNetCore.Http;
using System.Text;

namespace Circuit.Tests;

public class DeskHumanTests
{
    static PlaytestRun Loss(uint seed = 32, Difficulty mode = Difficulty.Standard)
    {
        var shots = Enumerable.Range(1, 3).Select(i => new PlaytestShot(1, i, 65, TestLoad.Normal, 3,
            new(2), i == 1 ? new Cell(2, Trait.Charged) : null, Layout.Starter(), 7, 4, 3, i == 2 ? 2 : 0,
            3, [1, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0], 13, 13 * i, false, 10, 0)).ToArray();
        return new(ReleaseInfo.Version, seed, mode, PlaytestOutcome.Lost, false, false, shots, []);
    }

    static PlaytestExport Export(params PlaytestRun[] runs) =>
        PlaytestExport.Decode(new PlaytestExport(PlaytestExport.Current, runs).Encode());

    [Fact]
    public void ComparesCompletedAttemptsAgainstTheExactProfileSeedAndDifficulty()
    {
        var loss = Loss();
        var other = Loss(32, Difficulty.Redline);
        var file = Export(loss, other, loss with { Retry = true });
        var pairs = HumanStudy.Compare(file, "planner", default).ToArray();

        Assert.Equal(3, pairs.Length);
        Assert.Same(pairs[0].Bot, pairs[2].Bot);
        Assert.NotSame(pairs[0].Bot, pairs[1].Bot);
        foreach (var pair in pairs)
        {
            Assert.Null(pair.Excluded);
            Assert.False(pair.Player!.Won);
            Assert.Equal(3, pair.Player.Shots);
            Assert.Equal(1, pair.Player.DryShots);
            Assert.Equal(1, pair.Player.Linked);
            Assert.Equal(new[] { Part.Bias, Part.Gain }, pair.Player.Active);
            var shots = new List<ShotFrame>();
            var end = Observation.Play(pair.Recording.Seed, pair.Recording.Mode, "planner", shots.Add, default);
            Assert.Equal(end.S.Phase == Phase.Won, pair.Bot!.Won);
            Assert.Equal(shots.Count, pair.Bot.Shots);
            Assert.Equal(shots.Count(s => s.Partner.HasValue), pair.Bot.Linked);
            Assert.Equal(shots.Count(s => s.Phase is Phase.Shopping or Phase.Won), pair.Bot.Clears);
            Assert.Equal(shots.Count(s => s.Result.Bypasses > 0), pair.Bot.DryShots);
            Assert.Equal(shots.SelectMany(s => s.Result.Events).Where(e => e.Kind == ActionKind.Hit)
                .Select(e => e.Part!.Value).Distinct().Order(), pair.Bot.Active.Order());
        }
    }

    [Fact]
    public void PreservesExcludedDataWithoutCountingAsDefeat()
    {
        var run = Loss();
        var active = run with { Outcome = PlaytestOutcome.Active, Shots = run.Shots[..1] };
        var rows = HumanStudy.Compare(Export(active, active with { Outcome = PlaytestOutcome.Abandoned },
            run with { Partial = true }, run with { Legacy = true }, run with { Version = "0.0.1" }),
            "standard", default).ToArray();
        Assert.Equal(new[] { "In progress", "Abandoned", "Partial recording", "Legacy rules", "Different build" },
            rows.Select(r => r.Excluded));
        Assert.All(rows, p =>
        {
            Assert.Null(p.Bot);
            Assert.Null(p.Player);
            Assert.NotEmpty(p.Recording.Shots);
        });
    }

    [Fact]
    public void CancelsAndRejectsUnknownBots()
    {
        var file = Export(Loss());
        Assert.Throws<ArgumentException>(() => HumanStudy.Compare(file, "other", default).First());
        Assert.Throws<OperationCanceledException>(() => HumanStudy.Compare(file, "expert", new(true)).First());
    }

    [Fact]
    public async Task OnlyReadsBoundedDesktopExports()
    {
        var req = new DefaultHttpContext().Request;
        req.ContentType = "application/json";
        var valid = Export(Loss()).Encode();
        req.Body = new MemoryStream(Encoding.UTF8.GetBytes(valid));
        Assert.Equal(valid, (await HumanStudy.Read(req, default)).Encode());
        foreach (var bytes in new[] { Encoding.UTF8.GetBytes(valid.Replace(ReleaseInfo.Version, "<script>")),
                     Encoding.UTF8.GetBytes("{\"runs\":[null]}"), new byte[] { 0xff, 0xff, 0xff } })
        {
            req.Body = new MemoryStream(bytes);
            var error = await Assert.ThrowsAsync<ArgumentException>(() => HumanStudy.Read(req, default));
            Assert.DoesNotContain("script", error.Message);
        }
        req.Body = new MemoryStream(Encoding.UTF8.GetBytes(valid));
        req.ContentLength = PlaytestExport.MaxBytes + 1;
        await Assert.ThrowsAsync<ArgumentException>(() => HumanStudy.Read(req, default));
        Assert.Equal(0, req.Body.Position);
        req.ContentLength = req.Body.Length;
        req.ContentType = "text/plain";
        await Assert.ThrowsAsync<ArgumentException>(() => HumanStudy.Read(req, default));
    }
}
