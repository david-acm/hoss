# Telemetry

Hoss sends OpenTelemetry to **Application Insights** (`appi-hoss-prod`, workspace-based on `log-hoss-prod`)
through the Azure Monitor OpenTelemetry distro. It is switched on by one setting:
`APPLICATIONINSIGHTS_CONNECTION_STRING`. In Azure the container app gets it as a secret env var
(`infra/modules/workload.bicep`). Locally, in the tests and in CI it is not set, so nothing is registered and
the app runs exactly as it does without telemetry: no exporter, no extra threads, no network calls.

The wiring is one file, `src/Hoss.Web/Telemetry.cs`.

## What is collected

| Signal | Source | Where it lands (App Insights / workspace table) |
|---|---|---|
| Incoming HTTP requests (API, Blazor, the SignalR hub; not the `/health/*` probes) | distro (ASP.NET Core) | `requests` / `AppRequests` |
| SQL Server calls (Polecat, Wolverine's outbox) | distro (SqlClient) | `dependencies` / `AppDependencies` |
| Outgoing HTTP calls | distro (HttpClient) | `dependencies` / `AppDependencies` |
| Wolverine message handling (outbox → `GameChangedHandler`, bot turns) | `Wolverine` activity source | `dependencies` / `AppDependencies`, in the request's trace |
| Polecat sessions | `Polecat` activity source (Polecat emits session spans only if `TrackConnections` is turned on, which it is not) | — |
| Wolverine and Polecat metrics (message counts and timings, append batch size, save duration) | `Wolverine`, `Polecat` meters | `customMetrics` / `AppMetrics` |
| Standard metrics, performance counters, Live Metrics | distro defaults | `performanceCounters`, Live Metrics blade |
| Logs: **Warning and above** from everything, **Information and above** from `Hoss.*` | `ILogger` (the `Logging:OpenTelemetry` section of `appsettings.json`) | `traces` / `AppTraces` |
| Unhandled exceptions | `ILogger` | `exceptions` / `AppExceptions` |

The console logs still go to the Container Apps environment as before (`ContainerAppConsoleLogs_CL`); the
`OpenTelemetry` log levels only filter what is exported.

### The domain signal

Two kinds of log line carry the game's own story. Both use structured properties (never string
interpolation), so they arrive in `customDimensions` and can be queried.

- **A rejected command:** one line per request a rule refused (the 400 ProblemDetails), written by
  `Features/Rejection.From`. Category `Hoss.Features.Rejection`; properties `RuleBroken` (the `IHossError`
  type, e.g. `NotYourTurn`, `MustFollowSuit`) and `GameId`. A bot move the rules reject is a bug, not a
  rejection: it is a separate Warning from `BotTurnHandler`.
- **A game milestone:** one line per committed `GameCreated`, `PlayerJoined`, `BotSeated`, `HandDealt`, `HandScored`,
  `GameWon`, `RematchStarted`, `PlayerLeft`, `BotTookSeat` and `PlayerReturned`, written by `Telemetry/GameMilestones`, a
  Polecat session listener that runs after every commit (a request's or a bot's). Category
  `Hoss.Telemetry.GameMilestones`; properties `Milestone`, `GameId`, and: `Seat` + `Team` (a person joined; never the
  name), `Seat` + `Level` (bot seated, bot took a seat), `HandNumber` + `Dealer` seat (dealt; never the cards), `Team` +
  `Points` (hand scored), `Team` (won), `NewGameId` (rematch, logged on the old game), `Seat` (left, returned). These
  are the steps of the funnel query below.
- **Feedback sent:** one line per committed `FeedbackSubmitted` (the in-app feedback button, `POST /api/feedback`),
  from the same listener: `Milestone` = `FeedbackSubmitted`, `Category` (`Bug`/`Idea`/`Other`), `GameId` and `Stage`
  (both empty when it was sent away from a table), and `FeedbackId`, the note's random id, which the owner's inbox shows
  under each note: the key from a note to its telemetry (query below). **Never the text the player typed**; read that from the event
  store (below).

- **A lost follow-up message:** one Error line when a `GameChanged` (the push or the bot driver) or a `BotTurn` is
  dead-lettered after its retries (two at once, then after 0.1 s, 0.5 s and 2 s), written by `GameMessageRetries`.
  Category `Hoss.GameMessageRetries`; properties `MessageType`, `GameId` and `Attempts`, with the last exception. The
  message itself stays in Wolverine's dead-letter table (`hoss.wolverine_dead_letters`). Pinned by the chaos experiment
  `GameChangedDeliveryShould.Log_one_error_with_the_game_when_a_push_keeps_failing`.
- **The database did not answer:** one Warning per API call that a database exception ended (the 503
  `DatabaseUnavailable` ProblemDetails, #96), written by `Features/DatabaseUnavailable`. Category
  `Hoss.Features.DatabaseUnavailable`; properties `Method` and `Path`, plus the exception. A burst of these right after
  an idle spell is the serverless database resuming; a steady stream is an outage.
- **Bot recovery on start:** one Information line per start, written by `Features/Bots/BotRecovery` once the host
  has started: category `Hoss.Features.Bots.BotRecovery`, property `BotTurns` (how many games had a bot due and got
  its turn sent again; docs/decisions/0003-bots.md). Above 0 means a stop left bot tables waiting.

Both are pinned by tests (`tests/Hoss.WebTests/Telemetry/DomainLogShould`, through the real endpoints, and
`tests/Hoss.Tests/Telemetry/GameMilestonesShould`), so a refactor cannot drop them unnoticed. HotDice lost its
game-event telemetry silently in a migration; that is the lesson these tests encode. To add a milestone, add
a case to `GameMilestones.Log` and a test next to the others.

### Concurrency conflicts (#95)

Two writers on one game's stream at once is routine (four people readying together, a person moving while a bot
does), and it is not logged at Error:

- **A command that loses the race** gets a 409 with nothing written; Wolverine.HTTP answers it without an Error line,
  and `GameSession` re-reads and sends it again (up to five more times, a short random pause before each, within
  about 2 s). It shows as a 409 in `requests` (`resultCode == "409"`).
- **A bot turn that loses the race** is dropped (the next `GameChanged` sends a new one). Wolverine logs the failed
  turn at **Warning** (`BotTurnHandler` sets the chain's `FailureLogLevel`; category `Hoss.Features.Bots.BotTurn`,
  "Failed to process message") and the discard at Information. A bot turn that fails for any other reason still ends
  in the error queue, logged at **Error** by `Wolverine.Runtime.WolverineRuntime` ("moved to the error queue").

Pinned by `tests/Hoss.WebTests/Chaos/ConcurrencyStormShould` (`Log_*` and `Still_log_*`).

### Cost

- Traces use the distro's default **rate-limited sampling: at most 5 traces a second**. Hoss is far below that,
  so in practice every request is kept; a burst is capped. Count with `sum(itemCount)`, not `count()`, so a
  sampled period still adds up.
- Logs are **not** sampled with the traces (`EnableTraceBasedLogsSampler = false`): every domain line arrives.
  Volume is held down by the log levels above instead.
- Everything lands in the Log Analytics workspace, whose **0.5 GB/day cap** and 30-day retention cover
  Application Insights too.

## Saved queries

Run these in Application Insights → **Logs** (they use the App Insights table names). Production smoke tests
create games on every deploy (`smoke-<run id>-N` players) and their milestones are counted too; they are
created but never won, so read "created" as an upper bound.

**Rejections by rule** (which rules players run into, i.e. where the UI lets them try something illegal):

```kusto
traces
| where timestamp > ago(7d)
| where customDimensions.CategoryName == "Hoss.Features.Rejection"
| summarize Rejections = count() by RuleBroken = tostring(customDimensions.RuleBroken)
| order by Rejections desc
```

**Games created and won per day:**

```kusto
traces
| where timestamp > ago(30d)
| where customDimensions.CategoryName == "Hoss.Telemetry.GameMilestones"
| extend Milestone = tostring(customDimensions.Milestone)
| where Milestone in ("GameCreated", "GameWon")
| summarize Games = count() by Milestone, Day = bin(timestamp, 1d)
| render columnchart
```

**Feedback by category per day** (the text itself is in the event store, stream `feedback-{id}`):

```kusto
traces
| where timestamp > ago(30d)
| where customDimensions.CategoryName == "Hoss.Telemetry.GameMilestones"
| where tostring(customDimensions.Milestone) == "FeedbackSubmitted"
| summarize Feedback = count() by Category = tostring(customDimensions.Category), Day = bin(timestamp, 1d)
| render columnchart
```

**The game funnel** (per game: created → a person joined → first deal → first hand scored → won → rematch, split by
tables with bots and without; the Funnels blade needs a user or session id, which Hoss does not collect, so this is a
query). Every deploy's smoke game (four people, dealt, never scored) counts in "without bots" up to the first deal:

```kusto
traces
| where timestamp > ago(30d)
| where customDimensions.CategoryName == "Hoss.Telemetry.GameMilestones"
| extend Milestone = tostring(customDimensions.Milestone), GameId = toint(customDimensions.GameId),
         HandNumber = toint(customDimensions.HandNumber)
| where isnotnull(GameId)
| summarize Created = countif(Milestone == "GameCreated"), People = countif(Milestone == "PlayerJoined"),
            Bots = countif(Milestone == "BotSeated"), Dealt = countif(Milestone == "HandDealt" and HandNumber == 1),
            Scored = countif(Milestone == "HandScored"), Won = countif(Milestone == "GameWon"),
            Rematch = countif(Milestone == "RematchStarted"), Left = countif(Milestone == "PlayerLeft") by GameId
| where Created > 0
| summarize Games = count(), Joined = countif(People > 0), FirstDeal = countif(Dealt > 0),
            FirstHandScored = countif(Scored > 0), Won = countif(Won > 0), Rematch = countif(Rematch > 0),
            SomeoneLeft = countif(Left > 0)
         by Table = iff(Bots > 0, "with bots", "without bots")
```

**Where games stop** (the last milestone of each game that never finished, after a day's grace):

```kusto
traces
| where timestamp > ago(30d)
| where customDimensions.CategoryName == "Hoss.Telemetry.GameMilestones"
| extend Milestone = tostring(customDimensions.Milestone), GameId = toint(customDimensions.GameId)
| where isnotnull(GameId)
| summarize arg_max(timestamp, Milestone), Started = min(timestamp), Finished = countif(Milestone == "GameWon") by GameId
| where Finished == 0 and Started < ago(1d)
| summarize Games = count() by LastStep = Milestone
| order by Games desc
```

**From a feedback note to its game** (paste the id the inbox shows under the note). The first part finds the note's
line and the request it came with; the second lists everything logged or requested for that game around it:

```kusto
let feedbackId = "<id from the inbox>";
let note = traces
  | where timestamp > ago(30d)
  | where customDimensions.CategoryName == "Hoss.Telemetry.GameMilestones"
  | where tostring(customDimensions.FeedbackId) == feedbackId
  | project sentAt = timestamp, operation_Id, gameId = toint(customDimensions.GameId), stage = tostring(customDimensions.Stage);
let sentAt = toscalar(note | project sentAt);
let gameId = toscalar(note | project gameId);
union
  (traces | where toint(customDimensions.GameId) == gameId
          | project timestamp, kind = "log", what = message, operation_Id),
  (requests | where url matches regex strcat(@"/api/games/", gameId, @"([/?]|$)")
            | project timestamp, kind = "request", what = strcat(name, " ", resultCode), operation_Id),
  (exceptions | where operation_Id in (note | project operation_Id)
              | project timestamp, kind = "exception", what = type, operation_Id)
| where timestamp between ((sentAt - 2h) .. (sentAt + 10m))
| order by timestamp asc
```

A note sent away from a table has no game: then only its own request (`operation_Id`) and the time are known; nothing
ties it to the player's earlier requests, because Hoss collects no session id (a proposal awaiting the owner, not
built).

**From a game to its feedback:**

```kusto
traces
| where timestamp > ago(30d)
| where customDimensions.CategoryName == "Hoss.Telemetry.GameMilestones"
| where tostring(customDimensions.Milestone) == "FeedbackSubmitted" and toint(customDimensions.GameId) == <game code>
| project timestamp, Category = tostring(customDimensions.Category), Stage = tostring(customDimensions.Stage),
          FeedbackId = tostring(customDimensions.FeedbackId)
```

**Request failures** (server errors; a 400 is a rejection and is counted by the first query):

```kusto
requests
| where timestamp > ago(24h)
| where toint(resultCode) >= 500
| summarize Failures = sum(itemCount) by name, resultCode
| order by Failures desc
```

**Slow requests** (p95 by endpoint; the SignalR hub and Blazor circuit connections are long-lived, so they are
left out):

```kusto
requests
| where timestamp > ago(24h)
| where url !contains "/hubs/" and url !contains "/_blazor"
| summarize Requests = sum(itemCount), P50 = percentile(duration, 50), P95 = percentile(duration, 95) by name
| order by P95 desc
```

## Privacy

No personal data is sent beyond what the platform collects on its own:

- **Player names are never logged.** They are typed in by players and show at the table, but the domain lines
  carry only game codes, seat numbers, teams, bot levels and rule names. Request bodies (where a name travels
  on join) are not captured; URLs carry the game code and seat-based player ids only.
- **IP addresses:** the Container Apps ingress and Application Insights see the client's IP. Application
  Insights uses it to derive a coarse location and does not store it (the stored client IP is `0.0.0.0`).
- SQL dependencies record the command (Polecat's generated SQL), never parameter values.
- **Feedback text is stored, not logged.** The feedback button sends what the player types (free text, up to 1000
  characters; they may type anything, including personal data) with a category and context the app fills in: the
  page path (no query string), the game code and stage when at a table, the theme, the viewport size and the
  browser's user agent. No name, seat or player id. It is stored in the **production database** as a
  `FeedbackSubmitted` event in its own `feedback-{id}` stream (append-only, kept like the game streams), and only
  category, game code, stage and the note's random id reach Application Insights. This is the data inventory until a privacy policy
  exists; that policy must list it.

When something new would leave the server (a new property, a new log line with user input, browser
telemetry), update this section in the same change.
