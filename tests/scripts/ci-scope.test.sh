#!/usr/bin/env bash
# What runs for which change (docs/ci-scope.md): .github/scripts/ci-scope.sh (ci.yml's `changes` job) on a fixture file
# list per kind of change, its --git mode in a throwaway repository, ci.yml's wiring, and the path filters of the
# workflows that start on their own (deploy.yml, ios-release.yml, ios-shell.yml, security.yml, iac-scan.yml) on the same fixtures,
# and the proof that lets a push to main skip what its PR's CI already ran (a fake gh). No GitHub, no .NET: git, bash, jq
# and python3.
# Run: bash tests/scripts/ci-scope.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SCRIPT="$ROOT/.github/scripts/ci-scope.sh"
WORKFLOWS="$ROOT/.github/workflows"
PASS=0; FAILED=0
WORK=""

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; [ -z "$WORK" ] || sed 's/^/    | /' "$WORK/log" 2>/dev/null; fi
  [ -z "$WORK" ] || rm -rf "$WORK"; WORK=""
}

# ── The table: kind of change -> files ──────────────────────────────────────────────────────────────────────────────
declare -A FILES=(
  [docs]="docs/deploy.md docs/decisions/0009-app-api-compatibility.md docs/screenshots/01-landing.png"
  [claude-md]="CLAUDE.md"
  [assets-readme]="assets/logo/README.md"
  [server]="src/Hoss/Features/PlayCard/PlayCardDecider.cs src/Hoss.Web/Program.cs"
  [shared]="src/Hoss.Shared/Domain/Card.cs"
  [ui]="src/Hoss.Ui/Pages/Game.razor"
  [shell]="src/Hoss.Shell/MauiProgram.cs"
  [icons]="src/Hoss.Web/wwwroot/icons/icon-ios.svg"
  [infra-bicep]="infra/main.bicep infra/env/prod.bicepparam infra/sql/grant-app-identity.sql"
  [infra-scripts]="infra/scripts/smoke-api.sh"
  [ci-workflow]=".github/workflows/ci.yml"
  [deploy-script]=".github/scripts/deploy-plan.sh"
  [ios-pipeline]=".github/workflows/ios-build.yml .github/scripts/ios-version.sh"
  [compile-needed-script]=".github/scripts/ios-compile-needed.sh"
  [ios-actions]=".github/actions/ios-signed-ipa/action.yml"
  [tests]="tests/Hoss.Tests/Domain/TrumpsShould.cs tests/Hoss.WebTests/Slices/PlayCardShould.cs"
  [nuget-bump]="Directory.Packages.props"
  [actions-bump]=".github/workflows/ci.yml .github/workflows/ios-build.yml .github/workflows/deploy-azure.yml"
  [dockerfile]="Dockerfile"
  [contracts]="contracts/app-live"
  [store-listing]="store/en-US/description.txt"
  [load-runner]="tools/Hoss.Load/LoadRun.cs tools/Hoss.Load/Hoss.Load.csproj"
  [release-note]="release-notes/2026-12-14-swap-asks-trump.md"
  [release-script]=".github/scripts/release-links.sh"
  [mac-runner-retry]=".github/workflows/mac-runner-retry.yml .github/scripts/mac-runner.sh"
)

# ci.yml's jobs each kind needs (the rest are skipped as not needed).
declare -A CI=(
  [docs]="" [claude-md]="" [assets-readme]="" [infra-bicep]=""
  [server]=all [shared]=all [ui]=all [shell]=all [icons]=all
  [ci-workflow]=all [deploy-script]=all [ios-pipeline]=all [compile-needed-script]=all
  [ios-actions]=all
  [nuget-bump]=all [actions-bump]=all
  [infra-scripts]="build-test smoke-scripts sql-image"
  [tests]="build-test chaos coverage e2e smoke-scripts sql-image"
  [dockerfile]="image"
  [contracts]="build-test sql-image"
  [store-listing]="build-test sql-image"
  [load-runner]="build-test sql-image"
  [release-note]="release-notes build-test sql-image"
  [release-script]=all
  [mac-runner-retry]=all
)
ALL_JOBS="build-test chaos coverage e2e smoke-scripts image sql-image release-notes"
# The jobs that start SQL Server: each needs `sql-image` (the cached image), which runs whenever one of them does.
SQL_JOBS="build-test chaos e2e smoke-scripts"

# The kinds that start each workflow (on the event named), every other kind must not.
declare -A STARTS=(
  [deploy.yml:push]="server shared ui icons infra-bicep infra-scripts deploy-script nuget-bump actions-bump dockerfile"
  [ios-release.yml:push]="shared ui shell icons ios-pipeline ios-actions actions-bump"
  # Every PR: its "iOS shell result" check must always appear (main's ruleset can require it); the first job decides
  # what spends macOS minutes (ios-compile-needed.sh, tested in ios-release.test.sh).
  [ios-shell.yml:pull_request]="${!FILES[*]}"
  [security.yml:pull_request]="server shared ui shell icons infra-bicep infra-scripts ci-workflow deploy-script ios-pipeline
                               ios-actions compile-needed-script tests nuget-bump actions-bump dockerfile contracts store-listing
                               release-script mac-runner-retry load-runner"
  # The Bicep security scan starts on a PR only when the scan's own files change (none of these kinds); per release it is
  # called by deploy.yml.
  [iac-scan.yml:pull_request]=""
  [ci.yml:pull_request]="${!FILES[*]}"
  [ci.yml:push]="${!FILES[*]}"
)

scope_of() { # scope_of <kind>: the jobs ci-scope.sh says are needed, sorted, one line
  tr ' ' '\n' <<<"${FILES[$1]}" | GITHUB_OUTPUT="" GITHUB_STEP_SUMMARY="" bash "$SCRIPT" | awk -F= '$2 == "true" { print $1 }' | sort | xargs
}
expected_jobs() { local want="${CI[$1]}"; [ "$want" = all ] && want="$ALL_JOBS"; tr ' ' '\n' <<<"$want" | sed '/^$/d' | sort | xargs; }

for kind in $(printf '%s\n' "${!FILES[@]}" | sort); do
  t() { local got want; got="$(scope_of "$1")"; want="$(expected_jobs "$1")"
        [ "$got" = "$want" ] || { echo "ci.yml jobs for $1: got [$got], want [$want]"; return 1; }; }
  check "ci-scope: $kind runs [$(expected_jobs "$kind")]" t "$kind"
done

t_every_kind_is_in_the_table() { local kind; for kind in "${!FILES[@]}"; do [ -n "${CI[$kind]+x}" ] || { echo "no CI row: $kind"; return 1; }; done; }
check "every kind of change has a CI row" t_every_kind_is_in_the_table

t_unknown_path_runs_everything() { [ "$(printf 'something/new.txt\n' | bash "$SCRIPT" | grep -c '=true')" = 8 ]; }
check "an unknown path runs every job" t_unknown_path_runs_everything

t_no_list_runs_everything() { [ "$(printf '\n' | bash "$SCRIPT" | grep -c '=true')" = 8 ]; }
check "no file list runs every job" t_no_list_runs_everything

t_docs_plus_code_runs_everything() { [ "$(printf 'docs/deploy.md\nsrc/Hoss/CritterStack.cs\n' | bash "$SCRIPT" | grep -c '=true')" = 8 ]; }
check "docs plus code runs every job" t_docs_plus_code_runs_everything

t_coverage_needs_both_reports() {
  # coverage merges Build & test's, the chaos shards' and the E2E shards' (JS) reports: never on without all three.
  [ "$(printf 'contracts/app-live\n' | bash "$SCRIPT" | grep '^coverage=')" = coverage=false ]
}
check "coverage runs only with build-test, chaos and e2e" t_coverage_needs_both_reports

t_sql_image_runs_with_any_sql_job() {
  # The cached SQL Server image: on whenever a job that starts SQL Server is, off when none is (a Dockerfile change
  # runs only Container image, which builds its own image).
  [ "$(printf 'Dockerfile\n' | bash "$SCRIPT" | grep '^sql-image=')" = sql-image=false ] &&
    [ "$(printf 'docs/a.md\n' | bash "$SCRIPT" | grep '^sql-image=')" = sql-image=false ] &&
    [ "$(printf 'contracts/app-live\n' | bash "$SCRIPT" | grep '^sql-image=')" = sql-image=true ] &&
    [ "$(printf 'infra/scripts/smoke-api.sh\n' | bash "$SCRIPT" | grep '^sql-image=')" = sql-image=true ]
}
check "sql-image runs exactly when a SQL Server job does" t_sql_image_runs_with_any_sql_job

t_writes_outputs_and_summary() {
  WORK="$(mktemp -d)"
  printf 'docs/deploy.md\n' | GITHUB_OUTPUT="$WORK/out" GITHUB_STEP_SUMMARY="$WORK/sum" bash "$SCRIPT" > "$WORK/log" 2>&1
  grep -qx 'build-test=false' "$WORK/out" && grep -qx 'image=false' "$WORK/out" && grep -q '| e2e | skipped: not needed |' "$WORK/sum"
}
check "writes \$GITHUB_OUTPUT and a summary table" t_writes_outputs_and_summary

# ── --git: the file list from the checkout ──────────────────────────────────────────────────────────────────────────
repo() {
  WORK="$(mktemp -d)"; : > "$WORK/log"; git init -q -b main "$WORK/repo"; cd "$WORK/repo" || return 1
  git config user.email t@example.com; git config user.name t
  mkdir -p docs src && echo a > docs/a.md && echo a > src/a.cs && git add -A && git commit -qm base
}
commit() { mkdir -p "$(dirname "$1")"; echo "$RANDOM" >> "$1"; git add -A; git commit -qm "$1"; }
scope_git() { "$@" bash "$SCRIPT" --git 2>>"$WORK/err" | tee -a "$WORK/out" | awk -F= '$2 == "true" { print $1 }' | xargs; }

t_git_pull_request_diffs_the_merge_commit_with_its_base() {
  repo || return 1
  git checkout -q -b pr; commit docs/b.md; git checkout -q main; commit src/main-moved.cs
  git merge -q --no-ff --no-edit pr   # the checkout of a pull_request event: the merge commit, base first
  local got; got="$(scope_git env EVENT=pull_request)"; cd "$ROOT" || return 1
  [ -z "$got" ]   # only the PR's docs: main's own src change since the branch point is not the PR's
}
check "--git on a PR diffs the merge commit with its base" t_git_pull_request_diffs_the_merge_commit_with_its_base

t_git_push_diffs_before_and_head() {
  repo || return 1; local before; before="$(git rev-parse HEAD)"; commit infra/scripts/owner-setup.sh
  local got; got="$(scope_git env EVENT=push BEFORE="$before")"; cd "$ROOT" || return 1
  [ "$got" = "build-test smoke-scripts sql-image" ]
}
check "--git on a push diffs BEFORE..HEAD" t_git_push_diffs_before_and_head

t_git_push_without_before_runs_everything() {
  repo || return 1; commit docs/c.md
  local got; got="$(scope_git env EVENT=push BEFORE=0000000000000000000000000000000000000000)"; cd "$ROOT" || return 1
  [ "$got" = "$ALL_JOBS" ]
}
check "--git on a new branch (BEFORE all zeros) runs every job" t_git_push_without_before_runs_everything

t_git_push_with_unknown_before_runs_everything() {
  repo || return 1; commit docs/c.md
  local got; got="$(scope_git env EVENT=push BEFORE=1111111111111111111111111111111111111111)"; cd "$ROOT" || return 1
  [ "$got" = "$ALL_JOBS" ]
}
check "--git with a BEFORE it cannot fetch runs every job" t_git_push_with_unknown_before_runs_everything

# ── A merge CI already proved (push to main) ────────────────────────────────────────────────────────────────────────
# Under main's "up to date" rule a squash merge's tree is the PR head's tree, which the PR's own CI run passed. On a push
# to main, ci-scope.sh then needs no job but the SQL Server image (it keeps main's cache entry, the one every PR reads)
# and names the proving run; anything less than proof runs the push's normal scope (here a src/ change: every job).
# A fake gh answers each API path from a fixture file; a missing fixture is an API error.
proof_repo() {
  WORK="$(mktemp -d)"; : > "$WORK/log"; mkdir -p "$WORK/bin" "$WORK/gh"; PUSH_BEFORE=""
  cat > "$WORK/bin/gh" <<'GH'
#!/usr/bin/env bash
echo "$*" >> "$FAKE_GH/calls"
[ "${1:-}" = api ] || exit 1
key="$(printf '%s' "$2" | tr '/?=&.' '_____')"
if [ -f "$FAKE_GH/$key" ]; then cat "$FAKE_GH/$key"; else echo "fake gh: no fixture for $2" >&2; exit 1; fi
GH
  chmod +x "$WORK/bin/gh"
  git init -q -b main "$WORK/repo"; cd "$WORK/repo" || return 1
  git config user.email t@example.com; git config user.name t
  mkdir -p docs src && echo a > docs/a.md && git add -A && git commit -qm first
  FIRST="$(git rev-parse HEAD)"
  echo a > src/a.cs && git add -A && git commit -qm base
  BASE="$(git rev-parse HEAD)"
  git checkout -q -b pr; echo pr >> src/a.cs; git commit -qam 'the PR'; HEAD_SHA="$(git rev-parse HEAD)"
  git checkout -q main; git checkout -q pr -- .; git commit -qm 'Squash of the PR (#42)'
  MERGE_SHA="$(git rev-parse HEAD)"
  local tree; tree="$(git rev-parse "$HEAD_SHA^{tree}")"
  route "repos/o/r/commits/$MERGE_SHA/pulls" "[$(pr_json)]"
  route "repos/o/r/git/commits/$HEAD_SHA" "{\"sha\":\"$HEAD_SHA\",\"tree\":{\"sha\":\"$tree\"}}"
  route "repos/o/r/compare/$BASE...$HEAD_SHA" '{"status":"ahead","ahead_by":1,"behind_by":0}'
  route "$(runs_path)" "{\"workflow_runs\":[$(run_json 7 success)]}"
  route "repos/o/r/actions/runs/7/jobs?filter=latest&per_page=100" "$(jobs_json success)"
}
route() { printf '%s' "$2" > "$WORK/gh/$(printf '%s' "$1" | tr '/?=&.' '_____')"; }
unroute() { rm -f "$WORK/gh/$(printf '%s' "$1" | tr '/?=&.' '_____')"; }
runs_path() { echo "repos/o/r/actions/workflows/ci.yml/runs?head_sha=$HEAD_SHA&event=pull_request&per_page=20"; }
pr_json() { # pr_json [number] [jq filter applied to the PR]
  jq -c -n --arg m "$MERGE_SHA" --arg h "$HEAD_SHA" --argjson n "${1:-42}" \
    "{number: \$n, merged_at: \"2026-12-22T10:00:00Z\", merge_commit_sha: \$m, base: {ref: \"main\"},
      head: {sha: \$h, repo: {full_name: \"o/r\"}}} | ${2:-.}"
}
run_json() { # run_json <id> <conclusion> [status] [head repo]
  jq -c -n --arg h "$HEAD_SHA" --argjson id "$1" --arg c "$2" --arg s "${3:-completed}" --arg r "${4:-o/r}" \
    '{id: $id, event: "pull_request", status: $s, conclusion: (if $s == "completed" then $c else null end), head_sha: $h,
      path: ".github/workflows/ci.yml", head_repository: {full_name: $r}, html_url: "https://github.com/o/r/actions/runs/\($id)"}'
}
jobs_json() { # jobs_json <CI result conclusion|none>
  if [ "$1" = none ]; then echo '{"jobs":[{"id":1,"name":"Build & test","status":"completed","conclusion":"success"}]}'
  else echo "{\"jobs\":[{\"id\":1,\"name\":\"Build & test\",\"status\":\"completed\",\"conclusion\":\"success\"},{\"id\":2,\"name\":\"CI result\",\"status\":\"completed\",\"conclusion\":\"$1\"}]}"; fi
}
# prove [env overrides...]: ci-scope.sh --git as ci.yml's `changes` job runs it on that push; prints the jobs it needs.
prove() {
  env PATH="$WORK/bin:$PATH" FAKE_GH="$WORK/gh" GH_TOKEN=x EVENT=push REF=refs/heads/main REPO=o/r BEFORE="${PUSH_BEFORE:-$BASE}" \
    GITHUB_OUTPUT="$WORK/output" GITHUB_STEP_SUMMARY="$WORK/summary" "$@" bash "$SCRIPT" --git 2>>"$WORK/err" \
    | tee -a "$WORK/out" | awk -F= '$2 == "true" { print $1 }' | xargs
  cat "$WORK/err" "$WORK/out" >> "$WORK/log" 2>/dev/null
}
full_run() { local got; got="$(prove "$@")"; cd "$ROOT" || return 1
  [ "$got" = "$ALL_JOBS" ] || { echo "got [$got], want every job" >> "$WORK/log"; return 1; }
  ! grep -q '^proven-run=.' "$WORK/output" || { echo "named a proving run" >> "$WORK/log"; return 1; }; }

t_a_proven_merge_runs_no_job() {
  proof_repo || return 1; local got; got="$(prove)"; cd "$ROOT" || return 1
  [ "$got" = sql-image ] || { echo "got [$got], want [sql-image]" >> "$WORK/log"; return 1; }
  grep -qx 'proven-pr=42' "$WORK/output" && grep -qx 'proven-run=https://github.com/o/r/actions/runs/7' "$WORK/output" \
    && grep -q 'PR #42' "$WORK/summary" && grep -q 'https://github.com/o/r/actions/runs/7' "$WORK/summary"
}
check "a merge whose tree its PR's CI proved green runs no job, and names the run" t_a_proven_merge_runs_no_job

t_a_proven_merge_reads_the_right_things() {
  # The run is ci.yml's, on the PR's head, from a pull_request event; its "CI result" job is the one read.
  proof_repo || return 1; prove > /dev/null; cd "$ROOT" || return 1
  grep -q "commits/$MERGE_SHA/pulls" "$WORK/gh/calls" && grep -q "actions/workflows/ci.yml/runs?head_sha=$HEAD_SHA&event=pull_request" "$WORK/gh/calls" \
    && grep -q 'actions/runs/7/jobs' "$WORK/gh/calls"
}
check "the proof reads ci.yml's pull_request run on the PR's head" t_a_proven_merge_reads_the_right_things

t_a_pull_request_is_never_proven() {
  proof_repo || return 1; git merge -q --no-ff --no-edit pr 2>/dev/null; full_run EVENT=pull_request || return 1
  [ ! -s "$WORK/gh/calls" ] || { echo "called gh on a pull_request" >> "$WORK/log"; return 1; }
}
check "proof: a pull_request event is never skipped (no API call)" t_a_pull_request_is_never_proven

proof_case() { # proof_case <name> <arrange function> [env overrides...]
  local name="$1" arrange="$2"; shift 2
  check "proof fails open, full scope: $name" fails_open "$arrange" "$@"
}
fails_open() { local arrange="$1"; shift; proof_repo || return 1; "$arrange" || return 1; full_run "$@"; }
nothing() { :; }
two_commits() { PUSH_BEFORE="$FIRST"; }
no_pr() { route "repos/o/r/commits/$MERGE_SHA/pulls" '[]'; }
two_prs() { route "repos/o/r/commits/$MERGE_SHA/pulls" "[$(pr_json 42),$(pr_json 43)]"; }
pr_not_merged() { route "repos/o/r/commits/$MERGE_SHA/pulls" "[$(pr_json 42 '.merged_at = null')]"; }
pr_merged_as_another_commit() { route "repos/o/r/commits/$MERGE_SHA/pulls" "[$(pr_json 42 '.merge_commit_sha = "1111111111111111111111111111111111111111"')]"; }
pr_into_another_branch() { route "repos/o/r/commits/$MERGE_SHA/pulls" "[$(pr_json 42 '.base.ref = "release"')]"; }
pr_from_a_fork() { route "repos/o/r/commits/$MERGE_SHA/pulls" "[$(pr_json 42 '.head.repo.full_name = "someone/r"')]"; }
pr_from_a_deleted_fork() { route "repos/o/r/commits/$MERGE_SHA/pulls" "[$(pr_json 42 '.head.repo = null')]"; }
another_tree() { route "repos/o/r/git/commits/$HEAD_SHA" "{\"sha\":\"$HEAD_SHA\",\"tree\":{\"sha\":\"2222222222222222222222222222222222222222\"}}"; }
head_behind_main() { route "repos/o/r/compare/$BASE...$HEAD_SHA" '{"status":"diverged","ahead_by":1,"behind_by":1}'; }
no_ci_run() { route "$(runs_path)" '{"workflow_runs":[]}'; }
run_failed() { route "$(runs_path)" "{\"workflow_runs\":[$(run_json 7 failure)]}"; }
run_cancelled() { route "$(runs_path)" "{\"workflow_runs\":[$(run_json 7 cancelled)]}"; }
run_in_progress() { route "$(runs_path)" "{\"workflow_runs\":[$(run_json 7 '' in_progress)]}"; }
run_from_a_fork() { route "$(runs_path)" "{\"workflow_runs\":[$(run_json 7 success completed someone/r)]}"; }
newest_run_failed() { route "$(runs_path)" "{\"workflow_runs\":[$(run_json 7 success),$(run_json 9 failure)]}"; }
ci_result_failed() { route "repos/o/r/actions/runs/7/jobs?filter=latest&per_page=100" "$(jobs_json failure)"; }
ci_result_cancelled() { route "repos/o/r/actions/runs/7/jobs?filter=latest&per_page=100" "$(jobs_json cancelled)"; }
ci_result_skipped() { route "repos/o/r/actions/runs/7/jobs?filter=latest&per_page=100" "$(jobs_json skipped)"; }
no_ci_result_job() { route "repos/o/r/actions/runs/7/jobs?filter=latest&per_page=100" "$(jobs_json none)"; }
pulls_api_error() { unroute "repos/o/r/commits/$MERGE_SHA/pulls"; }
commit_api_error() { unroute "repos/o/r/git/commits/$HEAD_SHA"; }
compare_api_error() { unroute "repos/o/r/compare/$BASE...$HEAD_SHA"; }
runs_api_error() { unroute "$(runs_path)"; }
jobs_api_error() { unroute "repos/o/r/actions/runs/7/jobs?filter=latest&per_page=100"; }
not_json() { route "repos/o/r/commits/$MERGE_SHA/pulls" 'not json'; }

proof_case "a direct push (no PR)" no_pr
proof_case "more than one PR merged as the commit" two_prs
proof_case "the PR is not merged" pr_not_merged
proof_case "the PR merged as another commit" pr_merged_as_another_commit
proof_case "the PR's base is not main" pr_into_another_branch
proof_case "the PR's head is in a fork" pr_from_a_fork
proof_case "the PR's head repository is gone" pr_from_a_deleted_fork
proof_case "the merged tree differs from the PR head's" another_tree
proof_case "the PR's head did not contain main's previous commit" head_behind_main
proof_case "no CI run on the PR's head" no_ci_run
proof_case "the PR's CI run failed" run_failed
proof_case "the PR's CI run was cancelled" run_cancelled
proof_case "the PR's CI run has not finished" run_in_progress
proof_case "the CI run is a fork's" run_from_a_fork
proof_case "the newest CI run on the head failed (an older one passed)" newest_run_failed
proof_case "its CI result failed" ci_result_failed
proof_case "its CI result was cancelled" ci_result_cancelled
proof_case "its CI result was skipped" ci_result_skipped
proof_case "the run has no CI result job" no_ci_result_job
proof_case "GitHub refuses the PR lookup" pulls_api_error
proof_case "GitHub refuses the head commit" commit_api_error
proof_case "GitHub refuses the comparison" compare_api_error
proof_case "GitHub refuses the run list" runs_api_error
proof_case "GitHub refuses the run's jobs" jobs_api_error
proof_case "GitHub answers something that is not JSON" not_json
proof_case "a push of more than one commit" two_commits
proof_case "workflow_dispatch" nothing EVENT=workflow_dispatch
proof_case "schedule" nothing EVENT=schedule
proof_case "a push to another branch" nothing REF=refs/heads/other
proof_case "no repository named" nothing REPO=

# ── ci.yml's wiring ─────────────────────────────────────────────────────────────────────────────────────────────────
# Every job but `changes`, "CI result" and "Flaky test issues" needs `changes` and runs only when its own output says so; the outputs are
# exactly ci-scope.sh's jobs. The jobs that start SQL Server also need `sql-image`.
t_ci_jobs_are_gated_by_changes() {
  WORK="$(mktemp -d)"
  python3 - "$WORKFLOWS/ci.yml" "$ALL_JOBS" "$SQL_JOBS" > "$WORK/log" 2>&1 <<'PY'
import re, sys
text = open(sys.argv[1]).read().split('\n')
want = sorted(sys.argv[2].split())
sql_jobs = sys.argv[3].split()
jobs, current = {}, None
in_jobs = False
for line in text:
    if re.match(r'^jobs:', line): in_jobs = True; continue
    if in_jobs and re.match(r'^\S', line): in_jobs = False
    if not in_jobs: continue
    m = re.match(r'^  ([A-Za-z0-9_-]+):\s*$', line)
    if m: current = m.group(1); jobs[current] = []; continue
    if current: jobs[current].append(line)
ok = True
def fail(msg):
    global ok; ok = False; print(msg)
if 'changes' not in jobs: fail('ci.yml has no `changes` job'); sys.exit(1)
body = '\n'.join(jobs['changes'])
outputs = sorted(re.findall(r'^      ([A-Za-z0-9_-]+): \$\{\{ steps\.scope\.outputs\[\'([A-Za-z0-9_-]+)\'\] \}\}', body, re.M))
names = sorted(o for o, src in outputs if o == src and not o.startswith('proven-'))
if names != want: fail(f'changes outputs {names}, want {want}')
if 'ci-scope.sh --git' not in body: fail('changes does not run ci-scope.sh --git')
# The proof of a merge CI already ran (push to main): its outputs for CI result, the API reads it needs (this job only),
# and what the script is told about the run.
for o in ('proven-pr', 'proven-run'):
    if (o, o) not in outputs: fail(f'changes does not output {o}')
for line in ('actions: read', 'pull-requests: read', 'REPO: ${{ github.repository }}', 'REF: ${{ github.ref }}',
             'GH_TOKEN: ${{ github.token }}'):
    if line not in body: fail(f'changes lacks `{line}`')
for job, lines in jobs.items():
    b = '\n'.join(lines)
    # The flaky-test issues job files what the test jobs left (#222): it runs after them, whenever one of them ran.
    if job == 'changes' or 'name: CI result' in b or 'name: Flaky test issues' in b: continue
    needs = re.search(r'^    needs: \[([^\]]*)\]', b, re.M)
    needed = [n.strip() for n in needs.group(1).split(',')] if needs else []
    if 'changes' not in needed: fail(f'{job} does not need changes')
    if job in sql_jobs and 'sql-image' not in needed: fail(f'{job} starts SQL Server but does not need sql-image')
    cond = f"if: ${{{{ needs.changes.outputs['{job}'] == 'true' }}}}"
    if cond not in b: fail(f'{job} lacks `{cond}`')
    if job not in want: fail(f'{job} is not a job ci-scope.sh decides')
sys.exit(0 if ok else 1)
PY
}
check "ci.yml: every job needs \`changes\` and runs on its output" t_ci_jobs_are_gated_by_changes

# ── The workflows' own path filters ─────────────────────────────────────────────────────────────────────────────────
# starts <workflow> <event> <files...>: exit 0 when GitHub would start the workflow for that event and those files.
# GitHub's rules: no `on.<event>` never starts; no filter always does; `paths` starts when some file's last matching
# pattern is not a `!` one; `paths-ignore` starts unless every file's last matching pattern ignores it.
starts() {
  python3 - "$WORKFLOWS/$1" "$2" "${@:3}" <<'PY'
import re, sys
path, event, files = sys.argv[1], sys.argv[2], sys.argv[3:]
lines = open(path).read().split('\n')
def block(lines, indent, key):
    out, inside = [], False
    for line in lines:
        if re.match(rf'^{" " * indent}{re.escape(key)}:', line): inside = True; continue
        if inside and line.strip() and not line.startswith(' ' * (indent + 1)) and not line.lstrip().startswith('#'): break
        if inside: out.append(line)
    return out, inside
on, found = block(lines, 0, 'on')
if not found: sys.exit(2)
ev, found = block(on, 2, event)
if not found: sys.exit(1)
def patterns(key):
    items, f = block(ev, 4, key)
    return [re.sub(r'\s+#.*$', '', l.strip()[2:]).strip().strip('\'"') for l in items if l.strip().startswith('- ')] if f else None
def rx(glob):
    out, i = '', 0
    while i < len(glob):
        if glob.startswith('**/', i): out += '(?:.*/)?'; i += 3
        elif glob.startswith('**', i): out += '.*'; i += 2
        elif glob[i] == '*': out += '[^/]*'; i += 1
        elif glob[i] == '?': out += '[^/]'; i += 1
        else: out += re.escape(glob[i]); i += 1
    return re.compile(out + r'\Z')
def last_match(pats, f):
    hit = None
    for p in pats:
        neg = p.startswith('!')
        if rx(p[1:] if neg else p).match(f): hit = not neg
    return hit
paths, ignore = patterns('paths'), patterns('paths-ignore')
if paths is not None: sys.exit(0 if any(last_match(paths, f) for f in files) else 1)
if ignore is not None: sys.exit(0 if any(not last_match(ignore, f) for f in files) else 1)
sys.exit(0)
PY
}

for key in $(printf '%s\n' "${!STARTS[@]}" | sort); do
  wf="${key%%:*}"; ev="${key#*:}"
  for kind in $(printf '%s\n' "${!FILES[@]}" | sort); do
    # shellcheck disable=SC2086 # the kinds and files are words
    if grep -qx -- "$kind" <<<"$(tr -s ' \n' '\n' <<<"${STARTS[$key]}")"; then
      t() { starts "$1" "$2" ${FILES[$3]}; }
      check "$wf on $ev starts for $kind" t "$wf" "$ev" "$kind"
    else
      t() { ! starts "$1" "$2" ${FILES[$3]}; }
      check "$wf on $ev does not start for $kind" t "$wf" "$ev" "$kind"
    fi
  done
done

echo "ci-scope.test.sh: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
