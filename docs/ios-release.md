# iOS release: GitHub to TestFlight

How the iOS app (`src/Hoss.Shell`) gets from a merge to an internal tester's phone, what it needs, and what to do when
it breaks. The decision behind the first (placeholder) app and keeping the shell out of `Hoss.sln` is
[ADR 0007](decisions/0007-ios-shell-placeholder.md); the app now runs the game ([The game in the app](#the-game-in-the-app)). Adapted from `david-acm/farkle`'s pipeline, made leaner.

```
push to main touching src/Hoss.Shell/**, src/Hoss.Ui/**, src/Hoss.Shared/** or the iOS pipeline, or Actions → "iOS release (TestFlight)" → Run workflow
  plan        ubuntu, no secrets       the variables are set and well-formed; `testflight-approval` has a required
                                       reviewer and deploys from main only; `testflight` and `ios-signing` deploy from
                                       main only. Otherwise it FAILS: nothing is built or uploaded.
  build       xcode-27, env ios-signing   signed .ipa (CFBundleVersion = run number) → artifact hoss-ios-<build> (14 days)
  render      xcode-27, no secrets     at the same time: the app built Release launches on a simulator and shows the
                                       landing page (ios-render.yml, about 25 minutes)
  approve     ubuntu, env testflight-approval   needs build AND render green ▶ ⏸ waits for the owner's approval (no secrets)
      ── everything above is cancelled by a newer release run; nothing below is ([Concurrency](#concurrency)) ──
  testflight  macos-latest, env testflight  needs approve ▶ altool upload (one at a time, never cancelled)
              — the release run ends here —
TestFlight processing (testflight-status.yml), started by the release run's success:
  gate        ubuntu, no secrets       `testflight-status` exists and deploys from main only; otherwise it FAILS and says so
  check       ubuntu, env testflight-status  waits (≤ 30 min) until App Store Connect has processed the build and
                                       TestFlight says READY_FOR_BETA_TESTING
```

PRs that touch the app or the pipeline also get **iOS shell** (`ios-shell.yml`): an unsigned simulator compile (about
2 minutes), no secrets. The slow **iOS app renders** check (`ios-render.yml`) runs on a PR only when it changes
`src/Hoss.Shell/**`, the iOS workflows, `setup-maui` or the iOS scripts (`.github/scripts/ios-render-needed.sh`); a
change to `Hoss.Ui`, `Hoss.Shared` or the icons is render-checked on `main` before its TestFlight build (above), and
every night (06:43 UTC; or Actions → iOS app renders → Run workflow). Web-only PRs run no macOS job. The scripts' logic is
tested on Linux in CI's **Build & test** job (`tests/scripts/ios-release.test.sh`, `tests/scripts/select-xcode.test.sh`,
with fake `gh`/`xcrun`/`curl`).

## Secrets and variables

| Name | Kind | Where | Value |
|---|---|---|---|
| (none) | — | **environment `testflight-approval`** | holds no secrets: it is the owner's approval (required reviewer, main only) |
| `ASC_API_KEY_P8` | **secret** | **environment `testflight`** | the full text of `AuthKey_<KEY_ID>.p8`, with its `BEGIN`/`END` lines |
| `ASC_API_KEY_P8` | **secret** | **environment `testflight-status`** | the same key (or a second one: see [The processing check](#the-processing-check)) |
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
- The **approval** is the environment `testflight-approval` (a required reviewer, main only, no secrets) on a small Linux
  job of its own, `approve`. It is separate from the upload so that a newer release run can cancel the wait for
  approval without ever being able to cancel an upload ([Concurrency](#concurrency)).
- The **upload key** is in `testflight` (main only, no reviewer), on the upload job, which runs only after `approve`
  succeeded in the same run: GitHub gives the key only to a job of an approved run, on `main`.
- A **copy** is in `testflight-status` (main only, no reviewer), for the processing check that runs after the upload
  on Linux and outside the release's lock. It reads build states; it never uploads.
- The **signing material** is in `ios-signing`: on `main` only, with no approval, so the build runs before the gate
  and the approval click is the last step before the upload. The build job (which restores and runs NuGet packages)
  never holds the upload key. Farkle keeps the signing material in repository secrets; an environment limited to
  `main` is tighter (no other branch's workflow can read it).
- GitHub creates an environment that a workflow names but that doesn't exist **on first use, without protection**.
  Create every environment with its rules **before** setting its secrets; `plan` refuses to run if any rule is missing
  (`testflight-approval` without a required reviewer, or any of the three deploying from more than `main`).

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
1. Environment `testflight-approval`: Required reviewers = the owner; Deployment branches = Selected branches, rule
   `main`. No secrets.
2. Environment `testflight`: no reviewer; Deployment branches = Selected branches, rule `main`.
3. Environment `ios-signing`: no reviewer; Deployment branches = Selected branches, rule `main`.
4. Environment `testflight-status`: no reviewer; Deployment branches = Selected branches, rule `main`
   ([The processing check](#the-processing-check)).
5. The secrets and variables in the table above. Then delete the local `.p8`, `.p12`, `.mobileprovision` and every
   base64 copy (`rm -P` on macOS); keep the `.p12` password and the `.p12` itself in a password manager if you want to
   reuse the certificate.

### Moving the approval to `testflight-approval` (once, for a repository set up before it)

Until 2026-12 the approval was a required reviewer on `testflight` itself. The order matters, so that there is never a
moment with no approval gate:

1. **First** create `testflight-approval` with the owner as required reviewer and `main` as its only deployment branch.
   While `testflight` keeps its reviewer too, a release asks twice (both pass `plan`): harmless.
2. **Only then** remove the required reviewer from `testflight` (keep its `main` branch rule and its secret).

If the workflow reaches `main` before step 1, `plan` fails closed ("Environment 'testflight-approval' does not exist"):
nothing is built or uploaded until the environment exists; then run the workflow again. From a terminal, with `gh`
logged in as the owner:

```bash
OWNER_ID="$(gh api user --jq .id)"
gh api --method PUT repos/david-acm/hoss/environments/testflight-approval --input - <<JSON
{"reviewers": [{"type": "User", "id": $OWNER_ID}],
 "deployment_branch_policy": {"protected_branches": false, "custom_branch_policies": true}}
JSON
gh api --method POST repos/david-acm/hoss/environments/testflight-approval/deployment-branch-policies \
  -f name=main -f type=branch
# check: one required reviewer, and the branch policy is exactly main
gh api repos/david-acm/hoss/environments/testflight-approval \
  --jq '[.protection_rules[] | select(.type == "required_reviewers") | .reviewers[].reviewer.login]'
gh api repos/david-acm/hoss/environments/testflight-approval/deployment-branch-policies --jq '[.branch_policies[].name]'

# only after the check above: testflight keeps main only and loses its reviewer (PUT replaces the protection, so send
# the branch policy again; the existing `main` rule and the secret stay)
gh api --method PUT repos/david-acm/hoss/environments/testflight --input - <<'JSON'
{"reviewers": [], "deployment_branch_policy": {"protected_branches": false, "custom_branch_policies": true}}
JSON
gh api repos/david-acm/hoss/environments/testflight --jq '[.protection_rules[].type], .deployment_branch_policy'
gh api repos/david-acm/hoss/environments/testflight/deployment-branch-policies --jq '[.branch_policies[].name]'
```

## Concurrency

A release run is cancellable until the owner approves it, and never after:

| Job | Concurrency group | `cancel-in-progress` | So |
|---|---|---|---|
| `plan` | `ios-release-prepare` | `true` | a newer run starting cancels an older run's plan, **and its wait for approval** (`approve` is in the same group) |
| `build` | `ios-release-prepare-build` | `true` | a newer run's signed build cancels an older one still building |
| `render` | `ios-release-prepare-render` | `true` | the same for the render check |
| `approve` | `ios-release-prepare` | `true` | only the newest build asks for approval |
| `testflight` | `ios-release-upload` | `false` | an upload that has started always finishes; one upload at a time |

- **No workflow-level group.** With one, a run waiting for approval held the lock and newer builds queued behind it.
- **build and render have groups of their own.** A group admits one job at a time across runs *and within a run*: the
  two run side by side, so a shared group would cancel one with the other.
- **Uploads stay in build-number order.** An upload is queued only when its run's `approve` succeeded, and a newer run
  cancels an older run's `approve` as soon as it starts. If an older approved upload is still waiting for the upload
  group when a newer one is approved, the newer replaces it (GitHub keeps one pending job per group): a build number is
  skipped, never sent after a higher one. `CFBundleVersion` stays the run number ([Versioning](#versioning)).
- **A cancelled run is not a failure to fix.** It reads *cancelled*: a newer run took its place. **TestFlight processing**
  runs only after a successful release run, so it ignores it.
- **Rare overlaps** (GitHub cancels by group, not by age): if an older run's build and render finish in the minute a
  newer run's `plan` holds `ios-release-prepare`, the older `approve` cancels the newer `plan`; the older build then
  asks for approval and the newer one is not built: run the workflow again. Approving an older run just before a newer
  run starts can likewise cancel that `approve` in its few seconds after the click: the newer build asks instead.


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

## The processing check

Apple's processing (usually 5-30 minutes after the upload) is waited for by **TestFlight processing**
(`testflight-status.yml`) on Linux, after the release run has ended, so the next release doesn't wait for Apple and no
macOS minutes are spent waiting. It needs its own environment, **`testflight-status`**, holding a copy of the
App Store Connect key. Until it exists, the workflow's `gate` job fails with "Environment 'testflight-status' does not
exist": the build was uploaded all the same.

One-time setup (the owner):

1. **Create the environment, main only, no reviewer.** Settings → Environments → **New environment** →
   `testflight-status` → Deployment branches and tags: **Selected branches and tags** → **Add deployment branch or tag
   rule** → `main`. No required reviewers. Or from a terminal, with `gh` logged in as the owner:

   ```bash
   gh api --method PUT repos/david-acm/hoss/environments/testflight-status --input - <<'JSON'
   {"deployment_branch_policy": {"protected_branches": false, "custom_branch_policies": true}}
   JSON
   gh api --method POST repos/david-acm/hoss/environments/testflight-status/deployment-branch-policies \
     -f name=main -f type=branch
   ```

2. **Give it the key** (you paste or pipe it; it never goes on the command line):

   ```bash
   gh secret set ASC_API_KEY_P8 --env testflight-status -R david-acm/hoss < AuthKey_2Y3PY6KS32.p8
   ```

   GitHub secrets can't be read back, and the `.p8` downloads only once. If you no longer have it, either generate a
   new Team key (role Developer) and set it in **both** `testflight` and `testflight-status` with the new `ASC_KEY_ID`
   ([Rotation](#rotation)), or give this check a key of its own: set the new key as `ASC_API_KEY_P8` here and its Key
   ID as an **environment variable** `ASC_KEY_ID` of `testflight-status` (it overrides the repository variable in
   this environment only).

3. Check: Actions → **TestFlight processing** → Run workflow on `main` with the number of the last uploaded build
   (the release run's number). Green means the environment and key work.

## Releasing

1. Merge a change under `src/Hoss.Shell/**` (or the pipeline) to `main`, or run **iOS release (TestFlight)** from the
   Actions tab on `main`.
2. `plan`, `build` and `render` run (about 25 minutes: the render check is the longer one). Once both are green the
   run shows **Review deployments** for `testflight-approval`: approve it. A red render check means this build would
   open on a blank screen: nothing is offered for approval. A newer merge cancels this run (until it is approved) and
   asks for approval of its own build instead.
3. `testflight` uploads (about 2 minutes, never cancelled) and the run ends. **TestFlight processing** then starts on its own and waits
   for Apple; green means the build is **Ready to Test**, and with automatic distribution the internal group gets it in
   the TestFlight app.
4. Nothing to approve? `plan` failed: its summary says what is missing.

External testers (Beta App Review), the App Privacy answers, the age rating and the App Store release are the
owner's, by hand in App Store Connect.

5. **When a build goes to the App Store** (or a TestFlight build testers will keep installed), record what it sends as
   the server's baseline ([ADR 0009](decisions/0009-app-api-compatibility.md)), from a checkout of the commit the build
   was made from (its run's commit), and bring the file to `main` in a PR:

   ```bash
   git worktree add ../hoss-release <commit> && cd ../hoss-release
   HOSS_APP_API_RELEASE="App Store 1.0 (build 9, <commit>)" HOSS_APP_API=write \
     dotnet test tests/Hoss.WebTests --filter "FullyQualifiedName~AppApiContractShould"
   # copy contracts/app-api.released.json into a branch of main and open a PR
   ```

   The PR's **App API compatibility** step then checks the server against that build.

## When the app goes live

Once people install the app from the App Store, the server must keep serving the requests of the build they have, until
they update ([ADR 0009](decisions/0009-app-api-compatibility.md); #137 broke TestFlight build 6's PLAY WITH BOTS).

1. Record the released build's baseline (step 5 of [Releasing](#releasing)).
2. In the same PR, change the last line of `contracts/app-live` from `off` to `on`. That one switch turns on the rule
   in `CLAUDE.md` and the check: from then on a PR that breaks a request of the released build fails **Build & test**.
3. Before that PR, read the **App API compatibility** section of a recent Build & test job summary: anything it lists
   would fail every PR once the switch is on. Fix each with a compatibility route (or record a newer baseline whose
   build no longer sends it).
4. When an old build is no longer supported (an App Store minimum version, or nobody runs it), record the newer
   baseline; the compatibility routes only it used can then go.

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
- **API key** (on a leak, or yearly): generate a new Team key; set `ASC_API_KEY_P8` in `testflight` **and**
  `testflight-status`, and `ASC_KEY_ID`; run the release; revoke the old key.

```bash
base64 -i dist.p12 | gh secret set IOS_DIST_CERT_P12_BASE64 --env ios-signing -R david-acm/hoss
base64 -i Hoss_AppStore.mobileprovision | gh secret set IOS_PROVISIONING_PROFILE_BASE64 --env ios-signing -R david-acm/hoss
gh secret set ASC_API_KEY_P8 --env testflight -R david-acm/hoss < AuthKey_XXXXXXXXXX.p8
```

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| `plan`: "Environment … does not exist / has no required reviewer / must allow deployments from main only" | Fix the environment in Settings → Environments, then run again. For `testflight-approval`, see [Moving the approval](#moving-the-approval-to-testflight-approval-once-for-a-repository-set-up-before-it). |
| A release run reads *cancelled* | A newer release run started before this one was approved ([Concurrency](#concurrency)): approve the newer one. |
| setup-maui: "Required Xcode not installed" | The newest iOS workload wants an Xcode the `xcode-27` image lacks. Use the runner image that ships it (change `runs-on` in `ios-build.yml`). |
| Build: "The profile … is for X, not Y" | The provisioning profile is for another App ID: regenerate it for `IOS_BUNDLE_ID`. |
| Build: "No 'Apple Distribution' identity" | The `.p12` is wrong, expired or revoked: rotate the certificate. |
| altool: "bundle version already used" | A re-run of an uploaded run: start a new run. |
| altool: 401 / "not authorized" | Wrong `ASC_KEY_ID`/`ASC_ISSUER_ID`, a revoked key, or a role too low: check the key, or use App Manager. |
| Check: "was uploaded and is still PROCESSING at Apple after 1800s" | The upload worked; Apple is slow. The build usually arrives in TestFlight on its own: look there. Don't re-run the release for it (the build number is taken). To check again: Actions → TestFlight processing → Run workflow with the build number. |
| TestFlight processing, `gate`: "Environment 'testflight-status' does not exist" | The one-time step in [The processing check](#the-processing-check) is not done yet. The build was uploaded all the same. |
| TestFlight processing: "ASC_API_KEY_P8 is empty: set it as a secret of the 'testflight-status' environment" | The environment exists without its copy of the key: set it ([The processing check](#the-processing-check)). |
| No **Review deployments** prompt, `render` red | The app built Release did not show its landing page on the simulator: see the `ios-render-*` artifact (screenshots, console, os_log). |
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

The app now runs the game, so the placeholder's **Data Not Collected** no longer holds. A draft from
[`privacy-inventory.md`](privacy-inventory.md), matching `Platforms/iOS/Resources/PrivacyInfo.xcprivacy` (keep the two
in step); the owner reviews it and submits the answers:
  - *User Content → Other User Content*: the player name typed to join a table (shown to the table; not linked to an
    identity; not tracking; purpose: App Functionality).
  - *User Content → Gameplay Content*: the game itself (seats, bids, trump, cards played, scores), stored on the server
    and shown to everyone who opens the game by its code (App Functionality; not linked; not tracking).
  - *User Content → Customer Support*: the optional feedback message, with its context (page, game, stage, theme,
    viewport, device user agent) (App Functionality; not linked; not tracking).
  - *Diagnostics → Other Diagnostic Data*: server-side request telemetry (path, status, duration, the app's user agent;
    errors) in Application Insights, only where enabled (App Functionality; not linked; not tracking). The manifest
    declares this one; the owner decides whether to also tick *Performance Data* or the *Analytics* purpose.
  - Not collected: contact info, location, identifiers, purchases, usage tracking, contacts, health, financial info.
  - Stored on the device (the seat and its token, the theme in the web view's localStorage) is not "collected" in
    Apple's sense, since it never leaves the device except as the game's own calls.
  - "Linked to the user": no, there are no accounts; the name is whatever the player types. "Tracking": no.
  - The privacy policy URL for the listing: `https://<site>/privacy` (it now covers the app: section "The iOS app");
    support URL: `https://<site>/support`. The owner's details in `OwnerDetails.cs` must be filled in first, or both
    pages show draft placeholders.

## The game in the app

The app runs the game's own screens: `Hoss.Ui` in a `BlazorWebView` ([ADR 0008](decisions/0008-shared-contracts.md)
made `Hoss.Ui` independent of the server core, which has no iOS runtime).

- **Server:** `HossApiAddress` in `Hoss.Shell.csproj` (production by default; `-p:HossApiAddress=https://…` for another
  site) becomes `AddHossUi(apiAddress, …)` in `MauiProgram`: the API calls and the SignalR hub go there. The .NET
  `HttpClient` and SignalR client are not browsers, so CORS doesn't apply, and `UseAntiforgery` only guards form posts.
  One app copy ([ADR 0006](decisions/0006-one-app-copy.md)) means no session affinity is needed.
- **Page:** `wwwroot/index.html` does what `Hoss.Web`'s `App.razor` does on the web: MudBlazor's CSS, the scoped-CSS
  bundle (`Hoss.Shell.styles.css`), `hoss-card-motion.js` before `blazor.webview.js`, MudBlazor's JS, dark colour
  scheme. The root component is `Hoss.Ui`'s `Routes`, plus `HeadOutlet`. No Blazor Server reconnect modal: a lost
  network is `GameSession`'s `Unreachable`/`AnswerLost` message, and the hub client reconnects on its own.
- **Links out:** privacy, support (from the table) and GitHub open in Safari through `Launcher` (the `openLink` of
  `AddHossUi`), at the site's address. From the landing page, privacy and support open inside the app.
- **Vibration:** WKWebView has no `navigator.vibrate`, so the table's vibration cues are UIKit haptics:
  `AddHossUi(..., haptic: NativeHaptics.PlayAsync)`; `hoss-feedback.js` keeps the web's timing and hands each due
  pattern to the app ([sound-and-haptics.md](sound-and-haptics.md#the-ios-app) has the mapping). Haptics need no
  permission and send nothing off the device. "iOS app renders" checks the relay on the simulator (`haptic: turn`).
- **Safe area:** `MainPage` has `SafeAreaEdges="Container"`: the web view stays clear of the notch, the status bar and
  the home indicator, and the page's colour (the wooden table's ground) fills those strips. `index.html` does not use
  `viewport-fit=cover`, so the game's CSS needs no `env(safe-area-inset-*)`. Status-bar text is light
  (`UIUserInterfaceStyle` Dark).
- **Not in the app:** the feedback inbox (`/feedback-inbox`) has no link and the app has no address bar, so it can't be
  reached.
- **Icon and launch screen:** `Resources/AppIcon/appicon.svg` and `Resources/Splash/splash.svg` are copies of
  `src/Hoss.Web/wwwroot/icons/icon-ios.svg` (the Iron Marker, full-bleed; iOS rounds the corners) and `icon-wood.svg`
  (rounded, on the wooden ground), each with a size added. MAUI names an asset after its file and rejects hyphens, so
  the site's files can't be used in place: **copy them again when the logo changes**. The iOS workflows also run for
  `src/Hoss.Web/wwwroot/icons/**`, so a logo change on main still starts a build.
- **Pipeline:** `ios-shell.yml` and `ios-release.yml` also run for `src/Hoss.Ui/**`, `src/Hoss.Shared/**` and the icons, so **every
  merged change to the game's screens starts a TestFlight release run that waits for approval.** Reject the deployment
  when you don't want that build; a newer merge cancels it on its own.
- **Still to check on a device:** the hub's WebSocket from a phone network; the package scan doesn't see the shell
  (outside `Hoss.sln`): `Hoss.Ui` now brings `Microsoft.Extensions.Validation` 10.0.16 directly, which should lift the
  NU1903 on 10.0.0 seen with the maui-ios 10.0.20 workload.
