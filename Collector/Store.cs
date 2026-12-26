using System.Buffers.Binary;
using System.Text.Json;
using Circuit;
using Npgsql;
using NpgsqlTypes;

namespace Collector;

internal sealed class Store(NpgsqlDataSource db)
{
    public async Task Initialize(CancellationToken token)
    {
        using var schema = new StreamReader(typeof(Store).Assembly.GetManifestResourceStream("Collector.schema.sql")!);
        await using var command = db.CreateCommand(await schema.ReadToEndAsync(token));
        await command.ExecuteNonQueryAsync(token);
    }

    public async Task Check(CancellationToken token)
    {
        await using var command = db.CreateCommand("SELECT 1 FROM playtest_runs LIMIT 1");
        await command.ExecuteScalarAsync(token);
    }

    // Readers filter at the cutoff even when this sweep is delayed.
    public async Task Sweep(CancellationToken token)
    {
        await using var command = db.CreateCommand("""
            DELETE FROM playtest_runs WHERE received <= now() - interval '90 days';
            DELETE FROM playtest_withdrawals WHERE revoked <= now() - interval '90 days';
            """);
        await command.ExecuteNonQueryAsync(token);
    }

    // Lock the participant, including when there is no row yet. A DELETE racing
    // the first PUT either wins first or removes the PUT before it commits.
    static async Task Lock(NpgsqlTransaction tx, byte[] owner, CancellationToken token)
    {
        await using var command = new NpgsqlCommand("SELECT pg_advisory_xact_lock($1)", tx.Connection, tx);
        command.Parameters.AddWithValue(BinaryPrimitives.ReadInt64BigEndian(owner));
        await command.ExecuteNonQueryAsync(token);
    }

    public async Task Withdraw(byte[] owner, CancellationToken token)
    {
        await using var connection = await db.OpenConnectionAsync(token);
        await using var tx = await connection.BeginTransactionAsync(token);
        await Lock(tx, owner, token);
        await using var command = new NpgsqlCommand("""
            WITH removed AS (DELETE FROM playtest_runs WHERE participant = $1)
            INSERT INTO playtest_withdrawals (participant) VALUES ($1)
            ON CONFLICT (participant) DO NOTHING
            """, connection, tx);
        command.Parameters.AddWithValue(owner);
        await command.ExecuteNonQueryAsync(token);
        await tx.CommitAsync(token);
    }

    public async Task<int> Put(byte[] owner, Guid id, PlaytestExport data, CancellationToken token)
    {
        await using var connection = await db.OpenConnectionAsync(token);
        await using var tx = await connection.BeginTransactionAsync(token);
        await Lock(tx, owner, token);

        await using var revoked = new NpgsqlCommand(
            "SELECT 1 FROM playtest_withdrawals WHERE participant = $1", connection, tx);
        revoked.Parameters.AddWithValue(owner);
        if (await revoked.ExecuteScalarAsync(token) != null) return 410;

        await using var prior = new NpgsqlCommand(
            "SELECT snapshot FROM playtest_runs WHERE participant = $1 AND attempt = $2 FOR UPDATE", connection, tx);
        prior.Parameters.AddWithValue(owner);
        prior.Parameters.AddWithValue(id);
        if (await prior.ExecuteScalarAsync(token) is string stored)
        {
            var existing = PlaytestExport.Decode(stored).Runs[0];
            var candidate = data.Runs[0];
            if (Extends(existing, candidate)) return 204; // equal or stale
            if (!Extends(candidate, existing)) return 409;
        }

        await using var write = new NpgsqlCommand("""
            INSERT INTO playtest_runs (participant, attempt, snapshot) VALUES ($1, $2, $3)
            ON CONFLICT (participant, attempt) DO UPDATE SET
                snapshot = excluded.snapshot, received = now()
            """, connection, tx);
        write.Parameters.AddWithValue(owner);
        write.Parameters.AddWithValue(id);
        write.Parameters.AddWithValue(NpgsqlDbType.Jsonb, data.Encode());
        await write.ExecuteNonQueryAsync(token);
        await tx.CommitAsync(token);
        return 204;
    }

    // The arrays inside a record compare by reference in C#. Compare their
    // canonical serialized prefix, including the rack, seed, build and rules.
    static bool Extends(PlaytestRun longer, PlaytestRun shorter)
    {
        if (longer.Shots.Length < shorter.Shots.Length || longer.Decisions.Length < shorter.Decisions.Length ||
            shorter.Partial && !longer.Partial) return false;
        var prefix = shorter.Outcome != PlaytestOutcome.Active ? longer : longer with
        {
            Shots = longer.Shots[..shorter.Shots.Length],
            Decisions = longer.Decisions[..shorter.Decisions.Length],
            Outcome = PlaytestOutcome.Active,
            Partial = shorter.Partial
        };
        return new PlaytestExport(PlaytestExport.Current, [prefix]).Encode() ==
            new PlaytestExport(PlaytestExport.Current, [shorter]).Encode();
    }

    internal sealed record Entry(Guid Id, string Participant, DateTime Received, JsonElement Run);
    internal sealed record Page(List<Entry> Items, long? Next);

    public async Task<Page> Read(long before, int limit, CancellationToken token)
    {
        await using var command = db.CreateCommand("""
            SELECT position, attempt, participant, received, snapshot->'runs'->0
            FROM playtest_runs
            WHERE position < $1 AND received > now() - interval '90 days'
            ORDER BY position DESC LIMIT $2
            """);
        command.Parameters.AddWithValue(before);
        command.Parameters.AddWithValue(limit + 1);
        await using var reader = await command.ExecuteReaderAsync(token);
        List<Entry> items = [];
        long last = 0;
        while (await reader.ReadAsync(token))
        {
            if (items.Count == limit) return new(items, last);
            last = reader.GetInt64(0);
            var pseudonym = Convert.ToHexStringLower(reader.GetFieldValue<byte[]>(2).AsSpan(0, 16));
            items.Add(new(reader.GetGuid(1), pseudonym, reader.GetDateTime(3),
                JsonSerializer.Deserialize<JsonElement>(reader.GetString(4))));
        }
        return new(items, null);
    }
}

internal sealed class Expiry(Store store, ILogger<Expiry> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try { await store.Sweep(token); }
            catch (NpgsqlException) { log.LogWarning("Playtest cleanup unavailable. Will retry next hour."); }
        }
        while (await timer.WaitForNextTickAsync(token));
    }
}
