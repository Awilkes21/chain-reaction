using Circuit;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Works;

// Owned by the game thread. Only the HTTP request runs on a worker. Pump
// observes completed tasks, so game input never waits on the network.
internal sealed class RunUploads : IDisposable
{
    const int MaxBody = 256 * 1024;
    const int MaxFile = 4 * 1024 * 1024;
    enum Mode { Off, Sharing, Delete }
    sealed record Current(Guid Id, uint Seed, Difficulty Level, bool Retry, string Version);
    sealed record Entry(Guid Id, string Body, bool Accepted = false);
    sealed record State(string Origin, string Key, Mode Mode, Current? Current, Entry[] Entries,
        int Failures = 0, DateTimeOffset RetryAfter = default);
    sealed record Request(Entry? Entry, CancellationTokenSource Cancel, Task<int> Result);

    static readonly JsonSerializerOptions Json = new()
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    readonly Uri? origin;
    readonly string path;
    readonly string stopPath;
    readonly Action<string> notify;
    readonly HttpClient http;
    readonly TimeProvider clock;
    State? state;
    Request? request;
    bool blocked, dirty;
    DateTimeOffset retrySave;
    string last = "";

    public PlaytestLog? Log { get; private set; }
    public bool HasConsent => state?.Mode == Mode.Sharing;
    public bool Enabled => HasConsent && !Changed;
    public bool Deleting => state?.Mode == Mode.Delete;
    public int Pending => state?.Entries.Count(e => !e.Accepted) ?? 0;
    public bool CanDelete => state != null && !Deleting;
    public bool CanEnable => origin != null && !blocked && !HasConsent && !Deleting && !Changed && (!dirty || state == null);
    bool Changed => state != null && state.Origin != origin?.AbsoluteUri;
    public string Destination => state?.Origin ?? origin?.AbsoluteUri ?? "No collector configured";
    public string Status => blocked ? "Sharing file unreadable. Uploads blocked." :
        dirty && state is { Mode: not Mode.Sharing } ? "Stop not saved. Sharing may resume on restart. Check disk access." :
        dirty ? "Cannot save sharing settings. Check disk access." :
        Changed && Deleting ? "Deletion paused. Reopen the build for the listed server." :
        Changed && HasConsent ? "Sharing paused. Reopen the build for the listed server to resume." :
        Changed ? "Sharing off. Previous uploads belong to the listed server." :
        Deleting ? "Sharing off. Deletion pending until connected." :
        !Enabled ? origin == null ? "Offline build. Online sharing unavailable." : "Online sharing off." :
        state!.Failures > 0 ? $"Connection failed. Retrying automatically. {Pending} queued." :
        Pending > 0 ? $"Sharing on. {Pending} queued." :
        last != "" ? last : Log == null ? "Sharing on for new runs." : "Sharing on. Waiting for a move.";

    public static string? ConfiguredEndpoint(string directory)
    {
        string? url = Environment.GetEnvironmentVariable("CHAIN_TELEMETRY_URL");
        if (url != null) return url;
        var file = new FileInfo(Path.Combine(directory, "telemetry-url.txt"));
        try { return file.Exists && file.Length <= 512 ? File.ReadAllText(file.FullName).Trim() : null; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    public RunUploads(string folder, string? endpoint, Action<string> notify,
        HttpMessageHandler? handler = null, TimeProvider? clock = null)
    {
        this.notify = notify;
        this.clock = clock ?? TimeProvider.System;
        path = Path.Combine(folder, "sharing-v1.json");
        stopPath = Path.Combine(folder, "sharing-stop");
        if (CollectorOrigin.TryParse(endpoint, out var parsed)) origin = parsed;
        http = new(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            Timeout = TimeSpan.FromSeconds(12),
            MaxResponseContentBufferSize = 4096
        };
        if (!File.Exists(path)) return;
        try
        {
            if (new FileInfo(path).Length > MaxFile) throw new InvalidDataException();
            var saved = JsonSerializer.Deserialize<State>(File.ReadAllText(path), Json);
            if (saved == null || !CollectorOrigin.TryParse(saved.Origin, out _) ||
                saved.Key.Length != 64 || !saved.Key.All(char.IsAsciiHexDigit) ||
                !Enum.IsDefined(saved.Mode) || saved.Failures is < 0 or > 8 ||
                saved.Entries.Length > PlaytestExport.MaxRuns ||
                saved.Current?.Id == Guid.Empty || saved.Entries.Any(e => e == null || e.Id == Guid.Empty) ||
                saved.Entries.DistinctBy(e => e.Id).Count() != saved.Entries.Length ||
                saved.Mode != Mode.Sharing && (saved.Entries.Length != 0 || saved.Current != null))
                throw new InvalidDataException();
            foreach (var entry in saved.Entries)
            {
                // Re-validate persisted requests. Never forward arbitrary JSON.
                if (Encoding.UTF8.GetByteCount(entry.Body) > MaxBody ||
                    PlaytestExport.Decode(entry.Body) is not { Runs.Length: 1 } export ||
                    export.Encode() != entry.Body) throw new InvalidDataException();
            }
            state = saved;
            // A locked outbox may have prevented an atomic replacement at opt-out.
            // Even a truncated stop marker must suppress all pending uploads.
            try { Halt(File.ReadAllText(stopPath) == "delete" ? Mode.Delete : Mode.Off); }
            catch (FileNotFoundException) { }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            state = null;
            blocked = true;
            notify("Online sharing file unreadable. Uploads are blocked.");
        }
    }

    public bool Enable()
    {
        if (!CanEnable) return false;
        var next = new State(origin!.AbsoluteUri, state?.Key ?? Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
            Mode.Sharing, null, []);
        if (!Store(next)) return false;
        state = next;
        last = "";
        return true;
    }

    public void Stop()
    {
        if (HasConsent) Halt(Mode.Off);
    }

    public void Delete()
    {
        if (CanDelete) Halt(Mode.Delete);
    }

    void Halt(Mode mode)
    {
        Cancel();
        Log = null;
        state = new(state!.Origin, state.Key, mode, null, []);
        if (Store(state)) return;
        try { File.WriteAllText(stopPath, mode == Mode.Delete ? "delete" : "stop"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            notify("Stop not saved. Sharing may resume on restart. Check disk access.");
        }
    }

    public void NewRun(Run game, bool retry)
    {
        if (!Enabled) return;
        // NewRun first closes the old recorder as abandoned, under its old ID.
        Log ??= new PlaytestLog(Capture);
        Log.NewRun(game, retry);
        state = state! with
        {
            Current = new(Guid.NewGuid(), game.S.Seed, game.S.Difficulty, retry, ReleaseInfo.Version),
            Entries = state.Entries.Where(e => !e.Accepted).ToArray()
        };
        last = "";
        Store(state);
    }

    public void Resume(Run game)
    {
        if (!Enabled || state?.Current is not { } active || active.Seed != game.S.Seed ||
            active.Level != game.S.Difficulty || active.Version != ReleaseInfo.Version ||
            !(game.Playing || game.Shopping)) return;
        var entry = state.Entries.FirstOrDefault(e => e.Id == active.Id);
        if (entry == null)
        {
            if (game.S.Fired != 0 || game.S.Vent) return;
            Log = new PlaytestLog(Capture);
            Log.NewRun(game, active.Retry);
            return;
        }
        var previous = PlaytestExport.Decode(entry.Body).Runs[0];
        if (previous.Outcome != PlaytestOutcome.Active || !PlaytestLog.Compatible(game, previous)) return;
        Log = new PlaytestLog(Capture, previous);
        Log.SetEnabled(true, game);
    }

    void Capture(PlaytestRun run)
    {
        if (!Enabled || state?.Current is not { } cur) return;
        string json = new PlaytestExport(PlaytestExport.Current, [run]).Encode();
        if (Encoding.UTF8.GetByteCount(json) > MaxBody)
        {
            notify("Online run too large. Sharing resumes next run.");
            return;
        }
        Entry[] entries = [.. state.Entries.Where(e => e.Id != cur.Id), new(cur.Id, json)];
        if (entries.Length > PlaytestExport.MaxRuns)
        {
            entries = entries[1..];
            notify("Online queue full. Oldest upload discarded.");
        }
        state = state with { Entries = entries, Current = run.Outcome == PlaytestOutcome.Active ? cur : null };
        Store(state);
    }

    bool Store(State next)
    {
        try
        {
            string json = JsonSerializer.Serialize(next, Json);
            while (Encoding.UTF8.GetByteCount(json) > MaxFile)
            {
                next = next with { Entries = next.Entries[1..] };
                state = next;
                json = JsonSerializer.Serialize(next, Json);
                notify("Online queue full. Oldest upload discarded.");
            }
            Saves.WriteEncoded(json, path);
            if (File.Exists(stopPath)) File.Delete(stopPath);
            dirty = false;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            dirty = true;
            retrySave = clock.GetUtcNow().AddSeconds(5);
            notify("Sharing changes could not be saved. Check disk access before quitting.");
            return false;
        }
    }

    public void Pump()
    {
        if (state == null) return;
        if (dirty)
        {
            if (clock.GetUtcNow() < retrySave || !Store(state)) return;
        }
        if (Changed || !(Enabled || Deleting)) return;
        if (request != null)
        {
            if (!request.Result.IsCompleted) return;
            var completed = request;
            request = null;
            completed.Cancel.Dispose();
            Resolve(completed.Entry, completed.Result.GetAwaiter().GetResult());
            return;
        }
        if (state.RetryAfter > clock.GetUtcNow()) return;
        var item = state.Entries.FirstOrDefault(e => !e.Accepted);
        if (item == null && !Deleting) return;
        var cancel = new CancellationTokenSource();
        var key = state.Key;
        var token = cancel.Token;
        request = new(item, cancel, Task.Run(() => Send(key, item, token)));
    }

    async Task<int> Send(string key, Entry? item, CancellationToken token)
    {
        try
        {
            var uri = new Uri(origin!, item == null ? "/v1/participant" : $"/v1/runs/{item.Id:D}");
            using var message = new HttpRequestMessage(item == null ? HttpMethod.Delete : HttpMethod.Put, uri);
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            if (item != null) message.Content = new StringContent(item.Body, Encoding.UTF8, "application/json");
            using var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, token);
            return (int)response.StatusCode;
        }
        catch (Exception)
        {
            // Keep transport failures out of the gameplay loop and never log
            // exception text that may contain request details.
            return 0;
        }
    }

    void Resolve(Entry? item, int status)
    {
        if (status == 410 || item == null && status == 204)
        {
            Log = null;
            state = null;
            try { File.Delete(path); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { dirty = true; }
            notify("Online records deleted. Sharing off.");
            return;
        }
        if (status == 204 || item != null && status is 400 or 409 or 413 or 422)
        {
            // An update may have arrived while this PUT was in flight.
            var entries = state!.Entries.Where(e => !ReferenceEquals(e, item) || e.Id == state.Current?.Id)
                .Select(e => ReferenceEquals(e, item) ? e with { Accepted = true } : e).ToArray();
            state = state with { Entries = entries, Failures = 0, RetryAfter = default };
            last = status == 204 ? "Sharing on. Latest upload received." : "Sharing on. Collector rejected a run.";
        }
        else
        {
            int failures = Math.Min(8, state!.Failures + 1);
            state = state with { Failures = failures, RetryAfter = clock.GetUtcNow().AddSeconds(2 << failures) };
        }
        Store(state);
    }

    void Cancel()
    {
        request?.Cancel.Cancel();
        request?.Cancel.Dispose();
        request = null;
    }

    public void Dispose()
    {
        Cancel();
        http.Dispose();
    }
}
