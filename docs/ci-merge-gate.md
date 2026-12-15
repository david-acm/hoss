# CI as the merge gate (#121)

`main` only takes a pull request whose CI is green on top of the current `main`. CI has one job that says so:
**`CI result`** (the last job of `.github/workflows/ci.yml`). It needs every other CI job (build and tests, the
E2E and Chaos shards, the coverage gate, the image, ...) and fails unless each of them succeeded or was skipped, so
the repository needs exactly one required check, and adding or splitting a job never changes a setting.
`tests/scripts/ci-result.test.sh` fails when a job is left out of its `needs`.

`ci.yml` has no path filter, so `CI result` appears on every PR, docs-only ones included: a skipped workflow would
report no check and the PR could never merge. Instead its first job, **What changed**, decides which jobs the change
needs, the others are skipped, and `CI result` counts a job skipped as not needed as a pass (and a needed job that was
skipped as a failure). The rules: [ci-scope.md](ci-scope.md).

Runs on `main` are never cancelled (each commit has its own concurrency group), so every merged commit gets a
`CI result`. Pull request runs still cancel their older run when the branch moves.

These settings are the owner's to apply, once. Agents cannot (the token has no administration rights).

## The settings

1. A **ruleset** on the default branch (`main`):
   - **Require status checks to pass**: the check `CI result`, from the GitHub Actions app.
   - **Require branches to be up to date before merging** (strict): the check must have run on the branch merged
     with the current `main`, not on a stale base.
   - Repository admins may bypass it (for an emergency fix while CI itself is broken).
2. **Allow auto-merge** (repository setting), so a pull request can be queued to merge the moment `CI result` is
   green.

## In the GitHub UI

1. **Settings → Rules → Rulesets → New ruleset → New branch ruleset.**
2. Ruleset name: `main merge gate`. Enforcement status: **Active**.
3. Bypass list: **Add bypass → Repository admin** (Always allow).
4. Target branches: **Add target → Include default branch**.
5. Branch rules: tick **Require status checks to pass**, then
   - tick **Require branches to be up to date before merging**,
   - **Add checks**: type `CI result` and pick it (source: GitHub Actions). It appears in the list once CI has run
     with this job on any branch.
6. **Create**.
7. **Settings → General → Pull Requests**: tick **Allow auto-merge**.

## With the GitHub CLI

From a shell signed in as the owner (`gh auth status`), in one go:

```bash
gh api -X POST repos/david-acm/hoss/rulesets --input - <<'JSON' && gh api -X PATCH repos/david-acm/hoss -F allow_auto_merge=true --jq '.allow_auto_merge'
{
  "name": "main merge gate",
  "target": "branch",
  "enforcement": "active",
  "bypass_actors": [
    { "actor_id": 5, "actor_type": "RepositoryRole", "bypass_mode": "always" }
  ],
  "conditions": { "ref_name": { "include": ["~DEFAULT_BRANCH"], "exclude": [] } },
  "rules": [
    {
      "type": "required_status_checks",
      "parameters": {
        "strict_required_status_checks_policy": true,
        "required_status_checks": [ { "context": "CI result", "integration_id": 15368 } ]
      }
    }
  ]
}
JSON
```

`actor_id: 5` is the built-in *Repository admin* role; `integration_id: 15368` is the GitHub Actions app, so only a
check posted by Actions (not by any other app or a commit status) satisfies the rule.

Check it took:

```bash
gh api repos/david-acm/hoss/rulesets --jq '.[] | "\(.id) \(.name) \(.enforcement)"'
gh api repos/david-acm/hoss/rules/branches/main --jq '.[] | .type, .parameters'
```

To undo: `gh api -X DELETE repos/david-acm/hoss/rulesets/<id>` (the id from the first command).

## The iOS check

A broken iOS build once merged while its PR's iOS checks were still running (#164: an XAML comment the iOS compile
rejects), and the next TestFlight build came about 1 h 40 min later. `ios-shell.yml` can be required too: it runs on
**every** pull request (no path filter) and ends in one job, **`iOS shell result`**, which is green when the iOS
compile passed or the PR did not need it (no change to `src/Hoss.Shell`, a project/package/SDK file or the iOS
pipeline: `.github/scripts/ios-render-needed.sh`), and red when the compile failed, was dropped for want of a runner,
was cancelled or was skipped although needed. A drop is re-run once automatically
([ios-release.md](ios-release.md#when-no-mac-runner-comes)); make this check required only if a second drop blocking a
merge until someone re-runs it is acceptable. A web-only PR gets it in seconds from two Linux jobs and spends no macOS minutes. The slow "iOS app
renders" check is not part of it (about 20 minutes; it stays advisory on a PR and runs before every TestFlight build).

The owner's step, once (after this check has run on any PR, so GitHub knows it): add **`iOS shell result`** (source:
GitHub Actions) next to `CI result` in the `main merge gate` ruleset.

- **In the GitHub UI:** Settings → Rules → Rulesets → `main merge gate` → Require status checks to pass → **Add checks**
  → type `iOS shell result`, pick it → **Save changes**.
- **With the GitHub CLI** (adds it to the existing ruleset, keeping everything else):

```bash
id="$(gh api repos/david-acm/hoss/rulesets --jq '.[] | select(.name == "main merge gate") | .id')"
gh api "repos/david-acm/hoss/rulesets/$id" \
  | jq '{name, target, enforcement, bypass_actors, conditions,
         rules: [.rules[] | if .type == "required_status_checks"
                  then .parameters.required_status_checks |= (map(select(.context != "iOS shell result"))
                       + [{"context": "iOS shell result", "integration_id": 15368}])
                  else . end]}' \
  | gh api -X PUT "repos/david-acm/hoss/rulesets/$id" --input - \
      --jq '.rules[] | select(.type == "required_status_checks") | .parameters.required_status_checks[].context'
```

It prints the required checks afterwards: `CI result` and `iOS shell result`. To drop it again, run the same with
`+ [...]` removed from the filter.

Required, it holds a PR that changes the app until its compile is green, about 2 minutes of compile plus the wait for
a macOS runner (usually seconds, sometimes 5-10 minutes on `xcode-27`). The check's name is the job's `name:` in
`ios-shell.yml`; renaming it means changing the ruleset in the same breath.

## What changes for agents

- Wait for **`CI result`** (and, once required, **`iOS shell result`**), not for single jobs: each is green only when
  every job it covers is.
- A branch behind `main` cannot merge until `main` is merged into it and CI is green again (never rebase or
  force-push; CLAUDE.md).
- `gh pr merge --auto` (or the REST/GraphQL equivalent) queues the merge for when `CI result` turns green.
