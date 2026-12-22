# What runs when

Checks and releases run only for the changes that matter to them. A docs-only change runs no build, no tests, no
deploy and no TestFlight release; a server-only change never starts an App Store build. When a rule is unsure, it
runs the check.

`tests/scripts/ci-scope.test.sh` (in **Build & test**) holds the table below as fixtures: it runs
`.github/scripts/ci-scope.sh` on each kind of change, checks `ci.yml`'s wiring, and evaluates the path filters of
`deploy.yml`, `ios-release.yml`, `ios-shell.yml`, `security.yml` and `iac-scan.yml` the way GitHub does. Change a filter or a rule
there and the table here in the same PR.

## The table

✓ runs, – does not. "CI jobs" are the jobs of `ci.yml` besides **What changed** and **CI result**, which always run.
`ios-shell.yml` starts on every PR too (its `iOS shell result` check must always appear); its column says which PRs get
its macOS **compile** (`ios-compile-needed.sh`), the rest run only its two Linux jobs.

| Change | CI jobs (`ci.yml`) | Prod deploy (`deploy.yml`, push) | iOS release (`ios-release.yml`, push) | iOS shell compile (`ios-shell.yml`, PR) | CodeQL + packages (`security.yml`, PR) |
|---|---|---|---|---|---|
| Docs only (`docs/**`, any `*.md`, ADRs, pictures) | – | – | – | – | – |
| `CLAUDE.md` only | – | – | – | – | – |
| Release notes (`release-notes/*.md`) | Release notes, Build & test, SQL Server image | – | – | – | – |
| `assets/**/README.md`, `assets/**` pictures | – | – | – | – | – |
| Server code (`src/Hoss/**`, `src/Hoss.Web/**`) | ✓ all | ✓ | – | – | ✓ |
| `src/Hoss.Shared/**` | ✓ all | ✓ | ✓ | ✓ | ✓ |
| `src/Hoss.Ui/**` | ✓ all | ✓ | ✓ | ✓ | ✓ |
| `src/Hoss.Shell/**` (the iOS app) | ✓ all | – | ✓ | ✓ | ✓ |
| Site icons (`src/Hoss.Web/wwwroot/icons/**`) | ✓ all | ✓ | ✓ | ✓ | ✓ |
| Infra: Bicep, parameters, SQL | – | ✓ | – | – | ✓ |
| `infra/scripts/**` | Build & test, Deploy smoke scripts, SQL Server image | ✓ | – | – | ✓ |
| `Dockerfile`, `.dockerignore` | Container image | ✓ | – | – | ✓ |
| `contracts/**` (App API compatibility) | Build & test, SQL Server image | – | – | – | ✓ |
| `store/**` listing text (`*.txt`; its `*.md` are docs) | Build & test (`store-listing.test.sh`), SQL Server image | – | – | – | ✓ |
| The load runner (`tools/Hoss.Load/**`, [load-testing.md](load-testing.md)) | Build & test (it is in `Hoss.sln`; its tests are in `Hoss.Tests`), SQL Server image | – | – | its `.csproj` only (any project file) | ✓ |
| Tests only (`tests/**`) | ✓ all but Container image | – | – | – | ✓ |
| `ci.yml`, CI or deploy scripts (`.github/**`) | ✓ all | deploy's own files only | – | – | ✓ |
| iOS workflows, actions and scripts (`ios-*.yml`, `.github/actions/ios-*`, `ios-*.sh`, setup-maui, ...) | ✓ all | – | ✓ (not `ios-compile-needed.sh`: it changes no app) | ✓ | ✓ |
| NuGet bump (`Directory.Packages.props`) | ✓ all | ✓ | – | – | ✓ |
| Actions bump (every workflow) | ✓ all | ✓ | ✓ | ✓ | ✓ |
| Anything else (build-wide files, a new folder) | ✓ all | as its path says | – | – | ✓ |

The **Bicep security scan** (`iac-scan.yml`) starts on a PR only when its own files change (the workflow,
`ps-rule.yaml`, `.ps-rule/**`, its summary script and test); otherwise `deploy.yml` calls it once per prod release, after
the roll ([deploy.md](deploy.md#bicep-security-scan)).

Scheduled and manual workflows (`chaos-nightly.yml`, `testflight-status.yml` after a release,
`deploy-dev.yml`, the weekly deploy and Security runs) have no path filter: they run on their schedule or when started.
Dependabot's PRs follow the same rows (NuGet bump, Actions bump).

## CI: always runs, skips inside

`main`'s merge gate requires the check **CI result** on every PR ([ci-merge-gate.md](ci-merge-gate.md)). A workflow
skipped by a path filter reports no check at all, so a PR it skipped could never merge. So `ci.yml` has no path filter.
Its first job, **What changed** (`changes`), lists the changed files (a PR: the merge commit against its base; a push:
`before..sha`) and `ci-scope.sh` says which jobs they need:

| A changed file under | needs |
|---|---|
| `release-notes/` | Release notes (the note check) and Build & test (the app builds the notes in), SQL Server image |
| `*.md` anywhere else; pictures under `docs/` or `assets/` | nothing |
| `infra/` `.bicep`, `.bicepparam`, `.sql` | nothing (deploy.yml's Bicep build + lint checks them on the PR) |
| `infra/scripts/` | Build & test (their script tests), Deploy smoke scripts, SQL Server image |
| `Dockerfile`, `.dockerignore` | Container image |
| `tools/Hoss.Load/` (the load runner) | Build & test (the solution builds it; `Hoss.Tests/Load` tests it), SQL Server image |
| `docker-compose.yml`, other `infra/` files, `contracts/`, `store/` | Build & test (`SqlServerImageShould` reads every `.yml`/`.json` file; the App API check reads `contracts/`; the listing check reads `store/`), SQL Server image |
| `tests/` | every job but Container image |
| anything else (`src/`, `.github/`, build-wide files, a new path) | every job |

Coverage gate runs only when Build & test, the chaos shards and the E2E shards all do (it merges their reports, and the E2E shards' JS coverage). **SQL Server image**
(`sql-image`: the cached SQL Server test image, #150) runs when any job that starts SQL Server does (Build & test, Chaos,
E2E, Deploy smoke scripts), so a docs-only, infra Bicep or Dockerfile-only change does not even look the cache up. No
file list (the diff could not be read) runs everything. Every other job `needs: [changes]` and has
`if: ${{ needs.changes.outputs['<job>'] == 'true' }}`; the four SQL Server jobs need `[changes, sql-image]`. The test
fails when a new job is not wired that way.

**CI result** (`ci-result.sh`) then reads the `changes` outputs: a job skipped as **not needed** passes; a job the change
**needs** that was skipped anyway fails, as do a failed or cancelled job and a failed `changes` job (with no scope,
every gated job would be skipped). The same holds for **SQL Server image**: skipped because no SQL Server job runs, it
passes; needed but failed (the image could not be pulled), it fails, and so does each SQL Server job it then skipped. A docs-only PR therefore shows **What changed** and **CI result**, both green, and
merges.

## Deploy

`deploy.yml` starts on pushes that touch what the image or the infrastructure is built from: `src/**` except
`src/Hoss.Shell/**`, `infra/**`, the Dockerfile, the build-wide files and the deploy's own workflows and scripts. Docs,
tests and CI-only changes never roll prod or run the live smoke. Within a deploy, `deploy-plan.sh` still skips Bicep when
`infra/` did not change. The roll waits for **CI result** on the commit (`wait-for-ci.sh`), which is green whether a job
ran or was skipped as not needed, so a deploy of an infra-only commit (where CI ran only **What changed**) rolls too.

## iOS release

`ios-release.yml` starts on pushes to `main` that change what the app is built from or how it is released:
`src/Hoss.Ui/**`, `src/Hoss.Shell/**`, `src/Hoss.Shared/**`, the site icons (the app's icon and splash are copies of
them; a logo change on main starts a build so the copy is not forgotten) and the release pipeline (`ios-release.yml`,
`ios-build.yml`, setup-maui, the `ios-signed-ipa` action and the release scripts). Not docs, server code, infra, tests, or a
non-iOS workflow; and not `ios-compile-needed.sh`, which only decides a PR's iOS compile and changes nothing in the app.

**`src/Hoss.Shared` counts whole.** `Hoss.Shared.csproj` has no package, no framework reference and no exclusion: the
SDK compiles every `.cs` file in it, and `Hoss.Ui` (so the app) references the project. There is no server-only folder
in it (deciders, events and endpoints stay in `src/Hoss`), so any change there changes what the app compiles. A file
that only the server needs belongs in `src/Hoss`, not in `Hoss.Shared`.

**A server change never forces an app release.** Installed apps keep calling the API they were built with; the App API
compatibility check (ADR 0009, `contracts/app-live`, in Build & test) fails a PR that would break the released build's
requests once the app is live. A breaking server change comes with a compatibility route on the server, not with a new
app build.

**Not covered (owner's call):** a NuGet bump of a package the app ships (MudBlazor, SignalR client) changes the app too,
but `Directory.Packages.props` mostly moves server and test packages, so it starts neither the release nor the PR's iOS
compile. Release such a bump from the Actions tab (Run workflow), or add `Directory.Packages.props` to
`ios-compile-needed.sh`'s pattern if every bump should get the two-minute compile.

## CodeQL

`security.yml` skips **pull requests** that change only `*.md` files or pictures under `docs/` / `assets/`, following
GitHub's advice to avoid unnecessary scans of pull requests: there is no code to analyse, and neither job is a required
check, so the PR still merges. Pushes to `main` and the weekly run still analyse every commit, so the default branch's
code scanning results stay current.
