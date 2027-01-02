# CLAUDE.md

Guidance for Claude Code (and humans) working in this repository.

## Overview

**Hoss** is a four-player, two-team trick-taking card game (24-card deck, right/left bars, bidding and
"going Hoss") built as an event-sourced .NET 10 backend on the **Critter Stack**: **Polecat** (the SQL
Server event store) + **Wolverine 7** (HTTP endpoints, message bus, outbox). Vertical slices, pure
deciders, validation-as-events. The UI is Blazor Interactive Server + MudBlazor in the same host
([ADR 0001](docs/decisions/0001-ui-stack.md)).

**Game rules: [`docs/rules.md`](docs/rules.md) is the source of truth**, including the owner's rule
decisions. Implement rules from there, not from the legacy code; if a rule is unclear or missing, ask —
don't invent one.

Lean by design: lean on the framework. No repositories, ports, MediatR, Kiota, auth, or interfaces with a
single implementation. Plain records and enums.

## Structure

```
src/Hoss.Shared/              plain net10.0, no packages (ADR 0008): what the server and the UI share, same namespaces
  Domain/                     the pure kernel: Card, Suit, Rank, Trumps (pure bar/trick/follow-suit functions), BidRules,
                              HandScore, Team, Seat, PlayerId, GameId, GameStage, BotLevel, HossErrors (IHossError + error
                              records), SeatToken (header/new/hash), HandStrength (the Medium bot's estimate of a hand per
                              trump; shared so Guided mode's bid hint reads it too), PlayerName (the name rules: NFC,
                              invisible characters dropped, spaces collapsed, 30 characters, the short EN/ES blocklist in
                              NameBlocklist.txt; JoinGame's decider stores the cleaned name, the app checks first; a stored
                              name is never re-checked)
  Features/<Slice>/           each slice's wire records: <Command>.cs (command + HTTP body) and <Command>Response.cs;
                              GetGame/GameResponse, FeedbackInbox/FeedbackNote + InboxKey, ProblemTitles,
                              GetFeatures/HossFeatures (every feature flag's name and default) + FeatureFlags,
                              Usage/ (SendUsage + UsageEvent: the allow-list of usage events; Visit: the X-Hoss-Visit header;
                              Device: the X-Hoss-Device header)
src/Hoss/                     core: the rest of the domain + slices (references Hoss.Shared, Polecat/Wolverine, ASP.NET
                              shared framework)
  Domain/                     Deck, Trick, ActiveSeats, BidOrder (who may bid now: after a Hoss the other three players at once,
                              the last Double Hoss gets it), Seating, HossGame (snapshot; SeatedPlayer.Proves checks a seat token), HossEvents (V1, V2),
                              FeedbackEvents
  Features/<Slice>/           one folder per slice: <Command>Decider.cs, <Command>Endpoint.cs (its records are in
                              Hoss.Shared)
  Features/Rejection.cs       first IHossError -> 400 ProblemDetails + one log line (RuleBroken, GameId)
  Features/Move.cs            a decider's answer -> response, events and push; Rejected.cs is the broken rule as a result
  Features/TurnTimes.cs       times a turn after its commit, on every endpoint that writes to a game (BotTurnHandler times a bot's the same way)
  Features/SeatGuard.cs       Wolverine middleware on every /players/{playerId}/ route: no seat token -> 403
  Features/TablesFull.cs      the door for a new table (CreateGame, PlayWithBots only): 400 BotTablesFull (friends still get in) or TablesFull, + Retry-After + one log line
  Tables/                     TableLimits (Hoss:TableLimits:Bots/Friends, unset = no limit), TablesInPlay (the count, in memory, fed
                              by a session listener), TablesRestore (recounts after a restart); docs/table-limits.md
  Features/GameChanged.cs     the one realtime notification every appending slice cascades
  Domain/Bots/                bot strategies, pure: BotView (one seat's legal knowledge), BotMove, BotBrain
                              (one strategy per BotLevel: EasyBot, MediumBot (bids by Hoss.Shared's HandStrength), HardBot + its
                              Guess (hidden cards dealt to fit what is known) and Playout (a hand played out on bitmasks))
  Features/LeaveGame/         beside the slice: AwaySeats (the seats with no page on screen, counted in memory), AwayTime (Hoss:AwaySeconds,
                              default 10, 0 = off, read live), AwayLeaver (leaves, and comes back, through the slices' deciders and the outbox); docs/away.md
  Features/Bots/              the bot driver: BotDriverHandler (GameChanged -> wait -> BotTurn), BotTurnHandler
                              (plays the move through the human slices' deciders, BotMoves), BotSettings + BotPace
  Realtime/                   GameHub (/hubs/game, group game-{id}) + GameChangedHandler (reload snapshot, push)
  RateLimits/                 middleware ahead of the API, /_blazor and /hubs/game (ADR 0012): RateLimitRules (which
                              requests, the numbers), RequestBudget (fixed UTC windows in memory, per client + overall),
                              LiveConnections (live connections each address holds at once, refused at negotiate),
                              ClientAddress (the ingress's X-Forwarded-For entry); the pages' own calls and the host's hub
                              connections prove Hoss.Shared's RelayKey (reads counted per page by visit id, the rest overall
                              only); 429 TooManyRequests with the RateLimits flag on (the default, prod), one Warning with it
                              off (staging, dev and the test hosts pin it off)
  Telemetry/GameMilestones.cs Polecat session listener: one log line per committed GameCreated/PlayerJoined/
                              BotSeated/HandDealt/HandScored/GameWon/RematchStarted/PlayerLeft/BotTookSeat/PlayerReturned/
                              FeedbackSubmitted (docs/telemetry.md; the funnel queries); VisitScope (the request's visit id,
                              from X-Hoss-Visit), UsageLog (one line per usage event), Tags (span tag names)
  DataRequests/               removal on request, no HTTP endpoint (docs/data-requests.md): Redaction (pure: the join,
                              the "Player 3" placeholder, the one-hour guard), PlayerRedaction (masks the person's joins
                              across the rematch chain with Polecat's masking rules, rebuilds the snapshots), FeedbackRemoval
                              (tombstones a feedback stream, deletes its note); run by Hoss.Web/DataRequests' JasperFx
                              commands redact-player and remove-feedback, which print codes, seats and ids, never a name
  Keys/                       ASP.NET Core Data Protection's keys in the database (#295): KeyStorage.AddHossDataProtection
                              (application name Hoss), PolecatKeyRepository (an IXmlRepository over ProtectionKey documents),
                              so a restart or redeploy keeps the antiforgery cookie and circuits readable
  GameMessageRetries.cs, LostGameMessages.cs   the retries of GameChanged and BotTurn, and what is done for a game once they run out (ADR 0003)
  CritterStack.cs             AddHoss(connectionString): AddPolecat + IntegrateWithWolverine + AddWolverine
src/Hoss.Ui/                  Razor Class Library, references Hoss.Shared and never Hoss (PortableUiShould; it must run
                              in the iOS app, which has no ASP.NET Core): Pages/ (Home, Lobby, TeamPanel, Game = the table at
                              /games/{id}/play?playerId=N), Layout/MainLayout,
                              Components/<Name>/ (PlayingCard, Hand, SeatBadge, ScoreBar (the top bar: FIRST TO 31 and its buttons), ScoreStrip (the
                              felt's foot: each team's total at its end, TrickRace between them: the hand's six tricks as one bar, the bid its
                              line, from TableView.Race), TricksLine (the side panel's and the sheet's counts),
                              TrumpMark, TrickArea, StatusLine, HandPlaces (moving a card without dragging), GameInfoSheet (the game only), SettingsSheet (every switch and the theme),
                              SuitIcon, TeamMarker,
                              TrumpChoice, SwapPanel, HandSummaryModal, GameWon, ScoreChange, Sparkles,
                              CardBacks, BidCards, Crown, Logo (the Iron Marker plaque, the landing page's title; masters and
                              app icons in assets/logo, served icons in Hoss.Web/wwwroot/icons), TableInfo, BotMarker, TeamNames, ReactionBubble + TableReactions,
                              ReplaceSeat, LeaveGuard, LeaveConfirm: the question ScoreBar's Leave game button asks, Ask: its look, shared by the
                              landing page's question before a new game), Layout/CornerBar (every
                              screen, fixed top-right, in the same place on landing, lobby and table: one pill of Sound (one
                              tap mutes the sounds and the music, the next brings back what was on: GameSettings.Mute/Unmute), Settings (the gear: SettingsSheet) and Layout/FeedbackButton; ScoreBar's Leave
                              game + ⓘ pill sits left of it, fixed by the same offsets (--hoss-corner-top/-side, HossThemeProvider), the info sheet, the lobby header and the landing sign keep clear of it;
                              FeedbackShould and SettingsCornerShould check it covers nothing),
                              Table/ (TableView: a GameResponse as one viewer sees it; HandSummary: the
                              last scored hand from the viewer's side; HandEnd: when its summary waits for the last trick, opens, unlocks and
                              closes, and when the game-won screen may come, with no clock: it answers the wait and
                              `Game.razor` runs it; CelebrationStage: when a big win's celebration gets its turn before the
                              summary, and the shouts it holds, clock-free too; TableMotion: what to animate between the view on
                              screen and the next one; TableStaging: the order it happens in (what is new waits for what leaves, the bidding for the
                              deal, the deal for the pairing reveal), clock-free, `Game.razor` runs its waits; NextCue: the sounds and taps that wait for a change to be drawn, clock-free; StatusText: the words above the hand; HandOrder; CardChoice: the card chosen for the trick, on your turn or before it, clock-free;
                              CardText; Reactions: the table's
                              shouts found by comparing the view before/after, ReactionWords of Shout records (words, words + an emoji, or an
                              emoji alone with its spoken label), ReactionStage: a shout holds 1.8 s; FanPeek: the reaction fan's one-time peek; RatingMoments: when the App Store rating prompt may be due (ReviewAsk decides); SwapChoice: the Hoss swap as the
                              lone player or the partner is making it, until the page sends it; SwapPrompt: the swap's panel as one viewer reads it, and the card it suggests),
                              Theme/ (HossPalette tokens → HossTheme → MudTheme + --hoss-* CSS vars;
                              HossMotion: durations/easings → --hoss-motion-*, per theme; HossThemes registry: wood (default) + neon, HossFonts, ThemeService,
                              HossThemeProvider), wwwroot/fonts (self-hosted woff2), wwwroot/textures (wood's walnut planks, felt nap and card
                              stock, and the lesson's grass, leaves, dirt, sand and asphalt: WebP tiles rendered by tools/textures/render.py, addressed from the root, /_content/...;
                              TexturesShould: our own files, 150 KB at most), GameSession (scoped
                              state + HTTP calls), VisitClient (the visit's one HttpClient, which every class that calls the API sends through: it carries the
                              visit, device and seat headers), VisitUsage (the usage events a visit reports), JustStarted (the note that a game was just started, which the table takes once for the pairing reveal), FeedbackClient (a player's note, the owner's inbox), GameSettings (sound, vibration, music, guided, reactions, switched in SettingsSheet; Sound, Vibration and Music remembered on the device by
                              SettingsMemory + Layout/SettingsKeeper, localStorage hoss-settings; Layout/MusicPlayer + wwwroot/hoss-music.js:
                              one pre-rendered tune per theme from wwwroot/music, rendered by tools/music; in the Christmas season the
                              theme's three carols in its style instead, shuffled, each played through), CuePlayer (sends the table's sounds and taps to hoss-feedback.js), GameHubClient (SignalR),
                              SeatMemory (this browser's seat and its token in localStorage: the landing page's
                              way back, a slim strip under the logo, and its question before a new game, "You're still
                              in game N" RESUME / START NEW; LeaveGuard asks before an in-progress game is left;
                              GameSession sends the token on every call, set in one place, UseSeat),
                              PushedView (when a push's public view can stand in for a seat's own read, and what it then sees),
                              WhatsNew/ (ReleaseNoteParser: one release note's markdown, pure; ReleaseNotes: the players'
                              notes embedded from release-notes/*.md by Hoss.Ui.csproj, newest first, NewSince/SeenMark),
                              WhatsNewMemory (the notes this device has seen, localStorage hoss-whats-new),
                              Components/WhatsNewList + WhatsNewSheet (the landing page's What's new), WhatsNew/LandingNews (which of them the
                              landing page's card offers, once, and whether the list is open) + Components/WhatsNewCard (the card), Pages/LandingTyping (which landing field is typed in, so that a phone keeps it above its keyboard), Components/AppStoreButton (the landing page's way to the iOS app, only on an iPhone or iPad),
                              HossUi.AddHossUi(apiAddress, openLink, share, haptic): ApiAddress (API, hub and connection check:
                              the host's own setting), ExternalLinks (the addresses players see or share,
                              at the page's origin on the web; Components/ExternalLink: a new tab on the web,
                              the host's opener in the app), Sharing (the lobby's INVITE: the browser's Web Share
                              API on the web, the host's share sheet in the app) and Haptics (Layout/HostHaptics: the
                              browser vibrates on the web, the host's native haptics in the app)
src/Hoss.Web/                 ASP.NET host: Program.cs, HostApiAddress.cs (where the pages call the API: Api:Address, set by Bicep in
                              Azure, else the address the server listens on), Components/App.razor, Components/LinkPreview (the title, description and
                              Open Graph tags of the first HTML, from the route alone, always on playhoss.app), appsettings, Telemetry.cs (OpenTelemetry ->
                              Application Insights, only with APPLICATIONINSIGHTS_CONNECTION_STRING; Blazor's spans and meters;
                              UseHossVisits), HossLogProcessor.cs (milestone and usage lines -> customEvents Hoss.<Name> with
                              their VisitId), SecurityHeaders.cs (every response's browser security headers: the content
                              security policy, no framing, nosniff, referrer, permissions, HSTS outside Development; a new
                              script, style, font or connection from another site needs a line there, or E2E
                              SecurityPolicyShould fails), FeatureFlagsSetup.cs
                              (Azure App Configuration + Microsoft.FeatureManagement -> FeatureFlags, docs/feature-flags.md),
                              Internal/Generated (committed codegen)
src/Hoss.Shell/               the iOS app: .NET MAUI Blazor Hybrid (BlazorWebView) hosting Hoss.Ui's Routes (com.davidacm.hoss);
                              wwwroot/index.html loads what App.razor loads on the web; the API/hub address is the
                              HossApiAddress MSBuild property (production by default); links out open in Safari (Launcher), INVITE opens
                              the iOS share sheet (Share), vibration cues play as UIKit haptics (Platforms/iOS/NativeHaptics).
                              NOT in Hoss.sln (macOS + maui-ios only; ADR 0007): docs/ios-release.md#the-game-in-the-app
tests/Hoss.Tests/             pure unit + decider tests (no I/O)
tests/Hoss.WebTests/          Alba + Testcontainers.MsSql integration tests (Harness/, Slices/)
tests/Hoss.UiTests/           bUnit component tests (FakeApi HTTP handler, FakeHub)
tests/Hoss.E2eTests/          Playwright smoke + screenshots (Category=E2E; CI job `e2e`)
docs/rules.md                 the game rules
docs/telemetry/*.kql          the saved telemetry queries: shown in docs/telemetry.md and loaded by the Grafana dashboard
                              (infra/modules/telemetry-dashboard.bicep); tests/scripts/telemetry-queries.test.sh keeps them in step
README.md                     the GitHub front page (players first, then how it is built); pictures in docs/screenshots/readme
release-notes/                one <YYYY-MM-DD>-<slug>.md per user-facing change (id, title, audience: players | testers, flag?):
                              the app's What's new shows the players' ones
contracts/                    the app's API contract (ADR 0009): app-api.json (what today's GameSession, VisitUsage, FeedbackClient and ServerSettingsClient send and read, generated),
                              app-api.released.json (what the latest released app build sends and reads), app-live (the switch)
docker-compose.yml            SQL Server 2025 for local dev
tests/sql/Dockerfile          the one SQL Server 2025 image (FROM ...:2025-latest@sha256:..., pinned by digest; Dependabot
                              bumps it): the test fixtures (SqlServerImage), smoke-api.test.sh, CI's image cache and compose
```

**Seat tokens ([ADR 0005](docs/decisions/0005-seat-tokens.md)):** `JoinGame` returns the seat's secret
`seatToken` once (the stream keeps only its SHA-256, in `V2.PlayerJoinedV2`). Every seat move below (each
`/players/{playerId}/...` route, through `Features/SeatGuard`, and `DealHand` by its own `Before`) needs it in the
`X-Hoss-Seat` header, else 403 `SeatTokenRequired`; `GetGame` shows a seat's cards only with it (else the public
view, never a 403). A seat joined before tokens has none and stays open; a bot's own seat is closed to HTTP; a
rematch keeps each person's token. `CreateGame` and `JoinGame` need none.

Slices today: `CreateGame` (`POST /api/games`), `JoinGame` (`POST /api/games/{id}/players`
`{name, team}` → `{gameId, playerId, team, seat, seatToken}`; the name through `PlayerName`: `PlayerNameRequired`,
`PlayerNameTooLong`, `PlayerNameNotAllowed`, then `PlayerNameTaken`), `ReadyUp` (`POST /api/games/{id}/players/{playerId}/ready`), `DealHand`
(`POST /api/games/{id}/hands` `{playerId}`; the dealer only, shuffled by the method-injected `Shuffler`),
`AddBot` (`POST /api/games/{id}/players/{playerId}/bots` `{team, level}`; `BotSeated`, ready at once; only a person
seated at the table adds one, with the seat's token; a bot may not take the last free seat unless a human is seated:
`BotsNeedAHuman`), `ChangeBotLevel` (`POST /api/games/{id}/players/{playerId}/bot-level` `{seat, level}`; the lobby only, any
seated person, any bot, which keeps its seat and name: stored as `BotTookSeat`, ADR 0003), `PlayWithBots` (`POST /api/games/with-bots` `{name, level, team, learn?}`: a new game with the
person seated, a partner bot and two opponents, everyone ready, in one stream append, all or nothing; answers what
`JoinGame` does, seat token included; `learn: true` is LEARN TO PLAY's table: Easy bots, the learner on East-West, seat 1,
the first dealer), `PlaceBid` (`POST /api/games/{id}/players/{playerId}/bids` `{bid}`; a Hoss / Double Hoss winner goes
alone: `PlayingAlone` records the seat that sits out, `HossGame.ActiveSeats` follows it), `SelectTrump`
(`POST /api/games/{id}/players/{playerId}/trump` `{suit}`; the bid winner, who then leads the first trick),
`PlayCard` (`POST /api/games/{id}/players/{playerId}/cards` `{card}`; `CardPlayed`, then `TrickWon`, and
after the sixth trick (or as soon as the bidding team is set, `HandScore.IsOver`: a lone hand's first lost trick) `HandScored` (one `HandScore.For` with the winning bid) and either `GameWon` at 31
or the next deal), `Rematch` (`POST /api/games/{id}/players/{playerId}/rematch`; a seated player on a
finished game: the first press starts a new stream with the same four players in the same seats, back in
the lobby, and records `RematchStarted` on the old game (`RematchGameId`); later presses return the same
code), `LeaveGame` (`POST /api/games/{id}/players/{playerId}/leave`; a seated person in a game in play: `PlayerLeft`,
the seat keeps its id and cards and waits), `ReplaceWithBot` (`POST /api/games/{id}/players/{playerId}/replace-with-bot`
`{seat, level}`; any person still seated gives a waiting seat to a stand-in bot: `BotTookSeat`), `ReturnToSeat`
(`POST /api/games/{id}/players/{playerId}/return`; the player who left takes the seat back, bot or not:
`PlayerReturned`) — see [ADR 0004](docs/decisions/0004-leaving-a-game.md); a seat that waits makes no move
(`Domain/Seating`, `PlayerLeftTheGame`), so play pauses there, `SubmitFeedback` (`POST /api/feedback` `{message,
category?, page?, gameId?, stage?, theme?, viewport?, userAgent?}`; no seat token, no game, no aggregate: each
submission starts its own `feedback-{id}` stream with `FeedbackEvents.V2.FeedbackSubmittedV2` (V1 plus the sender's
random `VisitId`; V1 notes still fold); an empty or
over-1000-character message is a 400; the text is never logged), `FeedbackInbox` (`GET /api/feedback?page=&category=`;
the owner's inbox at `/feedback-inbox`: the `X-Hoss-Inbox-Key` header must match `Feedback:InboxKey` (constant time; off
when unset or under 32 characters), else a bare 404; reads the `FeedbackNote` Inline snapshot of each feedback stream,
newest first, 50 a page; docs/deploy.md), `GetFeatures` (`GET /api/features`: `{name: bool}` for every
`HossFeatures` flag, for the iOS app; no store call, no secrets), `Usage` (`POST /api/usage` `{visitId, event, flag?}`:
an allow-listed `UsageEvent` (LEARN TO PLAY steps, a flag seen on or off), no seat token, `UsageThrottle` 60 a minute per
visit and 1200 in all (429), else one `UsageLog` line, a customEvent; **never stored**; docs/telemetry.md#usage-events), `GetGame` (`GET /api/games/{id}?playerId=N` with the
seat's token — the viewer's own cards plus a card count per seat, the trick in progress, the last trick, tricks taken, trump, scores, winner; no `playerId`, no
cards; for everyone alike, `LastDeal`: the last *scored* hand as dealt plus its swap, never the discard or the hand in
play (`HossGame.LastDeal`, kept from scoring to the next deal); and in the lobby or once finished, `Series` (tonight's
series, read back along the stored `RematchStarted` links by `GetGame/RematchChain`: no event or table of its own); with
`&advice=true` (sent only in Guided mode or LEARN TO PLAY: `GameSession.WantsAdvice`) and the seat's token, on the
seat's own move, `Advice`: the Hard bot's move from the seat's `BotView` and an `AdviceReason` code the app words
(`GetGame/Advisor`, pure; `GetGame/AdviceCache`: once per game, version and seat, seeded by them, one at a time, a read
waits at most 250 ms and then takes Medium's; `AdviceCostShould` measures it nightly); never in the push or to a
spectator).

Play state lives on `HossGame`: `Trump`, `TrickLeader` + `TrickPlays` (rebuilt into the engine's `Trick`
as `CurrentTrick`) and `TricksTaken`. `HossGame.ActiveSeats` is the one place that says who plays.

## Slice anatomy

1. **Command** — a record in `src/Hoss.Shared/Features/<Slice>/` (with its HTTP body record, if separate). Body-carrying
   commands double as the HTTP body (`JoinGame`).
2. **Decider** — `public static IReadOnlyList<object> Decide(command, HossGame state)`. Pure: no Polecat,
   Wolverine, ASP.NET, clock or randomness. Randomness/ids are chosen at the endpoint and passed in.
3. **Endpoint** — a static `[WolverinePost]` method; `[WriteAggregate(FromMethod = nameof(StreamId))] HossGame`
   loads the stream (`StreamId(int gameId) => "hoss-{gameId}"`; a missing stream is a 404 for free).
   Returns `(Results<Ok<TResponse>, Rejected>, Events, GameChanged?)`, built by `Move.Answer(game, decided, respond)`:
   a broken rule becomes a `Rejected` (it logs the rule and answers the 400) with nothing saved or pushed; otherwise
   `respond(after, events)` builds the response from the folded game, no re-read. A route plus a body arrive as one
   `[AsParameters] Request` record in the endpoint, whose `Command` builds the slice's command. Turn timing isn't the
   endpoint's job: `TurnTimes` runs after the commit on every endpoint that writes to a game. An endpoint that starts a
   stream (`PolecatOps.StartStream<HossGame>`) returns its own tuple and uses `Rejected.From`.
4. **Response** — a record of primitives/enums in the slice's `src/Hoss.Shared` folder (the UI reads it too).
5. **Tests** — decider tests first (`tests/Hoss.Tests/Features/<Slice>/`), then one Alba test per slice
   (happy path + one representative 400) in `tests/Hoss.WebTests/Slices/`.
6. **Regenerate codegen** (see Commands) and commit `src/Hoss.Web/Internal/Generated`.

A slice may use `Domain/` and the shared files directly in `Features/` (`Move`, `Rejected`, `GameChanged`), never another slice.
Cross-slice needs go in `Domain/`. **The one exception is `Features/Bots`**, which plays bot moves through the
other slices' deciders so bots obey exactly the human rules ([ADR 0003](docs/decisions/0003-bots.md)), and
`Features/PlayWithBots`, which builds its table through CreateGame's, JoinGame's, AddBot's and ReadyUp's deciders for
the same reason ([ADR 0010](docs/decisions/0010-server-sends-results.md)).

### Bots ([ADR 0003](docs/decisions/0003-bots.md))
A bot is a seat with `SeatedPlayer.Bot` set (`PlayerView.Bot` in the API). After every `GameChanged`,
`BotDriverHandler` checks `BotTurn.Due(game)`, waits a random 1.1–1.5 s (uniform between `Bots:MoveDelayMin` and
`Bots:MoveDelayMax`, drawn by the injected `BotPace`; the older `Bots:MoveDelay` still sets a fixed delay;
`Bots:DealDelay`, default 15 s, before dealing after a scored hand: the last trick's collect and the summary's cool-down;
`Bots:FirstBidDelay`, default 2.6 s, more before a hand's first bid, and `Bots:RevealDelay`, 1 s, more again on a first
hand a bot dealt: the page holds the bidding until the deal has landed and rested, `StageTiming.DealSettled`, #352) on its own `bots` queue, and sends `BotTurn`. Wolverine's
scheduled delivery is not used: from a transactional handler it waits for the inbox poll (up to 10 s).
A person asked to answer a Hoss has `Hoss:HossAnswerSeconds` (default 3, 0 = no limit; `Features/PlaceBid/HossAnswerTime`, read
live, docs/hoss-answer-time.md). The Hoss's event keeps it (`BidPlaced.AnswerSeconds`), and the bar (`GameResponse.AnswerSeconds`),
the bots' pace and the server's wait (that and 0.5 s, from the Hoss's own time in the stream) all read it from there: then `BotTurn.TimeUp`'s turn passes for them (`PlaceBidDecider.TimeUp`).
`BotTurnHandler` drops a turn the stream moved past and runs the move through the slice decider
(`BotMoves`). On start, `BotRecovery` (hosted service) sends the due `BotTurn` of every game in play again, so a
stop or a crash never leaves a bot table waiting; the version check makes a repeat harmless. On a host that keeps running,
`LostGameMessages` does it for a message whose tries ran out: it reads that game until the database answers (2 s, doubling to 30 s), then
sends its `GameChanged` again; nothing runs while nothing is lost. Strategies are pure (`BotBrain.Decide(BotView, BotLevel, Random)`), see only their own
cards, and choose among `BotView.LegalBids`/`LegalPlays`. `BotSimulationShould` plays hundreds of seeded
four-bot games through the deciders: every one must finish, no move rejected. **Hard** (`HardBot`) looks ahead: for each
bid, trump, exchange and card it guesses the hidden cards many times (counts, cards played, shown voids; for bidding and
trump, deals that fit the bids made, `Auction`) and plays the
hand out, then takes the choice that scored best; `BotStrengthShould` (seeded matches through `BotMatch`, each seed from
both sides; nightly, `Category=BotStrength`) holds Medium over Easy and Hard over Medium, and Hard's set rate against Medium under 18%, and `HOSS_BOT_MATCH_SEEDS=1000` re-measures. The server takes
`Hard` whenever asked; the UI offers it only with `ShowHard` on `BotLevelSheet` and `ReplaceSeat`, which the landing page, the lobby and
the table set from the `HardBot` feature flag (off by default). Because Wolverine 7 gives
each `GameChanged` handler its own envelope, slice tests assert the cascade with `tracked.SingleGameChanged()`.
The landing page offers two tiles ([`docs/ux-research.md`](docs/ux-research.md), ways in): **PLAY WITH BOTS** asks the
level in `Components/BotLevelSheet` (EASY / MEDIUM, and HARD with `ShowHard`; the last level highlighted and tagged LAST TIME through
`BotLevelMemory`, MEDIUM the first time), then runs one `GameSession.PlayWithBotsAsync(level)`: one call,
`POST /api/games/with-bots` (the server creates the game, seats the person on North-South, adds a partner bot and two
East-West bots and readies up, all or nothing), and opens the table; the opposing bot on seat 1 deals. **PLAY WITH FRIENDS** is `GameSession.PlayWithFriendsAsync` (create,
then join the host on North-South) and opens the lobby, whose INVITE / COPY LINK (`Components/InviteLinks`) share
`/games/{id}`. Mixed tables use the lobby's + ADD BOT (one per team, seated players only; the same level sheet); a tap on a seated bot asks its level again there (`Now`). The E2E host runs bots
with short delays (`HossAppFixture`).

### Realtime (SignalR through the outbox)
A slice never touches the hub: it **returns** `GameChanged`, Wolverine publishes it through the Polecat
outbox after the commit, and `Realtime/GameChangedHandler` reloads the snapshot and pushes
`GameView.For(game, viewer: null)` — the public view, card counts only — to group `game-{id}` as
`"GameChanged"`. Clients call the hub's `JoinGame(gameId)` and re-read their own cards with
`GET /api/games/{id}?playerId=N`. **`GameView` is the only way `HossGame` leaves the server**; never push
or return `HossGame.Hands` directly. Every view carries `Version` (the stream version): `GameSession` drops a re-read older
than the view it shows, since replies can finish out of order, and a re-read of a game it has left (the old game
answering after the page moved to its rematch). Wolverine runs a game's pushes in parallel, so they can arrive out of
order; the page re-reads, and the SignalR client hands one connection's pushes over one at a
time (`OrderingShould`, #94). **Applying the push (#405, [ADR 0011](docs/decisions/0011-apply-the-push.md), flag
`PushPayload`, off by default):** `GameHubClient.GameChanged` hands the handler the pushed view (null on a reconnect's
catch-up) and `GameSession.OnPushAsync` answers it: with `ApplyPushes` off (the lobby page; the table page sets it from the
flag) it re-reads; on, it shows the pushed public view with the seat's own `Hand` and `ReceivedCard` kept when nothing
private can have changed (no trick just led that the seat has yet to play to, whose `NextPlays` only its read has; newer `Version`, same hand, the seat's card count and `PartnerAsk` unchanged, not its turn, not
the lobby, not the lone player or partner before a lone hand's first trick, no read error showing), skips a push no newer
than the view, and otherwise re-reads (`PushPayloadShould`; `PushedView` holds the rules and makes the seat's view, `PushedViewShould`). So the push carries every public field the read has
(`GameChangedShould`: push equals read; the finished game's `Series` included, a lobby push none). A command that gets **409** (it raced another
command; nothing was written) is re-read and sent again by `GameSession.SendAsync`, after a short random pause, up to five more times within about 2 s (#95; `ConflictRetryShould`); a new command goes through it. **Delivery (#91):** the local queues
(push, bot driver, `BotTurn`) are **durable** (`UseDurableLocalQueues`: envelopes in Wolverine's tables in the `hoss` schema,
stored in the command's transaction), so a stop between commit and push loses nothing; the next host handles them
(up to about 45 s after a restart, 60 to 90 s after a crash). The messages of a save that landed but looked failed are queued by nobody;
Wolverine hands them out again after `InboxStaleTime` (30 s here, `CritterStack`; ADR 0003). `GameMessageRetries` retries those chains (2 at once, then 0.1 s /
0.5 s / 2 s), requeues a cancelled run (a shutdown, or 60 s on a database that hangs) twice; whichever way the tries run out,
`GivenUpGameMessages` (Wolverine's dead-letter interceptor) logs one Error (`MessageType`, `GameId`) and tells `LostGameMessages`. A
`BotTurn` that lost its race (`ConcurrencyException`) is discarded on every attempt, a retry's too (#402: Wolverine's
`Discard()` covers the first attempt only; `BotTurnHandler.Configure`).
Safe because each handler reloads what is stored (a repeated push carries the current table, a stale `BotTurn` is
dropped). `GameChangedDeliveryShould` holds the experiments.
**Quick reactions** (flag `QuickReactions`): the one thing a client *says* on the hub is `GameHub.React(gameId, playerId,
seatToken, reaction)`: a fixed id of `QuickReactions.All`, the seat's token checked as `SeatGuard` does, one per seat per
3 s (`ReactionThrottle`, in memory), relayed to the group as `Reacted` (`ReactionSent`, with `BotReplies`' rare bot
answer); never stored, never logged. New ids go after the others (build 112 shows an unknown id as nothing; the bots'
answers are seeded by an id's place); the four classic ones (#370) are English-only (`QuickReactionWords.EnglishOnly`): a Spanish
fan leaves them out, and one said shows as said. `TableReactions.Quick` shows it; "Your turn!" pokes the waiting player's
`IdleReminder` once per move. The badge that opens the fan (`StatusLine`) looks pressable: raised, a drawn speech tail, a
44 px tap reaching past the chip; early in the first game on a device the fan peeks once by itself at a calm moment
(`Table/ReactionHint`: a trick collected, the table waiting on another seat; `Game.razor` adds no summary, shout, motion
or open sheet; `Table/FanPeek` decides when it waits, shows and tucks back, clock-free), a still glow under reduced motion, remembered in localStorage `hoss-reaction-hint` (`ReactionHintMemory`).
Bot faces and lines (flag `BotVoices`) are UI only (`Table/BotVoices`).
**Lesson hold** (LEARN TO PLAY): the other thing a client says on the hub is `GameHub.HoldForLesson(gameId, playerId,
seatToken, hold)` (`Hoss.Shared/Features/Lessons/LessonHold`): the learner's page keeps the bots waiting while the coach
shows something on the felt, and lets go on NEXT, GOT IT or SKIP. Only the one person at a table of bots, with the seat's
token (`LessonHolds.Check`); in memory (`Features/Bots/LessonHolds`), at most 60 s (`LessonHold.Longest`), never stored or
logged. `BotDriverHandler` waits on it after the thinking time, so the held turn is sent when the hold ends (the version
check still drops it if the table moved); a restart forgets every hold (`LessonHoldShould`).
**Being away is leaving** ([docs/away.md](docs/away.md)): `Components/PagePresence` (table and lobby, a seated player only) + `wwwroot/hoss-presence.js`
tell `GameHub.PageShown(gameId, playerId, seatToken, shown)` whether the page is on screen, `GameHubClient` says it again on every new connection, and
a connection that ends is a page gone. After `Hoss:AwaySeconds` (default 10, 0 = off) without a page on screen, `AwayLeaver` leaves for the player
through `LeaveGameDecider`, by hand through `IPolecatOutbox`: a Wolverine message of its own would be one the previous version can't handle in a deploy.
Back on screen, a seat left that way is its player's again with no tap (`ComeBackAsync`), unless a bot has it; one left by the button is not.
`Components/ScreenAwake` + `wwwroot/hoss-awake.js` keep the screen on for a seated player's game in play (10 minutes from the last touch): the browser's wake
lock on the web, `ScreenLock` → `DeviceDisplay.KeepScreenOn` in the app.
A lobby seat is never left (counted again from the game's start); a stopping host counts nothing; a client that never calls `PageShown` (iPhone 1.0 and
1.0.1, the chaos players) is never counted. The E2E host has it off (`HossAppFixture.WithAwaySeconds`); `AppFixture.AwayClock` drives it in the integration tests.
A dropped connection never escapes `GameSession` (#97): a command with no answer shows `AnswerLost` and the re-read shows
whether it was applied; a read that can't get through keeps the table and shows `Unreachable` until one does.
`GameHubClient` never gives up a connection while the page is open (its own loop, not SignalR's automatic reconnect: every 2 s
for a minute, then every 30 s, and at once when the page is back on screen or the device online; a first connect that fails too) and after
every reconnect rejoins `game-{id}` (retrying a failed join) and re-reads. Pushes are per instance (no backplane):
`maxReplicas: 1` is what keeps every player of a game on one hub ([ADR 0006](docs/decisions/0006-one-app-copy.md):
one app copy, no backplane; `ConnectionsShould` proves what a second instance misses until the player's next read). In a deploy that lasted
some 40 s, so a table that waits for a bot (or for the time to answer a Hoss) re-reads by itself (`Table/BotWatch`, clock-free: 7 s, 18 s for the next
hand's deal; never while a person is to bid, name trump, swap or play; `SlowBotShould`). Keep both waits above the bots' own pace (`BotPatienceShould`), and
never have the page close its live connection to catch up: the old server would take that for the player leaving (docs/away.md). Tests: `tracked.Executed.SingleMessage<GameChanged>()` per slice;
the push itself is asserted against `Harness/RecordingHubContext` (no SignalR client package).

### Domain rules of thumb
- **Validation-as-events:** a rule violation is a record implementing `IHossError`, returned (never
  thrown, never appended). `HossGame` has no `Apply` for it, so it is inert on replay.
- **`HossGame`** is both aggregate and read model: Polecat Inline snapshot via `static Create(V1.GameCreated)`
  + `Apply(event)`; the pure `Fold(state, events)` runs the same methods for deciders/tests/responses.
  Adding state = property + `Apply` + a `Fold` case.
- **Event versioning:** never change a stored `V1` record; add a `V2` and fold both. **Gotcha:** Polecat's
  event alias is the snake_cased *type name* (`HossEvents.V1.GameCreated` is stored as `game_created`), so a
  `V2` record needs a distinct type name (e.g. `PlayerJoinedV2`) or it collides with V1.
  **And it reads an event back by its stored .NET name** (`Hoss.Domain.HossEvents+V1+GameCreated, Hoss`), not by the alias:
  rename or move an event class (or `HossEvents`, or its namespace) and the store leaves the old events out of the game,
  with no error. `HossGame`'s and `FeedbackNote`'s tables are named after the class too. `Replay/ReplayShould` fails on all of these.
  **A new event, or a stored name that has to change, takes two deploys** (first read it, then store it): the previous version
  still moves games while the new one starts ([`docs/deploy-overlap.md`](docs/deploy-overlap.md)).
- Suits are compared by **effective suit** (`Trumps.EffectiveSuit`): the left bar is trump.
- Value types (`GameId`, `PlayerId`, `Seat`) serialize as bare numbers, enums as names, `Card` as `"JS"`.

## Polecat + Wolverine 7 gotchas (from the spike)

1. **`WolverineFx.RuntimeCompilation` is required** for Dynamic codegen (Development, tests); Wolverine 7
   core has no Roslyn. It is referenced by `Hoss.Web`.
2. **Production defaults to `TypeLoadMode.Static` + `AssertAllPreGeneratedTypesExist`.** The generated code
   is committed in `src/Hoss.Web/Internal/Generated`; `Program.cs` points `ApplicationAssembly` at the host
   and keeps Development `Dynamic`. Forgetting `codegen write` after changing an endpoint breaks
   Production startup (and CI's drift check).
3. **`ApplyAllDatabaseChangesOnStartup()` is required:** Polecat does not create `pc_streams`/`pc_events`
   lazily on `FetchForWriting` (unlike Marten). Polecat creates schemas/tables but **not the database**.
4. **SQL Server 2025** (native `json` type). On 2022 you'd need `opts.UseNativeJsonType = false`.
5. **Concurrency → 409:** Wolverine.HTTP 7 maps `ConcurrencyException`/stream collisions to a 409
   ProblemDetails. Don't add a retry middleware that catches the exception — it never sees it.
6. Namespaces: `Polecat` (`IDocumentStore`, `IQuerySession`, `ConfigurePolecat`), `Wolverine.Polecat`
   (`[WriteAggregate]`, `Events`, `PolecatOps`, `IStartStream`); `IEvent<T>`, `StreamIdentity`,
   `SnapshotLifecycle` from `JasperFx.Events`.
7. Wolverine's envelope tables live in the same `hoss` schema as Polecat's `pc_*` tables.
8. **TrackedSession:** track arrange requests too (the `Api` helpers do), or a cascaded message from an
   untracked request can land in the next tracked session.
9. **Telemetry** ([`docs/telemetry.md`](docs/telemetry.md)): structured properties only, never a player's
   name, seat token, cards or feedback text. The rejected-command and milestone lines are pinned by
   `Hoss.WebTests/Telemetry/DomainLogShould` (log capture: `Harness/CapturedLogs`) — keep them green; a new milestone is a
   case in `GameMilestones.Log`. Each page load or app launch has a random **visit id** (`VisitClient.VisitId`, sent as
   `X-Hoss-Visit`; never derived from the player), carried on milestone and usage customEvents (`Hoss.<Name>`, by
   `HossLogProcessor`) and stored with feedback. Each browser or app install also has a random **device id**
   (localStorage `hoss-device`, `PlayerMemory.RecallDeviceAsync`, sent as `X-Hoss-Device` once `Layout/VisitKeeper` hands it to
   `VisitClient.UseDevice`), the telemetry's `user_Id`; never derived from the player, never stored with feedback. The `GameChanged` push carries the move's `traceparent`; the client
   re-reads under it. A saved query lives once in `docs/telemetry/*.kql`, shown in the doc and loaded by the Grafana
   dashboard.
10. `describe` dumps every config value — don't paste its output anywhere.
11. **Never `dotnet publish --no-restore` after a csproj-only restore (Dockerfile).** In .NET 10
    `_framework/blazor.web.js` comes from the `Microsoft.AspNetCore.App.Internal.Assets` package, which
    restore only adds when it can see the Razor sources. Without it the image serves blank pages while
    Development (and the tests) look fine. CI's `Container image` job checks the script is in the image.
12. **An unreadable JSON body is a 400, set by hand (#347):** Wolverine.HTTP 7.2 answers a malformed, empty or
    wrong-typed body (an enum name off the list, say) with `InvalidRequestBodyStatusCode`, 422 by default; `Program.cs`
    sets it back to 400, the status the released app shows a `detail` for. `UsageShould` pins it.
13. **Wolverine's count of its stored messages is off** (`DurabilityMetricsEnabled = false`): it needs `VIEW DATABASE STATE`,
    which the app's database user hasn't got, so it failed every 5 s ([`docs/telemetry.md`](docs/telemetry.md#waiting-messages)).
14. **Wolverine looks for stored messages less often than by default, and Live Metrics is off** (`QuietServer.StoredMessagesPoll`
    10 s, `StoppedServersPoll` 30 s; `Hoss:QuietServer` = false goes back, from the next start): Azure's idle rate needs under 1,000 bytes a second received
    ([`docs/telemetry.md`](docs/telemetry.md#a-quiet-server)). `ScheduledJobPollingTime` also paces the recovery of lost messages,
    so it can't be long.

## Testing layers

| Layer | Project | Owns |
|---|---|---|
| Unit / decider | `Hoss.Tests` | every game rule: deciders `(command, state) → events`, `Trumps`, `HossGame.Fold`, value types. Arrange state by folding events (`Lobby.Given(...)`). |
| Replay | `Hoss.Tests` (`Replay/`), `Hoss.WebTests` (`Replay/OldGamesShould`) | stored games stay readable: games written down by earlier versions ([`Replay/Samples`](tests/Hoss.Tests/Replay/Samples/README.md)), folded by today's code to the recorded state after every event, and played on from every saved snapshot. `SampleCoverageShould` fails when a stored event, field or enum name is in no sample: record today's games in the same PR (one command, in that README). Never edit a sample. |
| JS unit | `tests/Hoss.JsTests` (`node --test`, plain Node: no package, no browser) | the logic of `src/Hoss.Ui/wwwroot`'s scripts: the music's unlock, recovery and playlists, the feedback scheduler, patterns and host relay, the idle reminder's timings, the snow's tilt and the blizzard. A fake page and clock (`browser.mjs`: timers, frames, Web Audio, vibrate, visibility) that only moves when the test moves it; `fresh.mjs` imports a new copy of a script per test. Run: `node --test tests/Hoss.JsTests/*.test.mjs` (a glob: Node 22 refuses the folder). In Build & test, `prepush.sh` and `coverage.sh`. |
| Integration | `Hoss.WebTests` | the wire: routing, status codes, ProblemDetails, Polecat round-trip, snapshot, outbox (`TrackAsync`). One happy + one representative error per slice — don't re-prove rules here. |
| Component | `Hoss.UiTests` | what a page renders for a given API reply and which calls its buttons make (bUnit, scripted `FakeApi`, `FakeHub`). No game rules. |
| E2E | `Hoss.E2eTests` | one real-browser smoke path on the real host + SQL Server; screenshots at 390×844, 1280×800, 1920×1080 into `test-results/screenshots`, failing if a screen scrolls. |
| Chaos | `Hoss.WebTests` (`Chaos/`, `Harness/Chaos/`; `--filter Category=Chaos`) | fault experiments on the real host: seams inject a fault, release it in `finally`, then `SteadyState` checks convergence, no stuck table, the ledger, fold equals snapshot, no 5xx, monotonic views and no dead letters. Runs in CI's three parallel `chaos` shard jobs, not in Build & test. |
| Deploy overlap | `Hoss.WebTests` (`Chaos/DeployOverlapShould`; `Category=Chaos`, shard 2) | a deploy's seconds with two versions on one database: the version the PR replaces (`HEAD^1`, built by `tests/scripts/previous-server.sh`, its own process) and the PR's own play the same table, and either stops while a bot waits on it (the other way round is a rollback). Fails when a stored event, saved field, enum name or queued message changes so that one version can't go on with what the other stored; what to do then (two deploys, or the owner accepts it): [`docs/deploy-overlap.md`](docs/deploy-overlap.md). Skipped without `HOSS_PREVIOUS_SERVER`. Adds about 70 s to that shard (17 s of it the build, cached by its commit for the PR's next runs). |
| Chaos explore | `Hoss.WebTests` (`Chaos/ExploreShould`; `Category=ChaosExplore`) | the seeded exploratory run (#98): per seed a table (0-4 people, the rest Easy/Medium bots), seeded people (legal moves plus illegal, double and late taps, leaving, a return or a stand-in bot) and a seeded fault schedule from the chaos seams, played to the game's end or K hands; the steady state is checked after every fault clears and at the end, plus exactly-once (every accepted command appears once in the stream). Never per PR: it skips itself without `CHAOS_SEED`, CI filters `Category!=ChaosExplore`, and `.github/workflows/chaos-nightly.yml` runs it (nightly cron, or dispatch with `seeds`, `start`, `shards`): a plan job splits the seeds into contiguous ranges over up to 20 parallel runners, each with its own SQL Server, uploading its TRX and every seed's outcome or failure dump, and a summary job (`.github/scripts/chaos-summary.sh`, tested by `tests/scripts/chaos-summary.test.sh`) tables the seeds run, passed and failed, with each failing seed's invariant and repro, and fails the run when a seed failed or a planned seed left no outcome (the shards stay `continue-on-error`, so every shard still uploads). Repro: `CHAOS_SEED=<n> dotnet test tests/Hoss.WebTests --filter Category=ChaosExplore` (`CHAOS_COUNT=<m>` runs m seeds in a row, `CHAOS_RESULTS=<dir>` writes one `seed-<n>.txt` each). A finding is filed as its own issue (the summary job's last step does it, from the nightly and main only: `ci-issues.sh chaos`, one open issue per failing seed, "Chaos: seed <n> broke an invariant", label `chaos`, with its invariant and repro, a comment per run it failed in; `issues: write` on that job alone) and promoted into `Chaos/` as a deterministic experiment, skipped until fixed. |
| Motion capture | `Hoss.E2eTests` (`DealPacingShould`, `MotionCapture`; `Category=E2E`, shard 5) | the deal and the first bids timed on a phone (#413, from #352): one Easy bot table at 390×844, wood, neon and wood with reduced motion. The page records (`window.hossPacing`: animation events and a `MutationObserver`, never a sleep) when the player's six dealt cards have landed, when the bidding opens (`bid-cards` or `bid-pad` first drawn), the first bot bid and the bid pad; it fails if any of them comes before the hand has landed (it fails on #352's code before its fix, 8574dfbbe). `MotionCapture` records every painted frame with its time (DevTools `Page.startScreencast`) and writes `test-results/motion/deal-pacing/<variant>/` (`strip.png`, `frames/+NNNN.jpg`, `timing.md`) and `test-results/motion/deal-pacing.md`, the table of every variant; the E2E job puts that table on its summary (Motion timings) and uploads the rest in `e2e-results-*`. |
| Store screenshots | `Hoss.E2eTests` (`StoreScreenshotsShould`; `Category=StoreScreenshots`) | the App Store frames ([`store/README.md`](store/README.md)): six screens at iPhone 6.9" and iPad 13" (device pixels), both themes, English and Spanish, out of season, every flag on, into `test-results/store/<locale>/<device>/`. By hand only: it does nothing without `HOSS_STORE_SHOTS=1`, no E2E shard lists it (the shards filter `Category=E2E`, and `test-shards.sh` counts only that category), and `.github/workflows/store-screenshots.yml` (dispatch) runs it and uploads the PNGs. The listing text beside it is checked by `tests/scripts/store-listing.test.sh` (Build & test). |
| Bot strength | `Hoss.Tests` (`Features/Bots/BotStrengthShould`; `Category=BotStrength`) | the bots' strength bars over seeded matches (`BotMatch`: each seed from both sides; Medium and Hard over Easy above 90%, Hard over Medium above 80%, equal levels splitting the seats 40-60%, Hard set on under 18% of the bids it wins against Medium) and 100-game tables mixing Hard with the other levels (every game finishes, Hard goes alone too). A minute of Hard games (far longer under coverage), so never per PR: CI's unit step, `prepush.sh` and `coverage.sh` filter `Category!=BotStrength`, and `.github/workflows/bot-strength-nightly.yml` runs it (nightly cron or dispatch with `seeds`; a missed bar fails the run, the win rates go to the job summary). PRs keep a quick Hard check in `BotSimulationShould` (a few mixed tables, no rejected move; Hard wins most of six games against Medium and is set on under a quarter of its bids there). Locally: `dotnet test tests/Hoss.Tests --filter Category=BotStrength` (`HOSS_BOT_MATCH_SEEDS=1000` measures 2000 games a match). |
| Bot replay | `Hoss.Tests` (`Features/Bots/BotReplayShould`) | the bots play the same: seeded games of every level, move for move against the recordings in [`Features/Bots/Recorded`](tests/Hoss.Tests/Features/Bots/Recorded/README.md). A bot refactor leaves the recordings alone. A change meant to alter a bot's play (or the rules, the shuffle or a turn's dice) records the games again in the same PR (one command, in that README) and runs the bot strength tests. |
| Load | `tools/Hoss.Load` (a console, in `Hoss.sln`; its pure parts tested in `Hoss.Tests/Load`) | how much play a deployed copy holds (#99): NBomber virtual tables of the real `GameSession` + `GameHubClient` (4 people, or 1 person + 3 bots) against a short-lived **staging** copy of prod, never prod (`TargetGuard`: exit 2); scenarios S1 steady, S2 ramp to break, S6 bot-heavy; NBomber's reports plus `summary.json` (per route and step p50/p95/p99, push to re-read, hub connect, bot lateness) and `games.txt`. Never a `dotnet test`; run by `load-test.yml`. [`docs/load-testing.md`](docs/load-testing.md) (NBomber is free for personal use only). |

**Chaos harness** (#90; `tests/Hoss.WebTests/Harness/Chaos`, registered only by `ChaosAppFixture`, which `ChaosIsolationShould`
keeps out of production). One SQL Server container for the `ChaosCollection`; the real hub (not `RecordingHubContext`);
bots move at once unless `BotsThink(delay)`. `RestartAsync` (graceful), `KillAsync` (Wolverine `StopMode.Quick`: no drain,
nothing released; the closest in-process crash) and `StartSecondInstanceAsync` (same database, no backplane). Seams, all
keyed by game: `Pushes` (`ChaosHubContext`: hold, duplicate or fail the push), `Notifications` (hold `GameChanged` on the
push or bot-driver chain before it reads the snapshot), `Bots` (hold or fail a `BotTurn`), `Commits` (Polecat listener:
hold the commit, fail it with a database error or a `ConcurrencyException`, or let it land and lose its answer), `Loads` (fail a handler's read of the game:
a session logger on the handler's own session, since Wolverine never takes handler sessions from the container; `FailRead`
fails one viewer's `GET /api/games/{id}`), `Joins` (a hub filter: fail `JoinGame`), `Outage` (the app unreachable through
the players' ingress; a player pinned to a host is not cut off) and, per player, `ClientHttpFaults` (hold or lose a
response after the server answered). The database itself (#96): `PauseDatabaseAsync` (`docker pause` on the SQL Server
container, an auto-paused database as the app sees it) and `ScaleToZeroAsync` + `StartFromZero` (requests wait for the
new host, as the platform holds them); the chaos host uses production's connection settings (Connect Timeout=90, no
pool blocking period). A `ChaosPlayer` is one circuit: the real
`GameSession`, `GameHubClient` (its test hooks: `ConfigureConnection` points SignalR at the in-memory server, `RetryDelay`
makes it reconnect at once) and
`SeatMemory`, on an exclusive scheduler standing in for the renderer; it reaches the current host through `ChaosIngress`,
so it carries on across a restart. Waits are on events (`ChaosHold.Reached`, a player's change, a push attempt) or
Wolverine tracking, never sleeps. `ChaosTable` stages a game at an exact moment (its events appended to the store, as `Seeded` does) so a race can be set up on a known card or seat change; `SeatRacesShould` (#93) races bot moves, seat changes, the end of a hand, rematch presses and the last seat that way, in both orders. `CapturedLogs.WaitForAsync` waits for a line written after a tracked action ended. `Deals` (`ChaosDeals`) is the hosts' shuffle: the tests' seeded stream by default, or, keyed by a run's seed (`KeyBy`), the same deck for every shuffle until a deal commits, so a raced or retried deal never changes the game. A bot turn on its way when the host restarts is sent again by the new host's `BotRecovery` (#92, fixed by #104; `ConnectionsShould.Follow_a_bot_that_was_due_when_the_host_restarted`).

**UI conventions** (from HotDice): game screens never scroll at those three viewports; scoped `.razor.css`
reaches MudBlazor children only through `::deep` from an element the component renders itself; select
elements in tests by `data-testid`. **No hard-coded colours, fonts, radii or shadows** outside
`src/Hoss.Ui/Theme`: use MudBlazor colours or `var(--hoss-*)` (a test enforces it). Themes: `wood`
("Wooden table", default) and `neon` ([ADR 0002](docs/decisions/0002-ui-themes.md)); a new look is a token
change, and every theme is contrast-tested. Don't use bare `.black`/`.red`/… class names in CSS: MudBlazor
defines them globally (a test guards it). Display-face sizes are written
`max(var(--hoss-display-min), calc(Npx * var(--hoss-display-scale)))` so a pixel face never drops below 14px
(`TypographyShould` checks every CSS file); suit glyphs inside a display-face label go through `SuitText` (body
face). Chrome that should grow on a large desktop (1920×1080) takes `zoom: var(--hoss-zoom)`. The screens around the table
(landing page column, lobby, hand summary card, game won) take `zoom: var(--hoss-screen-zoom)` instead: `HossTheme.TabletZoom`
on a tablet held upright, 1 everywhere else; a zoom scales `dvh` too, so the landing page's heights go through
`--landing-vh` (1dvh / the zoom), and decorations laid against a zoomed page (the wise men over its foot, a snow cap's lift)
follow the token. **Seasons:** `Theme/HossSeason.cs` —
`SeasonCalendar` (singleton, the injected `TimeProvider`'s local date: Christmas Dec 1 to Jan 6; `Forced` is the hook
the tests and the E2E fixture's `InSeason` use; the E2E host defaults to no season, `HOSS_E2E_SEASON` changes it) and
each theme's `ChristmasPalette` (`--hoss-xmas-*`, laid over the theme by `HossThemeProvider` only in season, plus the
snowy card back). The provider cascades a `SeasonLook` (null out of season, `Folk` on wood, `Arcade` on neon) to the
few decorations: the logo's snow and holly / lights, `Components/Season/Snowfall` (landing and lobby, behind the page
at z-index -1, in three depths, far/mid/near, that `wwwroot/hoss-snow.js` shifts with the phone's tilt: the pointer on a
desktop, a slow drift without either, nothing with reduced motion; a shake (the phone's `devicemotion`: jolts or twists back and
forth; owner's decision: on a phone the tilt only leans the snow, it never starts the blizzard) or quick mouse sweeps blow up a blizzard,
`wwwroot/hoss-blizzard.js` (pure: when and how strong; `tests/Hoss.JsTests/blizzard.test.mjs` plays made-up iPhone readings through it,
`tests/Hoss.JsTests/BlizzardTraces.js`, shakes that must start it within 2 s and everyday handling that must not, and the E2E `BlizzardShould` shakes the real landing page; the storm layer's fixed flakes show, the snow speeds up and slants); iOS Safari asks once, from a tap on the page's ground,
and the iOS app grants it and asks for the page as the snow starts, no tap, no prompt: `Platforms/iOS/MotionPermission`, installed after
MAUI's own UI delegate and keeping it, and `MotionAccess`; the tilt never leaves the device; text with no ground of its
own gets a soft patch of the page's, `--hoss-xmas-text-ground`), `SnowCap` (a drift lying on the landing
page's tiles and main buttons and the lobby's JOIN and I'M READY: over the top border and a few pixels past the edge,
lit mounds, a shaded underside, a crease under the lip (`--hoss-xmas-snow-deep`), a cast shadow or glow
(`--hoss-xmas-snow-cast`) and one tongue of the same drift sagging over a corner and down one side, its `Variant` picking
the drift and the side; a capped MudButton shows the overhang and drops its ripple; above the label; `--snow-cap-depth`
where a button has little room); every flake has volume (a highlight, `--hoss-xmas-snow-shine`, and
two soft shadows or a glow, `--hoss-xmas-snow-volume`), `SeasonSprig`
(the felt's top-left corner, the hand summary), the snowflakes by the game-won crown, and "Deck the Table" (owner's
pick): `Garland` along the felt's top edge and `FeltSnow` (nine flakes, first in the felt, so the trump mark and cards
paint over them), `SantaHat` in `SeatBadge`, the gift-wrapped `CardBack`, `TrickSparkle` round the card that took a
trick, `ChristmasRibbon` (MERRY CHRISTMAS over GAME OVER, a small still cross above it), `Nativity` (line art, the hand
summary's top-right) `WiseMen` (a faded procession behind the landing page, z-index -1, only over empty ground, in two passes taken in turn: just below the logo (`wwwroot/hoss-wise-men.js` measures the logo element and sets the upper lane, `data-passes`, 1 where there is no gap under it), then lower down: above the fixed foot on a desktop, the strip under the foot on a phone, ending under its star, smaller where the column comes close; where it leaves no ground down there (the way back's strip at 1280×800, a phone with Records on) both passes walk high (`data-passes=high`; a phone's star and cross rise with them, `--wise-men-star-lift`, owner's choice), and with no ground anywhere (a short phone with a game to go back to) they stay out (`none`); `ChristmasShould` checks its band meets no text, link, tile or field: SVG parts from `SeasonArt.Caravan` walking by CSS transforms, four stepping legs a camel, out of step king to king; still under reduced motion, paused while `hoss-card-motion.js` marks the page `data-page-hidden`) and `SeasonCross` (small, still: under the wise
men's star on the landing page, and in the felt's top-right corner across from the sprig); in season
`Table/ChristmasWords` adds a few shouts ("Ho ho Hoss!", "Bah, humbug!") to the reactions. A decoration draws nothing
without the cascade; `ChristmasShould` (E2E) checks none covers anything a player taps or reads. The app icon follows the same season and flag (`Theme/SeasonIcons`): the page head's `Layout/IconLinks` (rendered statically by `App.razor`) links `icons/christmas/`, and the iOS app switches to its alternate icon `AppIconChristmas` (`Platforms/iOS/NativeAppIcon`, only when it differs). The owner's UX decisions are in [`docs/ux-research.md`](docs/ux-research.md).

**Game screens:** `Pages/Game.razor` composes the table from `TableView.For(game, playerId)` and switches on
`GameStage`. Every stage has its screen: bidding (bids are played like cards: `BidCards` lays each seat's latest bid
in that seat's trick spot, the same `data-place` spots as `TrickArea`, a pass dulled, the high bid crowned HIGH BID in
its team's colour with the shared `Crown` and the WINNING tag's `--hoss-ring-us/-them`, the seat to bid an empty
dashed spot; when bidding ends they are gathered to the winner like a taken trick (`data-collect-to`), and the winner
keeps a small "bid 4" on its badge, `TableView.BidSlots`/`BidsGatherTo`/`WinningBidTag`; `BidBoard` keeps the bid order),
`BidPad` of the legal bids for the player whose turn it is; legality from `Domain/BidRules`), trump selection
(`Components/TrumpChoice`: the bid winner picks a suit on the felt and confirms with the main button; others
see who is naming trump), the Hoss swap (Exchanging: `SwapPanel` on the felt, the ask is the best trump unless
"Ask for something else" picks another (rule 8), the hand picks the card to give up or to give, one main button sends it), trick play, the hand summary (a modal over the table after each
scored hand, open until NEXT HAND, which deals for the dealer and reads CONTINUE for the others; for its first 5 s a bar runs down
under the button and the dealer's NEXT HAND waits for it (`HandSummaryModal.CoolDown`), or until the next hand is
dealt: then it fades out on every screen, so the deal plays in the clear, and one the deal overtakes never opens) and the game-won screen (in place of the table at
`Finished`, with the hand-by-hand table from `HossGame.History`: the six most recent hands after one row for
the earlier ones; PLAY AGAIN starts the rematch, JOIN REMATCH once someone has, both go to the new lobby; HOME
goes to `/`). From 1024px wide, held sideways, the table is a desktop layout (CSS grid in
`Game.razor.css`): the felt in the middle, the other seats around it with their card backs (`CardBacks`, by
count from `GameView`), the trick spread over the felt with each card by its player's seat (`TrickArea
Fill`; each slot's `data-place` is its side seen from the viewer), and a side panel (`TableInfo`) keeping the
game info in view. Below 1024px, or upright, the phone is a table too (a grid with the seats laid over the felt's cell): your
partner's badge straddles the felt's top edge, the opponents sit on its left and right edges (stepping down the sides
while trump is named and during the swap, which need the width), your "bid 4" sits on the bottom edge, and the trick
spreads between them (`--trick-inset`). The felt's edges carry thin team strips (`--hoss-felt-edge-us` top and bottom,
`--hoss-felt-edge-them` on the sides). A tablet held upright (`HossTheme.TabletUpright`, iPad mini to iPad Pro 13)
gets that phone table scaled up (cards from the width, `--hoss-zoom` 1.3), and the phone's landing page, lobby, hand summary and
game won scaled up the same way (`--hoss-screen-zoom`; the game won keeps the phone's column there). A phone held sideways (short landscape touch
screen) gets `Layout/RotateHint`, a full-screen "TURN YOUR PHONE UPRIGHT" card, pure CSS over the live page (the iOS app
never turns on an iPhone: its Info.plist is portrait only there, all four orientations on iPad; `Shell/IosInfoPlistShould`); landing and
lobby have height steps so they fit a 375×553 phone (`DevicesShould` covers all of this).
**Choosing before your turn** (owner, docs/ux-research.md): once a trick is led the server tells each seat still to play
which cards will follow (`GameResponse.NextPlays`, the seat's own read only); `TableView.MayChooseEarly`/`Choosable` gray out
the rest and let the hand (`Hand Early`) choose or let go of a card, on this page only. Nothing plays by itself: `Table/CardChoice`
keeps the choice for the turn, drops it for good when the lead rules it out or the hand ends (`Follow`), and
answers a tap on it in the turn's first 500 ms with "Tap again" (`TurnSettles`): neither a play nor a choice undone (`EarlyPickShould`, UI and E2E).
**Arranging your cards** (owner, docs/ux-research.md): a card dragged with mouse or finger goes where it is dropped, in every
stage that shows the hand; RESET (`StatusLine Arranged`, over the hand's right end) brings back the automatic order. View
only: `Game.razor` holds the order of one hand (`_order`; both `Hand`s draw it), never sent, never stored. The rules are pure in
`Table/HandOrder` (`Arrange`, `Move`, `IsAutomatic`); `wwwroot/hoss-hand-drag.js` drags: `translate` only (the cards' states use
`transform`), names the cards rather than holding elements (Blazor draws them anew as your turn comes), swallows the click
of any press that moved, waits only for a card's entrance (never the coach's endless glow), puts its offsets back when the page rewrites a card's
`style` (a dealt card loses its `--motion-i` as the bidding ends), and calls `Hand.Arrange` once the
card has landed; an answer lost with the connection is waited for 2 s, then the cards slide back. The hand's cards are keyed, and an element that moves in
the page plays its CSS animation again, so a hand that was moved is never `dealt` again (`HandDealMotion`). While a hand has
`data-dragging`, `hoss-card-motion.js` leaves it alone; both slide cards through its `hossMotion.slideHand`. Without a pointer:
`Components/HandPlaces`, a button and a slider a card, out of sight until the keyboard's focus is on them
(`ArrangeCardsShould`, UI and E2E; `hand-drag.test.mjs`).
**Turn cues:** `StatusLine`, right above the hand, is the one place to look:
on your move (`TableView.IsMyMove`) a filled banner says exactly what to do (`YOUR BID`, `NAME TRUMP`, `PICK A CARD
TO PLAY`, `PICK A CARD TO GIVE UP`, `GIVE A CARD TO ANA`, `DEAL` / `NEXT HAND`), otherwise "Waiting for Dee to bid"
(that seat's badge carries the turn ring); a smaller second line (`StatusText.Detail`) names who is winning the trick
(`WinningSeat`, from `Trumps.WinningPlay`; the card is crowned WINNING in its team's colour) or what the move needs.
Only the control for the move looks active (the hand's accent bar, a filled main button; a disabled one is an
outline). **Sound and vibration** ([`docs/sound-and-haptics.md`](docs/sound-and-haptics.md)): `Table/TableCues` reads each change
like the motion does (one moment per change, nothing on first look, so a catch-up never bursts), `Table/NextCue` holds it
until `Game.razor` has drawn the change, and `CuePlayer` sends it to `wwwroot/hoss-feedback.js`, which synthesizes every sound with Web Audio (no audio files) and
vibrates: a light tap per card landing (your dealt cards, every card played, on the motion's own timings), your move,
win, loss; one success and one fail sound for the shouts (`TableCues.OutcomeOf`). The **feedback ladder** (`Table/Impact`:
trick, Hoss, hand, big, game, from your team's side) picks a pattern per rung (wins rise, losses fall) and, for big hands
and the game, the same motif a note further; the **idle reminder** (`Components/IdleReminder` + `wwwroot/hoss-reminder.js`)
ticks and breathes the status banner 15/30/60 s into your move's wait, each tick firmer than the last (`IdleReminder.PatternOf`: `nudge`, `nudgeagain`, `nudgelast`), never with a sound. A big win plays one of six **celebrations** on the felt before the summary opens (`Table/Celebrations`, `Components/Celebration`, `wwwroot/hoss-celebrate.js`; a tap skips it), the game won one of three on the won screen; they follow Reactions. Sound and Vibration are on by default; on iOS (Safari 17+ and the app) the audio session is ambient, so the silent switch
mutes the sounds and silent mode is vibration only.
In the iOS app (no `navigator.vibrate` in WKWebView) the same scheduler hands each due pattern to the host's relay
instead: `AddHossUi(..., haptic)` → `Haptics`, `Layout/HostHaptics` registers itself with the module (`useHost`), and the
shell's `NativeHaptics` plays UIKit impacts/notifications and logs `haptic: <pattern>` at Debug.
Guided mode tags the legal cards that would beat your partner's winning card PARTNER HAS IT (`BeatsPartner`, from the
server's `Advice`); with the `BidHint` flag on it also puts a small chip by YOUR BID, "≈ 3 tricks if ♠ is trump"
(`Table/BidHint`, the advice's estimate: your side's tricks with its best trump, worded as an estimate), and with the `TrickHint`
flag on the line above the hand says why the trick just taken was won (`Table/WhyItWon`; who won is the server's word). The coach's
suggested bid, trump and card are the advice too, worded from its reason code in the view's language (`Text/CoachWords`, English and Spanish); the app works
none of them out (`ServerResultsShould` guards it). **LEARN TO PLAY** (`LearnMode` flag; owner decision: coach words only there): a
quiet link on the landing page deals an Easy bot table with the learner on East-West, seat 1, the first dealer
(`GameSession.LearnToPlayAsync`: `POST /api/games/with-bots` with `learn: true`), turns Guided on and opens `/games/{id}/play?playerId=N&learn=true`. The lesson is
step by step, each step tied to a moment of the hand (`Table/Coach`, pure, from `TableView`): the seating intro (YOUR
PARTNER / THEM tags under the badges), DEAL, bidding, your bid, going Hoss, naming trump, the trump ladder (`Components/
Coach/TrumpLadder` over the felt: the trump suit high to low with RIGHT BAR / LEFT BAR, then NEXT, the other suits), your
lead, following suit, the hand's score. Info steps wait for GOT IT / NEXT; action steps (`OnMove`) end when the move is
made; a step whose moment has passed is dropped (`Coach.Fits`). An action step lights one suggested move
(`data-coach="focus"`: a bid, a suit, a card, DEAL) from the server's advice (no advice: nothing lit), worded as advice;
anything legal still plays. `Components/Coach/CoachBubble` draws the step in its own row between the felt and your name
(the side panel's top on a desktop; one line on a 375×553 phone), never on the felt; `Components/Coach/Lesson` keeps the
progress, reports each step once as a `Coach<Tip>` usage event and, while the ladder covers the felt, holds the bots
(the lesson hold, below). SKIP is always on screen; SKIP or PLAY ON (after the hand is scored) drop `learn` and the
game plays on as normal. Nothing is remembered: every LEARN TO PLAY starts the full lesson (owner decision).
**The first game** (`TapAndSee` flag, [docs/first-game.md](docs/first-game.md)) takes its place when on: a new player starts at
`/learn` with one trick and their name, then a path of five missions cut from four scripted hands (`FirstGame/`, data on the device; the
place is kept in `LessonMemory`), one glowing thing to tap a step; a changed hand or step must
still pass `FirstGameShould`, which plays it through the deciders.
**Card motion** comes from comparing the previous view with the new one,
never from new server events: `TrickArea` (with `Moving`) marks a card new on the felt `data-arrive-from`
(its player's side) and keeps a trick just taken as a layer marked `data-collect-to` (the winner's side), held
then gathered to the winner, while its "+1 TRICK" drops into the cell it fills on the race for the bid (`TrickRace`); cards landing together are staggered and a lead waits for the trick being
collected (`CardMotion` timings from the theme's `Motion*` tokens, `TimeProvider` for the queue). The right bar (`CardMotion.Slams`,
from `Trumps.IsRightBar`) arrives with a slam (`data-slam`: lifted big, dropped hard, a squash, an impact ring and bits in
the theme's `--hoss-slam-*` tokens, the felt jolted by `hoss-card-motion.js`; reduced motion: a fade and a glowing ring)
on a card's flight time, its impact (`MotionSlamImpact`) inside the trick's hold, and `TableCues` plays `slam` (sound and
pattern) in place of `card`. Both themes run their
event motion at `MotionPace.Table` (1.2, the owner's pace): `HossThemes` applies `Paced` once, scaling the duration
tokens, never Quick, the reduced-motion fade, the loops, the shouts' pop or the easings (`MotionPaceShould`). A hand's
last trick (taken as the table moves to the hand's end, `Overlay`) is held `CardMotion.LastTrickLinger` (1 s, the owner's,
not paced) longer than the others, then gathered as usual; it is never laid out again. The hand summary opens once it has
gone (`CardMotion.LastTakenTrick`), and so does the game-won screen after the game's last trick (#467: the table stays
until then). `wwwroot/hoss-card-motion.js` measures the real seats for the CSS
and slides your hand together, or into its new order (FLIP). The table motion (`TableMotion`: deal, scenes, bid pops, `CountUp` scores) sits
beside it: the stage scene is keyed by the stage, so the `TrickArea` lives outside it, and a score that changed
with the hand's last trick still on the felt counts up only once that trick is gone (`CountUp AfterTrick`); the
hand's shout (`TableReactions After`) waits for it too, and bursts out as the summary opens. A stage change plays in
order: what leaves the table (the deal, the bids gathered to the winner, the swap's card; `TableMotion.Busy` on
`StageTiming`) keeps it busy, and the next scene, its action and the trump mark wait for it (`--enter-delay`, set once
with their change so a re-read never retimes them); a card's own motion that a redraw would restart (the received
card, whose element changes when the hand starts or stops taking taps) is drawn only while it plays.
Every animation has a `prefers-reduced-motion` version. `HossThemeProvider` reads the stored theme before it paints anything
(the layout waits for it), so a neon player never sees the wooden table first. Reuse the shared components
and `TableView` (rules come from `Trumps`, never a copy) rather than restating them.

The tests' `Shuffler` is seeded (`AppFixture.ShuffleSeed`, reseeded before each test through
`Harness/SeededRandom`), so a dealt hand is the same on every run. It is registered as an instance:
Wolverine's codegen rejects a factory-registered service (service location is not allowed). The E2E host deals one
deck too (`Hoss.E2eTests/SeededDeck`, #122): every shuffle restarts from its seed, since the E2E collection has no
per-test hook and bot tables deal in the background, so a seat's cards depend only on who deals
(`HossSwapShould.DealTheSameCardsInEveryGame`). Bots still choose by the game's random code.

The test host sets `Bots:MoveDelay` (a fixed delay), `Bots:DealDelay`, `Bots:FirstBidDelay`, `Bots:RevealDelay` and `Hoss:HossAnswerSeconds` to 0, so a tracked request runs every bot move
it triggers before it returns.

Seat tokens in the tests: the Alba harness's `Harness/SeatKeys` remembers the token of every seat `Api.JoinAsync`
takes and a test-host middleware sends it with that seat's requests (a seat joined any other way is unknown, which is
how a test calls without it); `TableApi.DealAsync` adds it for the dealer named in the body. The E2E tests' `SeatBook`
does the same for `app.Api()` clients and stores the token in a fresh browser before it opens a seat's page
(`Screens.CaptureAsync` does this itself; `SeatBook.LearnAsync(page)` learns a seat a browser joined).

The harness (`Harness/AppFixture`) starts **one SQL Server 2025 container and one Alba host per
collection** and `ResetAllData` before each test. Docker must be running.

**Test hygiene:** deterministic only (no `DateTime.Now`, `Random`, `Thread.Sleep` in tests — poll/track,
inject seams); one behaviour per test, `…Should` classes with sentence-named methods; builders over inline
setup; no shared mutable state; pick the lowest layer that can catch the bug.

**Flaky tests (#14).** Every CI test step runs through `tests/scripts/test-retry.sh`: when tests fail, it reruns only
those, once (the step's own filter ANDed with `FullyQualifiedName~Class.Method`, read from the `Failed …` lines of the
first run's output, without coverage), and if they pass the job goes on with a `::warning::` per retried test and a **Retried tests** table in the job
summary; a second failure fails the job. A run that names no failed test (a build error, a crashed host) or more than
`RETRY_MAX` (5) failures is not retried, and neither is an aborted run (a hang or a crashed test host), even when tests
failed before it: a hang fails the step with `::error title=Test hang::` naming the running test. **A retry that
passed files an issue (#222):** with `FLAKY_RECORDS` set (CI's test jobs) the script leaves a record per retried test (its name, the
step, the rerun's verdict, the first failure's message), uploaded as `flaky-records-*`; ci.yml's **Flaky test issues**
job (the only one with `issues: write`; pushes to main and same-repo PRs, never a fork; after Build & test, Chaos and
E2E) runs `.github/scripts/ci-issues.sh flaky`: ONE open issue per test, "Flaky: Class.Method", label `flaky` (created if
missing), never a duplicate, and a comment per retry with the run, the PR or branch, the date and the first failure.
**Only a test whose rerun passed, in a job where no other rerun failed, is filed and counted:** one that fails its rerun
too is broken (by the PR, as a rule), and the job summary names it without an issue. A refused
GitHub call is a warning, never a red job (tested by `tests/scripts/ci-issues.test.sh`, fake `gh`). The retry is a
signal, not a fix: **a test that needed a retry twice in a week
is quarantined by CI**, with no code edit: `ci-issues.sh` labels its `flaky` issue `quarantined` (a comment and a
`::warning::` say so), `ci.yml`'s `changes` job lists the open quarantined issues once (`.github/scripts/quarantine.sh`)
and `test-retry.sh` leaves those tests out of every CI test step (a notice and a job-summary section name them), while
`.github/workflows/quarantine-nightly.yml` runs them every night without a retry. It is fixed at its root cause with a
reproduction first (see Bugs below) in a PR whose body closes the issue: that PR runs the test again, and merging it ends
the quarantine. A flaky test is never deleted, and never skipped without an issue. Fixed so far: the bUnit `RacesShould` read the request log
before the retried command arrived (now `FakeApi.HoldBeforeArrival`); the swap screens' GIVE stayed disabled when the
unseeded E2E deal left the partner without the asked suit (#122, `SeededDeck`); `ReconnectShould` met a bot partner's Hoss
ask (#110: every own-move banner counts); a hand count also matched the gift's `card-tag` on GIVE A CARD TO … (#330,
#392: `Selectors.HandCards`, #391); an E2E read the first `POST /api/games` reply as final when the random code was taken
(#386: `NewGame.CreateAsync`, #400); a bot-table chaos check counted the next hand's deal as a second one (#384:
`Ledger.Deals(hand)`, #382); `MusicShould` waited on a locator before the tap, which Chromium counts as a gesture (#239).
**A merged fix whose PR did not close the issue leaves it open** (and, if quarantined, the test out of CI): close it in
a later PR with `Closes #N`.

**What runs before a push, and what is left to CI.** Before every push run the fast tier in full: `dotnet build
Hoss.sln`, `tests/Hoss.Tests`, `tests/Hoss.UiTests`, and `codegen write` with no drift when an endpoint changed.
Run the slow tiers (`Hoss.WebTests`, `Hoss.E2eTests`) **only for what you changed**, with `--filter` on the
classes you added or touched (the red/green commits still prove the new behaviour locally). One command does all of
it: **`bash tests/scripts/prepush.sh`** (build, both fast suites with coverage, the JS unit tests, codegen drift, shellcheck on the
scripts changed since `origin/main`, and the coverage gate without WebTests; `--slow PlayCardShould --slow SmokeShould`
adds named WebTests/E2E classes; `--base <ref>` changes the base; stops at the first failure). The **full** WebTests
and E2E suites, the container image build, CodeQL, the vulnerable-package scan and the deploy checks run in CI
only (the container image vulnerability scan runs once per prod release, below): CI repeats everything on a clean machine against the merged state (the PR's run already tests that tree: see the push to `main` below), and its result is the one that counts.
Several agents sharing one machine each starting full suites (one SQL Server container per collection) is what
crashed Docker and filled the disk. A PR's verification section says which tests ran locally (with counts and
filters) and that the rest is left to CI; it never reports a suite as run when only CI ran it.

## Commands

```bash
docker compose up -d                              # local SQL Server 2025 (sa / Hoss_Dev_Passw0rd!)
dotnet build Hoss.sln
dotnet test tests/Hoss.Tests                      # fast, no Docker
dotnet test tests/Hoss.WebTests                   # needs Docker (Testcontainers)
dotnet test tests/Hoss.UiTests                    # bUnit, fast
PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH=/usr/bin/microsoft-edge dotnet test tests/Hoss.E2eTests   # Docker + a browser
dotnet run --project src/Hoss.Web                 # http://localhost:5080: the UI + API (Development, dynamic codegen)

# JasperFx CLI (no database needed for codegen)
dotnet run --project src/Hoss.Web --no-launch-profile -- codegen write   # regenerate Internal/Generated
dotnet run --project src/Hoss.Web --no-launch-profile -- codegen test
dotnet run --project src/Hoss.Web -- db-apply | resources list | describe
```

Local dev uses the `master` database of the compose container (Polecat won't create a database; tables go
in the `hoss` schema). `--no-launch-profile` runs codegen in Production with `ConnectionStrings:Hoss` from
the environment — any string works, it never connects.

CI (`.github/workflows/ci.yml`, PRs + pushes to `main`, no path filter), first **What changed** (`changes`:
`.github/scripts/ci-scope.sh` lists the changed files and says which jobs they need; a docs-only change needs none, an
`infra/` Bicep change none, a `tests/` change all but the image, `src/`, `.github/` or an unknown path all; every other
job `needs: [changes]` and runs only on its output: [`docs/ci-scope.md`](docs/ci-scope.md), tested with a fixture row per
kind of change by `tests/scripts/ci-scope.test.sh`, which also checks the path filters of deploy.yml, ios-release.yml,
ios-shell.yml (none: it runs on every PR) and security.yml), then all jobs in parallel except the last: **Build & test** (build,
unit tests, bUnit tests, the integration tests without `Category=Chaos`, a codegen drift check (`codegen write` then
`git diff --exit-code`), the JS unit tests, and the script tests: owner setup, load test, coverage gate, prepush, test-retry, CI issues, chromium-deps, test shards, CI result, image scan, the iOS release scripts, the Mac runner retry),
**Chaos (1-3)** (the chaos experiments, split by class), **E2E (Playwright, 1-5)**, **Deploy smoke scripts**,
**Container image**, then **Coverage gate**, which needs Build & test, the chaos shards and the E2E shards, **Flaky test issues** (files
the retried tests, see Flaky tests above), and last **CI result**. The E2E and Chaos shards
list their classes by hand in the job's matrix (`e2e_classes` / `chaos_classes`), balanced by each class's measured
time on CI; `tests/scripts/test-shards.sh check` (in Build & test) fails when a class tagged `E2E` or `Chaos` is in no
shard, in two, or a listed class no longer exists, so a new test class goes into the lightest shard in the same PR.
**SQL Server image cache:** the jobs that start SQL Server (Build & test, Chaos, E2E, Deploy smoke scripts) need a
first **SQL Server image** job and never pull from mcr.microsoft.com themselves: it keeps the pinned image of
`tests/sql/Dockerfile` in `actions/cache` as a `docker save` tarball keyed by the exact reference, pulling (bounded,
retried, `::error::` naming the registry) only on a miss; each job restores and loads it in the background
(`.github/actions/sql-image`) and waits for it before its tests (`.github/scripts/sql-image.sh`, tested by
`tests/scripts/sql-image.test.sh`); it needs `changes` too and runs only when one of those jobs does (its own
`sql-image` output). `Category=ChaosExplore` runs in no PR job. **Time limits** ([`docs/ci-timeouts.md`](docs/ci-timeouts.md), the numbers
behind them): every `dotnet test` in CI and the live smoke passes `--blame-hang-timeout 5m --blame-hang-dump-type mini`
(no test finishing for 5 min aborts the run with a dump of the test host; uploaded as `hang-dumps-*` or in the E2E
`test-results`) and has a step `timeout-minutes` (8 for Build & test's test steps and the deploy smoke scripts, 10 for
the Chaos and E2E shards: the hang timeout + the slowest healthy run + room for the dump), so a hang fails in minutes
with evidence instead of at the 15-20 min job timeout; `test-retry.test.sh` fails a test step without them. Chromium's
OS packages (`.github/actions/chromium`, E2E shards and live smoke) come from a cache of apt's `.deb` files and are
installed by `.github/scripts/chromium-deps.sh` in 150 s attempts, three at most (a slow apt mirror once took 13 min;
tested by `tests/scripts/chromium-deps.test.sh`). The iOS app has its own workflows (see **iOS app and TestFlight** below).
**`CI result` is the one check to wait for** (#121): the last job of `ci.yml`, it needs every other CI job and is green
only when each succeeded or was skipped as not needed (a job `changes` said is needed fails it when skipped); it is the check main's ruleset requires (settings for the owner:
[`docs/ci-merge-gate.md`](docs/ci-merge-gate.md)), and `tests/scripts/ci-result.test.sh` fails when a new job is left
out of its `needs`. A PR's new push cancels its older run; a run on `main` is never cancelled (one concurrency group
per commit), so every merged commit gets a result. **A push to `main` reruns nothing its PR proved:** `ci-scope.sh`
skips every job but SQL Server image when the commit is one PR's squash merge whose tree is the PR head's tree (the head
contained the previous main) and ci.yml's newest `pull_request` run on that head passed with `CI result` green; `CI result`
on `main` is then green and names that PR and run. Any doubt (a direct push, a fork, a mismatch, a run not green, an API
error, another event) runs the normal scope ([`docs/ci-scope.md`](docs/ci-scope.md#a-merge-ci-already-proved)). The prod deploy and the TestFlight release likewise start only for
their own paths: no deploy for docs, tests, CI-only or `src/Hoss.Shell` changes; no release for docs, server code, infra,
tests or non-iOS workflows (`src/Hoss.Shared` counts whole: the app compiles all of it; [`docs/ci-scope.md`](docs/ci-scope.md)).

**Coverage gate.** The three suites (`Hoss.Tests`, `Hoss.UiTests`, `Hoss.WebTests`) collect Coverlet coverage of
`Hoss`, `Hoss.Shared`, `Hoss.Ui` and `Hoss.Web` (`coverage.runsettings`; tests and `Internal/Generated` are not measured). On a PR,
`tests/scripts/coverage-gate.sh` fails if fewer than **90%** of the lines it adds or changes are covered (diff-cover;
the one `FAIL_UNDER` default in that script, to be raised once Razor markup noise is understood). The job summary
shows line and branch coverage per assembly and per changed file (branches are reported, not gated); the `coverage-<run id>` artifact (7 days) holds diff-cover's HTML
report. The coverage job downloads every test job's report (Build & test's three and one per chaos shard) and runs the
gate with `EXPECT_REPORTS` (6), so a shard whose report is missing, or covers no line (a filter that selected nothing),
fails it. **JS coverage:** with `HOSS_JS_COVERAGE` set (CI's E2E shards) the E2E fixture records Chromium's coverage of
`src/Hoss.Ui/wwwroot/hoss-*.js` (`JsCoverage.cs`: Playwright for .NET has no `page.coverage`, so CDP's precise binary block
coverage from each page's start, written when its context closes); the Coverage gate job, which then also needs the E2E
shards, turns every shard's files and the JS unit tests' (`NODE_V8_COVERAGE`, Build & test's `js-coverage-unit`) into one Cobertura report (`tests/scripts/js-coverage.mjs`, plain Node, tested by
`js-coverage.test.mjs`), adds line coverage per script to the summary and reports the PR's changed JS lines (`js-diff.md`,
`JS_COVERAGE`): **report only** until `JS_FAIL_UNDER` is set. **Gotcha:** Coverlet takes one comma-separated list per `<Include>`/`<Exclude>` element; repeating the
element silently drops assemblies or empties the report, which a diff gate reads as "covered". The gate therefore
fails when a report is missing, near-empty, or lacks an assembly from the Include list. Locally: `bash
tests/scripts/coverage.sh` (`FAST=1` skips WebTests/Docker, `FAIL_UNDER=80` overrides; reports in `coverage-report/`).

The separate **`e2e`** job in the same workflow runs `tests/Hoss.E2eTests` (`--filter Category=E2E`) in
parallel with build/test, in six shards (each its own host, SQL Server container and Chromium), so it never
lengthens that loop. It installs Chromium with the Playwright
package's own `playwright.ps1` (cached per Playwright version, alongside NuGet), leaves
`PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH` unset so the fixture uses that download, and on every run uploads
`test-results/` (the viewport screenshots + TRX) as the `e2e-results-<run id>-<shard>` artifact, kept 7 days.
Reproduce locally: `dotnet build tests/Hoss.E2eTests -c Release && pwsh
tests/Hoss.E2eTests/bin/Release/net10.0/playwright.ps1 install chromium && dotnet test tests/Hoss.E2eTests
--no-build -c Release --filter Category=E2E` (Docker running), or skip the install and point
`PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH` at an installed Chromium/Edge.

**What's new** ([`docs/ux-research.md`](docs/ux-research.md)): the release notes in `release-notes/` are embedded in
`Hoss.Ui` at build time (an `EmbeddedResource` in `Hoss.Ui.csproj`; the Dockerfile copies the folder), parsed by the pure
`WhatsNew/ReleaseNoteParser`: no endpoint, no server call, so the iOS app has them offline. Only `audience: players`
notes are shown, newest first: a quiet "What's new" link at the landing page's foot, a folded row in the game info
sheet, and once a "New since you last played" card in the landing page's fan slot (never beside the way back to a game,
never mid-game) until this device has seen the newest notes (`WhatsNewMemory`, `hoss-whats-new`; showing the list or
dismissing the card writes it). A note with `flag: <HossFeatures name>` is shown only while that flag is on
(`ReleaseNotes.Shown`, re-rendered on `FeatureFlags.Changed`), and its id stays in the seen mark so it counts as new
whenever its flag is switched on. The contract for a note (front matter, file name = id) is the release pipeline's;
`ReleaseNotesShould` checks every players' note of the folder is built in.

**Privacy policy and support** (`/privacy`, `/support`: `src/Hoss.Ui/Pages/Legal/`, linked from the landing page's
foot and the game info sheet, which opens them in a new tab): written from what the code collects, listed with code
citations in [`docs/privacy-inventory.md`](docs/privacy-inventory.md). **Any change to what Hoss collects, stores
(server or browser), logs, or sends to a third party (telemetry, cookies, localStorage keys, fonts, CDNs, a new
feedback field) updates `Privacy.razor` and that inventory in the same PR**; `Legal/PrivacyInventoryShould` and
`Legal/PrivacyShould` fail on new browser storage, a third-party load in `App.razor`, or an unlisted feedback field.
`Legal/PolicyDateShould` fails a change to the policy's stored items that leaves `OwnerDetails.EffectiveDate` where it was
(#415; the record is `tests/Hoss.UiTests/Legal/privacy-stored-items.txt`). **That record changes only in a PR that
moves the date**, which is the owner's: never re-record the list to make the test pass. Before an App Store submission, fill in
[Before you submit](docs/ios-release.md#releasing).
Owner-only facts (operator, contact email, jurisdiction, region, retention, audience, effective date) live in
`OwnerDetails.cs`; while any is `null` the pages show highlighted placeholders and a draft notice. These pages may
scroll vertically (the no-scroll rule is for game screens; `Screens.CaptureAsync(..., scroll: true)`). The rules
summary is one component, `Components/HowHossWorks`, shared by the info sheet, the support page and the guide.
**Terms of use** (`/terms`, `Pages/Legal/Terms.razor`, #295): plain words for a free game with optional tips, linked
from the support page (not from the landing page's foot). Its effective date is the owner's (`OwnerDetails.TermsEffectiveDate`,
not in `Missing`); a change to tips, accounts or what players may do updates it in the same PR (`Legal/TermsShould`).

**How to play** (`/how-to-play`, `/como-jugar`: `Pages/Legal/HowToPlayGuide`, words in `Text/HowToPlayWords`, from
`docs/rules.md` only; a rule that changes there changes both languages here): the one page `App.razor` prerenders, so
search engines read it in the first HTML; every other page stays unrendered until its circuit (one `GameSession` a page
load). `Routes.PaintAtOnce` lets the theme and language providers paint at once there, so it never blanks; a neon player
opening it directly sees the wooden table until the stored theme is read. Its language is its address's, flag or no flag.

**Health** (`src/Hoss.Web/Health.cs`, ASP.NET Core health checks): `/health/live` runs no check (startup and
liveness probes, never touches SQL); `/health/ready` reads the event store (readiness probe; a resuming database
only takes the replica out of rotation; it answers 503 at its 8 s timeout even when the database hangs). **Database
faults** (#96): a `DbException` escaping an `/api` call is a 503 `DatabaseUnavailable` ProblemDetails
(`Features/DatabaseUnavailable`), which the page words as "The game server is busy"; `ServerlessResume` adds
SqlClient open retries (6 x 10 s) to the connection string so an auto-paused Azure SQL database can resume (dev's free
serverless one; prod's is **S0**, always on, where they only cover a failover: keep them). **Prod sizing**
(`infra/env/prod.bicepparam`, [`docs/deploy.md`](docs/deploy.md#database-sku-and-replicas)): S0 database, one
replica, always on, so its quiet minutes get Azure's idle rate ([cost, way back](docs/deploy.md#always-on)). The repository
variable `MIN_REPLICAS=0` goes back to scaling to zero after an hour without traffic (`scaleToZeroAfterSeconds`, the
app's scale `cooldownPeriod`; dev always scales to zero, after 300 s). Never pair a serverless database with a long
cooldown or a warm app: a running app keeps it online.
A database leaving the free offer does so in its own update first (`infra/scripts/leave-free-tier.sh`, run by the
deploy; tested by `tests/scripts/leave-free-tier.test.sh`). **While the server wakes** ([`docs/waiting.md`](docs/waiting.md); flag `WaitingMessages`, off): a check or a call
unanswered for 2.5 s (`ConnectionStatus`, `WaitingCalls`) brings in `Components/WaitingCard`, the table being set line by line, each with its
scene (`Components/WaitingArt`) and Support Hoss under it (never saying that a tip shortens the wait); the web's reconnect card tells the same
lines (`hoss-waiting.js`). **Reconnect:** `Hoss.Ui/Layout/ReconnectModal` (rendered statically by
`App.razor`) is Blazor's `#components-reconnect-modal`, themed with `--hoss-*`: RECONNECTING while the circuit
retries, keeps retrying while the server is gone, and reloads the page when the server no longer knows the circuit
(a deploy, a restart); the table URL brings the player back to their seat (`ReconnectShould`).

**iOS app and TestFlight** ([`docs/ios-release.md`](docs/ios-release.md), [ADR 0007](docs/decisions/0007-ios-shell-placeholder.md)):
`src/Hoss.Shell` is outside `Hoss.sln`, so `dotnet build Hoss.sln` and the test suites never build it. **iOS shell**
(`ios-shell.yml`) runs on **every** PR and ends in one stable check, **`iOS shell result`** (the iOS check main's ruleset
can require: [`docs/ci-merge-gate.md`](docs/ci-merge-gate.md#the-ios-check)); its first Linux job
(`ios-compile-needed.sh`) decides whether the PR spends macOS minutes on the compile. GitHub's `xcode-27` runners are scarce
(a job no runner picks up in 15 min is dropped: docs/ios-release.md#when-no-mac-runner-comes), so it compiles the app
unsigned for the simulator only on PRs that can break the iOS build: `src/Hoss.Shell`, a `*.csproj`, `Directory.*`,
`global.json`, the NuGet config or the iOS pipeline (workflows, `setup-maui`, iOS actions and scripts); a Razor/CSS/C#
change in `Hoss.Ui`/`Hoss.Shared` or an icon change is not compiled for iOS on its PR (the web build compiles it; the
trade-off: an iOS-only compile break shows on `main`, in the TestFlight release's build, before any upload). Any macOS
job waits first for CI's **Build & test** on the PR's head (`linux-build`, `.github/scripts/mac-runner.sh
wait-linux-build`; passes when it passed or was not needed), so a push that fails on Linux takes no Mac. A compile,
or a TestFlight release on `main`, GitHub dropped for want of a runner is re-run **once** by **iOS runner retry**
(`mac-runner-retry.yml`, `workflow_run` after an iOS shell or iOS release run ends, `actions: write` on its one job only,
no secrets; `mac-runner.sh retry`, `TARGET=compile|release`, reads the job's annotation "not acquired by Runner", and
skips a real failure, a cancel, a run a newer push or release replaced, a release off `main` and a second drop, which
warns how to re-run it by hand); "iOS shell result" says
which it was (`mac-runner.sh explain`; tested by `tests/scripts/mac-runner.test.sh`, fake `gh`, in Build & test).
The result is green when that compile passed or was not needed (`ci-result.sh`, with `RESULT_TITLE`). There is **no
"iOS app renders" check** (a Release simulator launch to the landing page) on PRs, nightly or before a release: the
owner removed it (median 22 min, about 60% of each release; it only ever failed on compile errors the signed build also
catches, and never caught a startup-only bug; docs/ios-release.md). So **every merged UI change also starts a
TestFlight release, which uploads with no approval step** (TestFlight builds reach only the owner's internal testers).
**iOS release (TestFlight)** (`ios-release.yml`, push to `main` touching those paths, or `workflow_dispatch`): `plan`
(Linux, no secrets; fails closed unless the `ASC_KEY_ID`/`ASC_ISSUER_ID`/`IOS_BUNDLE_ID` variables are set and
`ios-signing` deploys from `main` only; warns if `ios-signing` still has a reviewer), then **one macOS job** `release` ("Build and upload to TestFlight")
in the `ios-signing` environment (certificate, profile and the App Store Connect key `ASC_API_KEY_P8`), each step only
if the ones before passed: the secrets are set (`ios-release-secrets.sh`), the signed `.ipa` (`.github/actions/ios-signed-ipa`,
`CFBundleVersion` = the run number), the `altool` upload (`testflight-upload.sh`). One job means one wait for a macOS
runner (a separate upload job once waited 10.6 min and twice never got one). Concurrency group `ios-release`,
`cancel-in-progress: false`: one at a time, a newer release replaces one still waiting, a started one is never
cancelled. `ios-build.yml` is now the PR compile only. Apple's
processing is then checked by **TestFlight processing** (`testflight-status.yml`, `workflow_run`, Linux, environment
`testflight-status` with a copy of the key, outside the `ios-release` lock; its `gate` fails until that environment
exists, main only: docs/ios-release.md#the-processing-check).
**Back from a long pause** (#211, [docs/ios-release.md](docs/ios-release.md#coming-back-after-a-long-pause)): iOS
may end the web view's process while the app is suspended; WebKit reloads the page and Blazor disposes the old page's
components against the new page, so a component's JS call in `DisposeAsync` must catch `JSException` as well as
`JSDisconnectedException` (an escaping one stops the new page: a blank table and Blazor's banner). `Layout/ErrorCard`
(`#blazor-error-ui`, rendered statically by `App.razor`, copied as rendered into the shell's `index.html`;
`ErrorCardShould` keeps them the same) is the fallback: its script reloads the page by itself once a minute at most
(sessionStorage `hoss-recover`), and only then shows a full-screen card, HOSS NEEDS A MOMENT and TRY AGAIN, with the
wooden table's token values as `:where(:root)` defaults for a page the theme never painted (`RecoverShould`, E2E). On
`Window.Resumed` the app also asks its web view for `document.readyState` and reloads it when there is no answer
(`MainPage.CheckAfterPauseAsync`).
The build runs on the `xcode-27` image; `.github/scripts/ios-workload-set.sh` pins the newest workload set whose iOS SDK
has its Xcode on the runner (a new iOS SDK can ship before the image's Xcode), and `.github/scripts/select-xcode.sh` selects the Xcode the installed iOS workload
asks for (the iOS SDK builds only with its matching Xcode), and the iOS 27 SDK requires the UIKit scene lifecycle
(`SceneDelegate` + `UIApplicationSceneManifest`). The scripts' logic is tested on Linux in **Build & test**
(`tests/scripts/ios-release.test.sh`, `select-xcode.test.sh`; fake `gh`/`xcrun`/`curl`). Build locally:
`dotnet build src/Hoss.Shell/Hoss.Shell.csproj -f net10.0-ios -r iossimulator-arm64` (a Mac whose Xcode matches the workload).

**Release notes and where a change shipped** ([`docs/release-notes.md`](docs/release-notes.md)): each user-facing PR
adds `release-notes/<YYYY-MM-DD>-<slug>.md` (front matter `id` = file name, `title` ≤ 40 characters in players' words (`testers` notes: 60),
`audience: players | testers`, optional `testers:` how-to-test line; then one or two plain sentences, no PR numbers);
CI's **Release notes** job checks every note (`.github/scripts/release-notes-check.sh`; a note-only PR runs it and Build
& test). Nothing is committed to `main` after a merge: **TestFlight processing** (`testflight-status.yml`) collects the
notes added and the app PRs merged since the previous successful release run (`release-base.sh`, `release-notes.sh`;
a PR without a note falls back to its title, TestFlight only), sets the build's **What to Test** and the beta app
description (`.github/testflight/beta-app-description.txt`) through the App Store Connect API (`asc-test-info.sh`, the
`testflight-status` key, token from `asc-token.sh`), opens a **pre-release** `testflight-build-<N>` with the notes and PR
list and its state (uploaded → ready for testers / failed / still processing; `testflight-github.sh`); `deploy.yml`'s
**released** job does the same for prod after a roll. Each PR and the issues it closes get ONE comment
(`<!-- hoss-release-status -->`, edited in place, a Production and a TestFlight line) and the labels `released:prod` /
`released:testflight` (`release-links.sh`). These steps only warn when GitHub or Apple refuse: they never fail an upload
or a deploy. Tested by `tests/scripts/release-notes.test.sh` and `release-links.test.sh` (fake `gh`/`curl`), in Build & test.

**Bicep security scan** (`.github/workflows/iac-scan.yml`, [`docs/deploy.md`](docs/deploy.md#bicep-security-scan)): PSRule
for Azure (`ps-rule.yaml`, baseline `Azure.Pillar.Security`) over `infra/env/*.bicepparam`, once per prod release
(deploy.yml's `iac-scan` job, after the roll), by hand, and on PRs that change the scan. Report only: job summary +
code scanning (`iac`), never a gate. A rule that clashes with a deliberate decision is suppressed in
`.ps-rule/Hoss.Rule.yaml` with its reason; never suppress an unweighed finding, and fixing one is an infra change.

**Dev environment:** **Deploy to dev** (`.github/workflows/deploy-dev.yml`, manual `workflow_dispatch` on any
branch: `gh workflow run deploy-dev.yml --ref <branch>`) deploys that branch to one dev site, `rg-hoss-dev`
(`infra/env/dev.bicepparam`: same subscription and region as prod, its own registry/app/free database, scale to
zero), which holds whatever was deployed last. Prod (`deploy.yml`, push to `main`) and dev share the deploy jobs in
`deploy-azure.yml` (plan, then infrastructure, image build and, for prod, the CI wait in parallel, then the roll: prod
rolls only once CI's `CI result` is green on the commit, `.github/scripts/wait-for-ci.sh`, and skips Bicep and the
database user when `infra/` and the deploy inputs are unchanged since the last recorded deploy,
`.github/scripts/deploy-plan.sh`; both tested by `tests/scripts/deploy-gate.test.sh` in deploy.yml's `scripts` job;
docs/deploy.md#how-a-deploy-runs); dev runs in the GitHub environment `dev` (OIDC subject `repo:david-acm/hoss:environment:dev`),
prod in none (subject stays the `main` branch), each in its own `concurrency` group. Owner setup:
`infra/scripts/owner-setup.sh --dev`. Docs: [`docs/deploy.md`](docs/deploy.md#the-dev-environment).
**Staging and load tests** ([`docs/staging.md`](docs/staging.md), #99): **Load test (staging)** (`load-test.yml`, dispatch
only) creates `rg-hoss-staging` from `infra/env/staging.bicepparam` (prod's shape or a bigger `size`; its own registry and
2 GB-capped telemetry; no shared flag store) through `deploy-azure.yml` (`target: staging`, environment `staging`), runs
`tools/Hoss.Load` against it, saves the run's metrics and queries, and **always deletes the group**; never prod
(`.github/scripts/load-test.sh` guards, tested by `tests/scripts/load-test.test.sh`). Its `report` job (the only one with
`issues: write`) posts every run's settings and numbers as one comment on #99 (#412); the wiki's Load test summary page
is updated from it by hand ([`docs/staging.md`](docs/staging.md#the-wiki-summary)). Owner setup: `owner-setup.sh --staging`.

**Deploy smoke tests** (`.github/workflows/deploy-azure.yml`, for prod and dev): after `infra/scripts/wait-ready.sh` sees `/health/ready`
answer 200, the deploy job
runs `infra/scripts/smoke-api.sh https://<fqdn>` (curl + jq: create, four `smoke-<run id>-N` players
join and ready, the dealer deals, each sees Bidding with 6 cards, the SignalR hub negotiates; blocking). Each seat's
calls send the `seatToken` its join returned (`X-Hoss-Seat`).
Then the `live-smoke` job runs `SmokeShould` against the live site: with `HOSS_BASE_URL` set the E2E
fixture starts no host or SQL container and uses that URL. Each deploy leaves those smoke games in the
production database. When a route or body the script uses changes, update the script:
`tests/scripts/smoke-api.test.sh` (CI job `smoke-scripts`) runs it against a local host. How to read a failure:
[`docs/azure-setup-walkthrough.md`](docs/azure-setup-walkthrough.md).

**Image scan:** after every prod release `deploy.yml`'s `image-scan` job
builds the same Dockerfile at the rolled commit and scans it with Trivy (HIGH/CRITICAL by default; repo variables
`IMAGE_SCAN_SEVERITY`, `IMAGE_SCAN_IGNORE_UNFIXED`): a table in the job summary and SARIF in the Security tab (category
`container-image`); report only, never a gate (`continue-on-error`, outside the roll's `needs`; guarded by
`tests/scripts/image-scan.test.sh`; [`docs/deploy.md`](docs/deploy.md#image-scan)).

**Alerts and incidents** ([`docs/runbook.md`](docs/runbook.md): site down, rollback, database, a bad iOS build, who to
contact): prod only, `infra/modules/alerts.bicep` (`alertsEnabled` in `infra/env/prod.bicepparam`, created only with
the repository secret `BUDGET_ALERT_EMAIL`, which the action group emails): a standard availability test on `/health/ready` from 3 US locations
every 5 min (alert at 2 failing), and log alerts on `/api` 5xx (> 5 in 10 min) and exceptions (> 10 in 10 min). **The
test is off unless the repository variable `AVAILABILITY_TEST=true`** (owner's decision, #278: its runs cost
about $31 a month; turn it on before App Store submission); without it there is no site-down alert
([`docs/deploy.md`](docs/deploy.md#uptime-and-error-alerts)).

**Feature flags** ([`docs/feature-flags.md`](docs/feature-flags.md)): one Azure App Configuration store (Free tier,
`rg-hoss-shared`, shared by prod with no label and dev with label `dev`, local auth off, read by the app's managed
identity as App Configuration Data Reader, endpoint in `AppConfiguration__Endpoint`). Every flag's name and default is in
`Hoss.Shared/Features/GetFeatures/HossFeatures.cs` (shipped features default on: `ThemeSounds`, `Music`, `Christmas`;
new ones off); the UI reads a flag only through the `FeatureFlags` singleton (`IsOn`, `Changed`), never from the server.
On the web `Hoss.Web/FeatureFlagsSetup` fills it from Microsoft.FeatureManagement (store refresh at most every 5 min,
polled every 30 s; no store or unreachable: the `FeatureManagement` configuration section, then the defaults, and the
app starts as usual); the iOS app reads `GET /api/features` at launch and on resume (`FeatureFetch`,
`Layout/FeatureFlagsKeeper`) and keeps the last answer in localStorage `hoss-features` (`FeatureMemory`). Tests set
flags through configuration (`FeatureManagement:<Name>`, `AppFixture`) or `UiTest.Flags.Set`. A new feature adds its
name and default to `HossFeatures`; nothing else.

## The released app's requests keep working ([ADR 0009](docs/decisions/0009-app-api-compatibility.md))

An installed app keeps calling the API it was built with until it is updated (#137 moved AddBot and TestFlight build 6
got a 404). **Standing rule, enforced once `contracts/app-live` says `on` (the app is live in the App Store): the
server keeps every request the latest released app build makes working.** A change that removes or renames a route,
or makes a request's body, query or headers incompatible, keeps the old shape working (e.g. a compatibility route that
forwards to the slice, through the same decider and seat guard) until no supported app build sends it. While the switch
is `off` the rule is reported, not enforced.
- `contracts/app-api.json` is **generated** from `GameSession`, `VisitUsage`, `FeedbackClient` and `ServerSettingsClient` (`tests/Hoss.WebTests/AppApi/AppApiRecorder`); a PR that
  changes what the UI sends refreshes it: `HOSS_APP_API=write dotnet test tests/Hoss.WebTests --filter
  "FullyQualifiedName~AppApiContractShould"` (`AppApiContractShould` fails when it is stale).
- `contracts/app-api.released.json` is the baseline, recorded when a build is released (docs/ios-release.md#releasing).
- **App API compatibility** (`AppApiCheckShould`, in the integration tests; CI's Build & test step of that name
  publishes the report to the job summary): every released request must still find a route with a compatible query,
  headers and body (`AppApiCompatibility`), and the hub method; and every field the released build **reads** (the
  contract's `reads`: each reply, push and hub answer the app deserializes, `AppApiRecorder.ReadTypes`) must still be sent
  in a shape it reads: not removed or renamed, not newly nullable, no enum name it does not know. Off: a break is a
  warning; on: it fails the PR.

## The server sends results; the app owns words and motion ([ADR 0010](docs/decisions/0010-server-sends-results.md))

The rules run on the server and their **results** for the viewer's seat travel in `GameResponse` (additive fields, the
seat's own view only, never the push); the app shows them and does not re-derive them. The app keeps layout, every
word (so each language lives in one place), motion and cue timing from comparing views, sound and haptics, theme and
season, the immediate tap feedback, retries and reconnect, and the device memories. A rule error's 400 keeps the rule's
name as `title` (the app words it) and carries a plain English `detail` (`Rejection.Detail`), which the app shows only for
a title it does not know. Content endpoints for shouts and coach text wait until after launch and Spanish.

## Standards

- **Warnings are errors**, nullable on, central package versions in `Directory.Packages.props` (keep the
  Wolverine family on one version).
- **TDD, red/green commits:** commit 1 = failing tests only (stubs that throw are fine so it compiles);
  commit 2+ = the implementation. Never mix both in one commit. Before changing existing code, first add
  tests that pin its current behaviour.
- **Bugs:** reproduce with a failing test through a real entry point first; keep it as a regression test.
- **Paths from known relative parts use `Path.Join`, not `Path.Combine`** (#176): Combine drops its earlier parts when a
  later one is rooted, so CodeQL flags every call; `PathJoinShould` keeps the tests free of it.
- **Report faithfully:** a PR states what was actually run, with real test counts, and which suites were left to CI.
- PRs that resolve an issue say `Closes #N`.
- **In a cloud sandbox** (GraphQL and `gh pr` refused, blocked hosts, no artifacts, no Playwright download): the
  workarounds are in [`docs/remote-sessions.md`](docs/remote-sessions.md). Read it before fighting a tool.
- **Merging agent PRs (owner's policy):** a PR that changes what players see or hear (UI, art, textures, icons,
  music, sounds, animation) waits for the owner's OK on its screenshots or clips before it merges; every other PR
  (fixes, tests, CI, docs, already-approved infra) is marked ready and auto-merges (squash) once `CI result` is green.
- **A PR that changes how the table moves shows the deal capture (#413):** a change to the table's motion or pacing
  (`TableMotion`, `StageTiming`, `CardMotion`, `HossMotion` or `MotionPace`, `hoss-card-motion.js`, the motion CSS of the
  hand, cards, bids or trick, `TableStaging`'s sequencing and holds, `BotSettings`' delays) runs `DealPacingShould` (`bash
  tests/scripts/prepush.sh --slow DealPacingShould`) and, before the owner is asked to look, puts its timing table
  (`test-results/motion/deal-pacing.md`, also on the CI E2E job's summary) in the PR body with a link to its frame strips
  (`strip.png` per variant in that shard's `e2e-results-*` artifact). A capture the change made worse (a bid drawn before
  the hand landed, a longer or shorter rest) is said so in the body, not left for the owner to find.
- **Update only the PR that merges next (#223):** `main` takes only up-to-date branches, so every merge leaves the other
  open PRs behind. Bring one branch up to date at a time: the PR next to merge, and only once its own `CI result` is
  green. Leave the others behind until their turn; updating them all reruns 10-17 minutes of CI each, and the next merge
  wastes it.

### Autonomy boundaries (AI agents)
Proceed on reversible, in-scope work. **Stop and ask first** before: changing or adding stored events or
the schema; adding/changing a public HTTP endpoint or contract beyond the task; adding or upgrading a
dependency; implementing a game rule not settled in `docs/rules.md`; removing, loosening or merging a game rule or
one of its rule errors (`IHossError` records in `HossErrors`), even one that looks unreachable or redundant after your
change (an `AddBot` change once deleted `BotsNeedAHuman` that way, #174; `Domain/RuleErrorsShould` pins the list);
anything destructive (force-push, history rewrite, data deletion); anything touching auth or secrets.
