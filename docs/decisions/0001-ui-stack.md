# ADR 0001 — UI stack

**Status:** accepted · 2026-12-12 · Refs #11

## Context
Hoss needs a browser UI now and a mobile app later (MAUI Blazor Hybrid, as farkle's ADR 0008). It should
look like a sibling of HotDice (MudBlazor, dark theme, yellow primary) and stay lean: no generated client,
no extra layers.

## Decisions

**Render mode: Blazor Web App, Interactive Server, in the existing `Hoss.Web` host.** One process, no
WASM download, no second client project, no OpenAPI/Kiota pipeline. The router renders interactively
with prerender off, so each page loads once inside its circuit.

**Components in one Razor Class Library, `src/Hoss.Ui`** (pages, layout, theme, two services), not in
`Hoss.Web`. It costs one csproj, and a MAUI shell can host the same components later. No further split.

**State: a plain scoped `GameSession` service with a `Changed` event.** One circuit = one scope = one
session (name, game id, my player id, the last `GameResponse`, the last error). Pages read it and
re-render on `Changed`.
- *Fluxor* would add actions, reducers, effects and a store for a screen with about four state
  transitions. That's more code, not less.
- *BlazorState* (farkle) is the same Redux shape on MediatR-style handlers, which this repo avoids.
- Revisit only if the game screen grows state that several components mutate independently.

**API calls: `HttpClient` + `System.Net.Http.Json` with the slices' own records** (`JoinGame`,
`CreateGameResponse`, `GameResponse`, …), at the page's base address. There's no Kiota and no copied
DTOs. Calling the core in-process isn't an option: the slices are Wolverine.HTTP endpoints, not services,
and HTTP is what the mobile app will use anyway. `Hoss.Ui` references `src/Hoss` for those records for
now. When the MAUI shell arrives, move the request/response records and `Team` into a dependency-free
contracts project so the shell doesn't pull in Polecat or Wolverine.

**Realtime: `GameHubClient`**, a small class wrapping the SignalR client (`/hubs/game`,
`JoinGame(gameId, playerId?)`, a no-argument `GameChanged` push → re-GET `GET /api/games/{id}?playerId=N`).
Until the hub exists the connection fails quietly and pages refresh after their own commands. Its methods
are virtual so bUnit tests substitute it without an interface.

**Identity:** no sign-in. The seated player's id lives in the lobby URL (`?playerId=N`), so a refresh
keeps the seat.

**Screens must not scroll** at 390×844, 1280×800 and 1920×1080 (the HotDice rule). The Playwright smoke
test asserts it by checking that each full-page screenshot is exactly the viewport's size.

## Consequences
- One host to run and deploy. Server memory grows per open tab (a circuit each); that's fine at this scale.
- Tests: bUnit (`tests/Hoss.UiTests`) for components against a scripted HTTP handler. Playwright
  (`tests/Hoss.E2eTests`, `Category=E2E`, not run in CI yet) drives the real host on Testcontainers SQL Server.
