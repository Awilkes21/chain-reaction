using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Circuit;
using Microsoft.AspNetCore.Http.Features;

namespace LabDesk;

internal static class Desk
{
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };
    static readonly SemaphoreSlim Jobs = new(4);
    internal sealed record Match(uint Seed, Difficulty Mode, string Bot, Weights? Champion = null);

    public static async Task Main(string[] args)
    {
        using var online = new OnlineStudy(Environment.GetEnvironmentVariable("CHAIN_TELEMETRY_URL"),
            Environment.GetEnvironmentVariable("CHAIN_LAB_TOKEN"));
        // Don't pass the private reader token to a launched browser or configuration providers.
        Environment.SetEnvironmentVariable("CHAIN_LAB_TOKEN", null);
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory,
            WebRootPath = "wwwroot"
        });
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.WebHost.ConfigureKestrel(server =>
        {
            server.ListenLocalhost(4972);
            server.Limits.MaxRequestBodySize = 8192;
        });
        var app = builder.Build();
        app.Use(async (ctx, next) =>
        {
            var req = ctx.Request;
            if (req.Host.Host is not ("localhost" or "127.0.0.1" or "[::1]") ||
                HttpMethods.IsPost(req.Method) && (req.Headers["X-Lab"] != "1" ||
                    req.Headers.TryGetValue("Origin", out var origin) &&
                    !string.Equals(origin, $"{req.Scheme}://{req.Host}", StringComparison.OrdinalIgnoreCase)))
            {
                ctx.Response.StatusCode = 403;
                return;
            }
            ctx.Response.Headers.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'";
            ctx.Response.Headers.CacheControl = "no-store";
            await next();
        });
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.MapGet("/api/catalog", () => Results.Json(new
        {
            bots = Observation.Bots,
            modes = Enum.GetNames<Difficulty>(),
            playtests = new { schema = PlaytestExport.Current, version = ReleaseInfo.Version,
                maxBytes = PlaytestExport.MaxBytes, online = online.Enabled },
            loads = Enum.GetValues<TestLoad>().ToDictionary(load => load.ToString(), load => load.Title()),
            parts = Catalog.Parts.ToDictionary(k => k.Key.ToString(), p =>
                new { p.Value.Name, p.Value.Mark, p.Value.Detail, p.Value.Cost })
        }, Json));
        app.MapPost("/api/watch", (HttpContext ctx) => Stream<Match, ShotFrame>(ctx, (match, emit, token) =>
        {
            if (!(Observation.Bots.Contains(match.Bot) || match.Bot == "champion" && match.Champion != null)
                || !Enum.IsDefined(match.Mode))
                throw new ArgumentException("Choose a listed bot and difficulty.");
            match.Champion?.Validate();
            Observation.Play(match.Seed, match.Mode, match.Bot, emit, token, match.Champion);
        }));
        app.MapPost("/api/balance", (HttpContext ctx) => Stream<BalanceOptions, BalanceFrame>(ctx, (options, emit, token) =>
        {
            options.Validate();
            foreach (var frame in Balance.Stream(options, token)) emit(frame);
        }));
        app.MapPost("/api/train", (HttpContext ctx) => Stream<TrainingOptions, TrainingFrame>(ctx, (options, emit, token) =>
        {
            options.Validate();
            foreach (var frame in Training.Stream(options, token)) emit(frame);
        }));
        app.MapPost("/api/playtests", (HttpContext ctx) =>
        {
            // Only this endpoint receives a full playtest export. Keep the 8 KiB
            // cap on all other experiments. No multipart data or upload paths.
            ctx.Features.GetRequiredFeature<IHttpMaxRequestBodySizeFeature>().MaxRequestBodySize = PlaytestExport.MaxBytes;
            string bot = ctx.Request.Query["bot"].ToString();
            return Stream<PlaytestExport, HumanPair>(ctx, (export, emit, token) =>
            {
                foreach (var pair in HumanStudy.Compare(export, bot, token)) emit(pair);
            }, HumanStudy.Read);
        });
        app.MapPost("/api/online", (HttpContext ctx) =>
        {
            string bot = ctx.Request.Query["bot"].ToString();
            return Stream<OnlineStudy.Batch, OnlineStudy.Frame>(ctx, (batch, emit, token) =>
                online.Compare(batch, bot, emit, token), online.Read);
        });

        const string address = "http://localhost:4972/";
        app.Lifetime.ApplicationStarted.Register(() =>
        {
            Console.WriteLine($"Chain Reaction Lab   {address}   Ctrl+C to stop");
            if (!args.Contains("--open")) return;
            try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { Console.WriteLine("Open the local address above in your browser."); }
        });
        await app.RunAsync();
    }

    // The engine uses synchronous callbacks. Give each request a bounded lifetime
    // and flush every completed observation without doing socket I/O inside Pilot.
    static async Task Stream<T, TFrame>(HttpContext ctx, Action<T, Action<TFrame>, CancellationToken> compute,
        Func<HttpRequest, CancellationToken, Task<T>>? read = null)
        where T : class
    {
        var token = ctx.RequestAborted;
        var response = ctx.Response;
        response.ContentType = "application/x-ndjson; charset=utf-8";
        if (!Jobs.Wait(0))
        {
            response.StatusCode = 429;
            await response.WriteAsync("{\"error\":\"Lab busy. Stop another experiment and retry.\"}\n", token);
            return;
        }
        using var stopped = CancellationTokenSource.CreateLinkedTokenSource(token);
        Task? producer = null;
        try
        {
            var options = read == null
                ? await JsonSerializer.DeserializeAsync<T>(ctx.Request.Body, Json, token) ?? throw new JsonException()
                : await read(ctx.Request, token);
            // Each endpoint bounds its shots, generations or study rows.
            var pipe = Channel.CreateUnbounded<TFrame>(new() { SingleReader = true, SingleWriter = true });
            producer = Task.Run(() =>
            {
                try { compute(options, frame => pipe.Writer.TryWrite(frame), stopped.Token); }
                finally { pipe.Writer.Complete(); }
            });
            await foreach (var frame in pipe.Reader.ReadAllAsync(token))
            {
                await response.WriteAsync(JsonSerializer.Serialize(frame, Json) + "\n", token);
                await response.Body.FlushAsync(token);
            }
            await producer;
        }
        catch (Exception) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            bool invalid = ex is ArgumentException or JsonException or BadHttpRequestException;
            if (!response.HasStarted) response.StatusCode = invalid ? 400 : 500;
            if (!invalid) Console.Error.WriteLine(ex);
            string error = ex switch
            {
                ArgumentException => ex.Message,
                _ when invalid => "Invalid request. Check the settings.",
                _ => "Experiment interrupted. See the local Lab console."
            };
            await response.WriteAsync(JsonSerializer.Serialize(new { error }) + "\n", token);
        }
        finally
        {
            stopped.Cancel();
            if (producer != null) await producer.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            Jobs.Release();
        }
    }
}
