# Privacy inventory

Everything Hoss collects, stores or sends, written from the code. The public privacy policy
([`src/Hoss.Ui/Pages/Legal/Privacy.razor`](../src/Hoss.Ui/Pages/Legal/Privacy.razor), at `/privacy`) is written from
this list. **Any change to what the app collects, stores, logs or sends to a third party updates this file and
`Privacy.razor` in the same PR.** `tests/Hoss.UiTests/Legal/PrivacyInventoryShould` fails when code starts using
browser storage the page doesn't name or `App.razor` loads something from another site; `PrivacyShould` fails when a
feedback field or a storage key is added without the page listing it.

Facts only the owner can give (operator, contact email, jurisdiction, hosting region, retention, audience, effective
date) live in [`src/Hoss.Ui/Pages/Legal/OwnerDetails.cs`](../src/Hoss.Ui/Pages/Legal/OwnerDetails.cs). While any is
`null` the pages show a highlighted placeholder and the policy a draft notice.

## On the server (Azure SQL, schema `hoss`)

| What | Where it comes from | Where it is kept | Who sees it |
|---|---|---|---|
| Player name (typed on the landing page; the server keeps it as `Domain/PlayerName` cleans it: invisible characters dropped, spaces collapsed, at most 30 characters, not on the short blocklist, not taken at the table) | `JoinGame` (`src/Hoss/Features/JoinGame`) | `PlayerJoinedV2.Name` in the game's stream (`pc_events`) and the `HossGame` snapshot | Everyone who opens the game by its code: `GetGame` without a seat returns names, scores, played cards (`GameView`) |
| Seat token | `JoinGame` returns it once (`Domain/SeatToken.New`) | Only its SHA-256 (`SeatToken.Hash`, `PlayerJoinedV2.SeatTokenHash`); [ADR 0005](decisions/0005-seat-tokens.md) | Nobody; the server compares hashes |
| Game history: seats, ready, deal, bids, trump, cards, tricks, scores, leaving/returning, bots, rematch | Every slice under `src/Hoss/Features` | Events in the `hoss-{id}` stream with Polecat's timestamp | As above (the public view) |
| Rematch | `Rematch` | A new stream with the same names and seat-token hashes | As above |
| Feedback: `Message` (≤ 1000 chars), `Category`, `Page` (path only: `FeedbackButton` drops `?` and `#`), `GameId`, `Stage`, `Theme`, `Viewport`, `UserAgent` (context clipped to 512 chars) | `SubmitFeedback` (`POST /api/feedback`) from `Layout/FeedbackButton` | `FeedbackEvents.V1.FeedbackSubmitted` in its own `feedback-{guid}` stream, with a timestamp. No name, no seat | The operator (read from the event store) |
| Visit id with feedback: the random id of the visit (page load or app launch) a note was sent from | `VisitClient.VisitId` (`Guid.NewGuid()`, never from the player, device or seat), sent as `X-Hoss-Visit` and in the feedback body | `FeedbackSubmittedV2.VisitId` in the note's `feedback-{id}` stream, kept with the note; shown in the owner's inbox | The owner (inbox) |
| Wolverine envelopes (`GameChanged`, bot turns: game ids only) | outbox | Wolverine tables in `hoss`, transient | — |
| ASP.NET Core Data Protection keys (random key material that protects the antiforgery cookie and Blazor's circuit state; nothing about a player) | `Keys/KeyStorage` (`src/Hoss/Keys`, #295) | `ProtectionKey` documents in `hoss`, one per key (a new one about every 90 days), so a restart keeps them | — |
| Quick reactions (the `QuickReactions` flag): a fixed reaction id (`QuickReactions.All`: "nice", "oops", …) said from a seat | `GameHub.React` (`src/Hoss/Realtime/GameHub.cs`), from `Pages/Game.razor`'s fan; checked against the seat's token | **Not kept**: relayed at once to the game's SignalR group (every screen at the table, spectators too) as `ReactionSent` with the seat number, never stored, never logged. Only an in-memory "last reaction" time per game and seat (`ReactionThrottle`) for the 3 s limit | Everyone at the table, at that moment |
| LEARN TO PLAY lesson hold: the game id, the seat, its token and "hold" or "let go" | `GameHub.HoldForLesson` (`src/Hoss/Realtime/GameHub.cs`), checked against the seat's token; only at a table where the caller is the one person (the rest bots) | **Not kept**: an in-memory "held until" time per game (`LessonHolds`, at most 60 s), never stored, never logged, forgotten on restart | Nobody (it only keeps the bots waiting) |
| Whether a seated player's page is on screen: the game id, the seat, its token and "shown" or "hidden" | `GameHub.PageShown` (`src/Hoss/Realtime/GameHub.cs`), from `Components/PagePresence`, checked against the seat's token | **Not kept**: in memory per seat (`AwaySeats`) while a page is open, and after that until a player who was counted out is back; forgotten on restart. Away for too long ends in the same `PlayerLeft` event the Leave game button stores ([away.md](away.md)) and one log line with the game and the seat | Everyone at the table sees that the player left, not why |
| Deploy smoke-test games (players `smoke-<run id>-N`) | `infra/scripts/smoke-api.sh`, every deploy | Left in the production database | Not user data |

Nothing deletes games or feedback automatically: they are kept until someone asks (`OwnerDetails.GameDataRetention`).
On request ([data-requests.md](data-requests.md)) the `redact-player` command masks a person's name in their join event
in every game of the rematch chain (to "Player 3", the seat, or "Removed player" when that is taken) and rebuilds the
snapshots, and `remove-feedback` deletes a note's stream and inbox document for good. Neither prints or logs a name or
a note's text. Azure SQL's point-in-time backups (7 days, the default) still hold them until they age out.

## In the browser

| Key | Kind | Code | Holds | Cleared |
|---|---|---|---|---|
| `hoss-seat` | localStorage | `src/Hoss.Ui/SeatMemory.cs` | `{gameId, playerId, name, token}`: the seat's token in clear, so the browser can keep playing | Game over or gone, "Forget it", or browser settings |
| `hoss-name` | localStorage | `src/Hoss.Ui/PlayerMemory.cs` (written by `NewTable` for `Pages/Home` after PLAY WITH FRIENDS / PLAY WITH BOTS / LEARN TO PLAY seat the player, and for `Pages/Game` after "Play with your family" does, and by `Pages/Lobby` after JOIN, and by `Pages/Home` when the player changes the name from its greeting, and by `Pages/Learn` when the player types it after the first trick; read by the home page to greet the player by it and fill the name field, and by the lobby to fill its name field) | the name this device last played under (the same text the player typed, which the game itself stores on the server) | Browser settings |
| `hoss-way-in` | localStorage | `src/Hoss.Ui/PlayerMemory.cs` (written with `hoss-name`; read once a visit by `Layout/VisitKeeper`) | one word: `bots` (PLAY WITH BOTS or LEARN TO PLAY), `friends` (PLAY WITH FRIENDS, or "Play with your family" on the game-won screen) or `joined` (sat down in someone else's lobby, by code or link); reported once a visit as the usage event `LastWayBots` / `LastWayFriends` / `LastWayJoined` (none when the key is absent); no player data | Browser settings |
| `hoss-device` | localStorage | `src/Hoss.Ui/PlayerMemory.cs` (`RecallDeviceAsync`: read, or made and written, at the start of every visit by `Layout/VisitKeeper`) | a random GUID, made from nothing about the player or the device; sent as `X-Hoss-Device` with every API call (the telemetry's `user_Id`, to count distinct devices a day) | Browser settings (a new one is made next visit) |
| `hoss-bot-level` | localStorage | `src/Hoss.Ui/BotLevelMemory.cs` | `Easy` or `Medium`: the level picked last in the bot level sheet (landing page's PLAY WITH BOTS, lobby's + ADD BOT), marked LAST TIME | Browser settings |
| `hoss-lesson` | localStorage | `src/Hoss.Ui/LessonMemory.cs` (written by `Pages/Learn`, read there and by the landing page; only with the `TapAndSee` flag on. `SeatMemory` turns `back` off when they take a seat) | `{done, kingFirst, back, open}`: the names of the lesson's missions that are done (of five), which of two cards opened it, whether the landing page brings this new player back to it, and the step the mission under way waits at with the steps before it (for BACK); no player data | Browser settings |
| `hoss-settings` | localStorage | `src/Hoss.Ui/SettingsMemory.cs` (written by `Layout/SettingsKeeper`, and by `Layout/LanguageProvider` for `language`) | `{"sound":bool,"vibration":bool,"music":bool,"language":"en"/"es"}`: the Sound, Vibration and Music switches, written only when the player flips one; nothing stored means Sound, Vibration and Music on (a value without `music`, stored before there was music, takes that default too; a stored `"music":false` keeps it off). `language` is written only when the player picks English or Español in Settings (the row exists only with the `Spanish` flag on, read by `Layout/LanguageProvider`); a language detected from the browser is not stored. Each write keeps the other fields | Browser settings |
| `hoss-whats-new` | localStorage | `src/Hoss.Ui/WhatsNewMemory.cs` (written by `Components/WhatsNewList` when the notes are shown, and by the landing page when its "New since you last played" card is dismissed) | the ids of the newest day's release notes seen, space-separated (e.g. `2026-12-14-celebrations 2026-12-14-swap-asks-trump`); no player data | Browser settings |
| `hoss-reaction-hint` | localStorage | `src/Hoss.Ui/ReactionHintMemory.cs` (read and written by `Pages/Game.razor`; only with the `QuickReactions` flag on) | the word `shown`: the reaction fan has peeked out of the player's badge once on this device (early in the first game where they can react), so it never does again; no player data | Browser settings |
| `hoss-theme` | localStorage | `src/Hoss.Ui/Theme/HossThemeProvider.razor` | `wood` or `neon` | Browser settings |
| `hoss-records` | localStorage | `src/Hoss.Ui/Records/RecordMemory.cs` (written by `Records/GameRecord` for `Components/GameWon` when a seated player's finished game is shown, and by the landing page when the remembered game turns out finished; read by `Components/RecordsSheet`); only with the `Records` flag on | the player's record on this device, folded by the pure `Records/RecordBook` from the finished games' own views: `{played, won, hossesCalled, hossesMade, doubleHossesCalled, doubleHossesMade, setsOnThem, bestComeback, streak, longestStreak, feats:[...], counted:[game codes]}`. No name, no seat token; never sent to the server | Browser settings (deleting the app) |
| `hoss-update-dismissed` | localStorage, **iOS app only** | `src/Hoss.Ui/AppVersionMemory.cs` (read and written by `Layout/AppVersionPrompt`) | the recommended version the player dismissed, e.g. `1.3.0`; no player data; never sent | Deleting the app |
| `hoss-features` | localStorage, **iOS app only** | `src/Hoss.Ui/FeatureMemory.cs` (written by `Layout/FeatureFlagsKeeper` when `FeatureFetch.FromApi`) | `{"Music":bool,"HardBot":bool,...}`: the feature flags the app last read from `GET /api/features` (docs/feature-flags.md), so it opens offline with them; no player data. The website never writes it (the server keeps the flags) | Deleting the app |
| `hoss-rating` | localStorage | `src/Hoss.Ui/ReviewAsk.cs` (only in the iOS app with `RatingPrompt` on) | how many games this device finished, the codes of the last few counted (so none counts twice) and the device-local date the App Store rating prompt was last asked for; when it is asked for, the usage event `RatingAsked` is sent; no player data | Browser settings (deleting the app) |
| `hoss-supporter` | localStorage | `src/Hoss.Ui/SupporterMemory.cs` (written after a completed optional tip) | the word `true`: this device unlocked the cosmetic Supporter card back; no tip amount or Apple transaction id | Browser settings (deleting the app) |
| `hoss-tip-prompt` | localStorage | `src/Hoss.Ui/TipPromptMemory.cs` (read and written by `SupportOffer` for `Components/GameWon` after a team win; only with the `TipJar` flag on) | `{v, winsSinceShown, shownCount, lastShownAt, lastCountedGame}`: win counter, how many times the game-won SUPPORT button has been shown, the device-local date (`YYYY-MM-DD`) it was last shown, and the last game code counted so it is never counted twice; no player data, never sent to the server | Browser settings (deleting the app) |

**Read, never kept or sent:** with the `Spanish` flag on and no language picked, `Layout/LanguageProvider` reads the
browser's preferred languages (`navigator.languages`, in `wwwroot/hoss-language.js`) once per visit to choose English or
Spanish. Nothing about it is stored, logged or sent to the server.
| `hoss-inbox-key` | sessionStorage | `src/Hoss.Ui/Pages/FeedbackInbox.razor.js` | the feedback inbox's access key, from the `#key=` link (owner only; players never open that page) | Tab close |
| `hoss-recover` | sessionStorage | `src/Hoss.Ui/Layout/ErrorCard.razor.js` (the web's `App.razor` and the iOS app's `index.html`) | the time (ms since 1970) the page last reloaded itself after the game on it stopped (#211), so it does so at most once a minute; no player data | Tab close (in the app, when iOS ends the app) |
| `.AspNetCore.Antiforgery.<id>` | session cookie | `app.UseAntiforgery()` in `src/Hoss.Web/Program.cs` (Blazor sets it on page load; `LegalPagesShould.SetNoCookieButTheAntiforgeryOne` pins that it is the only one) | a random anti-CSRF value | Browser close |
| Azure Container Apps session-affinity cookie | cookie set by the platform | `stickySessions: { affinity: 'sticky' }` in `infra/modules/workload.bicep` (SignalR state is per replica) | a routing value | Platform-defined |

Not stored: Guided and Reactions (`GameSettings`) are per circuit and reset on reload. No other sessionStorage, no
IndexedDB, no `document.cookie` in our code. `hoss-feedback.js` (sounds synthesized in the page, vibration; no audio files, nothing fetched) and `hoss-card-motion.js`
(measuring seats) send nothing; nor does `hoss-hand-drag.js` (arranging your cards): the order is kept by the page alone and stored nowhere. `hoss-music.js` (the Music switch, on by default) fetches one of two music files,
`/_content/Hoss.Ui/music/<tune>.ogg` or `.m4a`, from Hoss's own server (in the iOS app, from the app's own bundle),
only while Music is on and only after the player's first tap (the browser's rule for audio); the request carries nothing about the player, and the files are our own renders (`tools/music`). What's new (the release notes, `release-notes/*.md`) is built into `Hoss.Ui` at build
time: showing it calls no server, on the web or in the iOS app. The lobby's INVITE and COPY LINK (`Components/InviteLinks`) hand the table's link
(`/games/{id}`) to the browser's share sheet or clipboard, at the player's tap; Hoss sends it nowhere. In the Christmas season `hoss-snow.js`
(`Components/Season/Snowfall`, landing page and lobby) reads the device's tilt (`deviceorientation`; on a desktop the
mouse position) to lean the falling snow, and its motion (`devicemotion`: acceleration and rotation rate) to tell a
shake that blows up a blizzard (`hoss-blizzard.js`): read on the device, used for that moment and dropped, never kept
and never sent. iOS Safari asks first (`DeviceOrientationEvent.requestPermission`, one question for the orientation
and the motion), once, from a tap on the page's ground. The Blazor circuit (`/_blazor`) and the game hub (`/hubs/game`) carry UI events and
game updates to our own server only.

## Telemetry (only when `APPLICATIONINSIGHTS_CONNECTION_STRING` is set; Azure)

`src/Hoss.Web/Telemetry.cs`, details in [`telemetry.md`](telemetry.md). Server side only; there is no Application
Insights browser script.

- Requests (path and query, status, duration, user agent; not `/health/*`), SQL dependencies (not the routine background polling) and HTTP dependencies, Wolverine and
  Polecat spans and metrics, exceptions, standard metrics. Aggregated metrics with fixed tags and no game, seat, player
  or visit (`src/Hoss/Telemetry`): turn duration, bot queue wait and lateness, the game hub's open connections; and
  ASP.NET Core's Hosting, Kestrel and SignalR connection meters (`Telemetry.ServerMeters`).
- Logs: Warning+ from everything, Information+ from `Hoss.*`. Domain lines: `Hoss.Features.Rejection` (`RuleBroken`,
  `GameId`) and `Hoss.Telemetry.GameMilestones` (`GameCreated`, `PlayerJoined` + `Seat`/`Team`, `BotSeated` + `Seat`/`Level`,
  `HandDealt` + `HandNumber`/`Dealer` seat, `HandScored` + `Team`/`Points`, `GameWon` + `Team`, `RematchStarted` +
  `NewGameId`, `PlayerLeft` + `Seat`, `BotTookSeat` + `Seat`/`Level`, `PlayerReturned` + `Seat`, `FeedbackSubmitted` +
  `Category`/`GameId`/`Stage`/`FeedbackId`/`VisitId`, the note's random id, which links the line to the stored note). **Never a player's name, never the
  feedback text** (pinned by `Hoss.WebTests/Telemetry/DomainLogShould`).
- **The visit id** (`X-Hoss-Visit`, made per page load or app launch by `VisitClient`, kept in no storage): on request
  spans (`hoss.visit_id`, `microsoft.session.id`, i.e. `session_Id`), on the milestone and usage customEvents (`VisitId`, `session_Id`) and on the
  feedback line. Random, never derived from the player, the device or the seat.
- **The device id** (`X-Hoss-Device`, `Hoss.Shared/Features/Usage/Device`; made the first time a visit starts and kept in
  localStorage `hoss-device` by `PlayerMemory.RecallDeviceAsync`, handed to `VisitClient.UseDevice` by `Layout/VisitKeeper`):
  sent with every API call from then on; the host's `UseHossVisits` puts it on request spans (`enduser.pseudo.id`, i.e.
  `user_Id`) and runs the request from it (`VisitScope.CurrentDevice`), so `HossLogProcessor` stamps it on the milestone
  and usage customEvents (`user_Id`). Random, never derived from the player or the device; not stored with feedback or in
  the event store; kept 30 days in the diagnostics, 90 on the milestone and usage customEvents (`AppEvents`, Retention
  below). Clearing the site's data or deleting the app makes a new one.
- **Usage events** (`POST /api/usage`, `src/Hoss/Features/Usage`): a fixed event name (LEARN TO PLAY started, skipped,
  finished, each coach idea reached; a feature flag seen on or off, with the flag's name; `JoinByCode` when the landing
  page's code field opened a lobby; `InviteOpened` when the visit began on a lobby the visitor was not seated in;
  `AppVisit` once a visit in the iOS app; `LastWayBots`/`LastWayFriends`/`LastWayJoined` once a visit from `hoss-way-in`)
  and the visit id. No free text,
  no name, seat or game; rate-limited (60 a minute per visit); logged as `Hoss.Telemetry.UsageLog` (customEvent
  `Hoss.<Usage>`), **never stored** in the database. Sent from `VisitUsage` on the web and in the iOS app.
- **Blazor spans** (.NET 10's `Microsoft.AspNetCore.Components*` sources and meters): circuits, page navigations (route
  template) and the component and handler a click ran; never what a field contained.
- **A move's traceparent** on the `GameChanged` push (`GameResponse.TraceParent`, a W3C trace id, nothing about the
  player), so the players' re-reads join the move's trace.
- Milestone lines and usage events reach Application Insights as customEvents `Hoss.<Name>`; the dashboard
  (`infra/modules/telemetry-dashboard.bicep`, in the same resource group) only reads them.
- **Rate limit lines** (`Hoss.RateLimits`, [ADR 0012](decisions/0012-rate-limits.md)): the limit, the action, whether it
  was enforced, and a client tag (8 hex characters of an HMAC of the address with a random per-process salt). **Never the
  address.** The counts behind the limits are in memory only, keyed by address (or, for a web page's reads, its visit
  id), as are the live connections each address holds, and gone on restart.
- Microsoft may derive a rough location from the client IP; Application Insights does not keep the IP by default.
- Retention: the Log Analytics workspace is set to 30 days (`retentionInDays: 30` in `workload.bicep`), which covers the
  container logs but not Application Insights: Azure keeps each of its tables 90 days unless that table is set. So
  `workload.bicep` sets them one by one: `AppEvents` (the milestone and usage customEvents, with their visit and device
  ids) to 90 days, for the launch scorecard (#310, [telemetry.md](telemetry.md#launch-scorecard)), and every other one
  (`diagnosticsTables`: requests, dependencies, traces, exceptions, metrics...) to 30. The owner confirms both numbers in
  `OwnerDetails.TelemetryRetention`. Azure may take a day more to delete, and waits 30 days before it first deletes
  anything after a table's retention is shortened.
- Container console logs also go to the Container Apps environment.

## In the iOS app (`src/Hoss.Shell`)

The app runs the same pages (`Hoss.Ui`) in a web view and talks to the same server, so everything above about the
server and telemetry holds for it too. What differs:

- **Server address:** `HossApiAddress` in `Hoss.Shell.csproj` (the production site), read by `MauiProgram.ServerAddress`.
  The game's API calls and the game hub (`/hubs/game`) go there; there is no Blazor circuit (`/_blazor`) in the app.
- **Storage:** `hoss-seat`, `hoss-name`, `hoss-way-in`, `hoss-device`, `hoss-bot-level`, `hoss-lesson`, `hoss-settings`, `hoss-whats-new`, `hoss-reaction-hint`, `hoss-records`, `hoss-rating`, `hoss-theme`, `hoss-supporter`, `hoss-tip-prompt`, `hoss-features` and `hoss-update-dismissed` (the app only) are kept in the web view's localStorage, inside the app's own data; deleting
  the app removes them. `hoss-recover` is in its sessionStorage while the app runs. `hoss-inbox-key` never exists (the feedback inbox has no link in the app). No antiforgery
  cookie: the pages come from the app itself, not from the server. The HTTP client may keep the platform's affinity
  cookie, as a browser does.
- **Usage events and the visit id:** as on the web (above): the app makes a new visit id each launch and sends the
  same fixed usage events from the same code, plus `AppVisit` once a launch (the web never sends it).
- **Feature flags:** the app reads `GET /api/features` from the server when it opens and when it comes back to the
  foreground (`Layout/FeatureFlagsKeeper`, docs/feature-flags.md); the request carries no seat token and nothing about
  the player, and the answer (which features are on) is kept as `hoss-features`.
- **User agent:** a feedback note's `UserAgent` is the web view's; the server's request telemetry records the .NET HTTP
  client's (and SignalR's) user agent.
- **Links out:** privacy, support and GitHub links open in Safari (`Launcher`, the `openLink` of `AddHossUi`), where
  Safari's own policy applies. The lobby's INVITE opens the iOS share sheet (`Share`, the `share` of `AddHossUi`) with the
  table's link; what happens next is the user's choice of app. The app's page loads nothing from another site (`wwwroot/index.html`, pinned by
  `PrivacyInventoryShould.LoadNoScriptStyleOrFontFromAnotherSiteInTheIosApp`).
- **Permissions:** none asked (no camera, location, contacts, notifications, tracking). The web view's motion and
  orientation question (the snow's tilt, above) is answered by the app itself (`Platforms/iOS/MotionPermission`):
  the tilt stays on the device, so the app grants it without a prompt, and asks for the page as the snow starts, so no
  tap is needed either.
- **Apple's privacy manifest** (`Platforms/iOS/Resources/PrivacyInfo.xcprivacy`) declares Other User Content (the name),
  Gameplay Content (moves), Customer Support (feedback), purpose App Functionality; Other Diagnostic Data and
  Performance Data (server telemetry and its timings), purposes App Functionality and Analytics; and Product Interaction (the usage events above) and Device ID (the device id above), purpose Analytics.
  The last four are declared linked to the user (the telemetry keeps the device id beside a game and seat, and the
  database keeps the name typed for that seat); the first three are not. None is used for tracking. The App Store Connect answers, published by the owner on 2026-12-23, are in
  [`ios-release.md`](ios-release.md#app-privacy-published) that names the same types
  (`tests/Hoss.UiTests/Legal/PrivacyManifestShould` keeps the two in step); the owner publishes any change.

## Third parties

- **Microsoft Azure**: Container Apps (the site), Azure SQL (the event store), Application Insights / Log Analytics.
  Region: the `location` parameter (`infra/env/*.bicepparam`, default `eastus2`); the owner confirms it in
  `OwnerDetails.HostingRegion`.
- **None in the page**: fonts are self-hosted woff2 (`src/Hoss.Ui/wwwroot/fonts`, `Theme/HossFonts.cs`); MudBlazor's
  CSS/JS and Blazor's script come from our own host (`src/Hoss.Web/Components/App.razor`), and so does the music
  (`src/Hoss.Ui/wwwroot/music`). No Google Fonts, no CDN, no music or analytics or ad scripts.
- **Apple**: handles the payment for an optional tip in the iOS app (StoreKit, `src/Hoss.Shell/Platforms/iOS/NativeTips.cs`;
  only with the `TipJar` flag on). The app reads each tip's price and the purchase's id and result to finish it, stores
  only `hoss-supporter` (above), and sends our server only the usage events `TipSheetOpened` and `TipThanked`.
- **GitHub**: only when a player follows the support page's links (issues, `docs/rules.md`).
- **Ko-fi**: only when a player follows the website's tip link (`/support`, issue 305, and with `TipJar` on the Support Hoss sheet and the reconnect card's
  waiting lines; the web host's `Tips:WebLink`, Hoss's Ko-fi page by default; never in the iOS app, nor on a site page the app opens in Safari, which carries
  `from=ios`: `ExternalLinks.FromApp`). Hoss sends Ko-fi nothing; a
  tip there is between the player and Ko-fi.

## Not collected

No accounts, emails or passwords; no location, contacts, camera, microphone, payments or advertising identifiers.
