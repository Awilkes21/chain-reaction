using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Circuit;
using Microsoft.AspNetCore.RateLimiting;
using Npgsql;

namespace Collector;

internal static class Program
{
    const int MaxBytes = 256 * 1024;
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateSlimBuilder(args);
        var connection = builder.Configuration.GetConnectionString("Playtests")
            ?? throw new InvalidOperationException("Set ConnectionStrings__Playtests.");
        var reader = Key(builder.Configuration["CHAIN_LAB_TOKEN"])
            ?? throw new InvalidOperationException("Set CHAIN_LAB_TOKEN to 32 random bytes in hexadecimal.");
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.WebHost.ConfigureKestrel(server =>
        {
            server.AddServerHeader = false;
            server.Limits.MaxRequestBodySize = MaxBytes;
            server.Limits.MaxConcurrentConnections = 128;
        });
        builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connection));
        builder.Services.AddSingleton<Store>();
        builder.Services.AddHostedService<Expiry>();
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = 429;
            // Bound total ingestion even for clients that continually invent
            // new participant keys. Preserve capacity for withdrawal and reads.
            static void Window(FixedWindowRateLimiterOptions o, int requests)
            {
                o.PermitLimit = requests;
                o.Window = TimeSpan.FromMinutes(1);
                o.QueueLimit = 0;
            }
            options.AddFixedWindowLimiter("write", o => Window(o, 600));
            options.AddFixedWindowLimiter("withdraw", o => Window(o, 120));
            options.AddFixedWindowLimiter("read", o => Window(o, 120));
        });

        var app = builder.Build();
        await app.Services.GetRequiredService<Store>().Initialize(app.Lifetime.ApplicationStopping);
        app.Use(async (ctx, next) =>
        {
            ctx.Response.Headers.CacheControl = "no-store";
            try { await next(); }
            catch (BadHttpRequestException ex) when (!ctx.Response.HasStarted)
            {
                ctx.Response.StatusCode = ex.StatusCode;
            }
            catch (NpgsqlException) when (!ctx.Response.HasStarted)
            {
                app.Logger.LogWarning("Playtest database unavailable.");
                ctx.Response.StatusCode = 503;
            }
        });
        app.UseRateLimiter();
        app.MapGet("/healthz", async (Store store, CancellationToken token) =>
        {
            await store.Check(token);
            return Results.Ok();
        });

        app.MapPut("/v1/runs/{id:guid}", async (Guid id, HttpRequest request, Store store, CancellationToken token) =>
        {
            if (Participant(request, reader) is not { } owner) return Results.Unauthorized();
            if (id == Guid.Empty) return Results.BadRequest();
            if (request.ContentLength > MaxBytes) return Results.StatusCode(413);
            if (!request.HasJsonContentType() || request.Headers.ContainsKey("Content-Encoding"))
                return Results.StatusCode(415);
            PlaytestExport data;
            try
            {
                using var input = new StreamReader(request.Body, new UTF8Encoding(false, true), false, leaveOpen: true);
                data = PlaytestExport.Decode(await input.ReadToEndAsync(token));
            }
            catch (Exception ex) when (ex is InvalidDataException or DecoderFallbackException)
            {
                return Results.BadRequest();
            }
            if (data.Runs.Length != 1 || Encoding.UTF8.GetByteCount(data.Encode()) > MaxBytes)
                return Results.BadRequest();
            return Results.StatusCode(await store.Put(owner, id, data, token));
        }).RequireRateLimiting("write");

        app.MapDelete("/v1/participant", async (HttpRequest request, Store store, CancellationToken token) =>
        {
            if (Participant(request, reader) is not { } owner) return Results.Unauthorized();
            await store.Withdraw(owner, token);
            return Results.NoContent();
        }).RequireRateLimiting("withdraw");

        app.MapGet("/v1/runs", async (HttpRequest request, Store store, int? limit, long? before, CancellationToken token) =>
        {
            if (Bearer(request) is not { } key || !CryptographicOperations.FixedTimeEquals(key, reader))
                return Results.Unauthorized();
            if (limit is < 1 or > 50 || before is <= 0) return Results.BadRequest();
            return Results.Json(await store.Read(before ?? long.MaxValue, limit ?? 20, token));
        }).RequireRateLimiting("read");
        await app.RunAsync();
    }

    static byte[]? Key(string? text) => text is { Length: 64 } && text.All(char.IsAsciiHexDigit)
        ? Convert.FromHexString(text) : null;

    static byte[]? Bearer(HttpRequest request)
    {
        string auth = request.Headers.Authorization.ToString();
        return auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? Key(auth[7..]) : null;
    }

    // A participant's random capability authorizes only its own submissions
    // and deletion. Raw keys never enter the database, responses or URLs.
    static byte[]? Participant(HttpRequest request, byte[] reader) =>
        Bearer(request) is { } key && !CryptographicOperations.FixedTimeEquals(key, reader)
            ? SHA256.HashData(key) : null;
}
