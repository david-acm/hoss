# Release notes and where a change shipped

One source for what changed, read three ways:

- **Players** read it in the app's **What's new** (`Hoss.Ui/WhatsNew`, built in from `release-notes/`).
- **TestFlight testers** read it as each build's **What to Test**, and the app's beta description says how to test Hoss
  in general.
- **GitHub** shows where each merged PR (and the issues it closes) went: production, which TestFlight build, and that
  build's state.

Nothing here commits to `main` (its "CI result" gate is strict): the notes come in with each PR, and everything after a
merge is written by workflows into GitHub releases, comments, labels and App Store Connect.

## Writing a note

Each **user-facing** change adds one file in its PR: `release-notes/<YYYY-MM-DD>-<short-slug>.md` (the date the PR is
opened or merged; the name is the note's id, so it sorts by date).

```
---
id: 2026-12-14-swap-asks-trump
title: Swapping asks for trump
audience: players
testers: Win a Hoss bid, name trump and check the swap already asks for the best trump.
---
When you go Hoss, the swap now asks your partner for their best trump, so you only pick the card to give up.
```

| Key | | |
|---|---|---|
| `id` | required | the file name without `.md` |
| `title` | required | short, in the players' words, at most 40 characters: while the note is the newest it is the landing page's What's new headline, and a second line pushes the page down. A `testers` note, which is never there, may have 60 (as may the players' notes from before December 24, 2026) |
| `audience` | required | `players` (the app's What's new and TestFlight) or `testers` (TestFlight only: a change worth testing that players would not notice) |
| `testers` | optional | how to test it, one line; TestFlight only |
| `flag` | optional | the `HossFeatures` flag the feature is behind (e.g. `HardBot`): the app shows the note to players only while that flag is on, and counts it new on the landing card once it is switched on; TestFlight keeps it and names the flag on its "To test" line (testers can switch flags); CI accepts only a real flag |

The text under the front matter is one or two plain sentences for players (at most 400 characters). No PR or issue
numbers, no jargon, no markdown headings. Values may be quoted; no comments, no other keys, LF line endings.

**CI checks every note** (`.github/scripts/release-notes-check.sh`, job **Release notes** in `ci.yml`): a PR that only
adds a note runs that job and Build & test (the app builds the notes in). A change that players would not see (CI,
docs, a refactor) needs no note. A PR with no note still shows up in TestFlight's notes, by its title, if it changed the
app (below).

## TestFlight: What to Test and the GitHub pre-release

After an iOS release run uploads a build, **TestFlight processing** (`testflight-status.yml`) runs:

1. **announce** (Linux, no secrets; `GITHUB_TOKEN` with `contents`, `issues` and `pull-requests: write`, `actions: read`)
   - `release-base.sh`: this build's commit (the release run numbered like the build) and the commit of the **previous
     successful release run** on `main` (the previous uploaded build). With none, or one not in `main`'s history, it
     falls back to the last 20 commits and warns.
   - `release-notes.sh`: the `release-notes/*.md` files added between the two commits, and the PRs merged between them
     (first-parent commits named `Title (#N)` or `Merge pull request #N`) that changed the app (`src/Hoss.Shell`,
     `src/Hoss.Ui`, `src/Hoss.Shared`, the site icons) or added a note. It writes What to Test (plain text, at most
     4000 characters: **WHAT'S NEW** for the players' notes, **FOR TESTERS** for the testers' ones, each with its
     "To test" line, then **ALSO IN THIS BUILD** with the title of each app PR that added no note) and the same as
     markdown with the PR list.
   - `testflight-github.sh announce`: a **pre-release** `TestFlight <version> (build <N>)`, tag `testflight-build-<N>` on
     the built commit, its body a state line, the range and the notes; never "latest". Then each PR and each issue it
     closes gets its TestFlight line (below) and the label `released:testflight`.
2. **check** (environment `testflight-status`, the App Store Connect key's copy)
   - `asc-test-info.sh`: as soon as Apple lists the build (a few minutes after the upload, while it is still
     processing), the build's **What to Test** (`betaBuildLocalizations.whatsNew`, en-US) and the app's **beta
     description** (`betaAppLocalizations.description`, from `.github/testflight/beta-app-description.txt`) plus the
     **feedback email** when the repository variable `TESTFLIGHT_FEEDBACK_EMAIL` is set. Written only when they differ.
   - `asc-build-check.sh`: the processing wait, as before.
   - `asc-test-info.sh` again if the first try could not set What to Test.
3. **report** (Linux, no secrets): `testflight-github.sh state` puts the build's final state on the release and on every
   PR's TestFlight line: ✅ ready for testers, ❌ processing failed at Apple, ⚠️ held for export compliance, ⏳ still
   processing after the wait, or ❔ unknown (the check did not report), with the run's link.

**Nothing after the upload fails it.** The upload is in `ios-release.yml` and has already succeeded; here, a note or
link GitHub or Apple refuses is a `::warning::` and the step goes on. Only the processing check itself fails the run.

## Production

`deploy.yml`'s **released** job runs after a deploy that rolled prod (not a rollback with `image_tag`, not a run that was
superseded or blocked by CI). `release-base.sh` finds the commit of the previous run whose `Deploy to Azure (prod)` job
succeeded; `release-notes.sh` lists the PRs merged since that changed what the image or the infrastructure is built
from (`deploy.yml`'s paths); `release-links.sh` gives each its Production line and the `released:prod` label, and the
same to the issues it closes. A PR that already has `released:prod` is left alone (so a re-deploy never rewrites when a
change first went out).

## The comment on a PR

One comment per PR and per closed issue, written by `github-actions[bot]` and edited in place (found by the hidden
marker `<!-- hoss-release-status -->`), one line per channel; each workflow replaces only its own line:

> **Where this shipped** (kept up to date by the release workflows)
>
> - **Production:** deployed by [CD - Deploy run 88](#) · 2026-12-14 15:02 UTC · `abc1234`
> - **TestFlight:** [1.0 (build 42)](#) · ✅ ready for testers · 2026-12-14 15:40 UTC

On an issue the line ends with "(via #N)", the PR that closed it. Labels: `released:prod` and `released:testflight`
(created on first use).

## Owner steps

- **The App Store Connect key's role.** Writing What to Test and the beta description needs a key that can edit
  TestFlight test information. If the first run warns "403 ... give the key the App Manager role", raise the key used by
  `testflight-status` (Users and Access → Integrations → the key) to **App Manager**, or give `testflight-status` a key
  of its own with that role ([docs/ios-release.md](ios-release.md#the-processing-check)). The upload key in
  `ios-signing` can stay Developer.
- **Optional:** the repository variable `TESTFLIGHT_FEEDBACK_EMAIL` (the address testers' feedback goes to). Unset, the
  feedback email in App Store Connect is left as it is.
- **Workflow permissions:** Settings → Actions → General → Workflow permissions may stay "Read repository contents":
  each job asks for the write permissions it needs in its own `permissions:`.

## Tests

`tests/scripts/release-notes.test.sh` (the note check, the collector and the range, throwaway git repositories and a
fake `gh`) and `tests/scripts/release-links.test.sh` (comments, labels, the pre-release and its states, What to Test
and the beta description against fake `gh` and `curl`, and the three workflows' wiring) run in **Build & test**.
