# iOS release: GitHub to TestFlight

How the iOS app (`src/Hoss.Shell`) gets from a merge to an internal tester's phone, what it needs, and what to do when
it breaks. The decision behind the placeholder app and keeping the shell out of `Hoss.sln` is
[ADR 0007](decisions/0007-ios-shell-placeholder.md). Adapted from `david-acm/farkle`'s pipeline, made leaner.

```
push to main touching src/Hoss.Shell/** or the iOS pipeline, or Actions → "iOS release (TestFlight)" → Run workflow
  plan        ubuntu, no secrets       the variables are set and well-formed; `testflight` has a required reviewer and
                                       deploys from main only; `ios-signing` deploys from main only. Otherwise it FAILS:
                                       nothing is built or uploaded.
  build       xcode-27, env ios-signing   signed .ipa (CFBundleVersion = run number) → artifact hoss-ios-<build> (14 days)
  testflight  macos-latest, env testflight  ⏸ waits for the owner's approval ▶ altool upload ▶ waits (≤ 30 min) until
                                       App Store Connect has processed it and TestFlight says READY_FOR_BETA_TESTING
```

PRs that touch the app or the pipeline also get **iOS shell** (`ios-shell.yml`): an unsigned simulator compile, no
secrets. Web-only PRs run no macOS job. The scripts' logic is tested on Linux in CI's **Build & test** job
(`tests/scripts/ios-release.test.sh`, `tests/scripts/select-xcode.test.sh`, with fake `gh`/`xcrun`/`curl`).

## Secrets and variables

| Name | Kind | Where | Value |
|---|---|---|---|
| `ASC_API_KEY_P8` | **secret** | **environment `testflight`** | the full text of `AuthKey_<KEY_ID>.p8`, with its `BEGIN`/`END` lines |
| `IOS_DIST_CERT_P12_BASE64` | **secret** | **environment `ios-signing`** | base64 of the Apple Distribution certificate's `.p12` |
| `IOS_DIST_CERT_PASSWORD` | **secret** | **environment `ios-signing`** | the `.p12` export password |
| `IOS_PROVISIONING_PROFILE_BASE64` | **secret** | **environment `ios-signing`** | base64 of the App Store provisioning profile (`.mobileprovision`) |
| `ASC_KEY_ID` | variable | repository | the App Store Connect API key's Key ID (10 characters) |
| `ASC_ISSUER_ID` | variable | repository | the Issuer ID (a UUID, top of the API keys page) |
| `IOS_BUNDLE_ID` | variable | repository | `com.davidacm.hoss` |
| `IOS_MARKETING_VERSION` | variable (optional) | repository | the version people see, e.g. `1.1`; default `1.0` |
| `ASC_PROCESSING_TIMEOUT_SECONDS` | variable (optional) | repository | how long to wait for Apple's processing; default `1800` |

Why this split:
- The **ids are variables**: `plan` reads them before any approval, and they are useless without the key.
- The **upload key** is in `testflight`, so GitHub gives it only to a job a reviewer approved, on `main`.
- The **signing material** is in `ios-signing`: on `main` only, with no approval, so the build runs before the gate
  and the approval click is the last step before the upload. The build job (which restores and runs NuGet packages)
  never holds the upload key. Farkle keeps the signing material in repository secrets; an environment limited to
  `main` is tighter (no other branch's workflow can read it).
- GitHub creates an environment that a workflow names but that doesn't exist **on first use, without protection**.
  Create both environments with their rules **before** setting their secrets; `plan` refuses to run if either rule is
  missing.

Set secrets from a file or stdin, never as a command-line value: `gh secret set NAME --env testflight < file`.

## One-time setup

**Apple** (owner: payment, agreements, tax and banking, personal details, legal declarations):
1. Apple Developer Program membership active, on the owner's **personal (Individual) team**, never an employer's team:
   the team is the App Store seller and owns the app. An Apple Account can be on several teams, so check the team
   switcher (top right of the Developer portal and App Store Connect) before creating anything. The Paid Apps
   agreement isn't needed for TestFlight.
2. Developer portal → Identifiers: App ID `com.davidacm.hoss` (explicit, no capabilities beyond In-App Purchase, which
   Apple turns on for every App ID).
3. App Store Connect → Apps → New app: iOS, English (U.S.), bundle id `com.davidacm.hoss`, SKU `hoss-ios`. The store
   name must be unique and **Hoss** was taken, so the record is **Hoss: Card Game**. The name under the icon comes
   from the app (`ApplicationTitle`, "Hoss"), not from this record; the store name can change before a public release.
4. Certificates: an **Apple Distribution** certificate (CSR from Keychain Access); export it with its private key as a
   `.p12` with a strong random password. Profiles: an **App Store Connect** distribution profile for `com.davidacm.hoss`
   with that certificate.
5. App Store Connect → Users and Access → Integrations → App Store Connect API: the owner clicks **Request Access**
   once (it accepts Apple's API terms). Then a **Team key**, role **Developer** (the
   least role that uploads builds; use App Manager only if Apple refuses the upload). Note the Key ID and the Issuer ID.
   **The `.p8` downloads once.**
6. TestFlight → Internal Testing → a group (`Hoss team`) with **automatic distribution** on, and the owner as tester.

**GitHub** (Settings → Environments, Secrets and variables):
1. Environment `testflight`: Required reviewers = the owner; Deployment branches = Selected branches, rule `main`.
2. Environment `ios-signing`: no reviewer; Deployment branches = Selected branches, rule `main`.
3. The secrets and variables in the table above. Then delete the local `.p8`, `.p12`, `.mobileprovision` and every
   base64 copy (`rm -P` on macOS); keep the `.p12` password and the `.p12` itself in a password manager if you want to
   reuse the certificate.

## Current setup

None of these is secret; the key, certificate and profile themselves are, and live only in the GitHub environments.

| What | Value |
|---|---|
| Apple team | David Chaparro Montenegro (Individual), Team ID `S742ZD4BF2` |
| App Store Connect app | **Hoss: Card Game**, Apple ID `6846854536`, SKU `hoss-ios` |
| Bundle ID | `com.davidacm.hoss` |
| Distribution certificate | Apple Distribution, id `SRPP6R42GN`, expires **2027-12-13** |
| Provisioning profile | **Hoss App Store** (App Store), id `8KGKHUT3P9`, expires **2027-12-13** |
| API key | **Hoss GitHub TestFlight**, Team key, role Developer, Key ID `2Y3PY6KS32` |
| Issuer ID | `daa56025-d1af-42ab-aa48-9ac93e455bfe` |
| TestFlight group | **Hoss team** (internal, automatic distribution), the owner as tester |

The certificate and the profile expire together on 2027-12-13: rotate both before then ([Rotation](#rotation)). The
`.p12` and its password were not kept outside GitHub, so rotation means a new certificate, not a re-export.

## Releasing

1. Merge a change under `src/Hoss.Shell/**` (or the pipeline) to `main`, or run **iOS release (TestFlight)** from the
   Actions tab on `main`.
2. `plan` and `build` run (about 10–15 minutes). The run then shows **Review deployments** for `testflight`: approve it.
3. `testflight` uploads, then waits for Apple. Green means the build is **Ready to Test**; with automatic
   distribution the internal group gets it in the TestFlight app.
4. Nothing to approve? `plan` failed: its summary says what is missing.

External testers (Beta App Review), the App Privacy answers, the age rating and the App Store release are the
owner's, by hand in App Store Connect.

## Versioning

- `CFBundleVersion` (`ApplicationVersion`) = **`github.run_number` of `ios-release.yml`**. It only goes up, and App
  Store Connect requires a new one for every upload of the same version. Set by `.github/scripts/ios-version.sh`.
  - **Re-running a run** reuses its number: Apple refuses the upload ("bundle version already used"). Start a new run.
  - Renaming or recreating the workflow file restarts its run numbers: raise `IOS_MARKETING_VERSION` at the same
    time, since build numbers only need to rise within one version.
- `CFBundleShortVersionString` (`ApplicationDisplayVersion`) = `IOS_MARKETING_VERSION`, default `1.0`: one to three
  period-separated integers.
- The app shows both on its screen: "Version 1.0 (build 12)".

## Rotation

- **Distribution certificate** (expires after a year): create a new one, then a new profile with it; replace
  `IOS_DIST_CERT_P12_BASE64`, `IOS_DIST_CERT_PASSWORD` and `IOS_PROVISIONING_PROFILE_BASE64` in `ios-signing`; run the
  release; then revoke the old certificate.
- **Provisioning profile** (expires with its certificate, or when the App ID changes): regenerate it, replace
  `IOS_PROVISIONING_PROFILE_BASE64`.
- **API key** (on a leak, or yearly): generate a new Team key; set `ASC_API_KEY_P8` in `testflight` and `ASC_KEY_ID`;
  run the release; revoke the old key.

```bash
base64 -i dist.p12 | gh secret set IOS_DIST_CERT_P12_BASE64 --env ios-signing -R david-acm/hoss
base64 -i Hoss_AppStore.mobileprovision | gh secret set IOS_PROVISIONING_PROFILE_BASE64 --env ios-signing -R david-acm/hoss
gh secret set ASC_API_KEY_P8 --env testflight -R david-acm/hoss < AuthKey_XXXXXXXXXX.p8
```

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| `plan`: "Environment … does not exist / has no required reviewer / must allow deployments from main only" | Fix the environment in Settings → Environments, then run again. |
| setup-maui: "Required Xcode not installed" | The newest iOS workload wants an Xcode the `xcode-27` image lacks. Use the runner image that ships it (change `runs-on` in `ios-build.yml`). |
| Build: "The profile … is for X, not Y" | The provisioning profile is for another App ID: regenerate it for `IOS_BUNDLE_ID`. |
| Build: "No 'Apple Distribution' identity" | The `.p12` is wrong, expired or revoked: rotate the certificate. |
| altool: "bundle version already used" | A re-run of an uploaded run: start a new run. |
| altool: 401 / "not authorized" | Wrong `ASC_KEY_ID`/`ASC_ISSUER_ID`, a revoked key, or a role too low: check the key, or use App Manager. |
| Check: "still PROCESSING after 1800s" | Apple is slow: look in TestFlight before running again (the build may still arrive). |
| Check: `MISSING_EXPORT_COMPLIANCE` | `ITSAppUsesNonExemptEncryption` is missing from `Info.plist`. |
| Apple email "ITMS-91053: Missing API declaration" | Add the reason to `Platforms/iOS/Resources/PrivacyInfo.xcprivacy`. |
| MT7199 / launch crash on iOS 27 | The scene manifest or `SceneDelegate` is missing (`Info.plist`, `Platforms/iOS/SceneDelegate.cs`). |

Locally (a Mac with Xcode and the maui-ios workload; the local Xcode must match the workload's iOS SDK):

```bash
dotnet build src/Hoss.Shell/Hoss.Shell.csproj -f net10.0-ios -r iossimulator-arm64 -p:ApplicationVersion=7
xcrun simctl install booted src/Hoss.Shell/bin/Debug/net10.0-ios/iossimulator-arm64/Hoss.Shell.app
xcrun simctl launch booted com.davidacm.hoss
```

## App Privacy (draft for the owner; not submitted)

App Store Connect asks this per app, not per build; TestFlight internal testing doesn't need it.

- **The placeholder app** (today): **Data Not Collected.** It makes no network calls and stores nothing.
- **With the game** (from [`privacy-inventory.md`](privacy-inventory.md)), a draft to review when it ships:
  - *User Content → Other User Content*: the player name typed to join a table (shown to the table; not linked to an
    identity; not tracking; purpose: App Functionality).
  - *User Content → Customer Support*: the optional feedback message, with its context (page, game, stage, theme,
    viewport, device user agent) (App Functionality; not linked; not tracking).
  - *Diagnostics → Performance Data / Other Diagnostic Data*: server-side request telemetry (status, duration, user
    agent) in Application Insights, only where enabled (App Functionality / Analytics; not linked; not tracking).
  - Not collected: contact info, location, identifiers, purchases, usage tracking, contacts, health, financial info.
  - Stored on the device (the seat and its token, the theme in the web view's localStorage) is not "collected" in
    Apple's sense, since it never leaves the device except as the game's own calls.

## Next: the game screens

The next step (another task) puts `Hoss.Ui` into this app. What that work needs, found while building this pipeline:

1. **Project references.** `Hoss.Ui` references `src/Hoss` (the server core), which has `<FrameworkReference
   Include="Microsoft.AspNetCore.App" />` plus Polecat and Wolverine. ASP.NET Core has no iOS runtime pack, so the shell
   most likely can't reference `Hoss.Ui` as it is (expected from how the SDK resolves framework references; not yet
   proven by a build). What the UI uses from `Hoss` is `Hoss.Domain` (pure: no server usings) and the request/response
   records in `Features/*` (`GameResponse`, `JoinGame`, `SubmitFeedback`, …, next to their Wolverine endpoints). A
   likely fix is a pure project (domain + those records, same namespaces, so no wire or stored-event change) that both
   `Hoss` and `Hoss.Ui` reference. That is a sizeable refactor: ask the owner first.
2. **The API address.** `HossUi.cs` sets `GameSession`'s `HttpClient.BaseAddress` from `NavigationManager.BaseUri`, and
   `GameHubClient` builds the hub URL with `navigation.ToAbsoluteUri("hubs/game")`. In a `BlazorWebView` that is the
   web view's own origin (`app://0.0.0.1/`), not the server. Both need one host-supplied base address (production:
   `https://ca-hoss-web-prod.proudriver-b3ea80e9.centralus.azurecontainerapps.io`, configurable), with the web app
   keeping its current behaviour.
3. **What `App.razor` does that `wwwroot/index.html` must do:** load `_content/Hoss.Ui/hoss-card-motion.js` **before**
   `_framework/blazor.webview.js`, MudBlazor's CSS and JS, and the scoped CSS bundle (`Hoss.Shell.styles.css` here,
   not `Hoss.Web.styles.css`); `<meta name="color-scheme" content="dark">`; the root component becomes `Hoss.Ui`'s
   `Routes`.
4. **Server-only pieces:** `Layout/ReconnectModal` is Blazor Server's circuit reconnect UI (no circuit in a web view;
   `GameSession`'s `Unreachable`/`AnswerLost` already cover a lost network). The feedback inbox page is the owner's and
   needs no place in the app.
5. **Links:** the privacy and support pages open in a new tab (`target="_blank"`) from the landing page and the info
   sheet. In a web view, decide whether they open inside the app or in Safari (an external link opens Safari).
6. **Privacy, in the same PR:** the feedback's `UserAgent` becomes WKWebView's; the seat token and theme live in the
   web view's localStorage; the app calls the production API. Update `privacy-inventory.md`, `Privacy.razor`, the
   `PrivacyInfo.xcprivacy` manifest, and the App Privacy answers above.
7. **Server side:** the .NET `HttpClient` and SignalR client in the app are not browsers, so CORS doesn't apply;
   `UseAntiforgery` only guards form posts. The platform's session-affinity cookie isn't kept by a plain `HttpClient`,
   which is fine with one replica ([ADR 0006](decisions/0006-one-app-copy.md)). Check the hub's WebSocket from a phone
   network.
8. **Pipeline:** add `src/Hoss.Ui/**` and `src/Hoss/**` (or the new pure project) to the paths of `ios-release.yml` and
   `ios-shell.yml`. The shell is not in `Hoss.sln`, so `security.yml`'s vulnerable-package scan doesn't see it: with
   the local maui-ios 10.0.20 workload, restore warns NU1903 on `Microsoft.Extensions.Validation` 10.0.0 (transitive,
   from `Microsoft.AspNetCore.Components.WebView.Maui`); check it on the current workload.
