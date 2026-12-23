# Agent tooling in the cloud sandbox

Agents working on Hoss in a Claude Code cloud session run into the same walls every time (#124, #291). This page lists
each one with the workaround, so nobody has to find it again. Checked in a cloud session on 2026-12-22; when a retro
finds a new wall or one that no longer holds, update this page in the same PR.

## GitHub: REST only

- **GraphQL is refused** (HTTP 403), and so is everything built on it: `gh pr ...`, `gh issue ...`, `gh api graphql`.
  Use `gh api` with REST paths.
- **Open a PR** (push the branch first):
  ```bash
  gh api repos/david-acm/hoss/pulls -f title='...' -f head='<branch>' -f base=main -f body="$(cat body.md)" -F draft=true
  ```
- **The PR steps that need GraphQL** go through the `ccr/` routes on the same API:
  ```bash
  gh api repos/david-acm/hoss/pulls/<n>/ccr/review_threads                        # list review threads
  gh api -X POST repos/david-acm/hoss/pulls/<n>/ccr/comments/<comment_id>/resolve  # resolve one (or /unresolve)
  gh api -X POST repos/david-acm/hoss/pulls/<n>/ccr/ready_for_review              # draft -> ready
  gh api -X POST repos/david-acm/hoss/pulls/<n>/ccr/convert_to_draft
  gh api -X PUT  repos/david-acm/hoss/pulls/<n>/ccr/auto_merge -f merge_method=squash   # DELETE turns it off
  ```
- **Search** needs `is:issue` or `is:pull-request` in the query, or it answers 422:
  `gh api -X GET search/issues -f q='repo:david-acm/hoss is:issue <words>'`.
- **Page** with `per_page=100&page=N`; don't rely on `--paginate`.
- **Workflow dispatch and repository settings answer 403** (`quarantine-nightly.yml`'s dispatch did, #291). Don't
  look for another way in: ask the owner to run the workflow or change the setting, and say exactly which.

## CI evidence

- **Job logs read fine:** `gh api repos/david-acm/hoss/actions/jobs/<job_id>/logs` (find the ids with
  `.../actions/runs/<run_id>/jobs`). A skipped job has no log (404 `BlobNotFound`).
- **Artifacts can't be downloaded** (TRX, screenshots, chaos seed dumps): their storage host is blocked. Read the job's
  log and summary instead, and say in the PR what you couldn't see.
- **Don't push an empty commit to re-run CI.** Name the flaky test and its issue in the PR, and ask the owner for a
  re-run.
- **Waiting on CI:** don't poll with a foreground `sleep` loop. Subscribe to the PR's activity, or wait in the
  background.

## Network

- **Allowed:** the GitHub API, NuGet (`api.nuget.org`), the Microsoft package feed (`packages.microsoft.com`: .NET SDKs
  and Edge).
- **Blocked:** `docs.github.com`, `learn.microsoft.com`, the Playwright browser CDN, and GitHub's artifact storage.
  Look up Microsoft docs through the Microsoft Learn MCP tools when the session has them.
- A refused host is a policy, not a flake: don't retry it or probe other hosts. The proxy's `[agent-proxy]` lines at
  the end of a failed command name the host.

## Browsers for the E2E tests

- `playwright.ps1 install chromium` fails here (its CDN is blocked), and **WebKit can't run** in the sandbox.
- Use an installed Edge or Chromium instead: `PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH=/usr/bin/microsoft-edge dotnet test
  tests/Hoss.E2eTests --filter ...`. If neither is installed, Edge comes from `packages.microsoft.com`.

## A shared machine

- **One scratch folder per agent:** work in your own clone or worktree, and write temporary output there, never in
  another agent's folder or a fixed shared path.
- **Docker:** start at most one SQL Server container at a time, and run the slow tiers only for what you changed
  (CLAUDE.md, "What runs before a push"). Several agents running full suites at once crashed Docker and filled the disk.
- **Disk:** check free space before `Hoss.WebTests`, and delete your `bin/`, `obj/` and `TestResults/` when you're done.
