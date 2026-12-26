using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LabDesk;
using Microsoft.AspNetCore.Http;
using Works;

namespace Circuit.Tests;

// Only the disposable loopback stack created by Telemetry.cmd test is eligible.
// An ordinary dotnet test run needs neither Docker nor any network access.
public class CollectorIntegrationTests : IDisposable
{
    sealed class DockerFact : FactAttribute
    {
        public DockerFact()
        {
            if (Origin == null || Reader == null) Skip = "Run Telemetry.cmd test with Docker Desktop.";
        }
    }

    static string? Origin => Environment.GetEnvironmentVariable("CHAIN_TEST_COLLECTOR_URL");
    static string? Reader => Environment.GetEnvironmentVariable("CHAIN_TEST_LAB_TOKEN");
    static string Token() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    readonly HttpClient client = new(new HttpClientHandler { AllowAutoRedirect = false });
    readonly string folder = Directory.CreateTempSubdirectory("chain-collector-").FullName;
    public CollectorIntegrationTests()
    {
        Assert.True(CollectorOrigin.TryParse(Origin, out var target) && target.Host == "127.0.0.1");
        client.BaseAddress = target;
    }
    public void Dispose()
    {
        client.Dispose();
        Directory.Delete(folder, true);
    }

    async Task<string> Send(HttpMethod method, string path, string? bearer, int expected,
        string? body = null, string type = "application/json")
    {
        using var msg = new HttpRequestMessage(method, path);
        if (bearer != null) msg.Headers.Authorization = new("Bearer", bearer);
        if (body != null) msg.Content = new StringContent(body, Encoding.UTF8, type);
        using var result = await client.SendAsync(msg);
        Assert.Equal(expected, (int)result.StatusCode);
        Assert.True(result.Headers.CacheControl?.NoStore);
        return await result.Content.ReadAsStringAsync();
    }

    static string Sample(uint seed, PlaytestOutcome outcome = PlaytestOutcome.Active, int seconds = 1)
    {
        var change = new PlaytestDecision(1, "Redraw", seconds, 0, null, null, null, null, null, [], []);
        return new PlaytestExport(PlaytestExport.Current, [
            new(ReleaseInfo.Version, seed, Difficulty.Standard, outcome, false, false, [], [change])
        ]).Encode();
    }

    [DockerFact]
    public async Task RejectsUntrustedInputAndSeparatesReaderFromParticipant()
    {
        string member = Token(), path = $"/v1/runs/{Guid.NewGuid()}";
        string body = Sample(7);
        await Send(HttpMethod.Get, "/v1/runs", null, 401);
        await Send(HttpMethod.Get, "/v1/runs", member, 401);
        await Send(HttpMethod.Get, "/v1/runs?limit=51", Reader, 400);
        await Send(HttpMethod.Get, "/v1/runs?before=0", Reader, 400);
        await Send(HttpMethod.Delete, "/v1/participant", Reader, 401);
        await Send(HttpMethod.Put, path, Reader, 401, body);
        await Send(HttpMethod.Put, path, "short", 401, body);
        await Send(HttpMethod.Put, path, member, 415, body, "text/plain");
        await Send(HttpMethod.Put, path, member, 413, new string('x', 256 * 1024 + 1));
        var single = PlaytestExport.Decode(body).Runs.Single();
        foreach (var invalid in new[] { "{}", "null", "{\"schema\":1,\"runs\":[null]}",
            body.Replace("\"seed\":7", "\"email\":\"forbidden\",\"seed\":7"),
            body.Replace("\"shots\":[]", "\"shots\":[null]"),
            body.Replace("\"seed\":7", "\"seed\":7,\"seed\":8"),
            new PlaytestExport(PlaytestExport.Current, [single,single]).Encode() })
            await Send(HttpMethod.Put, path, member, 400, invalid);
    }

    [DockerFact]
    public async Task RetriesReplayOrderAndDeleteRacesAreSafeAndIsolated()
    {
        string a = Token(), b = Token(), path = $"/v1/runs/{Guid.NewGuid()}";
        var first = Sample(7);
        var final = Sample(7, PlaytestOutcome.Abandoned);
        await Task.WhenAll(Enumerable.Range(0, 12).Select(i => Send(HttpMethod.Put, path, a, 204, i % 2 == 0 ? first : final)));
        await Send(HttpMethod.Put, path, a, 409, Sample(8));
        await Send(HttpMethod.Put, path, a, 409, Sample(7, seconds: 3));
        await Send(HttpMethod.Put, path, a, 204, first);
        await Send(HttpMethod.Put, path, b, 204, Sample(9)); // same run UUID, different owner
        async Task<JsonElement> Get(string query = "")
        {
            var raw = await Send(HttpMethod.Get, "/v1/runs" + query, Reader, 200);
            Assert.DoesNotContain(a, raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(b, raw, StringComparison.OrdinalIgnoreCase);
            return JsonSerializer.Deserialize<JsonElement>(raw);
        }
        var page = await Get("?limit=1");
        Assert.Equal(9, page.GetProperty("items")[0].GetProperty("run").GetProperty("seed").GetInt32());
        var older = await Get("?limit=1&before=" + page.GetProperty("next").GetInt64());
        Assert.Equal(JsonValueKind.Null, older.GetProperty("next").ValueKind);
        Assert.Equal("Abandoned", older.GetProperty("items")[0].GetProperty("run").GetProperty("outcome").GetString());
        await Send(HttpMethod.Delete, "/v1/participant", a, 204);
        await Send(HttpMethod.Delete, "/v1/participant", a, 204);
        await Send(HttpMethod.Put, path, a, 410, final);
        Assert.Single((await Get()).GetProperty("items").EnumerateArray());

        async Task Race()
        {
            using var msg = new HttpRequestMessage(HttpMethod.Put, $"/v1/runs/{Guid.NewGuid()}");
            msg.Headers.Authorization = new("Bearer", b);
            msg.Content = new StringContent(first, Encoding.UTF8, "application/json");
            using var result = await client.SendAsync(msg);
            Assert.True(result.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NoContent);
        }
        await Task.WhenAll(Race(), Race(), Send(HttpMethod.Delete, "/v1/participant", b, 204), Race());
        Assert.Empty((await Get()).GetProperty("items").EnumerateArray());
    }

    [DockerFact]
    public async Task DesktopToDatabaseToLabWithResumeAndDeletion()
    {
        var game = new Run(15, Difficulty.Standard);
        Assert.True(game.Edit(game.S.Rack with { Track = 1 }));
        using var lab = new OnlineStudy(Origin, Reader);
        var request = new DefaultHttpContext().Request;
        request.QueryString = new("?bot=standard");
        async Task<List<OnlineStudy.Frame>> Read()
        {
            var batch = await lab.Read(request, default);
            List<OnlineStudy.Frame> rows = [];
            lab.Compare(batch, "standard", rows.Add, default);
            return rows.Where(r => r.Pair != null).ToList();
        }

        static async Task Flush(RunUploads sender)
        {
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            do
            {
                sender.Pump();
                await Task.Delay(10, deadline.Token);
            } while (sender.Pending > 0 || sender.Deleting);
        }

        void Shoot(RunUploads sender)
        {
            var before = Saves.Decode(Saves.Encode(game));
            var result = game.Fire(0);
            sender.Log!.Shot(game, before, 0, null, result);
            sender.Log.Observe(game);
        }

        using (var sender = new RunUploads(folder, Origin, _ => { }))
        {
            Assert.False(sender.Enabled);
            Assert.True(sender.Enable());
            sender.NewRun(game, false);
            Shoot(sender);
            Assert.Equal(1, sender.Pending);
            await Flush(sender);
        }
        var open = Assert.Single(await Read());
        Assert.Equal("In progress", open.Pair!.Excluded);

        using var resumed = new RunUploads(folder, Origin, _ => { });
        resumed.Resume(game);
        Shoot(resumed);
        Shoot(resumed);
        Assert.Equal(Phase.Lost, game.S.Phase);
        await Flush(resumed);
        var final = Assert.Single(await Read());
        Assert.Equal(open.Attempt, final.Attempt);
        Assert.Equal(open.Participant, final.Participant);
        Assert.Equal(3, final.Pair!.Player!.Shots);
        Assert.False(final.Pair.Player.Won);
        Assert.NotNull(final.Pair.Bot);
        resumed.Stop();
        Assert.Single(await Read());
        resumed.Delete();
        await Flush(resumed);
        Assert.Empty(await Read());
        Assert.False(resumed.Enabled);
    }
}
