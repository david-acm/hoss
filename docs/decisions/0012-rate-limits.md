# ADR 0012: Rate limits, per client and overall, logged before they bite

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

Reads and seat moves are not limited: a seat move needs the seat's token and the game's rules bound it. Windows are
fixed and aligned to UTC (a minute on the minute, a day at midnight). A request counts against every limit of its action
only when it fits all of them, so a refused request uses nothing. `Connect` is a rate of new connections rather than a
count of open ones: a socket refused by a concurrency limit would fall back to long polling and slip past it.

**A client is the ingress's address** (`ClientAddress`): the last `X-Forwarded-For` entry, else the connection's.

**The web pages' own calls skip the per-client limits** (`RelayKey`, in `Hoss.Shared`). The web host makes one
256-bit random key per process at startup; `AddHossUi` adds it to every `GameSession`'s client as `X-Hoss-Relay`, and a
request that proves it (constant-time) is counted against the overall limits only. A web player driving the page is
held by `Connect` (their browser's own address), and every page call still counts overall. The iOS app has no key: its
calls come from the device, so they are counted per client. A script calling the API directly is counted per client.

**Log first, then enforce: the `RateLimits` flag** (`HossFeatures`, default off; docs/feature-flags.md).
- **Off:** the request goes through, and the first refusal per limit, client and window is logged as one Warning
  (`Hoss.RateLimits`: `Limit`, `Action`, `Client`, `Enforced`), so the numbers can be tuned from real traffic.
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
  generous; the log-only week shows whether they need to move.
- During a deploy's revision overlap (ADR 0006) a page's call can land on the other copy, whose key differs, and is then
  counted per client against the host's address. That lasts seconds, and while the flag is off it only logs.
- A new limited request is a line in `RateLimitRules.ActionFor` and its limits; nothing else changes. Raising
  `maxReplicas` would need shared counts (each copy would otherwise allow the full limit).
- Adding a response status to existing requests doesn't break the released iOS app's requests (ADR 0009); an older app
  shows its generic error for a 429.
