# ADR 0008: Hoss.Shared, so the UI can run in the iOS app

**Status:** proposed · 2026-12-13 (Refs #17)

## Context
The iOS app (#17, [ADR 0007](0007-ios-shell-placeholder.md)) is a .NET MAUI Blazor Hybrid shell that should host the
same `Hoss.Ui` components as the web. `Hoss.Ui` referenced `src/Hoss`, the server core, for its request/response records
and domain types; `Hoss` carries `<FrameworkReference Include="Microsoft.AspNetCore.App" />`, Polecat and Wolverine.
ASP.NET Core has no iOS runtime pack, so an iOS app can't reference `Hoss.Ui` while it references `Hoss`.

What the UI actually used from `Hoss`: the pure domain types (`Card`, `Suit`, `Rank`, `Trumps`, `BidRules`, `HandScore`,
`Team`, `Seat`, ids, `GameStage`, `BotLevel`, `FeedbackCategory`, `PartnerCardRequest`, the `IHossError` records), the
slices' command/body and response records (`GameResponse`, `JoinGame`, `CardRequest`, …, `FeedbackInboxResponse` and
`FeedbackNote`), and a few constants (`SeatToken.Header`, `InboxKey.Header`, the feedback length limit, the
`SeatTokenRequired` and `DatabaseUnavailable` ProblemDetails titles). The UI also built its `HttpClient` with
`IHttpClientFactory` (`Microsoft.Extensions.Http`, which came in through the shared framework) and took the API and hub
address from `NavigationManager`, which in a web view is the app's own origin (`app://0.0.0.1/`).

## Decision
- **`src/Hoss.Shared`**: one plain `net10.0` project, no package and no framework reference. It holds the pure domain
  types above and every slice's `<Command>.cs` and `<Command>Response.cs` (the wire records), in the same folders and
  **the same namespaces** (`Hoss.Domain`, `Hoss.Features.<Slice>`). Both `Hoss` and `Hoss.Ui` reference it; `Hoss.Ui`
  no longer references `Hoss`. Deciders, endpoints, events (`HossEvents`, `FeedbackEvents`), `HossGame`, `Deck`,
  `Seating`, `Trick` and the bots stay in `Hoss`.
- Splits where a type mixed the two sides:
  - `FeedbackNote` is a plain record; its Polecat `Create(IEvent<…>)` moved to `FeedbackNoteProjection`, registered
    Inline with the projection's name kept as `FeedbackNote`. The document type, its table and index are unchanged.
  - `SeatToken` (header, `New`, `Hash`) is shared; `Proves` became `SeatedPlayer.Proves(token)` in `Hoss`.
  - `ProblemTitles` holds the two non-rule ProblemDetails titles; `SeatGuard.Title` and `DatabaseUnavailable.Title`
    point at them. `SubmitFeedback.MaxMessageLength`/`MaxContextLength`; the decider's constants point at them.
- **The API address is a host setting.** `ApiAddress` is the host's own, for every page alike: the iOS app passes the
  server's to `AddHossUi(apiAddress, openLink)`; the web host registers its own (`Hoss.Web/HostApiAddress`: the
  `Api:Address` setting, else the address it listens on; #477, until then the page's own origin). `GameSession`'s
  `HttpClient`, `GameHubClient`'s hub URL and `ConnectionStatus` resolve against it. Every session shares one
  `HttpClientHandler` (each platform's own HTTP stack: `SocketsHttpHandler` on the server, the native one on iOS) in
  place of `IHttpClientFactory`.
- **Links out of the game are a host setting too.** `ExternalLinks` / `Components/ExternalLink` render GitHub and the
  table's privacy/support links as a new tab on the web; a host with no tabs passes `openLink` and gets the address
  (a site path resolved against the site's address: the app's `apiAddress`, the page's origin on the web) to open in
  the system browser. The landing page's privacy/support links stay plain in-app links.
- **Guarded** by `Hoss.UiTests/PortableUiShould`: `Hoss.Ui` references no `Hoss`, Polecat, Wolverine, JasperFx, SqlClient
  or ASP.NET Core assembly beyond the components and the SignalR client; `Hoss.Shared` references only the base class
  library; neither project file names a framework reference or a server project; and no file in `Hoss.Ui` picks a
  render mode.

## Why not
- **A generated client (Kiota/NSwag)** or **hand-written DTOs in the UI**: two copies of the wire format to keep in step.
  The repo's rule is that the records are the slices' own.
- **Only the records the UI uses**: a slice would then have its records in two places depending on who reads them.
  "A slice's command and response records live in Hoss.Shared" is one rule.
- **Moving the inbox page to `Hoss.Web`** to keep `FeedbackNote` server-side: more churn (page, CSS, JS, tests) for the
  same result; the page is unreachable in the app anyway (no link to it, no address bar).

## Consequences
- **No wire, endpoint or stored-event change.** System.Text.Json writes the same JSON whatever assembly a record is in;
  events keep their types and assembly (their `dotnet_type` is unchanged). Polecat reads a non-hierarchy document as
  the requested type, so `FeedbackNote` rows written before the move still load. `codegen write` shows no drift.
- A new slice puts `<Command>.cs` and `<Command>Response.cs` in `src/Hoss.Shared/Features/<Slice>/`, the decider and
  endpoint in `src/Hoss/Features/<Slice>/`.
- Server-only UI stays out of the app by construction: render modes and the Blazor Server reconnect modal are only
  used by `Hoss.Web/Components/App.razor`, which the app replaces with its own `wwwroot/index.html`.

## What the app's `index.html` loads (what `App.razor` does today)
In `<head>`: `<meta charset="utf-8">`, the viewport meta (`width=device-width, initial-scale=1.0`, plus
`viewport-fit=cover` if the app draws under the notch), `<meta name="color-scheme" content="dark">`, `<base href="/">`,
`_content/MudBlazor/MudBlazor.min.css` and the app's scoped-CSS bundle (`Hoss.Shell.styles.css`, which carries
`Hoss.Ui`'s component styles). The root component is `Hoss.Ui`'s `Routes` (with `HeadOutlet`). In `<body>`, in this
order: `_content/Hoss.Ui/hoss-card-motion.js` (before Blazor, so it sees the first cards), `_framework/blazor.webview.js`,
`_content/MudBlazor/MudBlazor.min.js`. Loaded by the components themselves, nothing to add: the fonts
(`_content/Hoss.Ui/fonts/*.woff2`, `@font-face` from `HossThemeProvider`), `_content/Hoss.Ui/hoss-feedback.js`
(`Game`), `_content/Hoss.Ui/Layout/FeedbackButton.razor.js` and `Pages/FeedbackInbox.razor.js`. Not in the app:
`Layout/ReconnectModal` (+ its `.razor.js`), which is Blazor Server's circuit UI; a lost network is already worded by
`GameSession` (`Unreachable`, `AnswerLost`) and the hub client reconnects on its own.
