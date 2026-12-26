using System.Collections.Concurrent;
using System.Net;
using Works;

namespace Circuit.Tests;

public sealed class UploadTests : IDisposable
{
    const string Url = "https://lab.example.test";
    readonly string folder = Directory.CreateTempSubdirectory("chain-sharing-").FullName;
    readonly List<string> notes = [];
    string FilePath => Path.Combine(folder, "sharing-v1.json");
    public void Dispose() => Directory.Delete(folder, true);

    sealed record Sent(string Method, Uri Uri, string? Auth, string? Json)
    {
        public PlaytestRun Run => PlaytestExport.Decode(Json!).Runs.Single();
    }

    sealed class Server(Func<CancellationToken, Task<int>>? respond = null) : HttpMessageHandler
    {
        public readonly ConcurrentQueue<Sent> Requests = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requests.Enqueue(new(request.Method.Method, request.RequestUri!, request.Headers.Authorization?.ToString(),
                request.Content == null ? null : await request.Content.ReadAsStringAsync(token)));
            int status = respond == null ? 204 : await respond(token);
            return new((HttpStatusCode)status);
        }
    }

    sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    static async Task Until(RunUploads uploader, Func<bool> done)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!done())
        {
            uploader.Pump();
            await Task.Delay(5, deadline.Token);
        }
    }

    static Run Start(RunUploads uploader, uint seed = 15)
    {
        var game = new Run(seed, Difficulty.Standard);
        Assert.True(game.Edit(game.S.Rack with { Track = 1 }));
        uploader.NewRun(game, false);
        return game;
    }

    static void Shoot(RunUploads uploader, Run game)
    {
        var before = Saves.Decode(Saves.Encode(game));
        var shot = game.Fire(0);
        uploader.Log?.Shot(game, before, 0, null, shot);
        uploader.Log?.Observe(game);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("http://lab.example.test")]
    [InlineData("https://user:secret@lab.example.test")]
    [InlineData("https://lab.example.test/redirect")]
    [InlineData("https://lab.example.test/?token=xyz")]
    public void InvalidConfigurationAndMissingConsentStayOffline(string? url)
    {
        var server = new Server();
        using var upload = new RunUploads(folder, url, notes.Add, server);
        Assert.False(upload.Enable());
        Shoot(upload, Start(upload));
        upload.Pump();
        Assert.Null(upload.Log);
        Assert.Empty(server.Requests);
        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public async Task OnlyNewConsentedRunsAreSentAndLocalHistoryStaysSeparate()
    {
        var old = new Run(1);
        var local = new PlaytestLog(folder, notes.Add);
        local.SetEnabled(true, old);
        var before = Saves.Decode(Saves.Encode(old));
        local.Shot(old, before, 0, null, old.Fire(0));
        var original = File.ReadAllText(local.Export()!);
        var server = new Server();
        using var uploads = new RunUploads(folder, Url, notes.Add, server);
        Assert.False(uploads.Enabled);
        uploads.Resume(old);
        Assert.Null(uploads.Log);
        Assert.True(uploads.Enable());
        uploads.Resume(old);
        Assert.Null(uploads.Log);
        var game = Start(uploads);
        Shoot(uploads, new Run(15)); // unrelated practice
        Assert.Equal(0, uploads.Pending);
        while (game.Playing) Shoot(uploads, game);
        Assert.Equal(1, uploads.Pending);
        await Until(uploads, () => uploads.Pending == 0);
        var sent = Assert.Single(server.Requests);
        Assert.Equal("PUT", sent.Method);
        Assert.Equal(Url, sent.Uri.GetLeftPart(UriPartial.Authority));
        Assert.Matches(@"^/v1/runs/[a-f0-9-]{36}$", sent.Uri.PathAndQuery);
        Assert.Matches(@"^Bearer [a-fA-F0-9]{64}$", sent.Auth);
        Assert.Equal(15U, sent.Run.Seed);
        Assert.Equal(PlaytestOutcome.Lost, sent.Run.Outcome);
        Assert.Equal(3, sent.Run.Shots.Length);
        Assert.DoesNotContain(sent.Auth![7..], sent.Json!);
        Assert.Equal(original, File.ReadAllText(local.Export()!));
    }

    [Fact]
    public async Task AckCannotDiscardNewerActionsAndReloadPreservesTheAttemptId()
    {
        var wait = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var server = new Server(_ => wait.Task);
        Run game;
        using (var uploads = new RunUploads(folder, Url, notes.Add, server))
        {
            Assert.True(uploads.Enable());
            game = Start(uploads);
            Shoot(uploads, game);
            await Until(uploads, () => server.Requests.Count == 1);
            Shoot(uploads, game);
            wait.SetResult(204);
            await Until(uploads, () => uploads.Pending == 0);
        }
        var replay = new Server();
        using (var uploads = new RunUploads(folder, Url + "/", notes.Add, replay))
        {
            Assert.True(uploads.Enabled);
            Assert.Equal(0, uploads.Pending);
            game = Saves.Decode(Saves.Encode(game));
            uploads.Resume(game);
            Assert.NotNull(uploads.Log);
            Shoot(uploads, game);
            await Until(uploads, () => uploads.Pending == 0);
        }
        var sent = server.Requests.Concat(replay.Requests).ToList();
        Assert.Equal(new[] { 1, 2, 3 }, sent.Select(r => r.Run.Shots.Length));
        Assert.Single(sent.Select(r => r.Uri).Distinct());
        Assert.Single(sent.Select(r => r.Auth).Distinct());
        Assert.Equal(PlaytestOutcome.Lost, sent.Last().Run.Outcome);
    }

    [Fact]
    public async Task BackoffSurvivesRestartAndQueueKeepsMostRecentAttempts()
    {
        var clock = new Clock();
        var offline = new Server(_ => Task.FromResult(429));
        using (var uploads = new RunUploads(folder, Url, notes.Add, offline, clock))
        {
            Assert.True(uploads.Enable());
            for (uint i = 1; i <= 21; i++) Shoot(uploads, Start(uploads, i));
            Assert.Equal(20, uploads.Pending);
            await Until(uploads, () => uploads.Status.Contains("Retrying"));
            Assert.Single(offline.Requests);
        }
        var server = new Server();
        using var resumed = new RunUploads(folder, Url, notes.Add, server, clock);
        Assert.Equal(20, resumed.Pending);
        resumed.Resume(new Run(3));
        Assert.Null(resumed.Log);
        resumed.Pump();
        Assert.Empty(server.Requests);
        clock.Now += TimeSpan.FromMinutes(1);
        await Until(resumed, () => resumed.Pending == 0);
        Assert.Equal(offline.Requests.First(), server.Requests.First());
        Assert.Equal(20, server.Requests.Select(r => r.Uri).Distinct().Count());
        Assert.Equal(2U, server.Requests.First().Run.Seed);
        Assert.All(server.Requests.Take(19), r => Assert.Equal(PlaytestOutcome.Abandoned, r.Run.Outcome));
        Assert.Equal(PlaytestOutcome.Active, server.Requests.Last().Run.Outcome);
    }

    [Fact]
    public async Task StopCancelsPendingWorkAndDeleteRetriesUnderOldIdentityThenRotates()
    {
        var waiting = new Server(async token =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return 204;
        });
        var clock = new Clock();
        using (var uploads = new RunUploads(folder, Url, notes.Add, waiting, clock))
        {
            Assert.True(uploads.Enable());
            var game = Start(uploads);
            Shoot(uploads, game);
            await Until(uploads, () => waiting.Requests.Count == 1);
            uploads.Stop();
            Shoot(uploads, game);
            Assert.False(uploads.Enabled);
            Assert.Null(uploads.Log);
            Assert.Equal(0, uploads.Pending);
        }
        var offline = new Server(_ => throw new HttpRequestException());
        using (var uploads = new RunUploads(folder, Url, notes.Add, offline, clock))
        {
            Assert.False(uploads.Enabled);
            uploads.Delete();
            Assert.True(uploads.Deleting);
            Assert.False(uploads.Enable());
            await Until(uploads, () => !offline.Requests.IsEmpty);
        }
        clock.Now += TimeSpan.FromHours(1);
        var server = new Server();
        using var next = new RunUploads(folder, Url, notes.Add, server, clock);
        Assert.True(next.Deleting);
        await Until(next, () => !next.Deleting);
        var deletion = Assert.Single(server.Requests);
        Assert.Equal("DELETE", deletion.Method);
        Assert.Equal("/v1/participant", deletion.Uri.PathAndQuery);
        Assert.Equal(waiting.Requests.First().Auth, deletion.Auth);
        Assert.Null(deletion.Json);
        Assert.False(File.Exists(FilePath));
        Assert.True(next.Enable());
        Shoot(next, Start(next));
        await Until(next, () => next.Pending == 0);
        Assert.NotEqual(deletion.Auth, server.Requests.Last().Auth);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://other.example.test")]
    public async Task OtherOrAbsentDestinationPreservesConsentAndQueueForOriginalServerOnly(string? other)
    {
        using (var uploads = new RunUploads(folder, Url, notes.Add, new Server()))
        {
            Assert.True(uploads.Enable());
            Shoot(uploads, Start(uploads));
        }
        var original = File.ReadAllText(FilePath);
        var elsewhere = new Server();
        using (var changed = new RunUploads(folder, other, notes.Add, elsewhere))
        {
            Assert.False(changed.Enabled);
            Assert.True(changed.HasConsent);
            Assert.False(changed.Enable());
            Assert.Equal(1, changed.Pending);
            Assert.Contains("paused", changed.Status);
            Shoot(changed, Start(changed, 27));
            Assert.Null(changed.Log);
            changed.Pump();
        }
        Assert.Empty(elsewhere.Requests);
        Assert.Equal(original, File.ReadAllText(FilePath));
        var server = new Server();
        using var back = new RunUploads(folder, Url, notes.Add, server);
        Assert.True(back.Enabled);
        await Until(back, () => back.Pending == 0);
        Assert.Equal(15U, Assert.Single(server.Requests).Run.Seed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailedAtomicStopStillSuppressesPreviousConsentAtRestart(bool delete)
    {
        using (var uploads = new RunUploads(folder, Url, notes.Add, new Server()))
        {
            Assert.True(uploads.Enable());
            Shoot(uploads, Start(uploads));
            // Make the normal atomic replacement impossible, then restore
            // the old file as it would appear once an external lock cleared.
            File.Move(FilePath, FilePath + ".prior");
            Directory.CreateDirectory(FilePath);
            if (delete) uploads.Delete();
            else uploads.Stop();
            Assert.False(uploads.HasConsent);
            Assert.Equal(0, uploads.Pending);
            Directory.Delete(FilePath);
            File.Move(FilePath + ".prior", FilePath);
        }
        var server = new Server();
        using var next = new RunUploads(folder, Url, notes.Add, server);
        Assert.False(next.HasConsent);
        Assert.Equal(delete, next.Deleting);
        Assert.Equal(0, next.Pending);
        next.Pump();
        if (delete)
        {
            await Until(next, () => !next.Deleting);
            Assert.Equal("DELETE", Assert.Single(server.Requests).Method);
        }
        else Assert.Empty(server.Requests);
    }

    [Fact]
    public async Task RevocationDropsTheIdentityAndAllQueuedRuns()
    {
        var server = new Server(_ => Task.FromResult(410));
        using var uploads = new RunUploads(folder, Url, notes.Add, server);
        Assert.True(uploads.Enable());
        Shoot(uploads, Start(uploads));
        Shoot(uploads, Start(uploads));
        await Until(uploads, () => !uploads.Enabled);
        Assert.Null(uploads.Log);
        Assert.Equal(0, uploads.Pending);
        Assert.False(uploads.CanDelete);
        Assert.False(File.Exists(FilePath));
        Assert.Single(server.Requests);
    }

    [Fact]
    public void InvalidLocalStateAndFailedConsentWritesDoNotOptIn()
    {
        File.WriteAllText(FilePath, "{broken");
        using var uploads = new RunUploads(folder, Url, notes.Add);
        Assert.False(uploads.Enabled);
        Assert.False(uploads.Enable());
        Assert.Equal("{broken", File.ReadAllText(FilePath));
        using var unwritable = new RunUploads(Path.Combine(folder, "missing"), Url, notes.Add);
        Assert.False(unwritable.Enable());
        Assert.False(unwritable.Enabled);
    }
}
