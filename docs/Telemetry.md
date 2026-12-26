# Collect and review desktop playtests

Use the collector to compare opt-in desktop attempts against Lab bots. The game, local recording, JSON export and the browser demo all work without a server. The browser demo sends no runs.

## Try it on this PC

Start Docker Desktop in Linux container mode. From the checkout on Windows, run the commands below. The [source setup](../README.md#from-source) covers Godot 4.8 .NET and the .NET 10 SDK. A packaged game can also connect without the development tools.

| Command | What happens |
| --- | --- |
| `.\Telemetry.cmd up` | Build and start the API and PostgreSQL. Wait for the readiness check. |
| `.\Telemetry.cmd game` | Launch the game from source with the local destination set. |
| `.\Telemetry.cmd lab` | Launch the private reader in a separate terminal. Open **Playtests**. |
| `.\Telemetry.cmd status` | Check the containers and verify API access to the database. |
| `.\Telemetry.cmd down` | Stop the local services and preserve the database volume. |
| `.\Telemetry.cmd test` | Build a separate disposable stack, test it and remove it. |

1. Press **D** on the main menu. Open **Online Sharing** and verify the destination is `http://127.0.0.1:5088/`. Select **Share New Runs**. Local recording can stay off.
2. Start a **new** Standard run. Fire one shot. The sharing screen shows the queue and last upload status. Practice and previous runs are excluded. A run appears after its first recorded action.
3. In Lab, choose **Playtests → Load online**. Look for one unfinished attempt. Finish the run and select **Refresh latest**. The result replaces the earlier snapshot and a completed win or loss becomes eligible for a bot comparison.
4. To remove the test data, choose **Delete Online Runs → Stop and Delete** in the game. Wait for confirmation while connected. Refresh Lab to see the change. **Clear view** only resets the current browser view.

![Desktop sharing consent with a placeholder server](OnlineSharing.png)

The local services bind only to this computer. A copy configured for `127.0.0.1` on a friend's PC points back at *their* PC. For remote players, use [a hosted collector](#host-a-closed-test) or the [manual JSON workflow](Playtesting.md#local-recording). Starting `Play.cmd` or `Lab.cmd` without configuration uses the ordinary offline workflow.

## Understand the sample

The collector stores the latest complete snapshot for each attempt, including unfinished attempts. It records the server receipt time of the latest change. **Load older** adds pages of 20 in order of first submission, newest first. **Refresh latest** replaces the view with the newest page. Changing the opponent replays the **loaded** sample. Changing filters affects the rows and denominators on screen. Lab fetches when requested. It does not continuously poll.

![Lab comparing four synthetic recordings from three playtest IDs](OnlinePlaytests.png)

Participant counts are distinct, resettable playtest IDs in the selected sample. A shared profile can represent several people. Reinstalling or deleting the ID can count someone again. Repeated seeds, voluntary sharing and missing sessions bias win rates. A still-active run could mean a break, a closed game or a connection issue. Starting over while recording marks a tracked unfinished attempt abandoned. Only complete, current-build wins and losses under current rules count in paired statistics. A client can modify its own records. Use these observations for balancing and follow-up questions.

## Data and control

* The consent screen lists what is sent and shows the exact receiving origin. Each participant gets a random secret and each attempt a random ID. Each upload contains one [playtest recording](Playtesting.md), including the seed, difficulty, build, decisions, machine snapshots, time intervals, activation counts, energy and results. The API stores a digest of the participant secret. It has no account, hardware ID, IP address, name, diagnostic file or raw-input fields. A hosting provider or proxy can still observe connection metadata. Treat the data as pseudonymous.
* The game stores the opt-in, origin, **private participant key**, current attempt and pending uploads in `user://sharing-v1.json`. Never send anyone this file or a whole profile. It authorizes deletion. Consent and the queue are independent of the game save and the manual JSON file. Launching with another origin or no origin suspends transmission. Return to the original endpoint to manage the old ID. To switch collectors, delete the old online runs while connected first.
* Only new runs after consent are eligible. An active attempt can resume after reopening if the save matches. Uploads run in the background. On a transient failure the game retries with increasing delays while open. Newer snapshots supersede older ones under the same ID. The queue holds at most 20 attempts or 4 MiB. At capacity the oldest snapshot is discarded with a warning. Each request is capped at 256 KiB.
* **Stop Sharing** cancels pending work and clears the queue. Previously received attempts remain. A request that has reached the server may still finish. **Delete Online Runs** also requests erasure of this ID's runs. Pending deletions retry when the game is open with the original endpoint. Keep the profile until confirmed. A successful deletion resets the ID. Re-enabling after deletion creates an unrelated ID. If the profile is unwritable, fix disk access before exiting and verify the warning clears.
* Runs cease to appear 90 days after their last accepted change. Duplicate sends do not extend this. Cleanup runs at startup and hourly while the service is running. A withdrawal retains just the participant digest and withdrawal time for 90 days to reject late uploads. A fresh browser load discards already displayed results. A hosted operator must address logs, backups and exported copies separately.

## Operate the local service

`Telemetry.cmd up` generates three random 32-byte secrets in `Collector/.env.local` on first use. Keep this ignored file private and back it up separately from the Docker volume. Losing or replacing the DB password will not update the existing database role. The database lives in `chain-reaction_playtests`. Only the API port is published on loopback. The local PostgreSQL role is dedicated to the collector. A normal shutdown preserves its data. The services restart with Docker unless explicitly stopped.

Lab reads the API with a separate bearer key held by its local C# process. The browser receives temporary aliases. Lab listens on port 4972 on loopback. Use it on a trusted workstation. Other local programs could read the open Lab session. Close the Lab process when done. Never forward its port, include the reader token in a game package, or share the output of Docker configuration or inspection commands that expand secrets.

If the **Load online** button is missing, close any existing Lab and launch `.\Telemetry.cmd lab`. If uploads remain queued, check `.\Telemetry.cmd status` and compare the exact origin. For an older schema or build, check the version in the inspector before interpreting a missing pair. No updates reach an already open Lab view until you refresh it.

## Host a closed test

The local setup does **not** provision cloud resources or make the game public. Use a dedicated host or managed container service when ready to accept external submissions.

1. Build from the repository root with `docker build -f Collector/Dockerfile -t chain-collector:0.1.1 .`. The final image runs the ASP.NET Core service on port 8080. Give it a private PostgreSQL 16 database and a dedicated login with schema creation and usage privileges in its own database. The service creates its tables and indexes on startup. The supplied Compose file and init script are for local use.
2. Inject `ConnectionStrings__Playtests` and `CHAIN_LAB_TOKEN` through the host's secret manager. Use a fresh random 64-hex-character reader token. Use PostgreSQL certificate verification for a remote database, e.g. `Host=db.example.org;Database=chain;Username=chain_collector;Password=<secret>;SSL Mode=VerifyFull;Root Certificate=/run/secrets/db-ca.crt`. See [Npgsql transport security](https://www.npgsql.org/doc/security.html).
3. Publish a dedicated HTTPS origin, e.g. `https://playtest.example.org`. Keep port 8080 private. Route directly to the API without redirects. Use `GET /healthz` as a readiness check. At the public edge allow `PUT /v1/runs/{uuid}` and `DELETE /v1/participant`. Restrict `GET /v1/runs` to the operator using a private network or an access rule as well as bearer authentication. Keep PostgreSQL and Lab private. Configure per-client rate limits, request size limits, spending alerts and redaction of authorization headers, paths containing IDs, request bodies and client addresses. No CORS configuration is needed for the desktop game.
4. Verify a test round, retries, deletion, and the operator's read access on a staging endpoint. Confirm a backup can be restored and erased records stay erased after a restore. Publish the applicable privacy notice, including who operates the service, contact details, data uses, retention, transfers, hosting logs, backups and deletion options. Review the actual collection and hosting arrangement before inviting participants.
5. Run `.\tools\Package.cmd --collector https://playtest.example.org` with the actual host. The `-online-win-x64.zip` includes only the public origin in `telemetry-url.txt` beside the executable. Do not include a reader token in the game. A bare `.\tools\Package.cmd` omits the destination. Passing a loopback origin makes a separate `-local-win-x64.zip` for testing on the same computer.
6. On the operator's machine, supply `CHAIN_TELEMETRY_URL` and `CHAIN_LAB_TOKEN` to the Lab process from a private environment, then run `Lab.cmd` or the packaged `Start Lab.cmd`. The local Docker helper deliberately selects the local service. The game checks `CHAIN_TELEMETRY_URL` first, then `telemetry-url.txt`. Both clients accept HTTPS origins with no path, user information, query or fragment. Plain HTTP is restricted to loopback.

The write API accepts client-generated credentials. These isolate each participant's changes and deletion, but anyone who knows the endpoint can generate a new identity. Protect a wider test with admission controls and monitoring appropriate to the expected traffic. There is no Steam ownership verification, anti-cheat verification or public dashboard.

## Protocol and checks

| Request | Behavior |
| --- | --- |
| `PUT /v1/runs/{uuid}` | Participant bearer. One schema-1 export containing exactly one run. A compatible checkpoint, duplicate or older prefix returns 204. Conflicting history returns 409. A withdrawn key returns 410. |
| `DELETE /v1/participant` | Participant bearer. Removes that participant's runs and records the withdrawal atomically. Repeating the request returns 204. |
| `GET /v1/runs?limit=20&before=…` | Private Lab bearer. Omit `before` on the first page. Use the returned `next` cursor until null. Maximum 50 records per page. |
| `GET /healthz` | Returns 200 when the collector can query its table. |

All service limits are per process. The current ceilings are 600 uploads, 120 withdrawals and 120 reader requests per minute. Rejection returns 429. Storage and CPU should be monitored before increasing these values.

`dotnet test Tests -c Release` runs offline checks. The three Docker cases are skipped by default. `.\Telemetry.cmd test` runs them against a separate project and disposable database, then exercises expiry after restarting the collector. It uses generated data only. For the browser interface, build LabDesk in Release, install the [browser test dependencies](../Web/README.md#build-and-test) and run `node LabDesk/check.mjs --online` with port 4972 free. This uses an isolated synthetic feed and a muted browser.
