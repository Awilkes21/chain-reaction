using Circuit;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LabDesk;

// Lab is the only reader. Neither the collector token nor its persistent
// participant and run IDs should go to browser code, URLs or exported files.
internal sealed class OnlineStudy : IDisposable
{
    internal sealed record Frame(HumanPair? Pair = null, string? Attempt = null, string? Participant = null,
        DateOnly? Received = null, string? Next = null);
    internal sealed record Item(Guid Id, string Participant, DateTimeOffset Received, JsonElement Run);
    internal sealed record Page(Item[] Items, long? Next);
    internal sealed record Batch(Page Page, PlaytestExport Export);

    const int PageSize = 20;
    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 20
    };
    readonly byte[] sessionKey = RandomNumberGenerator.GetBytes(32);
    readonly HttpClient? client;
    public bool Enabled => client != null;

    public OnlineStudy(string? origin, string? token, HttpMessageHandler? handler = null)
    {
        if (!CollectorOrigin.TryParse(origin, out var uri) || token is not { Length: 64 } ||
            !token.All(char.IsAsciiHexDigit)) return;
        client = new HttpClient(handler ?? new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseCookies = false, PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        })
        {
            BaseAddress = uri, Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 6 * 1024 * 1024
        };
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
    }

    public void Dispose() => client?.Dispose();

    public async Task<Batch> Read(HttpRequest request, CancellationToken cancellation)
    {
        if (client == null) throw new ArgumentException("Online playtests are not configured in this Lab.");
        if (!Observation.Bots.Contains(request.Query["bot"].ToString()))
            throw new ArgumentException("Select a built-in bot profile.");
        long before = long.MaxValue;
        string path = $"/v1/runs?limit={PageSize}";
        if (request.Query.TryGetValue("before", out var cursor))
        {
            if (!long.TryParse(cursor.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out before) || before < 1)
                throw new ArgumentException("Invalid page. Refresh online runs.");
            path += $"&before={before}";
        }

        try
        {
            using var response = await client.GetAsync(path, cancellation);
            if (response.StatusCode != HttpStatusCode.OK)
                throw new ArgumentException(response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Collector access denied. Check the Lab token and restart Lab.",
                    HttpStatusCode.TooManyRequests => "Collector busy. Wait before trying again.",
                    _ => "Collector unavailable. Check its address and try again."
                });
            var page = JsonSerializer.Deserialize<Page>(await response.Content.ReadAsByteArrayAsync(cancellation), Json);
            if (page == null || page.Items.Length > PageSize ||
                page.Next is long next && (next <= 0 || next >= before || page.Items.Length == 0))
                throw new InvalidDataException();

            List<PlaytestRun> runs = [];
            foreach (var item in page.Items)
            {
                if (item == null || item.Id == Guid.Empty || item.Participant.Length != 32 ||
                    !item.Participant.All(char.IsAsciiHexDigitLower) || item.Received == default)
                    throw new InvalidDataException();
                // Apply the same type, field and gameplay limits as a local recording.
                var json = $$"""{"schema":{{PlaytestExport.Current}},"runs":[{{item.Run.GetRawText()}}]}""";
                runs.Add(PlaytestExport.Decode(json).Runs.Single());
            }
            return new(page, new(PlaytestExport.Current, [.. runs]));
        }
        catch (Exception e) when (e is JsonException or InvalidDataException)
        {
            throw new ArgumentException("Incompatible online playtests. Check the collector and Lab versions.");
        }
        catch (Exception e) when (e is HttpRequestException or IOException ||
                                  e is OperationCanceledException && !cancellation.IsCancellationRequested)
        {
            throw new ArgumentException("Could not reach the collector. Check the connection and try again.");
        }
    }

    // Stable within this Lab process, including across pagination and refresh.
    string Alias(string value) => Convert.ToHexStringLower(
        HMACSHA256.HashData(sessionKey, Encoding.UTF8.GetBytes(value)).AsSpan(0, 16));

    public void Compare(Batch batch, string bot, Action<Frame> emit, CancellationToken token)
    {
        int i = 0;
        foreach (var pair in HumanStudy.Compare(batch.Export, bot, token))
        {
            var item = batch.Page.Items[i++];
            emit(new(pair, Alias(item.Participant + item.Id), Alias(item.Participant),
                DateOnly.FromDateTime(item.Received.UtcDateTime)));
        }
        // A terminal frame also distinguishes an empty page from an interrupted stream.
        emit(new(Next: batch.Page.Next?.ToString(CultureInfo.InvariantCulture)));
    }
}
