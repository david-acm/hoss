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
| Incoming HTTP requests (API and the Blazor circuit; not the `/health/*` probes nor the long-lived `/hubs/*` connections) | distro (ASP.NET Core) | `requests` / `AppRequests` |
| SQL Server calls (Polecat, Wolverine's outbox) made for a request, a push or a bot's turn; of the background polling only the failed and the slow calls ([Cost](#cost)) | distro (SqlClient), `BackgroundSqlProcessor` | `dependencies` / `AppDependencies` |
| Outgoing HTTP calls (not the host's own `/hubs/*` negotiate) | distro (HttpClient) | `dependencies` / `AppDependencies` |
| Blazor: circuits, page navigations and the button a click ran (`HandleEvent`), so a click is the root of the API call it makes | `Microsoft.AspNetCore.Components`, `...Components.Server.Circuits` activity sources (.NET 10) | `dependencies` / `requests`, in the circuit's trace |
| Blazor metrics (circuits open, render and event durations) | `Microsoft.AspNetCore.Components`, `...Components.Lifecycle`, `...Components.Server.Circuits` meters | `customMetrics` / `AppMetrics` |
| A game's re-read after a push, under the move's trace (below) | `Hoss.Ui` activity source (`GameHubClient`) | `dependencies`, in the move's trace |
| Wolverine message handling (outbox → `GameChangedHandler`, bot turns) | `Wolverine` activity source | `dependencies` / `AppDependencies`, in the request's trace |
| Polecat sessions | `Polecat` activity source (Polecat emits session spans only if `TrackConnections` is turned on, which it is not) | — |
| Wolverine and Polecat metrics (messages handled and their timings, append batch size, save duration; not how many messages wait: [below](#waiting-messages)) | `Wolverine`, `Polecat` meters | `customMetrics` / `AppMetrics` |
| Per-turn think-time histogram (`hoss.turn.duration`, ms; human vs. bot by stage) | `Hoss.Gameplay` meter (`TurnMetrics`) | `customMetrics` / `AppMetrics` |
| Bot lateness and queue wait (`hoss.bot.lateness`, `hoss.bot.queue_wait`, ms) and the game hub's open connections (`hoss.hub.connections`) | `Hoss.Gameplay` meter (`BotMetrics`, `HubMetrics`) | `customMetrics` / `AppMetrics` |
| ASP.NET Core server metrics: requests in flight and their duration, open and queued TCP connections, SignalR connections (Blazor circuits and the game hub together) | `Microsoft.AspNetCore.Hosting`, `...Server.Kestrel`, `...Http.Connections` meters | `customMetrics` / `AppMetrics` |
| Standard metrics, performance counters (not Live Metrics: [A quiet server](#a-quiet-server)) | distro defaults | `performanceCounters` |
| Logs: **Warning and above** from everything, **Information and above** from `Hoss.*` | `ILogger` (the `Logging:OpenTelemetry` section of `appsettings.json`) | `traces` / `AppTraces` |
| Game milestones and usage events (below), as named events `Hoss.<Name>` | `ILogger` + `HossLogProcessor` | `customEvents` / `AppEvents` |
| Unhandled exceptions | `ILogger` | `exceptions` / `AppExceptions` |

The console logs still go to the Container Apps environment as before (`ContainerAppConsoleLogs_CL`); the
`OpenTelemetry` log levels only filter what is exported.

### The domain signal

Three kinds of log line carry the game's own story. Both use structured properties (never string
interpolation), so they arrive in `customDimensions` and can be queried.

- **A rejected command:** one line per request a rule refused (the 400 ProblemDetails), written by
  `Features/Rejection.From`. Category `Hoss.Features.Rejection`; properties `RuleBroken` (the `IHossError`
  type, e.g. `NotYourTurn`, `MustFollowSuit`) and `GameId`. A bot move the rules reject is a bug, not a
  rejection: it is a separate Warning from `BotTurnHandler`.
- **A table turned away** (docs/table-limits.md; off unless a limit is set): one Information line per new table refused
  because the tables are full, written by `Features/TablesFull`. Category `Hoss.Features.TablesFull`; properties `Kind`
  (`Bots` or `Friends`), `FriendsLetIn` (true: only bot tables were full), `BotLimit` and `FriendLimit`, and nothing about the player. `Tables/TablesRestore` logs the
  limits in force when they change.
- **A game milestone:** one line per committed `GameCreated`, `PlayerJoined`, `BotSeated`, `HandDealt`, `HandScored`,
  `GameWon`, `RematchStarted`, `PlayerLeft`, `BotTookSeat` and `PlayerReturned`, written by `Telemetry/GameMilestones`, a
  Polecat session listener that runs after every commit (a request's or a bot's). Category
  `Hoss.Telemetry.GameMilestones`; properties `Milestone`, `GameId`, and: `Seat` + `Team` (a person joined; never the
  name), `Seat` + `Level` (bot seated, bot took a seat: a stand-in, or before the first deal a bot whose level was changed in the lobby), `HandNumber` + `Dealer` seat (dealt; never the cards), `Team` +
  `Points` (hand scored), `Team` (won), `NewGameId` (rematch, logged on the old game), `Seat` (left, returned). These
  are the steps of the funnel query below. Each line arrives as a **customEvent named `Hoss.<Milestone>`**
  (`Hoss.GameCreated`, `Hoss.HandDealt`, ...) with the same properties plus `VisitId` (below) when a request made it;
  a bot's move or a delivered message has none.
- **Feedback sent:** one line per committed `FeedbackSubmitted` (the in-app feedback button, `POST /api/feedback`),
  from the same listener: `Milestone` = `FeedbackSubmitted`, `Category` (`Bug`/`Idea`/`Other`), `GameId` and `Stage`
  (both empty when it was sent away from a table), `VisitId` (the visit it was sent from; empty for a note stored before
  visits, `FeedbackSubmitted` V1), and `FeedbackId`, the note's random id, which the owner's inbox shows
  under each note: the key from a note to its telemetry (query below). **Never the text the player typed**; read that from the event
  store (below).

- **A lost follow-up message:** one Error line when a `GameChanged` (the push or the bot driver) or a `BotTurn` is
  given up after its retries (two at once, then after 0.1 s, 0.5 s and 2 s; or the third try cancelled after 60 s on a
  database that hangs), written by `GivenUpGameMessages`.
  Category `Hoss.GameMessageRetries`; properties `MessageType`, `GameId` and `Attempts`, with the last exception. The
  message itself then goes to Wolverine's dead-letter table (`hoss.wolverine_dead_letters`); when that write fails too, Wolverine
  says so in an Error of its own and tries the message again later, so a message can have more than one of these lines. Pinned by the chaos experiment
  `GameChangedDeliveryShould.Log_one_error_with_the_game_when_a_push_keeps_failing`.
- **A lost message made good:** written by `LostGameMessages`, category `Hoss.LostGameMessages`, property `GameId`: one
  Information line when a game whose message was given up was sent its change again (`Times`: how often at this
  version of the table), one Warning, with the exception, when it could not be read or sent at first (once per loss, however long the
  outage), and one Error when it is given up after 20 tries (`Times`; the exception when it could
  not be read; docs/decisions/0003-bots.md). Pinned by
  `BotTableStallShould` and `LostGameMessagesShould`.
- **The database did not answer:** one Warning per API call that a database exception ended (the 503
  `DatabaseUnavailable` ProblemDetails, #96), written by `Features/DatabaseUnavailable`. Category
  `Hoss.Features.DatabaseUnavailable`; properties `Method` and `Path`, plus the exception. A burst of these right after
  an idle spell is the serverless database resuming; a steady stream is an outage.
- **Bot recovery on start:** one Information line per start, written by `Features/Bots/BotRecovery` once the host
  has started: category `Hoss.Features.Bots.BotRecovery`, property `BotTurns` (how many games had a bot due and got
  its turn sent again; docs/decisions/0003-bots.md). Above 0 means a stop left bot tables waiting.
  A game the sweep cannot read is skipped with one Error line in the same category, property `GameStream` (`hoss-{code}`)
  plus the exception (#313); the other tables still get their turns.

Both are pinned by tests (`tests/Hoss.WebTests/Telemetry/DomainLogShould`, through the real endpoints, and
`tests/Hoss.Tests/Telemetry/GameMilestonesShould`), so a refactor cannot drop them unnoticed. HotDice lost its
game-event telemetry silently in a migration; that is the lesson these tests encode. To add a milestone, add
a case to `GameMilestones.Log` and a test next to the others.

### Turn duration (`hoss.turn.duration`)

`Telemetry/TurnMetrics` emits an aggregated OpenTelemetry histogram **`hoss.turn.duration`** (unit: `ms`) on
`Meter("Hoss.Gameplay")` (registered in `src/Hoss.Web/Telemetry.cs`) so human and bot pacing can be compared across
stages before calibrating `BotSettings`.

| Tag | Values | Notes |
|---|---|---|
| `actor` | `human` \| `bot` | Whether a person or a bot (including a stand-in bot) made the move |
| `stage` | `bidding` \| `trump` \| `hoss_swap` \| `play` | Gameplay stage of the move |
| `bot_level` | `none` \| `easy` \| `medium` \| `hard` | `none` for human turns; the bot's difficulty otherwise |
| `trick_number` | `1`–`6` | `play` stage only; omitted on other stages |
| `is_lead` | `true` \| `false` | `play` stage only; `true` when leading a trick |
| `forced` | `true` \| `false` | `play` stage only; `true` when only one legal card remains |

Measurement is server-side (`now - previousTurnAt`), kept in a bounded in-memory map keyed by game id (cleared when a
hand scores or a player leaves, and reset on `HandDealt`, `BotTookSeat` and `PlayerReturned` so pauses and restarts
never skew think time). When a **human** leads trick 2–6 after a completed trick, the default Wood `TakenTrick`
animation duration (`2268 ms` at `MotionPace.Table = 1.3`, clamped at `0 ms`) is subtracted; bots do not wait for client
animations and are not adjusted. The server cannot see a player's theme or reduced-motion setting, so the subtraction
always uses the default Wood timing (Neon is `1924 ms`; reduced motion fades quickly).
A turn, a person's or a bot's, is recorded once its move is saved (`Features/TurnTimes`, `BotTurnHandler.AfterCommit`), and
the next turn's clock starts then: a time includes the move's own save (milliseconds), not the save before it. A move that
was not saved (a lost race, a failed try) is not counted.
`TurnDurationShould.Keep_the_subtracted_trick_animation_in_step_with_the_default_themes_taken_trick` fails when a pacing
change moves Wood's `TakenTrick` away from `TurnMetrics.TakenTrickAnimation`. No game code, player id, seat or name is ever tagged.

In Log Analytics workspace queries (instead of the Application Insights Logs blade below), replace `customMetrics`,
`timestamp`, `name`, `valueCount`, `valueSum`, `value`, and `customDimensions` with `AppMetrics`, `TimeGenerated`,
`Name`, `ItemCount`, `Sum`, `Sum / ItemCount`, and `Properties`.

### During a load test

A load test (#99, NBomber against a short-lived staging copy of prod) reads these alongside its own timings.

**The load runner's own timings are the primary numbers.** Application Insights keeps at most 5 traces a second (Cost,
below), so under load `requests` is a sample: its percentiles are a sample's, and counts must be `sum(itemCount)`. The
metrics here are not sampled: OpenTelemetry aggregates them in the app and exports one row per series a minute
(`valueCount`, `valueSum`, `valueMin`, `valueMax`). A histogram's percentile in KQL is therefore a percentile of those
per-minute averages, not of single moves; read `Max_ms` and the average for the true extremes.

- **`hoss.hub.connections`** (gauge, `{connection}`, no tags; `Telemetry/HubMetrics`, counted by
  `GameHub.OnConnectedAsync`/`OnDisconnectedAsync`): connections open to `/hubs/game`, one per open table page (a web
  player's circuit holds one, as does the iOS app). ASP.NET Core's `signalr.server.active_connections` counts the Blazor
  circuits' own connections as well, and `aspnetcore.components.circuit.active` (Blazor's meter, already exported)
  counts the circuits.
- **`hoss.bot.queue_wait`** (histogram, ms; `Telemetry/BotMetrics`): how long a message waited in its local queue before
  its handler started, from Wolverine's envelope send time. `message`: `game_changed` (the bot driver's copy of a
  `GameChanged`, on the `bots` queue of 64 slots, each held for the bot's thinking time) or `bot_turn`.
- **`hoss.bot.lateness`** (histogram, ms; `Telemetry/BotMetrics`): how much later a bot's turn started than it was meant
  to: the `GameChanged`'s send time plus the thinking time `BotPace` drew (`BotTurn.DueAt`, set by `BotDriverHandler`).
  It includes both queue waits and any overshoot of the wait itself. A LEARN TO PLAY hold is the learner's time and an
  early deal (everyone closed the hand summary) is on purpose, so neither counts. Tags: `bot_level` (`easy` \| `medium`
  \| `hard`), `stage` (`deal` \| `bidding` \| `trump` \| `hoss_swap` \| `play`, as the turn found the game), `stale`
  (`true` when the stream had moved past the turn and it was dropped). A turn `BotRecovery` re-sends after a restart has
  no due time and is not measured.
- **ASP.NET Core's server meters** (`Telemetry.ServerMeters`): `http.server.active_requests` and
  `http.server.request.duration` (`Hosting`), `kestrel.active_connections`, `kestrel.queued_connections` and
  `kestrel.connection.duration` (`Kestrel`), `signalr.server.active_connections` and `signalr.server.connection.duration`
  (`Http.Connections`). Their tags are ASP.NET Core's (route, method, status, transport), never a game or a player.
- The database's DTU, workers and sessions and the container's CPU, memory and restarts are Azure platform metrics, read
  with `az monitor metrics list`, not telemetry.

No game code, seat, player id or name is a tag on any of these: they would be high-cardinality and personal. The
queries are **Load test: connections** and **Load test: bot queue wait and lateness** below.

### Visits

Each page load (a Blazor circuit on the web, a launch of the iOS app) makes one **visit id**: a random GUID made by
`VisitClient` (`Guid.NewGuid()`), never derived from anything about the player, the device or the seat, and forgotten
when the page closes (it is in no storage). `VisitClient` sends it as the `X-Hoss-Visit` header on every API call
(`Hoss.Shared/Features/Usage/Visit`). The host's `UseHossVisits` middleware puts it on the request's span
(`hoss.visit_id`, `microsoft.session.id`, which Application Insights reads as `session_Id`) and runs the request in it (`Telemetry/VisitScope`), so the milestone lines that request
commits carry it, and `HossLogProcessor` stamps it on their customEvent as `VisitId` and `session_Id`. Feedback sent from
the visit stores it too (`FeedbackSubmittedV2.VisitId`, shown in the owner's inbox), which is how a note is joined to what
its sender did before sending it (query below). Telemetry keeps it 30 days (each table's retention) and the milestone
and usage customEvents 90 ([launch scorecard](#launch-scorecard)); a note keeps it as long as the note.

### Devices

The **device id** counts distinct devices: a random GUID the UI makes the first time a visit starts on a browser or in the
iOS app and keeps in localStorage `hoss-device` (`PlayerMemory.RecallDeviceAsync`, called by `Layout/VisitKeeper`), never
derived from anything about the player or the device. `VisitClient.UseDevice` sends it as the `X-Hoss-Device` header on
every API call from then on (`Hoss.Shared/Features/Usage/Device`), so the calls a page makes before its first render (the
first read of a game it opened on) have none. `UseHossVisits` puts it on the request's span as `enduser.pseudo.id`, which
Application Insights reads as **`user_Id`**, and runs the request from it (`VisitScope.CurrentDevice`), so
`HossLogProcessor` stamps it on the milestone and usage customEvents as `user_Id` too. It is not stored with feedback or in
the event store. A device whose storage is cleared (or a private window, or a reinstalled app) gets a new one, and one
person on a phone and a laptop is two devices, so read it as devices, not people. Before it shipped (Dec 23, 2026 on the
web), `user_Id` is empty, and it stays empty from the iOS app until an app build with it is installed: build 112 (1.0)
has no device id, so each of its launches is a new visit with no device. The live smoke run after each deploy holds one
fixed id (`tests/Hoss.E2eTests/SmokeDevice`), which the [launch scorecard](#launch-scorecard) leaves out.

### Usage events

`POST /api/usage` `{visitId, event, flag?}` (`Features/Usage/UsageEndpoint`) is how the UI says what a player did that no
command records. **Nothing free:** `event` is one of the fixed `UsageEvent` names (`LearnStarted`, `LearnSkipped`,
`LearnFinished`, one `Coach<Tip>` per LEARN TO PLAY step reached: `CoachSeats`, `CoachDeal`, `CoachBidding`, `CoachYourBid`,
`CoachHoss`, `CoachTrump`, `CoachBars` (the trump ladder), `CoachOtherSuits`, `CoachLead`, `CoachFollow`, `CoachScoring`; `FlagOn` / `FlagOff` with `flag` the name of a `HossFeatures` flag, reported once a visit
and again when it changes; the ways in: `JoinByCode` (the landing page's GOT A CODE? field opened a lobby),
`InviteOpened` (the visit began on a lobby, `/games/{id}`, and the visitor was not seated there: an invite link),
`AppVisit` (once a visit, only in the iOS app: `Sharing.ByHost`) and `LastWayBots` / `LastWayFriends` /
`LastWayJoined` (once a visit, from the device key `hoss-way-in`, how this device came in last time; nothing when the
key is absent); optional tips: `TipSheetOpened` (the Support Hoss sheet opened from the landing page, Settings or the game-won screen) and
`TipThanked` (a tip completed; no amount or transaction id); `RatingAsked` (the App Store rating prompt was asked for in the iOS app, #303); `FamilyInviteTapped` ("Play with your family" tapped on the game-won screen after a game with bots, #304: a friends table opened from there)), anything else is a 400 `UnknownUsageEvent`. No seat token, no game. `UsageThrottle` allows
60 a minute per visit and 1200 a minute in all (in memory), else 429 `TooManyUsageEvents`. Each accepted event is **one
log line only, never stored in the event store**: category `Hoss.Telemetry.UsageLog`, properties `Usage`, `Flag` (for
`FlagOn`/`FlagOff`) and `VisitId`, which arrives as the customEvent `Hoss.<Usage>`. The UI sends them from `VisitUsage`
(`SendUsageAsync`, `SendUsageOnceAsync`, `SeeFlagsAsync`), the landing page's LEARN TO PLAY and code field, the
lobby (`InviteOpened`), `Components/Coach/Lesson`, `Layout/VisitKeeper` (`AppVisit`, `LastWay*`) and
`Layout/FeatureFlagsKeeper`, the same code on the web and in the iOS app; a failed send is dropped, never retried and
never shown. Pinned by `Hoss.WebTests/Slices/UsageShould`, `Hoss.Tests/Features/Usage/*` and `Telemetry/UsageLogShould`.

### A move's trace reaches every player

The `GameChanged` push carries the move's W3C `traceparent` (`GameResponse.TraceParent`, set only on pushes:
`GameChangedHandler.TraceParentOf`, which Wolverine's outbox span inherits from the request that made the move). Each
client starts its re-read under it (`GameHubClient.RaiseGameChangedAsync`: an activity `GameChanged` of the `Hoss.Ui`
source, parent = the move), so the four players' `GET /api/games/{id}` join the move's trace in the transaction view. An
app that does not know the field ignores it (additive; ADR 0009). The push, bot-turn and request spans carry
`hoss.game_id`.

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

### Waiting messages

Wolverine can count the messages it has stored (waiting, scheduled, outgoing) every 5 seconds. **Hoss has that switched
off** (`DurabilityMetricsEnabled = false` in `CritterStack`). The count asks `sys.dm_db_partition_stats` first, which needs
the right `VIEW DATABASE STATE`; the app's database user has only what `infra/sql/grant-app-identity.sql` grants, so that
call failed every time, and Wolverine then counted row by row. Each failure was sent as a failed SQL dependency: about
17,000 a day in December 2026, hiding any real one. Nothing read the counts. Storing, sending, retrying and recovering
messages do not use them.

- **Not sent:** `wolverine.inbox.count`, `wolverine.outbox.count` and `wolverine.scheduled.count`. With the count off,
  Wolverine still reports them, always 0, so `Telemetry.CountsNotTaken` drops them.
- **What shows a pile-up:** while messages are still handled, only slowly, `hoss.bot.queue_wait` and `hoss.bot.lateness`
  rise (query **Load test: bot queue wait and lateness**), and a message given up on is an Error line (**A lost follow-up
  message**, above). **A complete stall shows in neither:** both are recorded only when a message's handler starts. For that
  case read the stored rows: `SELECT status, COUNT(*) FROM hoss.wolverine_incoming_envelopes GROUP BY status`, where
  `Incoming` is what still waits.
- **To have the counts back** (untested), grant the app's database user the rights that Microsoft's page on
  `sys.dm_db_partition_stats` names, `VIEW DATABASE STATE` and `VIEW DEFINITION`, then remove the setting and
  `CountsNotTaken`. Whether the first right alone is enough has not been tried. Removing the setting without the rights
  brings the failures back:
  `BackgroundSqlShould.Send_no_failed_call_of_an_idle_host_with_productions_database_rights` fails.

To see whether anything else fails, count the failed SQL calls by the hour (Application Insights → **Logs**):
`dependencies | where type == "SQL" and success == false | summarize sum(itemCount) by bin(timestamp, 1h), resultCode`.

### A quiet server

Azure Container Apps bills a replica at its lower **idle rate** only while it handles no request, uses under 0.01 vCPU and
**receives under 1,000 bytes a second**, and only when the app keeps at least one replica, as production's
does ([always on](deploy.md#always-on)). On 31 December 2026 production's quiet minutes received about 1,220 bytes a second (the lowest
1,056), most of it answers to questions the server asks by itself. So it asks less often. On a test server, side by side for
eight minutes, its database then sent it about 525 bytes a second instead of 800, and the 12 Live Metrics calls a minute were gone:

| What | By default | Hoss | Why it is safe |
|---|---|---|---|
| Wolverine's look for stored messages (`ScheduledJobPollingTime`) | 5 s | 10 s | A message in normal play is queued in memory as its change commits. Only a lost one waits for two looks, after `InboxStaleTime` (30 s). At 15 s a table could wait over a minute, and `DatabaseFaultsShould` failed. |
| Its look for messages a stopped server still held (`OrphanedMessageSweepPollingTime`) | 5 s | 30 s | A server that stops hands its messages back itself, and the 10 s look finds them; after a crash the next start sends every due bot turn (`BotRecovery`). Only a message still being handled 30 s into the stop waits for this look, such as a bot held back for a learner: up to about 40 s after a deploy, 10 s before. |
| Live Metrics (`EnableLiveMetrics`) | asks Azure every 5 s whether someone is watching | off | The Live Metrics page in the portal stays empty. Everything else is sent as before, a minute or so behind. |

Wolverine's heartbeat (`HealthCheckPollingTime`, 10 s) is left alone: it is how one server sees that another has crashed.
`QuietWhenIdleShould` holds these settings.

**The way back:** all three go back to their defaults with one setting in the App Configuration store
([feature flags](feature-flags.md#the-store)), and no code change or deploy. The server reads it only as it starts, so restart it
after: open tables lose their connection while it starts, about 20 seconds, and then go on.

```bash
STORE=$(az appconfig list -g rg-hoss-shared --query "[0].name" -o tsv)

# production. For the dev site add --label dev to both kv commands, and use rg-hoss-dev and ca-hoss-web-dev below.
# the old timings and Live Metrics
az appconfig kv set --name "$STORE" --key Hoss:QuietServer --value false --auth-mode login --yes

# quiet again
az appconfig kv delete --name "$STORE" --key Hoss:QuietServer --auth-mode login --yes

# restart, after either
RG=rg-hoss-prod; APP=ca-hoss-web-prod
REV=$(az containerapp show -g $RG -n $APP --query properties.latestReadyRevisionName -o tsv)
az containerapp revision restart -g $RG -n $APP --revision "$REV"
```

The server writes `Quiet server: True` or `False` to its console log as it starts
(`az containerapp logs show -g $RG -n $APP --type console --tail 200`), too early for Application Insights. A deploy keeps the setting: the
Bicep creates the store and writes no settings in it, and each new version reads it. If the store can't be reached at the
start, the server is quiet.

Whether production is under the limit, Azure's own metrics say: `RxBytes`
(total a minute, divided by 60) and `UsageNanoCores` on the container app, in minutes with no `Requests`.

### Cost

- Traces use the distro's default **rate-limited sampling: at most 5 traces a second**. Hoss is far below that,
  so in practice every request is kept; a burst is capped. Count with `sum(itemCount)`, not `count()`, so a
  sampled period still adds up.
- Logs are **not** sampled with the traces (`EnableTraceBasedLogsSampler = false`): every domain line arrives.
  Volume is held down by the log levels above instead.
- **The background database polling is not sent** (`BackgroundSqlProcessor`). Wolverine and Polecat poll the database
  around the clock, players or not, and those spans were about 200 MB a day in December 2026, most of what production
  sent. Left out: a SQL call with no parent span, and Wolverine's `wolverine_node_assignments` check with its SQL calls,
  when it succeeded in under 250 ms. Kept: every SQL call made for a request, a push or a bot's turn, and any
  background call that failed or took 250 ms or longer. So a count or an average over the background calls that are
  left says nothing about how many ran or how fast they usually are; the database's own metrics (`sqldb-hoss` →
  Metrics) do.
- Everything lands in the Log Analytics workspace, whose **0.5 GB/day cap** covers Application Insights too. Its 30-day
  retention does not: Azure keeps Application Insights tables 90 days unless each one is set, so `workload.bicep` sets
  them to 30 by name (`diagnosticsTables`). `AppEvents` alone keeps the 90 days, at no charge, for the
  [launch scorecard](#launch-scorecard).

## Saved queries

Each query is a file in [`docs/telemetry/`](telemetry/), shown here verbatim and loaded by the dashboard (below);
`tests/scripts/telemetry-queries.test.sh` (CI's Build & test) fails when the two differ, so change the `.kql` file and
paste it here. Run them in Application Insights → **Logs**. Two of them take a value: `$feedbackId` and `$gameCode` are
the dashboard's text boxes; in Logs, replace them by hand. Milestones and usage events are `customEvents` from this
change on; lines logged before it are `traces` (`customDimensions.CategoryName == "Hoss.Telemetry.GameMilestones"`) and
these queries do not count them. Production smoke tests create games on every deploy (`smoke-<run id>-N` players) and
their milestones are counted too; they are created but never won, so read "created" as an upper bound.

**Rejections by rule** (which rules players run into, i.e. where the UI lets them try something illegal;
`rejections.kql`):

```kusto
traces
| where timestamp > ago(7d)
| where customDimensions.CategoryName == "Hoss.Features.Rejection"
| summarize Rejections = count() by RuleBroken = tostring(customDimensions.RuleBroken)
| order by Rejections desc
```

**Games created and won per day** (`games-per-day.kql`):

```kusto
customEvents
| where timestamp > ago(30d)
| where name in ("Hoss.GameCreated", "Hoss.GameWon")
| summarize Games = count() by Milestone = tostring(customDimensions.Milestone), Day = bin(timestamp, 1d)
| render columnchart
```

**Feedback by category per day** (the text itself is in the event store, stream `feedback-{id}`; `feedback-per-day.kql`):

```kusto
customEvents
| where timestamp > ago(30d)
| where name == "Hoss.FeedbackSubmitted"
| summarize Feedback = count() by Category = tostring(customDimensions.Category), Day = bin(timestamp, 1d)
| render columnchart
```

**The game funnel** (per game: created → a person joined → first deal → first hand scored → won → rematch, split by
tables with bots and without; `game-funnel.kql`). `SomeoneLeft` also counts players who were only away too long
([away.md](away.md)), not just the Leave game button. Every deploy's smoke game (four people, dealt, never scored) counts in
"without bots" up to the first deal:

```kusto
customEvents
| where timestamp > ago(30d)
| where name startswith "Hoss." and isnotempty(customDimensions.Milestone)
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

**Where games stop** (the last milestone of each game that never finished, after a day's grace; `where-games-stop.kql`):

```kusto
customEvents
| where timestamp > ago(30d)
| where name startswith "Hoss." and isnotempty(customDimensions.Milestone)
| extend Milestone = tostring(customDimensions.Milestone), GameId = toint(customDimensions.GameId)
| where isnotnull(GameId)
| summarize arg_max(timestamp, Milestone), Started = min(timestamp), Finished = countif(Milestone == "GameWon") by GameId
| where Finished == 0 and Started < ago(1d)
| summarize Games = count() by LastStep = Milestone
| order by Games desc
```

**From a feedback note to its game and its visit** (the id the inbox shows under the note; `note-to-game.kql`). It
finds the note's event, then lists everything for that game, and everything the same visit did (its usage events,
milestones and requests), from two hours before the note to ten minutes after:

```kusto
let feedbackId = "$feedbackId";
let note = customEvents
  | where timestamp > ago(30d)
  | where name == "Hoss.FeedbackSubmitted" and tostring(customDimensions.FeedbackId) == feedbackId
  | project sentAt = timestamp, operation_Id, gameId = toint(customDimensions.GameId),
            visitId = tostring(customDimensions.VisitId);
let sentAt = toscalar(note | project sentAt);
let gameId = toscalar(note | project gameId);
let visitId = toscalar(note | project visitId);
union
  (customEvents | where toint(customDimensions.GameId) == gameId or (isnotempty(visitId) and tostring(customDimensions.VisitId) == visitId)
                | project timestamp, kind = "event", what = name, operation_Id),
  (traces | where toint(customDimensions.GameId) == gameId
          | project timestamp, kind = "log", what = message, operation_Id),
  (requests | where url matches regex strcat(@"/api/games/", gameId, @"([/?]|$)")
                 or (isnotempty(visitId) and tostring(customDimensions["hoss.visit_id"]) == visitId)
            | project timestamp, kind = "request", what = strcat(name, " ", resultCode), operation_Id),
  (exceptions | where operation_Id in (note | project operation_Id)
              | project timestamp, kind = "exception", what = type, operation_Id)
| where timestamp between ((sentAt - 2h) .. (sentAt + 10m))
| order by timestamp asc
```

A note sent away from a table has no game: then its visit is the only link. A note stored before visits (V1) has
neither, and only its own request (`operation_Id`) and time are known.

**From a game to its feedback** (`game-to-notes.kql`):

```kusto
let gameCode = toint("$gameCode");
customEvents
| where timestamp > ago(30d)
| where name == "Hoss.FeedbackSubmitted" and toint(customDimensions.GameId) == gameCode
| project timestamp, Category = tostring(customDimensions.Category), Stage = tostring(customDimensions.Stage),
          FeedbackId = tostring(customDimensions.FeedbackId), VisitId = tostring(customDimensions.VisitId)
```

**Learn to play, step by step** (visits that reached each step of the lesson; `learn-funnel.kql`):

```kusto
customEvents
| where timestamp > ago(30d)
| where name in ("Hoss.LearnStarted", "Hoss.CoachSeats", "Hoss.CoachDeal", "Hoss.CoachBidding", "Hoss.CoachYourBid",
                 "Hoss.CoachHoss", "Hoss.CoachTrump", "Hoss.CoachBars", "Hoss.CoachOtherSuits", "Hoss.CoachLead",
                 "Hoss.CoachFollow", "Hoss.CoachScoring", "Hoss.LearnSkipped", "Hoss.LearnFinished")
| summarize Visits = dcount(tostring(customDimensions.VisitId)) by Step = tostring(customDimensions.Usage)
| extend Order = indexof("LearnStarted CoachSeats CoachDeal CoachBidding CoachYourBid CoachHoss CoachTrump CoachBars CoachOtherSuits CoachLead CoachFollow CoachScoring LearnSkipped LearnFinished", Step)
| order by Order asc
| project Step, Visits
```

**Optional tips, step by step** (visits that opened Support Hoss and visits that completed a tip; `tip-funnel.kql`):

```kusto
customEvents
| where timestamp > ago(30d)
| where name in ("Hoss.TipSheetOpened", "Hoss.TipThanked")
| summarize Visits = dcount(tostring(customDimensions.VisitId)) by Step = tostring(customDimensions.Usage)
| extend Order = indexof("TipSheetOpened TipThanked", Step)
| order by Order asc
| project Step, Visits
```

**Play with your family, per day** (tables opened from the game-won screen after a game with bots, how many someone else joined, how many were played; `family-invite.kql`):

```kusto
// "Play with your family" (flag FamilyInvite, #304), per day over 30 days: tables opened from the game-won screen after a
// game with bots, how many someone else sat down at, and how many were played (a hand dealt). A family table is the
// game the same visit created in the minute before its FamilyInviteTapped event (sent once the table is open).
let since = ago(30d);
let ev = customEvents
  | where timestamp > since and name startswith "Hoss."
  | extend VisitId = tostring(customDimensions.VisitId), Milestone = tostring(customDimensions.Milestone),
           GameId = toint(customDimensions.GameId)
  | where isnotempty(VisitId);
let taps = ev | where name == "Hoss.FamilyInviteTapped" | project VisitId, TappedAt = timestamp;
let tables = ev
  | where Milestone == "GameCreated"
  | project VisitId, GameId, CreatedAt = timestamp
  | join kind=inner taps on VisitId
  | where TappedAt >= CreatedAt and TappedAt < CreatedAt + 1m
  | summarize arg_max(CreatedAt, GameId) by VisitId, TappedAt
  | project GameId, Host = VisitId, Day = startofday(TappedAt);
let joins = ev | where Milestone == "PlayerJoined" | summarize Joiners = make_set(VisitId) by GameId;
let dealt = customEvents                                     // a bot's deal carries no visit: not from ev
  | where timestamp > since and name startswith "Hoss." and tostring(customDimensions.Milestone) == "HandDealt"
  | extend GameId = toint(customDimensions.GameId) | distinct GameId | extend Dealt = true;
tables
| join kind=leftouter joins on GameId
| join kind=leftouter dealt on GameId
| extend Others = array_length(set_difference(Joiners, pack_array(Host)))
| summarize Opened = count(), SomeoneJoined = countif(Others > 0), Played = countif(Dealt == true) by Day
| order by Day desc
```

**Feature flags seen** (visits that saw each flag on or off; `flags-seen.kql`):

```kusto
customEvents
| where timestamp > ago(30d)
| where name in ("Hoss.FlagOn", "Hoss.FlagOff")
| summarize Visits = dcount(tostring(customDimensions.VisitId)) by Flag = tostring(customDimensions.Flag),
            State = iff(name == "Hoss.FlagOn", "on", "off")
| order by Flag asc, State desc
```

**Ways in** (how each visit started playing: PLAY WITH BOTS and its level, PLAY WITH FRIENDS, LEARN TO PLAY, or
joining someone's table, by code (`JoinByCode`) or by link (`InviteOpened`); with how the device came in last time
(`LastWay*`, from `hoss-way-in`) and web or iOS app (`AppVisit`). Visits from before those events, or app builds without
them, show a join as "code or link" and the last time as "first time"; `ways-in.kql`):

```kusto
// How each visit started playing, over 30 days: the way in (a code and a link told apart), the bot level picked, how
// this device came in last time (hoss-way-in) and whether the visit was in the iOS app. One row per combination.
let since = ago(30d);
let ev = customEvents
  | where timestamp > since and name startswith "Hoss."
  | extend VisitId = tostring(customDimensions.VisitId), Milestone = tostring(customDimensions.Milestone),
           Usage = tostring(customDimensions.Usage), GameId = toint(customDimensions.GameId),
           Level = tostring(customDimensions.Level)
  | where isnotempty(VisitId);                                   // curl smoke games send no visit
let rematches = ev | where Milestone == "RematchStarted" | project GameId = toint(customDimensions.NewGameId);
let lessons = ev | where Usage == "LearnStarted" | distinct VisitId | extend Lesson = true;
let bots = ev | where Milestone == "BotSeated"
  | summarize Bots = count(), Level = take_any(Level), BotsAt = min(timestamp) by VisitId, GameId;
let created = ev
  | where Milestone == "GameCreated" and GameId !in (rematches)
  | project VisitId, GameId, At = timestamp
  | join kind=leftouter bots on VisitId, GameId
  | join kind=leftouter lessons on VisitId
  | extend BotTable = Bots >= 3 and BotsAt - At < 1m           // PLAY WITH BOTS seats three bots at once
  | extend Way = case(Lesson == true, "Learn to play", BotTable, "Play with bots",
                      Bots > 0, "Play with friends, bots added in the lobby", "Play with friends"),
           Level = iff(BotTable and Lesson != true, Level, "")
  | project VisitId, At, Way, Level;
let joined = ev
  | where Milestone == "PlayerJoined"
  | join kind=leftanti (ev | where Milestone == "GameCreated" | project VisitId, GameId) on VisitId, GameId
  | summarize At = min(timestamp) by VisitId
  | extend Way = "Joined someone's table (code or link)", Level = "";
let firsts = union created, joined | summarize arg_min(At, Way, Level) by VisitId;   // a visit's first way in
let marks = customEvents
  | where timestamp > since and name in ("Hoss.JoinByCode", "Hoss.InviteOpened", "Hoss.AppVisit",
                                          "Hoss.LastWayBots", "Hoss.LastWayFriends", "Hoss.LastWayJoined")
  | summarize Code = countif(name == "Hoss.JoinByCode"), Link = countif(name == "Hoss.InviteOpened"),
              App = countif(name == "Hoss.AppVisit"), Last = take_anyif(name, name startswith "Hoss.LastWay")
              by VisitId = tostring(customDimensions.VisitId);
firsts
| join kind=leftouter marks on VisitId
| extend Way = case(Way startswith "Joined" and Link > 0, "Joined by link", Way startswith "Joined" and Code > 0, "Joined by code", Way),
         LastTime = case(Last == "Hoss.LastWayBots", "bots", Last == "Hoss.LastWayFriends", "friends",
                         Last == "Hoss.LastWayJoined", "joined", "first time (or cleared)"),
         Where = iff(App > 0, "iOS app", "web")
| summarize Visits = count() by Way, Level, LastTime, Where
| order by Visits desc
```

**Visits and devices per day** (distinct visits, how many of them took a seat, and distinct devices; a visit is a page
load or an app launch, a device a browser or an app install, neither a person; `visits-per-day.kql`):

```kusto
// Visits and devices per day (UTC), over 30 days: every visit id seen on a usage event, a milestone or an API request,
// how many of those visits took a seat, and the distinct device ids (user_Id) among them. A visit is one page load or app
// launch; a device is one browser or app install (docs/telemetry.md#devices), empty before the device id shipped. Curl
// smoke games send neither and are not counted.
let since = ago(30d);
union
  (customEvents | where timestamp > since and name startswith "Hoss."
                | project timestamp, VisitId = tostring(customDimensions.VisitId), Device = user_Id,
                          Seated = tostring(customDimensions.Milestone) == "PlayerJoined"),
  (requests | where timestamp > since
            | project timestamp, VisitId = tostring(customDimensions["hoss.visit_id"]), Device = user_Id, Seated = false)
| where isnotempty(VisitId)
| summarize Visits = dcount(VisitId), VisitsThatSat = dcountif(VisitId, Seated), Devices = dcountif(Device, isnotempty(Device))
         by Day = bin(timestamp, 1d)
| order by Day desc
```

**Request failures** (server errors; a 400 is a rejection and is counted by the first query; `request-failures.kql`):

```kusto
requests
| where timestamp > ago(24h)
| where toint(resultCode) >= 500
| summarize Failures = sum(itemCount) by name, resultCode
| order by Failures desc
```

**Slow requests** (p95 by endpoint; the Blazor circuit connections are long-lived, so they are left out, and the hub is
not recorded; `slow-requests.kql`):

```kusto
requests
| where timestamp > ago(24h)
| where url !contains "/hubs/" and url !contains "/_blazor"
| summarize Requests = sum(itemCount), P50 = percentile(duration, 50), P95 = percentile(duration, 95) by name
| order by P95 desc
```

**Turn duration by stage: human vs. bot** (P50/P75 think time in ms over 14 days; `turn-duration.kql`):

```kusto
customMetrics
| where timestamp > ago(14d)
| where name == "hoss.turn.duration"
| extend Actor = tostring(customDimensions.actor),
         Stage = tostring(customDimensions.stage),
         BotLevel = tostring(customDimensions.bot_level)
| summarize Turns = sum(valueCount),
            P50_ms = round(percentile(value, 50), 0),
            P75_ms = round(percentile(value, 75), 0),
            Avg_ms = round(sum(valueSum) / sum(valueCount), 0)
         by Stage, Actor, BotLevel
| order by Stage asc, Actor asc, BotLevel asc
```

**Play-stage turn duration by trick, lead and forced** (trick 1–6 breakdown for calibrating forced last cards and
trick leads; `turn-duration-play.kql`):

```kusto
customMetrics
| where timestamp > ago(14d)
| where name == "hoss.turn.duration"
| where tostring(customDimensions.stage) == "play"
| extend Actor = tostring(customDimensions.actor),
         Trick = toint(customDimensions.trick_number),
         IsLead = tostring(customDimensions.is_lead),
         Forced = tostring(customDimensions.forced)
| summarize Turns = sum(valueCount),
            P50_ms = round(percentile(value, 50), 0),
            P75_ms = round(percentile(value, 75), 0)
         by Actor, Trick, IsLead, Forced
| order by Actor asc, Trick asc, IsLead desc, Forced asc
```

**Load test: connections** (per minute over a run: the game hub's connections, all SignalR connections, Blazor circuits,
TCP connections open and queued, requests in flight; each the sum of its series' highest value that minute;
`load-connections.kql`):

```kusto
customMetrics
| where timestamp > ago(6h)
| where name in ("hoss.hub.connections", "signalr.server.active_connections", "aspnetcore.components.circuit.active",
                 "kestrel.active_connections", "kestrel.queued_connections", "http.server.active_requests")
| summarize Value = max(value) by name, Series = tostring(customDimensions), Minute = bin(timestamp, 1m)
| summarize Value = sum(Value) by name, Minute
| render timechart
```

**Load test: bot queue wait and lateness** (per metric and tag set over a run; `P95_of_minute_avg_ms` is a percentile
of per-minute averages, so read `Max_ms` for the worst move; `load-bots.kql`):

```kusto
customMetrics
| where timestamp > ago(6h)
| where name in ("hoss.bot.queue_wait", "hoss.bot.lateness")
| extend Message = tostring(customDimensions.message), Stage = tostring(customDimensions.stage),
         BotLevel = tostring(customDimensions.bot_level), Stale = tostring(customDimensions.stale)
| summarize Count = sum(valueCount),
            Avg_ms = round(sum(valueSum) / sum(valueCount), 0),
            P95_of_minute_avg_ms = round(percentile(value, 95), 0),
            Max_ms = round(max(valueMax), 0)
         by Metric = name, Message, Stage, BotLevel, Stale
| order by Metric asc, Max_ms desc
```

## Launch scorecard

The day-90 review of the App Store launch (#310: whether to unlock the supporter extras, pitch Apple Arcade, test search
ads) rests on five numbers. **Launch scorecard** on the dashboard (`launch-scorecard.kql`) gives them one row per launch
week. Weeks are UTC and start at the App Store release of 1.0 (build 112): week 1 starts Dec 23, 2026 at 01:09 UTC
(Dec 22, 8:09 PM in Pennsylvania), each week starts at 01:09 UTC, and week 13 ends on day 91. Every count is of people at tables: a seat a person took (a `PlayerJoined` with a
visit), never a bot or a curl smoke game, and never the live smoke run (its device id, `SmokeDevice`, is in the query's
`leftOut` list, with every visit that sent it; a device of yours or a tester's can go there too).

**The smoke run without its id.** It holds that id since Dec 23, 2026 at 17:06 UTC; the deploys between the release and
then ran as ordinary browsers. The query therefore counts no web visit from before 17:06 (every web game of those hours
was a smoke run's; a real web visit then would be lost too), and after it no web visit without a device id within a
minute of a smoke run. App launches are never left out this way.

| The number | Columns | How to read it |
|---|---|---|
| Installs | (none) | Not in telemetry. App Store Connect → App Analytics, week by week. |
| Games finished per player | `Games`, `Rematches`, `GamesFinished`, `FinishedPerPlayer` | Tables a person sat at (rematches among them), the ones won, and the won seats per player (a friend table of three counts once in `GamesFinished` and three times in the seats). |
| Friend tables started | `FriendTables`, `InvitesOpened`, `JoinedByCode` | New tables (not rematches) with two or more people; visits that began on an invite link, and visits that typed a code. |
| Players coming back | `Players`, `AppPlayers`, `Devices`, `NewDevices`, `ReturningDevices`, `BackNextWeekPct`, `ReturningDeviceVisits` | A player is a device ([Devices](#devices)), or a visit where none was sent; `AppPlayers` are the ones in the iOS app. Coming back is counted on devices only: `ReturningDevices` sat down in an earlier launch week too, `BackNextWeekPct` is the share of the week's devices seated again the week after (shown once that week is over). `ReturningDeviceVisits` is visits whose browser or app had played before (`LastWay*`, which build 112 sends too). Apple's retention for opted-in users is in App Store Connect. |
| Share who tip | `TipSheet`, `Tipped`, `TipPct` | Players who opened Support Hoss and who completed an App Store tip (#302), and tippers as a share of `AppPlayers`. Ko-fi tips on the website are not recorded, so the web has no share. |

How the counts behave:

- **A rematch** seats every person of the old game inside the presser's request, so its joins all carry one visit and
  device. The scorecard counts a rematch's seats (in `GamesFinished` and the won seats) but takes its players from their
  own joins of the first game; a player whose only table in a week was a rematch is not in that week's `Players`.
- **iOS build 112 sends no device id**, so until players install a later build every app launch that sits down is a new
  player: `Players` and `AppPlayers` count launches there, `FinishedPerPlayer` and `TipPct` run low, and the iOS app adds
  nothing to the coming-back columns except `ReturningDeviceVisits`. The web has device ids from Dec 23 (week 1).
- **`TipPct` mixes units while build 112 is in use:** its tippers and its `AppPlayers` are app launches, a later build's
  are devices, so the share moves when players update even if nobody tips more. Compare weeks with the same build mix.
- **Devices, not people:** a phone and a laptop are two players, and a cleared browser is a new one. Any two people at a
  table make a friend table, you and a tester included, unless their devices are in `leftOut`. With a handful of players
  a week, read the counts, not the percentages.

**The history.** Diagnostics are kept 30 days, but the scorecard needs 90, so `workload.bicep` keeps the one table it reads,
`AppEvents` (the milestone and usage customEvents), for 90 days. Application Insights tables keep 90 days at no charge,
so the budget is untouched; requests, traces and the rest are set to 30 in the same file. A longer retention also keeps the
launch-week rows already ingested, so nothing needs a snapshot. Ninety days is just short of the whole window: week 1
starts to empty on Mar 23, 2027, the last day of week 13, and week 12's `BackNextWeekPct` needs week 13 to end. Read the
day-90 numbers by Mar 22 (copy the panel's rows), or keep `AppEvents` longer: about 120 days covers it, at Log Analytics'
retention price for the days past 90.

**Tested on sample telemetry:** `tests/scripts/launch-scorecard.test.sh` runs the query on a Kusto engine over
`tests/telemetry/launch-scorecard.sample.kql` (a rematch, the smoke run with and without its device id, build 112 launches, one open since before the release, a tip, the second before
the release and a week's first second) and compares the rows with `launch-scorecard.expected.csv`. It needs `KUSTO_URL` (the free Kusto emulator,
`mcr.microsoft.com/azuredataexplorer/kustainer-linux`); without it, as in CI, it says it was skipped.

```kusto
// The 90-day launch scorecard (#310): one row per launch week, the numbers the day-90 review decides on (supporter
// unlock, Arcade pitch, search ads test). Weeks are UTC, from the App Store release of 1.0 (build 112): week 1 runs from
// Dec 23, 2026 01:09 UTC (Dec 22, 8:09 PM ET) and week 13 ends on day 91. Only seats a person took count: bots, curl smoke games (no visit) and
// the live smoke run (its device id, below, and its earlier runs without one) drop out. A player is a device id (user_Id, docs/telemetry.md#devices), or a
// visit where none was sent: iOS build 112 sends none, so there each app launch that sat down is one player.
// Installs are not in telemetry: App Store Connect, App Analytics. How to read it: docs/telemetry.md#launch-scorecard.
let launch = datetime(2026-12-23T01:09:00Z);
let leftOut = dynamic(["e2e5e0ce-0000-4000-8000-000000000000"]);   // the live smoke run (SmokeDevice); add testers' here
let raw = materialize(customEvents
  | where timestamp >= launch and name startswith "Hoss."
  | extend VisitId = tostring(customDimensions.VisitId), Milestone = tostring(customDimensions.Milestone),
           GameId = toint(customDimensions.GameId), Seat = toint(customDimensions.Seat));
// App launches, from a day before the release: one open since then still plays on in week 1.
let appVisits = customEvents
  | where timestamp >= launch - 1d and name == "Hoss.AppVisit"
  | distinct VisitId = tostring(customDimensions.VisitId)
  | where isnotempty(VisitId);
// The smoke run holds its device id since Dec 23, 2026 17:06 UTC. Until then its browsers look like players, and every
// web game since the release was one of its own, so no web visit before that counts. Since then, one of its pages can
// still leave before it sends the id: a web visit without a device within a minute of the smoke run is its own.
let smokeMarked = datetime(2026-12-23T17:06:00Z);
let smokeMinutes = raw | where user_Id == tostring(leftOut[0]) | distinct Minute = bin(timestamp, 1m)
  | mv-expand Near = pack_array(Minute - 1m, Minute, Minute + 1m) to typeof(datetime) | distinct Near;
let leftVisits = union
    (raw | where user_Id in (leftOut) and isnotempty(VisitId) | distinct VisitId),
    (raw | where isnotempty(VisitId) and VisitId !in (appVisits)
      | summarize Start = min(timestamp), Device = max(user_Id) by VisitId
      | where Start < smokeMarked or (isempty(Device) and bin(Start, 1m) in (smokeMinutes))
      | project VisitId);
let ev = materialize(raw
  | where user_Id !in (leftOut) and VisitId !in (leftVisits)
  | extend Player = case(isnotempty(user_Id), user_Id, isnotempty(VisitId), strcat("visit:", VisitId), ""),
           Week = bin_at(timestamp, 7d, launch));
// A rematch seats every person of the old game in the presser's request, so its joins carry one visit: count its seats,
// not its players (they were counted at their own join).
let rematches = ev | where Milestone == "RematchStarted" | distinct GameId = toint(customDimensions.NewGameId);
let joins = ev | where Milestone == "PlayerJoined" and isnotempty(Player);
let seats = joins | where GameId !in (rematches)
  | summarize App = max(toint(VisitId in (appVisits))) by Player, GameId, Week;
let weeks = seats | summarize App = max(App) by Player, Week;
let deviceWeeks = weeks | where Player !startswith "visit:" | project Player, Week;
let players = weeks
  | join kind=leftouter (deviceWeeks | summarize First = min(Week) by Player) on Player
  | summarize Players = count(), AppPlayers = countif(App == 1), Devices = countif(isnotnull(First)),
              NewDevices = countif(First == Week), ReturningDevices = countif(First < Week) by Week;
let back = deviceWeeks
  | join kind=inner (deviceWeeks | project Player, Next = Week) on Player
  | where Next == Week + 7d
  | summarize Back = dcount(Player) by Week;        // this week's devices seated again next week (shown once it ends)
let tables = union
    (seats | summarize People = dcount(Player), Week = min(Week) by GameId | extend Rematch = false),
    (joins | where GameId in (rematches) | summarize People = dcount(Seat), Week = min(Week) by GameId | extend Rematch = true);
let games = tables
  | summarize Games = count(), Rematches = countif(Rematch), FriendTables = countif(People >= 2 and not(Rematch)) by Week;
let finished = tables
  | join kind=inner (ev | where Milestone == "GameWon" | summarize WonAt = min(timestamp) by GameId) on GameId
  | summarize GamesFinished = count(), FinishedSeats = sum(People) by Week = bin_at(WonAt, 7d, launch);
let marks = ev
  | summarize InvitesOpened = dcountif(VisitId, name == "Hoss.InviteOpened" and isnotempty(VisitId)),
              JoinedByCode = dcountif(VisitId, name == "Hoss.JoinByCode" and isnotempty(VisitId)),
              ReturningDeviceVisits = dcountif(VisitId, name startswith "Hoss.LastWay" and isnotempty(VisitId)),
              TipSheet = dcountif(Player, name == "Hoss.TipSheetOpened" and isnotempty(Player)),
              Tipped = dcountif(Player, name == "Hoss.TipThanked" and isnotempty(Player))   // App Store tips only
           by Week;
range Week from launch to min_of(now(), launch + 90d) step 7d
| join kind=leftouter players on Week
| join kind=leftouter back on Week
| join kind=leftouter games on Week
| join kind=leftouter finished on Week
| join kind=leftouter marks on Week
| extend Players = coalesce(Players, 0), AppPlayers = coalesce(AppPlayers, 0), Devices = coalesce(Devices, 0)
| project LaunchWeek = toint((Week - launch) / 7d) + 1, From = format_datetime(Week, "yyyy-MM-dd HH:mm"),
          Players, AppPlayers, Devices, NewDevices = coalesce(NewDevices, 0), ReturningDevices = coalesce(ReturningDevices, 0),
          BackNextWeekPct = iff(Week + 14d > now() or Devices == 0, real(null), round(100.0 * coalesce(Back, 0) / Devices, 0)),
          Games = coalesce(Games, 0), Rematches = coalesce(Rematches, 0), GamesFinished = coalesce(GamesFinished, 0),
          FinishedPerPlayer = iff(Players == 0, real(null), round(1.0 * coalesce(FinishedSeats, 0) / Players, 1)),
          FriendTables = coalesce(FriendTables, 0), InvitesOpened = coalesce(InvitesOpened, 0),
          JoinedByCode = coalesce(JoinedByCode, 0), ReturningDeviceVisits = coalesce(ReturningDeviceVisits, 0),
          TipSheet = coalesce(TipSheet, 0), Tipped = coalesce(Tipped, 0),
          TipPct = iff(AppPlayers == 0, real(null), round(100.0 * coalesce(Tipped, 0) / AppPlayers, 0))
| order by LaunchWeek asc
```

## Bots against people

**Bots against people** on the dashboard (`bots-against-people.kql`) says how often people beat the bots, so a change to how
they play can be judged on real games and not only on bot-against-bot tests. It counts finished games in which a side with
at least one person played a side of two bots, one row per version of the bots, level of the two bots (`Against`) and partner
(`Partner`: a bot's level, or `Person` for two people).

- **The person's partner is usually a bot of the same level**, so `Hard + Hard` against a `Hard` partner compares one person
  with one Hard bot in the same seat: 50% means the person plays as well as the bot.
- **Read `Low` and `High` before the percentage.** They are its 95% range (Wilson). When two rows' ranges overlap, the
  difference may be chance; with 80 games the range is about 11 points either way. It also takes every game as independent,
  while a few regulars play most of them, so one person's games can move a row.
- **Before and after a change to the bots:** once the change is live, add a line to `botVersions` with that moment (UTC, a
  minute or two after the roll, when the old server is gone). Games first dealt from then on get rows of their own. A change
  to a `.kql` file alone starts no deploy, so the dashboard gets the line with the next infrastructure deploy, at the latest
  the weekly one (Monday 05:17 UTC); a manual **CD - Deploy** run with `full: true` brings it sooner, but rolls the server.
  A line splits every level's rows; add up the rows of a level that didn't change.
- **The `1.0 release` row is not one unchanged bot:** it spans the Double Hoss rule of Dec 26, 2026 (#482), which changed when a
  bot answers a Hoss.
- **Not counted:** unfinished games (the deploys' smoke games among them; if people quit more often when they are behind,
  their rate reads too high), games in which a bot played on for someone who left, and games with a person on both sides. The
  owner's own games are counted: telemetry holds no names.
- **No lost bids.** `HandScored` has the team and the points, not who won the bid (#578).
- **The history** is the 90 days `AppEvents` keeps ([launch scorecard](#launch-scorecard)), so a version's count falls once its
  oldest games pass that.

```kusto
// How often people beat the bots: finished games in which a side with at least one person played a side of two bots. One
// row per version of the bots, level of the two bots, and who the person's partner was. Low and High are the 95% range of
// the percentage: when two rows' ranges overlap, the difference may be chance. A game in which a bot played on for
// someone who left is not counted. When a change to how the bots play goes live, add a line to botVersions with that
// moment, rounded up past the roll. How to read it, and how a new line reaches the dashboard:
// docs/telemetry.md#bots-against-people.
let botVersions = datatable(Since: datetime, Bots: string) [
  datetime(2026-12-23T01:09:00Z), "1.0 release",
  datetime(2027-01-02T17:25:00Z), "Hard guesses more before a card"   // #588, live at 17:23 UTC
];
let ev = materialize(customEvents
  | where timestamp >= toscalar(botVersions | summarize min(Since)) and name startswith "Hoss."
  | extend Milestone = tostring(customDimensions.Milestone), GameId = toint(customDimensions.GameId),
           Seat = toint(customDimensions.Seat), Level = tostring(customDimensions.Level), Team = tostring(customDimensions.Team)
  | where isnotnull(GameId));
let games = ev
  | where Milestone in ("HandDealt", "GameWon")
  | summarize DealtAt = minif(timestamp, Milestone == "HandDealt"), Winner = take_anyif(Team, Milestone == "GameWon") by GameId
  | where isnotnull(DealtAt) and isnotempty(Winner)
  | extend Any = 1 | join kind=inner (botVersions | extend Any = 1) on Any
  | where Since <= DealtAt
  | summarize arg_max(Since, Bots, DealtAt, Winner) by GameId;
let taken = ev
  | where Milestone in ("PlayerJoined", "PlayerReturned", "BotSeated", "BotTookSeat")
  | join kind=inner (games | project GameId, DealtAt) on GameId;
let standIns = taken | where Milestone == "BotTookSeat" and timestamp > DealtAt | distinct GameId;
// Each side as the first cards were dealt: a seat goes to the last to take it, a bot at the last level set in the lobby.
let sides = materialize(taken
  | where timestamp <= DealtAt and GameId !in (standIns)
  | extend Sits = iff(Milestone startswith "Player", "Person", Level)
  | summarize arg_max(timestamp, Sits) by GameId, Seat
  | summarize People = countif(Sits == "Person"), BotLevels = strcat_array(array_sort_asc(make_list_if(Sits, Sits != "Person")), " + "),
              Seats = count() by GameId, NorthSouth = Seat % 2 == 0
  | where Seats == 2);
sides
| where People > 0
| extend OtherSide = not(NorthSouth)
| join kind=inner (sides | where People == 0 | project GameId, OtherSide = NorthSouth, Against = BotLevels) on GameId, OtherSide
| join kind=inner games on GameId
| summarize Games = count(), PeopleWon = countif(Winner == iff(NorthSouth, "NorthSouth", "EastWest"))
         by Since, Bots, Against, Partner = iff(People == 2, "Person", BotLevels)
| extend P = 1.0 * PeopleWon / Games, Z2 = 1.96 * 1.96
| extend Middle = (P + Z2 / (2 * Games)) / (1 + Z2 / Games),
         Reach = 1.96 * sqrt(P * (1 - P) / Games + Z2 / (4.0 * Games * Games)) / (1 + Z2 / Games)
| order by Since desc, Games desc
| project Bots, Since = format_datetime(Since, "yyyy-MM-dd HH:mm"), Against, Partner, Games, PeopleWon,
          PeopleWonPct = round(100 * P, 0), Low = round(100 * (Middle - Reach), 0), High = round(100 * (Middle + Reach), 0)
```

## The dashboard

`infra/modules/telemetry-dashboard.bicep` deploys **Hoss telemetry**, an [Azure Monitor dashboard with
Grafana](https://learn.microsoft.com/azure/azure-monitor/visualize/visualize-grafana-overview) (free, in preview; not
Azure Managed Grafana) with one panel per saved query, into each environment's resource group (`dash-hoss-prod`,
`dash-hoss-dev`) with every deploy of the workload. Its tag `GrafanaDashboardResourceType=microsoft.insights/components`
lists it under the Application Insights resource → **Dashboards with Grafana**. The panels query that resource through
the built-in Azure Monitor data source, each with its own time window (as in Logs, not the dashboard's time picker); the
text boxes *Feedback id* and *Game code* feed the two lookups. To change a panel's query, change its `.kql` file (and
the copy above); a panel's title, chart or place is in the module. Viewers need Reader on the dashboard and Monitoring
Reader on the Application Insights resource. The preview's API (`Microsoft.Dashboard/dashboards@2025-09-01-preview`)
and the Grafana JSON model are not checked by `bicep build`; the first deploy is where a mistake in them would show.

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
  category, game code, stage, the note's random id and the visit id reach Application Insights. Since visits, the note
  also stores the random visit id it was sent from (`FeedbackSubmittedV2`), kept with the note. This is the data inventory until a privacy policy
  exists; that policy must list it.

- **The visit id** is random per page load or app launch, never stored on the device, never derived from the player,
  the device or the seat; it is kept 30 days in telemetry (90 on the milestone and usage customEvents, for the
  [launch scorecard](#launch-scorecard)), and with a feedback note as long as the note.
- **Usage events** are fixed names (and a feature flag's name), never free text, never a name, seat or game; logged, not
  stored.
- **Turn duration metrics (`hoss.turn.duration`)** are aggregated numeric histograms with fixed low-cardinality tags only
  (`actor`, `stage`, `bot_level`, and on `play`: `trick_number`, `is_lead`, `forced`); never a game code, seat, player
  id, name or visit id.
- **Load metrics** (`hoss.hub.connections`, `hoss.bot.queue_wait`, `hoss.bot.lateness`, and ASP.NET Core's Hosting,
  Kestrel and SignalR meters) are aggregated numbers with fixed tags (a message kind, a bot level, a stage, whether the
  turn was stale; ASP.NET Core's route, method, status and transport); never a game code, seat, player id, name or visit id.
- **Blazor spans** name the component and the handler a click ran (e.g. `HandleEvent ... OnClick`) and the page's route
  template, never what a field contained.

When something new would leave the server (a new property, a new log line with user input, browser
telemetry), update this section in the same change.
