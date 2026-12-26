using System.Net;
using System.Text;
using System.Text.Json;
using LabDesk;
using Microsoft.AspNetCore.Http;

namespace Circuit.Tests;

public sealed class OnlineLabTests
{
    const string Address = "https://collector.example";
    const string Participant = "c7b86588fd6a66fb6215b6b31a3871e2";
    static readonly string Token = new('b', 64);
    static readonly Guid Id = Guid.Parse("d1fea38c-0538-4d31-b4d5-e3d6d157de26");

    sealed class Transport(Func<HttpRequestMessage, HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(reply(request));
    }

    static HttpRequest Request(string query = "?bot=standard")
    {
        var request = new DefaultHttpContext().Request;
        request.QueryString = new(query);
        return request;
    }

    static object Item(Guid id, string participant = Participant, uint seed = 15)
    {
        PlaytestRun recording = new(ReleaseInfo.Version, seed, Difficulty.Standard, PlaytestOutcome.Active,
            false, false, [], [new(1, "Redraw", 4, 0, null, null, null, null, null, [], [])]);
        using var file = JsonDocument.Parse(new PlaytestExport(PlaytestExport.Current, [recording]).Encode());
        var run = file.RootElement.GetProperty("runs")[0].Clone();
        return new { id, participant, received = "2026-05-01T02:30:00Z", run };
    }

    static HttpResponseMessage Reply(string json) =>
        new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task UsesPrivateTokenAndGroupsAttemptsWithoutReturningCollectorIds()
    {
        const long cursor = 9007199254740993;
        var payload = JsonSerializer.Serialize(new
        {
            items = new[] { Item(Id), Item(Guid.NewGuid()), Item(Id, new string('8', 32)) }, next = 1
        });
        using var study = new OnlineStudy(Address, Token, new Transport(req =>
        {
            Assert.Equal(HttpMethod.Get, req.Method);
            Assert.Equal("Bearer " + Token, req.Headers.Authorization!.ToString());
            Assert.Equal($"{Address}/v1/runs?limit=20&before={cursor}", req.RequestUri!.AbsoluteUri);
            return Reply(payload);
        }));
        Assert.True(study.Enabled);
        var batch = await study.Read(Request($"?bot=standard&before={cursor}"), default);
        List<OnlineStudy.Frame> frames = [];
        study.Compare(batch, "standard", frames.Add, default);
        Assert.Equal(4, frames.Count);
        Assert.Equal("In progress", frames[0].Pair!.Excluded);
        Assert.Equal(new DateOnly(2026, 5, 1), frames[0].Received);
        Assert.Equal(frames[0].Participant, frames[1].Participant);
        Assert.NotEqual(frames[0].Participant, frames[2].Participant);
        Assert.Equal(3, frames[..3].Select(f => f.Attempt).Distinct().Count());
        Assert.Null(frames[^1].Pair);
        Assert.Equal("1", frames[^1].Next);
        string browser = JsonSerializer.Serialize(frames);
        Assert.DoesNotContain(Token, browser);
        Assert.DoesNotContain(Participant, browser);
        Assert.DoesNotContain(Id.ToString(), browser);
        List<OnlineStudy.Frame> refreshed = [];
        study.Compare(batch, "planner", refreshed.Add, default);
        Assert.Equal(frames[0].Attempt, refreshed[0].Attempt);
        Assert.Equal(frames[0].Participant, refreshed[0].Participant);
    }

    [Fact]
    public async Task NoRequestsWithBadCredentialsInvalidDestinationsOrUntrustedParameters()
    {
        foreach (var (address, token) in new[] { (Address, "bad"), (Address, new string('x', 64)),
                     ("http://collector.example", Token), (Address + "/private", Token), (Address + "?key", Token) })
        {
            using var study = new OnlineStudy(address, token, new Transport(_ => throw new InvalidOperationException()));
            Assert.False(study.Enabled);
            await Assert.ThrowsAsync<ArgumentException>(() => study.Read(Request(), default));
        }
        using var enabled = new OnlineStudy("http://127.0.0.1:5124", Token, new Transport(_ => throw new InvalidOperationException()));
        Assert.True(enabled.Enabled);
        foreach (var query in new[] { "?bot=invalid", "?bot=standard&before=-1", "?bot=standard&before=x%26y", "?bot=standard&before=0" })
            await Assert.ThrowsAsync<ArgumentException>(() => enabled.Read(Request(query), default));
    }

    [Fact]
    public async Task ValidatesRemoteRowsCursorsAndBoundsBeforeComparisons()
    {
        var valid = JsonSerializer.Serialize(new { items = new[] { Item(Id) }, next = 11 });
        foreach (var json in new[]
        {
            valid.Replace("Redraw", "Untrusted"), valid.Replace(Participant, "Invalid"),
            valid.Replace(Id.ToString(), Guid.Empty.ToString()), valid.Replace("11}", "12}"),
            JsonSerializer.Serialize(new { items = Enumerable.Repeat(Item(Id), 21), next = 11 }),
            """{"items":[null],"next":1}""", """{"items":[],"next":1}""", """{"items":[],"next":null,"bad":0}"""
        })
        {
            using var study = new OnlineStudy(Address, Token, new Transport(_ => Reply(json)));
            var error = await Assert.ThrowsAsync<ArgumentException>(() =>
                study.Read(Request("?bot=standard&before=12"), default));
            Assert.Contains("Incompatible", error.Message);
            Assert.DoesNotContain("Untrusted", error.Message);
        }
    }

    [Fact]
    public async Task EmptyCollectorStillReturnsAnEndFrame()
    {
        using var study = new OnlineStudy(Address, Token, new Transport(_ => Reply("""{"items":[],"next":null}""")));
        var batch = await study.Read(Request(), default);
        List<OnlineStudy.Frame> frames = [];
        study.Compare(batch, "standard", frames.Add, default);
        Assert.Equal(new OnlineStudy.Frame(), Assert.Single(frames));
    }

    [Theory]
    [InlineData(302, "unavailable")]
    [InlineData(401, "denied")]
    [InlineData(403, "denied")]
    [InlineData(429, "busy")]
    [InlineData(500, "unavailable")]
    public async Task ErrorMessagesDoNotReflectUpstreamContent(int status, string summary)
    {
        using var study = new OnlineStudy(Address, Token, new Transport(_ =>
            new((HttpStatusCode)status) { Content = new StringContent(Token) }));
        var error = await Assert.ThrowsAsync<ArgumentException>(() => study.Read(Request(), default));
        Assert.Contains(summary, error.Message);
        Assert.DoesNotContain(Token, error.Message);
    }
}
