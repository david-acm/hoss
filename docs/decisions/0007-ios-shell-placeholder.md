# ADR 0007: The iOS app ships a placeholder first, outside Hoss.sln

**Status:** accepted · 2026-12-13 (#17)

## Context
Hoss will be a .NET MAUI Blazor Hybrid app that hosts the same `Hoss.Ui` components in a native web view (#17, as
Farkle's ADR 0008). Two problems are independent: the release pipeline (Apple identity, signing, the approval gate,
TestFlight) and putting the game's components into a web view (the API address, project references, privacy). Doing
both in one change makes each failure harder to place.

## Decision
- **Pipeline first, with a placeholder app.** `src/Hoss.Shell` is a MAUI Blazor Hybrid app with the real identity
  (bundle id, name, version scheme) and one Razor screen showing its version and build. It makes no network calls,
  stores nothing and doesn't reference `Hoss.Ui`, so the first TestFlight builds raise no privacy questions. Being
  Blazor Hybrid already, the game step only adds the reference and wiring; the app's type doesn't change.
- **The shell stays out of `Hoss.sln`.** Only macOS with the maui-ios workload can build it. Linux CI keeps building
  and testing the solution without MAUI; the shell has its own workflows (`ios-shell.yml`, `ios-release.yml`) that run
  only when it or its pipeline changes.
- The release workflow is gated: signing material in the `ios-signing` environment (main only), the upload key in
  `testflight` (main only, a required reviewer), and a `plan` job that fails closed when either is missing.
  *Superseded in part (2026-12-14):* the approval step was dropped (TestFlight builds reach only the owner's internal
  testers) and the release became one macOS job in `ios-signing`, which now also holds the upload key; the `plan` job
  still fails closed. See [docs/ios-release.md](../ios-release.md).

## Consequences
- `dotnet build Hoss.sln` and the test suites never build the shell. Its compile check is the `iOS shell` PR job.
- The game step must solve the API base address (`HossUi.cs` uses `NavigationManager.BaseUri`, which is the web view
  inside the app) and `Hoss.Ui`'s reference to the server core; ADR 0008 and
  `docs/ios-release.md#the-game-in-the-app` say how that was done.
- The real icon replaces two SVGs in `src/Hoss.Shell/Resources`; nothing else changes.
