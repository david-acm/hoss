# iOS release: GitHub to TestFlight

How the iOS app (`src/Hoss.Shell`) gets from a merge to an internal tester's phone, what it needs, and what to do when
it breaks. The decision behind the first (placeholder) app and keeping the shell out of `Hoss.sln` is
[ADR 0007](decisions/0007-ios-shell-placeholder.md); the app now runs the game ([The game in the app](#the-game-in-the-app)). Adapted from `david-acm/farkle`'s pipeline, made leaner.

```
push to main touching src/Hoss.Shell/**, src/Hoss.Ui/**, src/Hoss.Shared/** or the iOS pipeline, or Actions → "iOS release (TestFlight)" → Run workflow
  plan        ubuntu, no secrets       the variables are set and well-formed; `ios-signing` deploys from main only.
                                       Otherwise it FAILS: nothing is built or uploaded. (A reviewer still on
                                       `ios-signing` is a warning: the release then waits for that approval.)
  release     xcode-27, env ios-signing   ONE job; each step runs only if every step before it passed:
                1. the four secrets are set (ios-release-secrets.sh; seconds, not after the builds)
                2. signed .ipa (CFBundleVersion = run number) → artifact hoss-ios-<build> (14 days)
                   (.github/actions/ios-signed-ipa)
                3. altool upload to App Store Connect (testflight-upload.sh, about 2 minutes)
              — the release run (and its `ios-release` lock) ends here —
TestFlight processing (testflight-status.yml), started by the release run's success:
  gate        ubuntu, no secrets       `testflight-status` exists and deploys from main only; otherwise it FAILS and says so
  announce    ubuntu, no secrets       the notes since the previous uploaded build, the pre-release testflight-build-<N>,
                                       each shipped PR's TestFlight line + label (docs/release-notes.md)
  check       ubuntu, env testflight-status  sets What to Test and the beta description, then waits (≤ 30 min) until
                                       App Store Connect has processed the build and TestFlight says READY_FOR_BETA_TESTING
  report      ubuntu, no secrets       the build's final state on the pre-release and the PRs
```

Every PR runs **iOS shell** (`ios-shell.yml`, no path filter), so its last job, **`iOS shell result`**, always reports
and main's ruleset can require it ([ci-merge-gate.md](ci-merge-gate.md#the-ios-check)). Its first job (Linux, seconds,
`.github/scripts/ios-compile-needed.sh`) reads the PR's files and decides whether it needs the macOS **compile**
(`iOS shell / Compile (simulator, unsigned)`: an unsigned simulator build, about 2 minutes, no
secrets) for a PR that can break the iOS build: `src/Hoss.Shell/**`, a `*.csproj`, `Directory.Build.*`,
`Directory.Packages.props`, `global.json`, the NuGet config, or the iOS pipeline (`.github/workflows/ios-*.yml`,
`setup-maui`, `.github/actions/ios-*`, the iOS scripts and `select-xcode.sh`). A Razor, CSS or C# change in `Hoss.Ui`
or `Hoss.Shared`, or an icon change, is not compiled for iOS on its PR ([below](#when-no-mac-runner-comes)).

**No render check.** An "iOS app renders" check (a Release simulator build launched to its landing page) used to run
on shell PRs, nightly and before most TestFlight builds. It was removed (2026-12-16, owner's decision): over the last 20
releases it ran 16 times at a median of 22 minutes, about 60% of each release; its only two failures were compile errors
the signed build catches too, and it never caught a startup-only bug (#203, #211, #213, #214 all got past it).
Startup problems are found on the TestFlight build itself.

The compile waits on Linux first: **Linux build passed?** (`linux-build`) waits for CI's **Build & test** on the PR's head
commit and passes when it passed or CI did not need it, so a push that fails to build on Linux takes no Mac.

`iOS shell result` is green when the compile passed or was not needed, red when it failed, was dropped, was cancelled or
was skipped although needed (`.github/scripts/ci-result.sh`, as CI's `CI result`), and names the reason (below). Web-only PRs run no macOS job. The scripts' logic is
tested on Linux in CI's **Build & test** job (`tests/scripts/ios-release.test.sh`, `tests/scripts/select-xcode.test.sh`,
with fake `gh`/`xcrun`/`curl`).

### When no Mac runner comes

GitHub's `xcode-27` image runs only on its arm64 macOS pool, which is often short: a job no runner picks up within
**15 minutes** is dropped with the annotation `The job was not acquired by Runner of type hosted even after multiple
attempts` (0 steps, no runner; 14 PR compiles on 2026-12-14, 7 on 12-15). Nothing in the workflow controls that limit
(`timeout-minutes` starts only once a runner has the job). So PRs spend fewer Mac jobs, and a dropped compile or release is retried once:

- **Fewer Mac jobs.** The PR compile runs only for the changes above, and only after Linux **Build & test** passed.
  The trade-off: a Razor construct in `Hoss.Ui`/`Hoss.Shared` that breaks only the iOS compile is no longer caught on
  its PR. It shows on `main`, where every such change starts a TestFlight release whose signed build fails before any
  upload; fix it with a follow-up PR.
- **One retry of a drop.** When an `iOS shell` run of a PR ends, **iOS runner retry** (`mac-runner-retry.yml`,
  `workflow_run`, Linux, `actions: write` + `checks: read` on its one job, no secrets, main's copy of the scripts) runs
  `.github/scripts/mac-runner.sh retry`: it re-runs the compile job (and `iOS shell result` after it) once, only when
  the compile's annotations say it was dropped for want of a runner, the run is on its first attempt, nobody re-ran it
  already and no newer push replaced it (re-running an older run would cancel the newer one through the concurrency
  group). A real build failure, a cancel by a newer push, a second drop or annotations it cannot read are never re-run.
  A re-run happens after the whole run ends.
- **Releases are retried once too.** When an `iOS release (TestFlight)` run of `main` (a push or a dispatch) ends with
  its one macOS job, `Build and upload to TestFlight`, dropped the same way, the same workflow re-runs the run's
  failed jobs once (`TARGET=release`). The re-run job uses its own `ios-signing` environment, so the retry needs no
  secret. Never re-run: a real failure (build, signing, upload), a cancel by a newer release (the
  `ios-release` concurrency group), a run a newer release of `main` has replaced (it ships the same commits and more),
  a run off `main`, or a second drop.
- **A second drop** (attempt 2 dropped again, compile or release) is not re-run automatically: the retry job warns
  (`::warning::` and its summary) and says how to re-run it by hand once runners are free: the run's page → **Re-run
  failed jobs**, or `gh run rerun <run id> --failed -R david-acm/hoss`. For a release, dispatching Actions → iOS release
  (TestFlight) → Run workflow on `main` works too.
- **What the PR shows.** `iOS shell result` runs `mac-runner.sh explain` when the compile did not pass and puts the
  reason in a `::error::` and the job summary: dropped (re-run once automatically), dropped again (not re-run: re-run
  the failed jobs later or push again), a real build failure (never re-run), or cancelled. A drop stays red: the check
  never reports an unbuilt compile as green. It is not a required check (`CI result` is), so a drop does not block a
  merge.

Tested on Linux by `tests/scripts/mac-runner.test.sh` (fake `gh`), in CI's Build & test.

## Secrets and variables

| Name | Kind | Where | Value |
|---|---|---|---|
| `ASC_API_KEY_P8` | **secret** | **environment `ios-signing`** | the full text of `AuthKey_<KEY_ID>.p8`, with its `BEGIN`/`END` lines |
| `ASC_API_KEY_P8` | **secret** | **environment `testflight-status`** | the same key (or a second one: see [The processing check](#the-processing-check)) |
| `IOS_DIST_CERT_P12_BASE64` | **secret** | **environment `ios-signing`** | base64 of the Apple Distribution certificate's `.p12` |
| `IOS_DIST_CERT_PASSWORD` | **secret** | **environment `ios-signing`** | the `.p12` export password |
| `IOS_PROVISIONING_PROFILE_BASE64` | **secret** | **environment `ios-signing`** | base64 of the App Store provisioning profile (`.mobileprovision`) |
| `ASC_KEY_ID` | variable | repository | the App Store Connect API key's Key ID (10 characters) |
| `ASC_ISSUER_ID` | variable | repository | the Issuer ID (a UUID, top of the API keys page) |
| `IOS_BUNDLE_ID` | variable | repository | `com.davidacm.hoss` |
| `IOS_MARKETING_VERSION` | variable (optional) | repository | the version people see, e.g. `1.1`; default `1.0.1` (raise it, or the defaults, for each new App Store version: Apple closes a version to new builds once it is released) |
| `ASC_PROCESSING_TIMEOUT_SECONDS` | variable (optional) | repository | how long to wait for Apple's processing; default `1800` |

Why this split:
- The **ids are variables**: `plan` reads them before the release job starts, and they are useless without the key.
- The **signing material and the upload key** are both in `ios-signing`, because one job builds and uploads and a job
  has one environment. It deploys from `main` only (no other branch's workflow can read it) and has **no reviewer**:
  TestFlight builds reach only the owner's internal testers, so there is no approval step. Each secret is handed only
  to the step that uses it (the signed build gets the certificate and profile, never the
  key; the upload gets the key). Farkle keeps the signing material in repository secrets; an environment limited to
  `main` is tighter.
- A **copy** of the key is in `testflight-status` (main only, no reviewer), for the processing check that runs after
  the upload on Linux and outside the release's lock. It reads build states; it never uploads.
- Why one job: the upload used to be a second macOS job behind a reviewer's approval. After the approval it waited
  10.6 minutes for a GitHub-hosted macOS machine once and twice never got one (cancelled), while nothing else in the
  account used macOS. One job waits for a runner once, before the work starts. (Uploading from Linux was ruled out:
  Apple's Linux Transporter needs an `AppStoreInfo.plist` only Xcode makes.)
- GitHub creates an environment that a workflow names but that doesn't exist **on first use, without protection**.
  Create it with its rule **before** setting its secrets; `plan` refuses to run if the rule is missing.

Set secrets from a file or stdin, never as a command-line value: `gh secret set NAME --env ios-signing < file`.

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
1. Environment `ios-signing`: **no reviewer**; Deployment branches = Selected branches, rule `main`.
2. Environment `testflight-status`: no reviewer; Deployment branches = Selected branches, rule `main`
   ([The processing check](#the-processing-check)).
3. The secrets and variables in the table above. Then delete the local `.p8`, `.p12`, `.mobileprovision` and every
   base64 copy (`rm -P` on macOS); keep the `.p12` password and the `.p12` itself in a password manager if you want to
   reuse the certificate.

**Moving from the approval setup** (before one-job releases, the key lived in a `testflight` environment with a
required reviewer). Once, with `gh` logged in as the owner, from the folder holding the `.p8` (it goes in on stdin,
never on the command line):

```bash
gh secret set ASC_API_KEY_P8 --env ios-signing -R david-acm/hoss < AuthKey_2Y3PY6KS32.p8
gh api repos/david-acm/hoss/environments/ios-signing --jq '[.protection_rules[] | select(.type=="required_reviewers")] | length'   # must print 0
gh api --method DELETE repos/david-acm/hoss/environments/testflight   # removes its reviewer and its copy of the key
```

No workflow names `testflight` any more. If the `.p8` is gone, generate a new Team key and set it in both `ios-signing`
and `testflight-status` with the new `ASC_KEY_ID` ([Rotation](#rotation)).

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
   new Team key (role Developer) and set it in **both** `ios-signing` and `testflight-status` with the new `ASC_KEY_ID`
   ([Rotation](#rotation)), or give this check a key of its own: set the new key as `ASC_API_KEY_P8` here and its Key
   ID as an **environment variable** `ASC_KEY_ID` of `testflight-status` (it overrides the repository variable in
   this environment only).

3. Check: Actions → **TestFlight processing** → Run workflow on `main` with the number of the last uploaded build
   (the release run's number). Green means the environment and key work.

The same job also writes each build's **What to Test** and the app's beta description through the API
([release-notes.md](release-notes.md)). That needs a key allowed to edit TestFlight test information: if its step warns
with a 403, give this environment's key the **App Manager** role (or a key of its own with it); the upload key can stay
Developer. Those writes only warn: they never fail the check.

## Releasing

1. Merge a change under `src/Hoss.Shell/**` (or the pipeline) to `main`, or run **iOS release (TestFlight)** from the
   Actions tab on `main`.
2. `plan` runs, then the one macOS job: the signed build, then the upload (about 2 minutes). Nothing to approve. A red
   signed build stops it before the upload.
3. The run ends once the build is uploaded. **TestFlight processing** then starts on its own and waits for Apple; green
   means the build is **Ready to Test**, and with automatic distribution the internal group gets it in the TestFlight
   app.
4. Red `plan` or a red first step ("Check the release secrets are set")? Its summary says what is missing.
5. A newer merge while a release runs: the newer release waits and starts when this one ends; if yet another arrives
   meanwhile, it replaces the waiting one. A release that has started is never cancelled, so an upload is never cut
   off. To stop the release of a build you don't want, cancel its run before the upload step.

External testers (Beta App Review), the App Privacy answers, the age rating and the App Store release are the
owner's, by hand in App Store Connect.

Before a build goes to external testers or the App Store, run the [device checklist](device-checklist.md) on a real
iPhone and iPad and record the result in the release's issue or PR.

**Before you submit (#415).** The device checklist covers how the app behaves; this one covers what is live and what we claim about it. Build 112
went to review with tips already on in production (nobody had checked the tip products went with it), a support page
calling Hoss open source with no licence in the repository, and a privacy policy whose date had not moved when the tip
details were added. Copy the block below into the release's issue or PR and fill it in before **Submit for Review**.
The App Store Connect lines are the owner's: only the owner can see or change them there.

```markdown
## Before you submit: <version> (build <N>)

**Flags live in production** (`az appconfig feature list --name "$STORE" --label '\0' --auth-mode login -o table`: prod
reads the flags with no label, and without `--label` the list mixes in dev's; an unset flag is its default in
`HossFeatures`, `docs/feature-flags.md`)
- [ ] Each flag that is on in prod works in this build (a flag the build doesn't know does nothing; one it shows needs
      the build's screens and words ready): <flags on>
- [ ] `TipJar` on: each tip product (`com.davidacm.hoss.tip.coffee`, `.pizza`, `.feast`, `NativeTipStore.ProductIds`)
      is Approved in App Store Connect; a product that is new since the last release is attached to this version
      instead, so it goes to review with it (owner)
- [ ] No flag needs to be switched before or after the release; or, which and when: <…>

**Public claims** (true of this build and of what is live)
- [ ] Free, no ads, nothing to buy to play: the support page, the terms ("Free to play"), the store description
- [ ] Nothing sold: the privacy policy says "we don't sell your data", and tips are optional, handled by Apple in the
      app and by Ko-fi on the web
- [ ] Source: nothing calls Hoss open source while `LICENSE` reserves all rights (support page, README, store text)
- [ ] The store listing (`store/<locale>/*.txt`) and the review notes (`store/review-notes.txt`) match the build
- [ ] The iOS build shows no Ko-fi or other outside payment link (tips there are Apple's in-app purchases only:
      `Tips.OutsideLink`, and pages the app opens in Safari carry `from=ios`, #420)
- [ ] The privacy policy and the terms say the same about what is collected (a tip, an email, a name, a message)

**Privacy policy** (`/privacy`, `src/Hoss.Ui/Pages/Legal/Privacy.razor`)
- [ ] Its effective date (`OwnerDetails.EffectiveDate`) is on or after the last change to what it describes
      (`PolicyDateShould` fails a change to its stored items without a new date)
- [ ] Its list of stored items and every count of them in words agree ("up to N things", the iOS app section)
- [ ] Everything new since the last submission that is collected, stored or sent is in the policy and in
      `docs/privacy-inventory.md`

**App Store privacy answers** (owner, App Store Connect → App Privacy)
- [ ] Each data type and purpose matches the App Privacy answers in `docs/ios-release.md`, `docs/privacy-inventory.md`
      and `PrivacyInfo.xcprivacy` (`PrivacyManifestShould`)
- [ ] "Linked to you" and "Tracking" answers re-read for anything new (an identifier, a new event)
```

A line that does not hold is fixed before the submission, or said in the issue with the owner's decision.

6. **When a build goes to the App Store** (or a TestFlight build testers will keep installed), record what it sends as
   the server's baseline ([ADR 0009](decisions/0009-app-api-compatibility.md)), from a checkout of the commit the build
   was made from (its run's commit), and bring the file to `main` in a PR:

   ```bash
   git worktree add ../hoss-release <commit> && cd ../hoss-release
   HOSS_APP_API_RELEASE="App Store 1.0 (build 9, <commit>)" HOSS_APP_API=write \
     dotnet test tests/Hoss.WebTests --filter "FullyQualifiedName~AppApiContractShould"
   # copy contracts/app-api.released.json into a branch of main and open a PR
   ```

   The PR's **App API compatibility** step then checks the server against that build.

   In the same PR, record the games today's server stores, so later code keeps reading them (one command:
   [`Replay/Samples`](../tests/Hoss.Tests/Replay/Samples/README.md#record-todays-version)).

7. **When a new version (a new `IOS_MARKETING_VERSION`) goes live in the App Store**, raise `AppVersionCeiling.Released`
   (`src/Hoss/Features/GetAppVersion/AppVersionCeiling.cs`) to it in the same PR as step 6. Until then the server
   ignores any `Hoss:IosVersion:Recommended` / `Mandatory` above the old one ([update prompts](#update-prompts-363)).

## When the app goes live

Once people install the app from the App Store, the server must keep serving the requests of the build they have, until
they update ([ADR 0009](decisions/0009-app-api-compatibility.md); #137 broke TestFlight build 6's PLAY WITH BOTS).

1. Record the released build's baseline (step 6 of [Releasing](#releasing)).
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
- `CFBundleShortVersionString` (`ApplicationDisplayVersion`) = `IOS_MARKETING_VERSION`, default `1.0.1`: one to three
  period-separated integers.
- The app shows both on its screen: "Version 1.0 (build 12)".

### Update prompts (#363)

The app asks players to update when `Hoss:IosVersion:Recommended` (a dismissible UPDATE AVAILABLE) or
`Hoss:IosVersion:Mandatory` (a blocking UPDATE REQUIRED) in Azure App Configuration is above its installed version
(`GET /api/app-version`, read at launch and on resume; unset means no prompt).

**Ship the version before you ask for it.** The app compares its own `CFBundleShortVersionString`
(`AppInfo.Current.VersionString` = `IOS_MARKETING_VERSION`, default `1.0.1` for every TestFlight build) with
`Hoss:IosVersion:Recommended` / `Hoss:IosVersion:Mandatory`. Every build of one version reports the same number, so a
`Mandatory` above the newest released version would lock **every** player out, even on the newest build. The server
guards against that (#414): it answers no threshold above `AppVersionCeiling.Released`
(`src/Hoss/Features/GetAppVersion/AppVersionCeiling.cs`, the newest version in the App Store) and logs one warning per
key and value ("… above the newest App Store version …: ignored"). `Recommended` follows the same rule, since an UPDATE
AVAILABLE with no update in the store only sends players to a listing with nothing new. So to ask for version 1.1: raise
`IOS_MARKETING_VERSION`, ship the build, release it in the App Store, raise `Released` (step 7 of
[Releasing](#releasing)), and only then set the threshold. A threshold set too early does nothing until then.

## Rotation

- **Distribution certificate** (expires after a year): create a new one, then a new profile with it; replace
  `IOS_DIST_CERT_P12_BASE64`, `IOS_DIST_CERT_PASSWORD` and `IOS_PROVISIONING_PROFILE_BASE64` in `ios-signing`; run the
  release; then revoke the old certificate.
- **Provisioning profile** (expires with its certificate, or when the App ID changes): regenerate it, replace
  `IOS_PROVISIONING_PROFILE_BASE64`.
- **API key** (on a leak, or yearly): generate a new Team key; set `ASC_API_KEY_P8` in `ios-signing` **and**
  `testflight-status`, and `ASC_KEY_ID`; run the release; revoke the old key.

```bash
base64 -i dist.p12 | gh secret set IOS_DIST_CERT_P12_BASE64 --env ios-signing -R david-acm/hoss
base64 -i Hoss_AppStore.mobileprovision | gh secret set IOS_PROVISIONING_PROFILE_BASE64 --env ios-signing -R david-acm/hoss
gh secret set ASC_API_KEY_P8 --env ios-signing -R david-acm/hoss < AuthKey_XXXXXXXXXX.p8
gh secret set ASC_API_KEY_P8 --env testflight-status -R david-acm/hoss < AuthKey_XXXXXXXXXX.p8
```

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| `plan`: "Environment … does not exist / must allow deployments from main only" | Fix the environment in Settings → Environments, then run again. |
| `plan` warning: "Environment 'ios-signing' still has a required reviewer" | The release waits for that approval before it gets a runner. Remove the reviewer (Settings → Environments → `ios-signing`). |
| "Check the release secrets are set": "… is not set: it is a secret of the 'ios-signing' environment" | Set it ([Secrets and variables](#secrets-and-variables)); nothing was built. |
| setup-maui: "Required Xcode not installed" | The iOS workload wants an Xcode the `xcode-27` image lacks. setup-maui normally avoids this: `.github/scripts/ios-workload-set.sh` reads the workload sets of the SDK's band on NuGet, newest first, and installs the newest whose iOS SDK major.minor matches an installed Xcode (December 2026: set 10.0.405.2 brought iOS SDK 27.3 before the image had Xcode 27.3, so it installs 10.0.405.1, iOS 27.2). The log's "Install the maui-ios workload" step names each set it passed over. You see this error only when that pick failed ("iOS workload not pinned": NuGet unreachable, or none of the newest sets matches); then use the runner image that ships the Xcode (change `runs-on` in `ios-build.yml` and `ios-release.yml`). |
| Build: "The profile … is for X, not Y" | The provisioning profile is for another App ID: regenerate it for `IOS_BUNDLE_ID`. |
| Build: "No 'Apple Distribution' identity" | The `.p12` is wrong, expired or revoked: rotate the certificate. |
| altool: "bundle version already used" | A re-run of an uploaded run: start a new run. |
| altool: 401 / "not authorized" | Wrong `ASC_KEY_ID`/`ASC_ISSUER_ID`, a revoked key, or a role too low: check the key, or use App Manager. |
| Check: "was uploaded and is still PROCESSING at Apple after 1800s" | The upload worked; Apple is slow. The build usually arrives in TestFlight on its own: look there. Don't re-run the release for it (the build number is taken). To check again: Actions → TestFlight processing → Run workflow with the build number. |
| TestFlight processing, `gate`: "Environment 'testflight-status' does not exist" | The one-time step in [The processing check](#the-processing-check) is not done yet. The build was uploaded all the same. |
| TestFlight processing: "ASC_API_KEY_P8 is empty: set it as a secret of the 'testflight-status' environment" | The environment exists without its copy of the key: set it ([The processing check](#the-processing-check)). |
| Check: `MISSING_EXPORT_COMPLIANCE` | `ITSAppUsesNonExemptEncryption` is missing from `Info.plist`. |
| Apple email "ITMS-91053: Missing API declaration" | Add the reason to `Platforms/iOS/Resources/PrivacyInfo.xcprivacy`. |
| MT7199 / launch crash on iOS 27 | The scene manifest or `SceneDelegate` is missing (`Info.plist`, `Platforms/iOS/SceneDelegate.cs`). |

Locally (a Mac with Xcode and the maui-ios workload; the local Xcode must match the workload's iOS SDK):

```bash
dotnet build src/Hoss.Shell/Hoss.Shell.csproj -f net10.0-ios -r iossimulator-arm64 -p:ApplicationVersion=7
xcrun simctl install booted src/Hoss.Shell/bin/Debug/net10.0-ios/iossimulator-arm64/Hoss.Shell.app
xcrun simctl launch booted com.davidacm.hoss
```

## App Privacy (published)

App Store Connect asks this per app, not per build; TestFlight internal testing doesn't need it.

The app now runs the game, so the placeholder's **Data Not Collected** no longer holds. The answers, from
[`privacy-inventory.md`](privacy-inventory.md), matching `Platforms/iOS/Resources/PrivacyInfo.xcprivacy` (keep the two
in step). The owner published them in App Store Connect on 2026-12-23 and publishes any change to them:
  - *User Content → Other User Content*: the player name typed to join a table (shown to the table; not linked to an
    identity; not tracking; purpose: App Functionality).
  - *User Content → Gameplay Content*: the game itself (seats, bids, trump, cards played, scores), stored on the server
    and shown to everyone who opens the game by its code (App Functionality; not linked; not tracking).
  - *User Content → Customer Support*: the optional feedback message, with its context (page, game, stage, theme,
    viewport, device user agent) (App Functionality; not linked; not tracking).
  - *Diagnostics → Other Diagnostic Data*: server-side request telemetry (path, status, the app's user agent; errors)
    in Application Insights, only where enabled (purposes: **App Functionality** and **Analytics**, since the telemetry
    dashboard also reads it for usage; linked; not tracking). The app's requests carry the launch's random visit id
    (`X-Hoss-Visit`), so one launch's diagnostics read together; it is not an identifier in Apple's sense (below).
  - *Diagnostics → Performance Data*: the same telemetry's timings (request, database and handler durations, standard
    metrics) (App Functionality and Analytics; linked; not tracking). The owner's decision.
  - *Usage Data → Product Interaction*: the usage events (`POST /api/usage`, `src/Hoss/Features/Usage`): a fixed event
    name (LEARN TO PLAY started, skipped or finished; which coach idea was shown; a feature flag seen on or off, with
    the flag's name; a code join, an invite link opened, the app visit itself, and how the device came in last time:
    bots, friends or joined) and the launch's random visit id. Logged as customEvents in Application Insights and read on the
    telemetry dashboard, never stored in the database (purpose: **Analytics** only, since nothing in the app depends
    on them: `GameSession.SendUsageAsync` ignores the answer; linked; not tracking). The owner's decision.
  - *Identifiers → Device ID*: the app's random device id (`X-Hoss-Device`, kept in the web view's storage as
    `hoss-device`, made on first launch; `Hoss.Shared/Features/Usage/Device`), sent with every call from the start of a
    launch so the telemetry counts distinct devices a day (`user_Id`). Made from nothing about the player or the device
    (it is not the IDFA or the IDFV), not shared with anyone (purpose: **Analytics** only; linked; not tracking). The
    owner's decision; see "Linked to the user" below.
  - Not collected: contact info, location, user IDs, purchases, other usage data, advertising data, contacts,
    health, financial info. The visit id is made at random at each launch, kept in no storage and derived from
    nothing about the player or the device, so it is neither a *User ID* nor a *Device ID*.
  - Stored on the device (the seat and its token, the theme in the web view's localStorage) is not "collected" in
    Apple's sense, since it never leaves the device except as the game's own calls.
  - "Linked to the user": **yes** for *Device ID*, *Other Diagnostic Data*, *Performance Data* and *Product
    Interaction*; no for the rest. There are no accounts, but with the device id a device's diagnostics and usage events
    can be read together across launches, and its milestones name the game and seat it joined, whose stored name is
    whatever the player typed. Apple counts data as linked when it is tied to the user's identity "via their account,
    device, or other details", so the owner answered "linked" for these four (published in App Store Connect on
    2026-12-23). `PrivacyInfo.xcprivacy`'s `NSPrivacyCollectedDataTypeLinked` is true for the same four, and
    `PrivacyManifestShould` keeps this list and the manifest in step.
  - "Tracking": no, for every type. Nothing is combined with other companies' data for advertising or sold to a broker.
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
- **Universal Links:** game invitations at `https://playhoss.app/games/<id>` open that lobby in the app. The web
  host serves `/.well-known/apple-app-site-association` for the App ID
  `S742ZD4BF2.com.davidacm.hoss` (the Team ID prefix, not the app's Apple ID); the shell signs with
  `applinks:playhoss.app` in `Platforms/iOS/Entitlements.plist`. Before a signed release, enable **Associated Domains** for the App ID and
  regenerate the App Store provisioning profile so it contains that entitlement. The website remains the fallback
  when the app is not installed.
- **Vibration:** WKWebView has no `navigator.vibrate`, so the table's vibration cues are UIKit haptics:
  `AddHossUi(..., haptic: NativeHaptics.PlayAsync)`; `hoss-feedback.js` keeps the web's timing and hands each due
  pattern to the app ([sound-and-haptics.md](sound-and-haptics.md#the-ios-app) has the mapping). Haptics need no
  permission and send nothing off the device.
- **Safe area (edge to edge):** `MainPage` has `SafeAreaEdges="None"` and the web view's scroll view
  `ContentInsetAdjustmentBehavior.Never`, so the web view fills the screen; `index.html` (like the site's `App.razor`)
  uses `viewport-fit=cover`. The theme's own ground (wood or neon) fills the status bar / Dynamic Island band and the
  home-indicator band, and the content keeps clear of them by the theme's `--hoss-safe-*` insets (`env(safe-area-inset-*)`,
  `HossThemeProvider`; `MainLayout` pads every screen by them, fixed overlays add them). The page's native colour
  (#3A2416, the splash's) only shows before the web view paints. Status-bar text is light (`UIUserInterfaceStyle` Dark),
  right for both dark themes. `DevicesShould.KeepControlsAndTextOutOfTheNotchAndHomeIndicatorBands` checks the layout
  in Chromium with stand-in insets (`--hoss-safe-area-test-*`).
- **Coming back after a long pause:** see [below](#coming-back-after-a-long-pause).
- **Not in the app:** the feedback inbox (`/feedback-inbox`) has no link and the app has no address bar, so it can't be
  reached.
- **Icon and launch screen:** `Resources/AppIcon/appicon.svg` and `Resources/Splash/splash.svg` are copies of
  `src/Hoss.Web/wwwroot/icons/icon-ios.svg` (the Iron Marker, full-bleed; iOS rounds the corners) and `icon-wood.svg`
  (rounded, on the wooden ground), each with a size added. MAUI names an asset after its file and rejects hyphens, so
  the site's files can't be used in place: `assets/logo/render.js` writes them with the site's icons, and
  `AppIconsShould` fails if they drift. The iOS workflows also run for
  `src/Hoss.Web/wwwroot/icons/**`, so a logo change on main still starts a build.
- **Pipeline:** `ios-release.yml` also runs for `src/Hoss.Ui/**`, `src/Hoss.Shared/**` and the icons (their PRs no
  longer compile for iOS: [When no Mac runner comes](#when-no-mac-runner-comes)), so **every
  merged change to the game's screens starts a TestFlight release run, which uploads without an approval** once the
  signed build passes. Cancel the run before its upload step when you don't want that build.
- **Still to check on a device:** the hub's WebSocket from a phone network; the package scan doesn't see the shell
  (outside `Hoss.sln`): `Hoss.Ui` now brings `Microsoft.Extensions.Validation` 10.0.16 directly, which should lift the
  NU1903 on 10.0.0 seen with the maui-ios 10.0.20 workload.

### Coming back after a long pause

The owner's report (#211): after about 30 minutes in the background, the app came back to a blank wooden table with
Blazor's error banner at the bottom. What happens, from the code of MAUI 10's `BlazorWebView` and ASP.NET's
`WebViewManager`:

1. While the app is suspended, iOS ends the web view's **web content process** (memory). MAUI 10 sets no
   `webViewWebContentProcessDidTerminate` handler, so WebKit loads the page again itself once the app is visible (but not
   when it did so in the last 30 s or so).
2. The new page asks Blazor to attach (`AttachPage`). `WebViewManager.AttachToPageAsync` first disposes the old page's
   components, whose JS objects lived in the process that is gone; their JS calls reach the **new** page, which
   answers with a `JSException` ("JS object instance with ID N does not exist").
3. `Layout/HostHaptics` (on every screen of the app) caught only the web's `JSDisconnectedException` there. The
   `JSException` reached the renderer as an unhandled error, Blazor sent `NotifyUnhandledException` to the new page,
   and that page stopped for good: nothing drawn but `index.html`'s wooden ground, and `#blazor-error-ui`.

What the app does now:

- **No failure on the way back:** a component disposed after its page is gone catches the `JSException` too
  (`HostHapticsShould.Close_quietly_when_the_app_reloaded_the_page_under_it`). The others already did.
- **The page reloads itself:** `Hoss.Ui`'s `Layout/ErrorCard.razor.js` (in `index.html`, and in the site's
  `App.razor` through `<ErrorCard />`) watches `#blazor-error-ui`; the first time Blazor shows it, it hides it and
  reloads the page, which brings the player back to the table. At most once a minute (the time in sessionStorage
  `hoss-recover`), so a page that keeps failing never loops.
- **The app checks its page on resume:** `App`'s `Window.Resumed` calls `MainPage.CheckAfterPauseAsync`, which asks the
  web view for `document.readyState` and reloads it when there is no answer (a process WebKit did not bring back).
- **When reloading did not help:** the card, full screen on the theme's ground: "HOSS NEEDS A MOMENT", one plain
  sentence and **TRY AGAIN** (a reload). It carries the wooden table's values of its tokens (`:where(:root)`), so it
  is themed even on a page that failed before the theme painted. `index.html` holds a copy of the component's markup
  as rendered; `ErrorCardShould` fails when they differ (copy `cut.Markup` from a test). `RecoverShould` (E2E) checks
  the reload, the once-a-minute guard, TRY AGAIN and the card in both themes on the website.

Only a device shows the real thing: leave a game for 30 min or more (or open enough other apps that iOS reclaims
memory), come back, and the table should reappear by itself. The device log (`Diagnostics/DeviceLog`) says
`web view: no answer after the pause` when the resume check had to reload.
