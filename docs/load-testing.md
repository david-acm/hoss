# Load testing

How much play the deployed Hoss holds, and what gives first (#99). The runner, `tools/Hoss.Load`, plays virtual tables
of the game's own client against a **short-lived staging copy of prod** and writes NBomber's reports plus a
`summary.json` of its own measurements. It is a separate tool, not a test suite: no `dotnet test` runs it, and nothing in
CI starts it on a PR. The `load-test.yml` workflow (staging: provision, deploy, run, delete) drives it in Azure.

**Baseline first.** There are no pass/fail targets yet: a run that completes exits 0 whatever it measured. The first
staging runs set the baseline; the targets (SLOs) are agreed with the owner from those numbers and written here after.

## The guard

The runner never loads production. Before anything else it refuses (exit code **2**, with the reason on stderr) a target
whose host is:

- `ca-hoss-web-prod.proudriver-b3ea80e9.centralus.azurecontainerapps.io` (the prod app's own address);
- `playhoss.app`, `www.playhoss.app` or any other host under `playhoss.app`;
- any host with `-prod` in its name.

There is no override flag. A plain `http://` target is allowed only on loopback (a local host); anything else must be
`https://`. The guard is `tools/Hoss.Load/TargetGuard.cs`, pinned by `tests/Hoss.Tests/Load/TargetGuardShould.cs`.

Leave the table limits ([`table-limits.md`](table-limits.md)) unset on the target, or the run measures refusals. Its results are
what those limits are set from.

## The virtual table

Each table is the real client, not a copy of it: every virtual person is the UI's own `GameSession` (the seat token in
`X-Hoss-Seat`, a random visit id per person in `X-Hoss-Visit`, the 409 retry, the re-read after each command and the
version guard) and its own `GameHubClient` connection to `/hubs/game`, both from `src/Hoss.Ui`, driven the way
`tests/Hoss.WebTests/Harness/Chaos/ChaosPlayer.cs` drives them without a browser. Neither needs a browser or JS: the hub
client takes a `NavigationManager` (a stub pointing at the target) and an `ApiAddress`. So a run sends exactly what the
iOS app sends (direct HTTP plus one hub connection per person); a web player costs the server more (a Blazor circuit and
a server-side hub client through the ingress, #99), which this runner does not model.

- **Two kinds of table**, mixed by `--bot-share` (spread evenly: with 0.5 every other table):
  - **4 people**: one PLAY WITH FRIENDS (create + join North-South), three joins (North-South, East-West, East-West),
    everyone ready;
  - **1 person + 3 bots**: one PLAY WITH BOTS (`POST /api/games/with-bots`, Medium bots).
- **Every person** holds a hub connection, joins `game-{id}`, and on every `GameChanged` re-reads
  `GET /api/games/{id}?playerId=N` with its token, one push at a time, as the table page does.
- **Moves** come only from what the server lists or what needs no rule (`tools/Hoss.Load/Moves.cs`), chosen like a plain
  sensible person so games end and tables turn over: a bid from `LegalBids` up to what the hand and a partner are worth
  (Hoss.Shared's `HandStrength`, the bid hint's estimate; now and then a Hoss with a hand that could go alone), the
  hand's best trump, the swap (skip, or ask for the best card and discard one; the partner gives any card), and a card
  from `LegalPlays`: lead the strongest, take an opponent's trick with the weakest card that can, otherwise play low.
  Each move waits a think time of 1-3 s (times `--think`); a human dealer's NEXT HAND also waits out the summary's 5 s
  cool-down. Each person closes the hand summary on the hub (`DismissHandSummary`) after a think time, as CONTINUE does.
- **A table ends** when its game is won (a new table takes its place, so the count holds), when the run ends, or when it
  goes wrong: its setup failed, nothing changed for 90 s (**stalled**), or a person's move failed 5 times in a row
  (**stuck**).
- **Names and games:** every person is named `load-<run-id>-<n>`; every game id the run created is a line of
  `games.txt`, so a cleanup can find exactly those games.

### Why NBomber, and its licence

The owner approved NBomber (#99, 2026-12-13) for its reports. Each NBomber copy of the `tables` scenario is a table in
play, and each move is an NBomber step, so NBomber's report shows the moves; the runner's own `summary.json` adds what
NBomber cannot see (per route, the push re-read, the hub, the bots).

**Licence:** NBomber is closed source and **free for personal use only** (its licence, section 2.6; it prints "THIS
VERSION IS FREE ONLY FOR PERSONAL USE" at every run). Use by or for an organisation needs a paid NBomber Commercial
Subscription and its key (`NBomberRunner.WithLicense`, not wired up). If Hoss is run as an organisation's project, that
is an owner decision before the runs continue.

## Running it

```bash
dotnet run --project tools/Hoss.Load -c Release -- --target <https base url> --scenario <S1|S2|S6> --run-id <id> \
  [--tables N] [--duration <TimeSpan>] [--ramp-per-minute N] [--bot-share 0..1] [--think <factor>] --out <dir>
```

| Option | Meaning | Default |
|---|---|---|
| `--target` | the app to load (the guard above) | required |
| `--scenario` | `S1`, `S2` or `S6` | required |
| `--run-id` | letters, digits and `-`, at most 16 (a player name holds 30) | required |
| `--out` | where the reports, `summary.json` and `games.txt` go | required |
| `--tables` | tables at the start (S1: all of them) | S1 5, S2 2, S6 5 |
| `--duration` | how long (S2, S6: at most); `00:05:00`, `90s`, `5m`, `1h` | S1 5m, S2 30m, S6 20m |
| `--ramp-per-minute` | tables added at the start of each minute (S2, S6) | S2 5, S6 10 (S1 ignores it) |
| `--bot-share` | share of 1-person + 3-bot tables | S1, S2 0.5; S6 1 |
| `--think` | scales the 1-3 s think time (0: none) | 1 |

Exit codes: **0** the run completed (whatever it measured), **2** the guard refused the target, **1** bad arguments or the
runner itself failed.

### Locally

Keep local runs tiny (1-5 tables, a minute or two): the app, SQL Server and the runner share one machine, so the numbers
say nothing about Azure.

```bash
docker compose up -d                                   # SQL Server 2025
dotnet run --project src/Hoss.Web                      # http://localhost:5080
dotnet run --project tools/Hoss.Load -c Release -- --target http://localhost:5080 --scenario S1 \
  --run-id local1 --tables 2 --duration 2m --think 0.3 --out load-results/s1
```

Stop the host and `docker compose down` afterwards. Bots wait their real 1.1-1.5 s locally too (Development uses the
defaults), so bot lateness is measurable on a laptop.

### On staging

`load-test.yml` provisions the staging copy, deploys the commit, waits for `/health/ready`, runs the scenario and deletes
the resource group. On the staging copy:

- **`RateLimits` must be off** for S1-S6: one runner is one source address, and with the limits on (the default, as in
  prod) its tables would be refused (429). `infra/env/staging.bicepparam` pins it off (`appSettings`); dev's does too.
  S7 is the one scenario that turns them on.
- Telemetry goes to staging's own Log Analytics workspace with its own daily cap, so a run can never stop prod's ingestion.
- The whole resource group is deleted after the run, so the `load-` games need no cleanup there.

## Scenarios

| Scenario | What it does | Stops |
|---|---|---|
| **S1 steady** | holds `--tables` tables (a finished game makes way for a new one) for `--duration` | at the end of `--duration` |
| **S2 ramp to break** | starts with `--tables`, adds `--ramp-per-minute` at the start of each minute | when it breaks (below), or at `--duration` |
| **S6 bot-heavy** | the same ramp with bot tables only (`--bot-share 1`), until the 64-slot bot queue saturates | when bot moves come late or it breaks, or at `--duration` |

A ramp **breaks** (`tools/Hoss.Load/BreakDetector.cs`, checked every 10 s over the last minute) when a table stalled, or
with at least 20 calls more than 5% of them failed or their p95 passed 5 s; S6 also when, over at least 10 bot moves, the
p95 gap between a bot being due and its move landing passed 3 s (twice the bot's longest planned wait). These are where a
ramp stops, not targets; `summary.json` says why in `parameters.stoppedBecause`.

**Still to build** (TODO, #99; not in the runner yet):

- **S3 spike from cold**: the app at zero replicas and the database idle, then 10x the tables in 30 s; time to the first
  200 (overlaps #96).
- **S4 soak**: 1-2 h steady; process and circuit memory, connection count, bot queue wait over time (opt-in).
- **S5 hot stream**: four seats plus extra writers on one game (409 races, #95).
- **S7 rate limits** (after #296): a burst from one source with `RateLimits` off (one log line, nothing refused), then on
  (429 with `Retry-After`).

## Output

Everything goes into `--out`:

| File | What |
|---|---|
| `summary.json` | the runner's own measurements (below) |
| `games.txt` | one created game id a line |
| `nbomber_report_*.html` / `.md` / `.csv` / `.txt` | NBomber's report of the `tables` scenario: each move as a step |
| `nbomber-log-*.txt` | NBomber's log (the licence line, the plan, an early stop) |

### Reading summary.json

Every series has `count`, `errors`, `outcomes` (how each ended: an HTTP status, `ok`, `no-answer`, ...) and `p50Ms`,
`p95Ms`, `p99Ms`, `maxMs` over **every** sample (nearest rank; nothing is sampled away, unlike Application Insights,
whose request percentiles under load are a sample: docs/telemetry.md).

| Key | What |
|---|---|
| `parameters` | the run: target, scenario, run id, tables, duration, ramp, bot share, think, the plan (tables per stage), start and end, `stoppedBecause` |
| `tables` | how many tables ended each way: `Finished`, `Stopped` (the run ended first), `SetupFailed`, `Stalled`, `Stuck` |
| `games` | games created (the lines of `games.txt`) |
| `routes` | per route (`POST /api/games/{id}/players/{playerId}/cards`, `GET /api/games/{id}`, `POST /hubs/game/negotiate`, ...): every HTTP call the clients made, retries included. `errors` counts a 4xx other than 409, a 5xx and no answer; a 409 is a race the client retried and shows only in `outcomes` |
| `steps` | per move (`create-and-join`, `play-with-bots`, `join`, `ready`, `deal`, `bid`, `trump`, `ask-partner`, `give-card`, `play-card`): the whole client call, its 409 retries and its re-read; `table-stalled` lists stalls |
| `hub` | `connect` (start + `JoinGame`), `DismissHandSummary` (outcomes by the hub's answer) |
| `pushToReread` | a `GameChanged` push's arrival to the end of the re-read it caused, waiting included (#99's push-to-re-read latency). Each is labelled `reread`, or, with the target's `PushPayload` flag on (#405: the virtual players read `GET /api/features` once at the start and answer pushes as the table page would), `applied` or `skipped` when no read was made. To load-test it on, add `FeatureManagement__PushPayload: 'true'` to `infra/env/staging.bicepparam`'s `appSettings` |
| `botMoves` | at bot tables, from the person's pushes: `gapMs` from the push that showed a bot was due to the push that showed its move (a bid after the hand's first, or a card; views that skipped a move are left out), `latenessMs` how far past the planned longest wait (`expectedMaxMs`, 1500) each gap went |

Read a bot gap as the planned 1.1-1.5 s wait plus the bot's thinking, the commit and the push; a p95 well past 1.5 s
means turns wait for a bot-queue slot. Application Insights and the Azure platform metrics (SQL DTU, workers, sessions;
Container Apps CPU, memory, restarts) cover the server side of the same run.

## Results

The first staging baseline goes here: the date, the commit, staging's size, each scenario's parameters, and from
`summary.json` the maximum sustained tables and people, the first bottleneck with its evidence, the p95 per route, the
push-to-re-read p95 and bot lateness at saturation.
