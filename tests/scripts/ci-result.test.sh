#!/usr/bin/env bash
# Tests for .github/scripts/ci-result.sh (the "CI result" job: the one check main's ruleset requires, #121) on
# hand-written `needs` JSON, and the guard that it needs every other job of ci.yml. jq, no GitHub.
# Run: bash tests/scripts/ci-result.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SCRIPT="$ROOT/.github/scripts/ci-result.sh"
PASS=0; FAILED=0

# needs <job>=<result>... : the JSON of `toJSON(needs)` for those jobs.
needs() {
  local pair json="{}"
  for pair in "$@"; do json="$(jq -c --arg k "${pair%%=*}" --arg r "${pair#*=}" '. + {($k): {result: $r, outputs: {}}}' <<< "$json")"; done
  echo "$json"
}

run() { WORK="$(mktemp -d)"; NEEDS="$1" GITHUB_STEP_SUMMARY="$WORK/summary.md" bash "$SCRIPT" "${@:2}" > "$WORK/log" 2>&1; echo $? > "$WORK/exit"; }
exit_is() { [ "$(cat "$WORK/exit")" = "$1" ]; }
says() { grep -q -- "$1" "$WORK/log"; }

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/log" 2>/dev/null; fi
  rm -rf "$WORK"
}

t_all_success_passes() {
  run "$(needs build-test=success e2e=success image=success)"
  exit_is 0 && says 'every CI job passed'
}

t_a_failure_fails_and_is_named() {
  run "$(needs build-test=success e2e=failure image=success)"
  exit_is 1 && says 'e2e: failure' && ! says 'build-test: failure'
}

t_a_cancelled_job_fails() {
  # A cancelled run is no result: main's merged commit must never count as green without its tests.
  run "$(needs build-test=cancelled e2e=success)"
  exit_is 1 && says 'build-test: cancelled'
}

t_a_skipped_job_passes() {
  # A job skipped by its own `if` (or because a job it needs failed, which then fails this check by itself).
  run "$(needs build-test=success coverage=skipped)"
  exit_is 0
}

t_every_job_skipped_fails() {
  # Nothing ran: no evidence either way.
  run "$(needs build-test=skipped e2e=skipped)"
  exit_is 1 && says 'no CI job ran'
}

t_no_needs_fails() {
  run "{}"
  exit_is 1
}

t_writes_a_summary_table() {
  run "$(needs build-test=success e2e=failure)"
  grep -q '| e2e | failure |' "$WORK/summary.md" && grep -q '| build-test | success |' "$WORK/summary.md"
}

# scoped <changes outputs as job=true|false,...> <job>=<result>...: needs JSON with the `changes` job (ci-scope.sh) first.
scoped() {
  local outputs="$1" pair json; shift
  json="$(jq -c -n --arg o "$outputs" '{changes: {result: "success", outputs: ($o | split(",") | map(split("=") | {(.[0]): .[1]}) | add)}}')"
  for pair in "$@"; do json="$(jq -c --arg k "${pair%%=*}" --arg r "${pair#*=}" '. + {($k): {result: $r, outputs: {}}}' <<< "$json")"; done
  echo "$json"
}

t_a_job_not_needed_by_the_change_passes_skipped() {
  # A docs-only change: `changes` says no job is needed, every job is skipped by its `if`, the check is green.
  run "$(scoped 'build-test=false,e2e=false' build-test=skipped e2e=skipped)"
  exit_is 0 && says 'build-test: skipped (not needed for this change)'
}

t_a_job_the_change_needs_must_not_be_skipped() {
  # `changes` said the job is needed, yet it was skipped (an `if` gone wrong): no evidence, so red.
  run "$(scoped 'build-test=true,e2e=true' build-test=success e2e=skipped)"
  exit_is 1 && says 'e2e: skipped although this change needs it'
}

t_a_failed_changes_job_fails() {
  # Without a scope every gated job is skipped: that must never read as green.
  run "$(jq -c '.changes.result = "failure"' <<< "$(scoped 'build-test=true' build-test=skipped)")"
  exit_is 1 && says 'changes: failure'
}

t_a_cancelled_job_the_change_does_not_need_still_fails() {
  run "$(scoped 'build-test=true,e2e=false' build-test=success e2e=cancelled)"
  exit_is 1 && says 'e2e: cancelled'
}

t_a_sql_image_nothing_needs_passes_skipped() {
  # A Dockerfile-only change: only Container image runs; sql-image (the cached SQL Server image) has no job to serve.
  run "$(scoped 'build-test=false,chaos=false,e2e=false,smoke-scripts=false,image=true,sql-image=false' \
        sql-image=skipped build-test=skipped chaos=skipped e2e=skipped smoke-scripts=skipped image=success)"
  exit_is 0 && says 'sql-image: skipped (not needed for this change)'
}

t_a_needed_sql_image_that_failed_fails() {
  # The image could not be pulled: sql-image fails, and the SQL Server jobs it gates are skipped although needed.
  run "$(scoped 'build-test=true,e2e=true,sql-image=true' sql-image=failure build-test=skipped e2e=skipped)"
  exit_is 1 && says 'sql-image: failure' && says 'e2e: skipped although this change needs it'
}

t_a_merge_its_pr_proved_passes_and_names_the_proof() {
  # A push to main whose tree the PR's CI run already passed (ci-scope.sh's proof): only the SQL Server image ran, the
  # check is green, and it says which PR and run proved the tree.
  run "$(scoped 'build-test=false,e2e=false,sql-image=true,proven-pr=42,proven-run=https://github.com/o/r/actions/runs/7' \
        sql-image=success build-test=skipped e2e=skipped)"
  exit_is 0 && says 'proven by PR #42 run https://github.com/o/r/actions/runs/7' \
    && grep -q 'Proven by PR #42 run https://github.com/o/r/actions/runs/7' "$WORK/summary.md"
}

t_an_unproven_run_says_nothing_of_a_proof() {
  run "$(scoped 'build-test=true,proven-pr=,proven-run=' build-test=success)"
  exit_is 0 && ! says 'proven by' && ! grep -qi 'proven by' "$WORK/summary.md"
}

t_ci_result_needs_every_other_job() {
  # A job left out of `needs` could fail while "CI result" (the required check) stays green.
  WORK="$(mktemp -d)"; bash "$SCRIPT" --check-needs "$ROOT/.github/workflows/ci.yml" > "$WORK/log" 2>&1; echo $? > "$WORK/exit"
  exit_is 0
}

t_check_needs_catches_a_missing_job() {
  WORK="$(mktemp -d)"
  cat > "$WORK/ci.yml" <<'YML'
jobs:
  build-test:
    runs-on: ubuntu-latest
  e2e:
    runs-on: ubuntu-latest
  result:
    name: CI result
    needs: [build-test]
    if: always()
YML
  bash "$SCRIPT" --check-needs "$WORK/ci.yml" > "$WORK/log" 2>&1; echo $? > "$WORK/exit"
  exit_is 1 && says 'e2e'
}

# ios-shell.yml's "iOS shell result" (the iOS check main's ruleset can require, docs/ci-merge-gate.md): the same script,
# its `changes` job saying whether the compile is needed.
t_ios_shell_result_passes_when_the_compile_was_not_needed() {
  run "$(scoped 'compile=false' compile=skipped)"
  exit_is 0 && says 'compile: skipped (not needed for this change)'
}
t_ios_shell_result_fails_when_a_needed_compile_failed_or_was_skipped() {
  run "$(scoped 'compile=true' compile=failure)"; exit_is 1 || return 1
  run "$(scoped 'compile=true' compile=skipped)"; exit_is 1 && says 'compile: skipped although this change needs it'
}
t_ios_shell_result_passes_when_the_needed_compile_passed() {
  run "$(scoped 'compile=true' compile=success)"
  exit_is 0
}
t_summary_takes_the_result_title() {
  WORK="$(mktemp -d)"
  NEEDS="$(needs compile=success)" RESULT_TITLE="iOS shell result" GITHUB_STEP_SUMMARY="$WORK/summary.md" bash "$SCRIPT" > "$WORK/log" 2>&1
  grep -qx '### iOS shell result' "$WORK/summary.md"
}

check "every job succeeding passes" t_all_success_passes
check "a failed job fails and is named" t_a_failure_fails_and_is_named
check "a cancelled job fails" t_a_cancelled_job_fails
check "a skipped job passes" t_a_skipped_job_passes
check "every job skipped fails" t_every_job_skipped_fails
check "no needs fails" t_no_needs_fails
check "a summary table lists every job" t_writes_a_summary_table
check "a job the change does not need passes skipped" t_a_job_not_needed_by_the_change_passes_skipped
check "a job the change needs fails when skipped" t_a_job_the_change_needs_must_not_be_skipped
check "a failed changes job fails" t_a_failed_changes_job_fails
check "a cancelled job fails even when not needed" t_a_cancelled_job_the_change_does_not_need_still_fails
check "a sql-image nothing needs passes skipped" t_a_sql_image_nothing_needs_passes_skipped
check "a needed sql-image that failed fails" t_a_needed_sql_image_that_failed_fails
check "a merge its PR proved passes and names the proving run" t_a_merge_its_pr_proved_passes_and_names_the_proof
check "an unproven run says nothing of a proof" t_an_unproven_run_says_nothing_of_a_proof
check "ci.yml's CI result needs every other job" t_ci_result_needs_every_other_job
check "--check-needs catches a job missing from needs" t_check_needs_catches_a_missing_job
check "iOS shell result: passes when the compile was not needed" t_ios_shell_result_passes_when_the_compile_was_not_needed
check "iOS shell result: fails when a needed compile failed or was skipped" t_ios_shell_result_fails_when_a_needed_compile_failed_or_was_skipped
check "iOS shell result: passes when the needed compile passed" t_ios_shell_result_passes_when_the_needed_compile_passed
check "the summary takes RESULT_TITLE as its heading" t_summary_takes_the_result_title

echo "ci-result.test.sh: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
