# ADR 0009: The server keeps the released app's requests working

**Status:** accepted · 2026-12-14 · built now, **enforced once the app is live** (`contracts/app-live`)

## Context
#137 moved AddBot from `POST /api/games/{id}/bots` to `POST /api/games/{id}/players/{playerId}/bots`. Production
deployed it, and the installed TestFlight build 6 (built from d2de94d, before #137) got a 404 on PLAY WITH BOTS. The
website never shows this kind of break: its pages and its server deploy together. An installed app does not: it keeps
calling the API it was built with until the person updates it, and some never do.

## Decision
**The rule.** The server keeps every request the latest released app build makes working. A change that removes or
renames a route, or makes a request's body, query or headers incompatible, keeps the old shape working (for example a
compatibility route that forwards to the slice, through the same decider and the same seat guard) until no supported
app build sends it. Enforced only once the switch is on; until then it is reported.

**The contract.** `contracts/app-api.json` lists every request the app sends: method, route template, query names,
headers, and each body field with its JSON shape (`string`, `integer`, `enum(A|B)`, `card`, a trailing `?` when it may
be null), plus the SignalR hub and the hub methods it invokes. It is generated, never edited by hand:
`tests/Hoss.WebTests/AppApi/AppApiRecorder` drives every API call of `GameSession` (the one class of `Hoss.Ui` that talks
to the server, in the website and the app alike) against a recording handler. `AppApiContractShould` fails when the
committed file is not what today's code sends, like the codegen drift check, and when a new `GameSession` call is not
driven. Refresh it with:

```bash
HOSS_APP_API=write dotnet test tests/Hoss.WebTests --filter "FullyQualifiedName~AppApiContractShould"
```

**The released baseline.** `contracts/app-api.released.json` is that contract as it was when an app build was
released, with `release` naming the build. It is recorded from a checkout of the commit the build was made from, at
the moment the build goes to the people who will keep it installed (the App Store; a TestFlight build testers rely on):

```bash
HOSS_APP_API_RELEASE="App Store 1.0 (build 9, abc1234)" HOSS_APP_API=write \
  dotnet test tests/Hoss.WebTests --filter "FullyQualifiedName~AppApiContractShould"
# then copy contracts/app-api.released.json to main in a PR
```

It was seeded from TestFlight build 6 (d2de94d), which reported one break, the old AddBot route; it was re-recorded from
TestFlight build 76 (61eff67), the build the internal testers keep installed, so the report is clean and a new break
stands out.

**The check ("App API compatibility").** `AppApiCheckShould` (in `Hoss.WebTests`, on the integration host) reads the
server's route table from ASP.NET's `EndpointDataSource`, where every Wolverine endpoint carries its `HttpChain`
(`ServerApi`), and checks each released request (`AppApiCompatibility.Check`). A request breaks when:
- no route has its path shape (literal segments, any case; a placeholder per route value whatever its name or
  constraint), or the route no longer answers its method;
- the server no longer reads a query value it sends, or needs one (a non-nullable value type) it does not send;
- the server needs a header it does not send: one a guard reads (a `Before` middleware such as `SeatGuard`, or an
  endpoint's own `Before`) or a non-nullable `[FromHeader]`;
- the body: the server no longer reads one, now reads one the app does not send, no longer reads a field, reads a
  field as another shape, dropped an enum name the app sends, or needs (non-nullable, no default) a field the app does
  not send;
- the hub is not mapped at its path, or has no method by that name taking those arguments.

Adding things never breaks: a new route, an optional field or header, a new enum name, a header the server ignores.
The same test also checks today's contract against today's server (always enforced: the website runs it).

**The switch.** `contracts/app-live`, one committed line, `off` or `on` (reviewable in the PR that flips it). Off, the
check runs on every PR and CI's **App API compatibility** step (Build & test) writes what would break to the job
summary and a warning, but never fails. On, a break fails the integration tests, and so the PR. It goes on when the app
goes live in the App Store ([docs/ios-release.md](../ios-release.md#when-the-app-goes-live)); one switch turns on both
the rule and the check.

## Why not
- **A hand-maintained list of endpoints**: drifts from what the app really sends; the recorder reads the calls.
- **OpenAPI and a diff tool**: a new package and a document the server does not otherwise need; and the question is
  "what does the shipped app send", which only the app's code answers.
- **Replaying requests against a running server**: slower and needs game state for every call; route, body and header
  compatibility is decidable from the endpoint metadata.
- **A repository variable for the switch**: invisible in review and in the code's history.
- **A compatibility route for AddBot now**: the owner chose to keep the app pre-release; build 8 already has the new
  route. Once live, such a route is the way.

## Consequences
- A PR that changes what `GameSession` sends also changes `contracts/app-api.json` in the same PR, visible in review.
- Not checked: what the app reads from responses (fields renamed or removed in `GameResponse` and friends) and
  headers a handler reads from `HttpContext` by hand. The rule still covers them; review does the checking.
- A compatibility route stays until the released baseline (and every build still supported) no longer sends the old
  shape; then it is removed, and the check says nothing.
