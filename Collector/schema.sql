-- Each attempt has an immutable insertion position, even as it gains shots.
CREATE TABLE IF NOT EXISTS playtest_runs (
    position bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    participant bytea NOT NULL CHECK (octet_length(participant) = 32),
    attempt uuid NOT NULL,
    received timestamptz NOT NULL DEFAULT now(),
    snapshot jsonb NOT NULL,
    UNIQUE (participant, attempt)
);
CREATE INDEX IF NOT EXISTS playtest_runs_expiry ON playtest_runs(received);

-- A late PUT must not recreate a deleted participant's history.
CREATE TABLE IF NOT EXISTS playtest_withdrawals (
    participant bytea PRIMARY KEY CHECK (octet_length(participant) = 32),
    revoked timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS playtest_withdrawals_expiry ON playtest_withdrawals(revoked);
