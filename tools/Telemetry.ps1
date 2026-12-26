param(
    [ValidateSet('up','down','status','game','lab','test','help')]
    [string]$Action = 'help'
)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$settings = Join-Path $PWD 'Collector\.env.local'
$project = 'chain-reaction'
$origin = 'http://127.0.0.1:5088'
$names = @('CHAIN_DB_ADMIN', 'CHAIN_DB_PASSWORD', 'CHAIN_LAB_TOKEN')

function New-CollectorKey {
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $bytes = New-Object byte[] 32
        $rng.GetBytes($bytes)
        return [BitConverter]::ToString($bytes).Replace('-', '')
    } finally { $rng.Dispose() }
}

function Invoke-CollectorCompose {
    & docker compose --project-name $project --env-file $settings --file compose.yaml @args
    if ($LASTEXITCODE -ne 0) { throw "Docker Compose failed ($LASTEXITCODE)." }
}

function Wait-Collector {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while ($timer.Elapsed.TotalSeconds -lt 30) {
        try {
            $response = Invoke-WebRequest -UseBasicParsing -Uri "$origin/healthz" -TimeoutSec 2 -MaximumRedirection 0
            if ($response.StatusCode -eq 200) { return }
        } catch { }
        Start-Sleep -Milliseconds 500
    }
    throw 'The collector is unavailable. Run Telemetry.cmd status and check Docker Desktop.'
}

function Get-TestOrigin {
    $address = Invoke-CollectorCompose port collector 8080
    if ($address -notmatch '^127\.0\.0\.1:[0-9]+$') { throw 'Expected a private test endpoint.' }
    return 'http://' + $address
}

if ($Action -eq 'help') {
    Write-Output 'Telemetry.cmd up | game | lab | status | down | test'
    Write-Output 'Start Docker Desktop, then run up. Use game and lab in separate terminals. See docs/Telemetry.md.'
    exit 0
}

# Shell variables take precedence over Compose env files. Never silently use
# production credentials or another host in the local development commands.
foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $null) }
$env:CHAIN_COLLECTOR_PORT = '5088'
$env:CHAIN_TELEMETRY_URL = $origin

if ($Action -eq 'test') {
    # A separate Compose project with disposable credentials, port and volume.
    $project = 'chain-check-' + [guid]::NewGuid().ToString('N')
    $settings = [IO.Path]::GetTempFileName()
    $env:CHAIN_COLLECTOR_PORT = '0'
} elseif ($Action -ne 'up' -and !(Test-Path -LiteralPath $settings)) {
    throw 'Run Telemetry.cmd up first.'
}

if ($Action -eq 'test' -or !(Test-Path -LiteralPath $settings)) {
    $lines = foreach ($name in $names) { $name + '=' + (New-CollectorKey) }
    [IO.File]::WriteAllLines($settings, $lines, [Text.Encoding]::ASCII)
}

function Get-LabReaderKey {
    $line = Get-Content -LiteralPath $settings | Where-Object { $_ -cmatch '^CHAIN_LAB_TOKEN=[A-Fa-f0-9]{64}$' }
    if (!$line -or $line -is [array]) { throw 'Check CHAIN_LAB_TOKEN in the local collector env file.' }
    return $line.Split('=')[1]
}

function Test-CollectorExpiry {
    # Simulate a stopped collector coming back after a long outage. Use the
    # disposable DB only. A fresh withdrawal must still block late uploads.
    $age = @'
INSERT INTO playtest_runs(participant, attempt, snapshot, received)
VALUES (decode(repeat('aa', 32), 'hex'), gen_random_uuid(), '{}', now() - interval '91 days');
INSERT INTO playtest_withdrawals(participant, revoked) VALUES
    (decode(repeat('aa', 32), 'hex'), now() - interval '91 days'),
    (decode(repeat('bb', 32), 'hex'), now());
'@
    Invoke-CollectorCompose exec -T db psql -U postgres -d chain -v ON_ERROR_STOP=1 -c $age
    Invoke-CollectorCompose restart collector
    # Docker may choose a different ephemeral port after a restart.
    $origin = Get-TestOrigin
    Wait-Collector
    $counts = @'
SELECT (SELECT count(*) FROM playtest_runs),
       (SELECT count(*) FROM playtest_withdrawals WHERE revoked < now() - interval '90 days'),
       (SELECT count(*) FROM playtest_withdrawals WHERE participant = decode(repeat('bb', 32), 'hex'));
'@
    for ($i = 0; $i -lt 10; $i++) {
        $result = Invoke-CollectorCompose exec -T db psql -U postgres -d chain -At -c $counts
        if ($result -eq '0|0|1') { Write-Output 'Retention and database restart check passed.'; return }
        Start-Sleep -Milliseconds 500
    }
    throw 'Unexpected retention state after restarting the collector.'
}

switch ($Action) {
    'up' {
        Invoke-CollectorCompose up --build --detach --wait
        Wait-Collector
        Write-Output "Collector ready at $origin. Run Telemetry.cmd game or Telemetry.cmd lab."
    }
    'down' { Invoke-CollectorCompose down }
    'status' {
        Invoke-CollectorCompose ps
        Wait-Collector
        Write-Output "Collector ready at $origin."
    }
    'game' {
        & .\Play.cmd
        exit $LASTEXITCODE
    }
    'lab' {
        $env:CHAIN_LAB_TOKEN = Get-LabReaderKey
        & .\Lab.cmd
        exit $LASTEXITCODE
    }
    'test' {
        try {
            Invoke-CollectorCompose up --build --detach --wait
            $origin = Get-TestOrigin
            Wait-Collector
            $env:CHAIN_TEST_COLLECTOR_URL = $origin
            $env:CHAIN_TEST_LAB_TOKEN = Get-LabReaderKey
            & dotnet test Tests -c Release --filter 'FullyQualifiedName~CollectorIntegrationTests'
            if ($LASTEXITCODE -ne 0) { throw 'Collector checks failed.' }
            Test-CollectorExpiry
        } finally {
            try { Invoke-CollectorCompose down --volumes --rmi local }
            finally { [IO.File]::Delete($settings) }
        }
    }
}
