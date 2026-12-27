# ADR 0012: Rate limits, per client and overall, on in production

**Status:** accepted · 2026-12-17 (owner decision, production readiness assessment #295: options A + B)

## Context
Nothing limited how fast anyone could open games, take seats, send feedback or open page connections. Each of those
writes to the Basic database (2 GB, 30 workers) or holds a Blazor circuit's memory on the one 0.5 vCPU replica, so one
script could fill the database, starve real tables or run through the budget. Only usage events (`UsageThrottle`) and
reactions (`ReactionThrottle`) were limited.

Two facts shape the design:
- **The web pages' API calls come from the server, not the browser.** A page's `GameSession` runs in the circuit,
  inside the web host, and calls the API through the public address (ADR 0006). Every web player's `/api` request
  arrives from the host's own outbound address, so a plain per-address limit would count all web players as one client.
- **The real address is the ingress's.** The Container Apps ingress appends the caller's address to
  `X-Forwarded-For`; the earlier entries are whatever the caller sent.

Options weighed (#295): (A) overall caps per action; (B) per-client limits with ASP.NET's limiter; (C) Azure Front
Door with WAF rate rules (about $35+/month, over the whole $20 budget); (D) a challenge such as Turnstile (friction, a
third party that sees every visitor, awkward in the iOS app). The owner chose **A + B**.

## Decision
**What is limited** (`src/Hoss/RateLimits/RateLimitRules.cs`, numbers pinned by `RateLimitRulesShould`):

| Action | Requests | Per client | Overall |
|---|---|---|---|
| `OpenGame` | `POST /api/games`, `/api/games/with-bots`, `/api/games/{id}/players/{playerId}/rematch` | 10 a minute, 60 an hour | — (the table limits) |
| `Join` | `POST /api/games/{id}/players` | 30 a minute | — |
| `Feedback` | `POST /api/feedback` | 5 in 10 minutes, 20 a day | 200 a day |
| `Connect` | `POST /_blazor/negotiate` (a page's live connection) | 60 a minute | — |
| `Read` | `GET /api/games/{id}` | 600 a minute (per page for the web pages' own calls) | — |
| `Live` | live connections held at once: a Blazor circuit or a game-hub connection | 30 at once | — |

Seat moves are not limited: a seat move needs the seat's token and the game's rules bound it. Windows are
fixed and aligned to UTC (a minute on the minute, a day at midnight). A request counts against every limit of its action
only when it fits all of them, so a refused request uses nothing. `Connect` is a rate of new connections rather than a
count of open ones: a socket refused by a concurrency limit would fall back to long polling and slip past it.

**A client is the ingress's address** (`ClientAddress`): the last `X-Forwarded-For` entry, else the connection's.

**Reads and live connections** (owner decision, 2026-12-22, on review of this PR). Reads are what load the Basic
database, so a client may read a game 600 times a minute: a busy table's seat reads a few times a second at most, and a
household's devices at one table share 10 a second. The web pages' reads all come from the host, so they are counted per
page, by the visit id the host's own session sends (`X-Hoss-Visit`, `RateLimitRules.ClientOf`): a page can't change it,
and a new page is a new circuit, held by `Connect`. **Live connections** are counted while their transport request is
open (a WebSocket or event stream for the connection's life, a long poll most of it; `LiveConnections`), and a client
holding 30 is refused at the `negotiate` that would open another, before SignalR picks a transport, so a refusal can't
fall back to long polling. A browser tab is one circuit and the app one hub connection, so a household or a classroom on
one address stays well under it. The web host's own game-hub connections (one per circuit) prove the relay key
(`GameHubClient.Prepare`) and aren't counted: the circuits are.

**The web pages' own calls skip the per-client limits** (`RelayKey`, in `Hoss.Shared`). The web host makes one
256-bit random key per process at startup; `AddHossUi` adds it to every visit's client (`VisitClient`) as `X-Hoss-Relay`, and a
request that proves it (constant-time) is counted against the overall limits only. A web player driving the page is
held by `Connect` (their browser's own address), and every page call still counts overall. The iOS app has no key: its
calls come from the device, so they are counted per client. A script calling the API directly is counted per client.

**On in production: the `RateLimits` flag** (`HossFeatures`, default **on**, owner decision 2026-12-22, after the
staging load tests; docs/feature-flags.md). Staging and dev pin it off in their `appSettings`, so load tests are never
refused, and so do the test hosts; a flag in the shared store wins over both.
- **Off:** the request goes through, and the first refusal per limit, client and window is logged as one Warning
  (`Hoss.RateLimits`: `Limit`, `Action`, `Client`, `Enforced`).
- **On:** a refused request answers **429** with a `TooManyRequests` ProblemDetails and `Retry-After` (seconds to the end
  of the window). The page says "Too many tries. Wait a minute and try again." (in Spanish too).

**Never the address in the log.** `Client` is 8 hex characters of an HMAC-SHA256 of the address with a per-process
random salt: lines from one client group together for the process's lifetime, but can't be traced to an address.

**Memory is bounded.** Counts live in memory (one app copy, ADR 0006; a restart forgets them). Each limit keeps at most
`RequestBudget.MaxClients` (50,000) clients; past that, past windows are dropped first, and a new client that still
doesn't fit is counted overall only.

## Consequences
- **Opening games has no overall cap** (owner decision, 2026-12-22, on review of this PR). An overall cap of 300 an hour
  let a handful of addresses, each inside its own per-client limit, stop new games for everyone until the hour ended. The
  table limits (#410, docs/table-limits.md) now bound the tables in play, which is what guards the database, so
  `OpenGame` keeps only its per-client limits. The web pages' own calls, counted overall only, are then held by
  `Connect` and the table limits alone.
- An attacker can still use up feedback's overall cap: feedback stops for everyone until the day ends. Games are
  untouched, and the database and budget are safe.
- Many players can share an address (school Wi-Fi, mobile carriers, a family's router), so the per-client numbers are
  generous; the `Hoss.RateLimits` lines (runbook) show whether they need to move, and switching the flag off in the
  store stops refusing within about five minutes.
- During a deploy's revision overlap (ADR 0006) a page's call can land on the other copy, whose key differs, and is then
  counted per client against the host's address (its reads, and its game-hub connections against the 30). That lasts
  seconds, and at today's traffic stays far under the limits.
- A new limited request is a line in `RateLimitRules.ActionFor` and its limits; nothing else changes. Raising
  `maxReplicas` would need shared counts (each copy would otherwise allow the full limit).
- Adding a response status to existing requests doesn't break the released iOS app's requests (ADR 0009); an older app
  shows its generic error for a 429.
