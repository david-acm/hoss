#!/usr/bin/env bash
# Tests for .github/scripts/mac-runner.sh (the PR compile and the TestFlight release on the scarce xcode-27 runners): the
# wait for CI's Linux build, the explanation in "iOS shell result", and the one automatic re-run of a compile or a
# release GitHub dropped for want of a runner (mac-runner-retry.yml). Against a fake gh answering from files: no GitHub,
# no macOS.
# Run: bash tests/scripts/mac-runner.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
SCRIPT="$HERE/../../.github/scripts/mac-runner.sh"
ROOT="$HERE/../.."
PASS=0; FAILED=0
REPO=david-acm/hoss
SHA=0123456789abcdef0123456789abcdef01234567
COMPILE='iOS shell / Compile (simulator, unsigned)'
RELEASE='Build and upload to TestFlight'
DROP_NOTE='The job was not acquired by Runner of type hosted even after multiple attempts'

setup() {
  WORK="$(mktemp -d)"; FAKES="$WORK/fakes"; API="$WORK/api"; mkdir -p "$FAKES" "$API"
  export FAKE_LOG="$WORK/calls.log" FAKE_API="$API" GITHUB_OUTPUT="$WORK/github_output" GITHUB_STEP_SUMMARY="$WORK/summary"
  : > "$FAKE_LOG"; : > "$GITHUB_OUTPUT"; : > "$GITHUB_STEP_SUMMARY"
  # gh api [-X METHOD] <path> [--jq <expr>]: a GET prints $FAKE_API/<path, / as _>.json (or, when that is missing, the
  # next of <name>-1.json, -2.json, ..., the last repeating) through --jq; no file is a 404. A POST is logged and exits
  # $FAKE_POST_EXIT (default 0).
  cat > "$FAKES/gh" <<'SH'
#!/usr/bin/env bash
echo "gh $*" >> "$FAKE_LOG"
[ "$1" = api ] || { echo "fake gh: unexpected: $*" >&2; exit 99; }
shift; method=GET; path=""; filter=""
while [ $# -gt 0 ]; do
  case "$1" in -X) method="$2"; shift 2 ;; --jq) filter="$2"; shift 2 ;; *) path="$1"; shift ;; esac
done
if [ "$method" != GET ]; then echo "$method $path" >> "$FAKE_API/posted"; exit "${FAKE_POST_EXIT:-0}"; fi
base="$FAKE_API/$(printf '%s' "$path" | tr '/' '_')"
f="$base.json"
if [ ! -f "$f" ] && [ -f "$base-1.json" ]; then
  n=$(( $(cat "$base.calls" 2>/dev/null || echo 0) + 1 )); echo "$n" > "$base.calls"
  f="$base-$n.json"; [ -f "$f" ] || f="$(ls "$base"-*.json | sort -V | tail -1)"
fi
[ -f "$f" ] || { echo "gh: Not Found (HTTP 404)" >&2; exit 1; }
if [ -n "$filter" ]; then jq -r "$filter" "$f"; else cat "$f"; fi
SH
  chmod +x "$FAKES/gh"
}

run() { # run <mode> [env assignments...]: output in $WORK/out.txt, exit code in $WORK/exit
  local mode="$1"; shift
  env PATH="$FAKES:$PATH" REPO="$REPO" POLL_SECONDS=0 "$@" bash "$SCRIPT" "$mode" > "$WORK/out.txt" 2>&1; echo $? > "$WORK/exit"
}
exit_code() { cat "$WORK/exit"; }
output() { grep "^$1=" "$GITHUB_OUTPUT" | tail -1 | cut -d= -f2-; }
posted() { cat "$API/posted" 2>/dev/null; }
check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/out.txt"; fi
}

# ── fixtures ─────────────────────────────────────────────────────────────────────────────────────────────────────────
# compile_job <attempt> <status> <conclusion> [annotation message]: the run's jobs in that attempt and the compile's
# annotations (job id 700 + attempt).
compile_job() {
  local attempt="$1" status="$2" conclusion="$3" note="${4:-}" id=$((700 + $1))
  local c='null'; [ -z "$conclusion" ] || c="\"$conclusion\""
  cat > "$API/repos_${REPO/\//_}_actions_runs_55_attempts_${attempt}_jobs?per_page=100.json" <<JSON
{"jobs":[{"id":11,"name":"iOS checks needed?","status":"completed","conclusion":"success"},
         {"id":$id,"name":"$COMPILE","status":"$status","conclusion":$c,"steps":[]},
         {"id":12,"name":"iOS shell result","status":"in_progress","conclusion":null}]}
JSON
  if [ -n "$note" ]; then
    printf '[{"annotation_level":"failure","message":"%s"}]\n' "$note" > "$API/repos_${REPO/\//_}_check-runs_${id}_annotations?per_page=100.json"
  else
    echo '[]' > "$API/repos_${REPO/\//_}_check-runs_${id}_annotations?per_page=100.json"
  fi
}
# the_run <status> <attempt> [newest run id of the branch]
the_run() {
  printf '{"id":55,"status":"%s","run_attempt":%s,"workflow_id":9,"head_branch":"feature/x","event":"pull_request"}\n' \
    "$1" "$2" > "$API/repos_${REPO/\//_}_actions_runs_55.json"
  printf '{"workflow_runs":[{"id":%s}]}\n' "${3:-55}" \
    > "$API/repos_${REPO/\//_}_actions_workflows_9_runs?branch=feature_x&event=pull_request&per_page=1.json"
}

# ── retry: only a compile GitHub dropped for want of a runner, once ──────────────────────────────────────────────────
t_retry_reruns_a_compile_dropped_for_want_of_a_runner() {
  setup; compile_job 1 completed cancelled "$DROP_NOTE"; the_run completed 1
  run retry RUN_ID=55 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ "$(posted)" = "POST repos/$REPO/actions/jobs/701/rerun" ] && [ "$(output retried)" = true ]
}
t_retry_reruns_a_drop_reported_as_failure_too() {
  setup; compile_job 1 completed failure "$DROP_NOTE"; the_run completed 1
  run retry RUN_ID=55 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ "$(posted)" = "POST repos/$REPO/actions/jobs/701/rerun" ]
}
t_retry_never_reruns_a_real_build_failure() {
  setup; compile_job 1 completed failure "Process completed with exit code 1."; the_run completed 1
  run retry RUN_ID=55 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ -z "$(posted)" ] && [ "$(output retried)" = false ] && grep -q 'failed' "$WORK/out.txt"
}
t_retry_never_reruns_a_compile_a_newer_push_cancelled() {
  setup; compile_job 1 completed cancelled "Canceling since a higher priority waiting request for ios-shell-refs/pull/7/merge exists"
  the_run completed 1
  run retry RUN_ID=55 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ -z "$(posted)" ] && [ "$(output retried)" = false ]
}
t_retry_does_nothing_when_the_compile_passed_or_was_skipped() {
  setup; compile_job 1 completed success; the_run completed 1; run retry RUN_ID=55 ATTEMPT=1; local a; a="$(posted)"
  compile_job 1 completed skipped; run retry RUN_ID=55 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ -z "$a" ] && [ -z "$(posted)" ]
}
t_retry_does_not_rerun_a_second_drop() {
  setup; compile_job 2 completed cancelled "$DROP_NOTE"; the_run completed 2
  run retry RUN_ID=55 ATTEMPT=2
  [ "$(exit_code)" = 0 ] && [ -z "$(posted)" ] && [ "$(output retried)" = false ] &&
    grep -q '::warning title=iOS compile retry::.*dropped again' "$WORK/out.txt" && grep -q 'gh run rerun 55 --failed' "$WORK/out.txt"
}
t_retry_says_nothing_alarming_about_a_second_attempt_that_was_not_a_drop() {
  setup; compile_job 2 completed failure "Process completed with exit code 1."; the_run completed 2
  run retry RUN_ID=55 ATTEMPT=2
  [ "$(exit_code)" = 0 ] && [ -z "$(posted)" ] && ! grep -q '::warning' "$WORK/out.txt"
}
t_retry_does_not_rerun_when_a_newer_push_replaced_the_run() {
  # Re-running it would cancel the newer run (ios-shell.yml's concurrency group).
  setup; compile_job 1 completed cancelled "$DROP_NOTE"; the_run completed 1 99
  run retry RUN_ID=55 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ -z "$(posted)" ] && [ "$(output retried)" = false ]
}
t_retry_does_not_rerun_a_run_already_rerun_by_hand() {
  setup; compile_job 1 completed cancelled "$DROP_NOTE"; the_run in_progress 2
  run retry RUN_ID=55 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ -z "$(posted)" ]
}
t_retry_does_not_rerun_when_the_annotations_cannot_be_read() {
  # Unsure is not a drop: a real failure must never be re-run.
  setup; compile_job 1 completed cancelled "$DROP_NOTE"; the_run completed 1
  rm "$API"/*annotations*
  run retry RUN_ID=55 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ -z "$(posted)" ]
}
t_retry_fails_when_github_refuses_the_rerun() {
  setup; compile_job 1 completed cancelled "$DROP_NOTE"; the_run completed 1
  run retry RUN_ID=55 ATTEMPT=1 FAKE_POST_EXIT=1
  [ "$(exit_code)" != 0 ] && grep -q 'refused' "$WORK/out.txt"
}
t_retry_fails_when_the_jobs_cannot_be_read() {
  setup; run retry RUN_ID=55 ATTEMPT=1; [ "$(exit_code)" != 0 ] && [ -z "$(posted)" ]
}

# ── retry, TARGET=release: the TestFlight release on main, the same rules ───────────────────────────────────────────
# release_job <attempt> <status> <conclusion> [annotation message]: run 77's jobs in that attempt (release job 800 +
# attempt) and the release job's annotations.
release_job() {
  local attempt="$1" status="$2" conclusion="$3" note="${4:-}" id=$((800 + $1))
  local c='null'; [ -z "$conclusion" ] || c="\"$conclusion\""
  cat > "$API/repos_${REPO/\//_}_actions_runs_77_attempts_${attempt}_jobs?per_page=100.json" <<JSON
{"jobs":[{"id":21,"name":"Plan","status":"completed","conclusion":"success"},
         {"id":$id,"name":"$RELEASE","status":"$status","conclusion":$c,"steps":[]}]}
JSON
  if [ -n "$note" ]; then
    printf '[{"annotation_level":"failure","message":"%s"}]\n' "$note" > "$API/repos_${REPO/\//_}_check-runs_${id}_annotations?per_page=100.json"
  else
    echo '[]' > "$API/repos_${REPO/\//_}_check-runs_${id}_annotations?per_page=100.json"
  fi
}
# release_run <status> <attempt> [branch] [event] [newest release run id of main, any event]
release_run() {
  printf '{"id":77,"status":"%s","run_attempt":%s,"workflow_id":4,"head_branch":"%s","event":"%s"}\n' \
    "$1" "$2" "${3:-main}" "${4:-push}" > "$API/repos_${REPO/\//_}_actions_runs_77.json"
  printf '{"workflow_runs":[{"id":%s}]}\n' "${5:-77}" > "$API/repos_${REPO/\//_}_actions_workflows_4_runs?branch=main&per_page=1.json"
}
t_release_retry_reruns_a_release_dropped_for_want_of_a_runner() {
  setup; release_job 1 completed cancelled "$DROP_NOTE"; release_run completed 1
  run retry TARGET=release RUN_ID=77 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ "$(posted)" = "POST repos/$REPO/actions/runs/77/rerun-failed-jobs" ] &&
    [ "$(output retried)" = true ] && grep -q 'TestFlight release' "$GITHUB_STEP_SUMMARY"
}
t_release_retry_reruns_a_dispatched_release_on_main() {
  setup; release_job 1 completed cancelled "$DROP_NOTE"; release_run completed 1 main workflow_dispatch
  run retry TARGET=release RUN_ID=77 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ "$(posted)" = "POST repos/$REPO/actions/runs/77/rerun-failed-jobs" ]
}
t_release_retry_never_reruns_a_real_failure() {
  # A failed build, signing or upload: its log says why, a re-run would not help.
  setup; release_job 1 completed failure "Process completed with exit code 1."; release_run completed 1
  run retry TARGET=release RUN_ID=77 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ -z "$(posted)" ] && [ "$(output retried)" = false ]
}
t_release_retry_never_reruns_a_release_cancelled_by_a_newer_one() {
  setup; release_job 1 completed cancelled "Canceling since a higher priority waiting request for ios-release exists"
  release_run completed 1
  run retry TARGET=release RUN_ID=77 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ -z "$(posted)" ] && [ "$(output retried)" = false ]
}
t_release_retry_does_not_rerun_a_release_a_newer_one_replaced() {
  # The newer release ships everything this one would: re-running the older one would only queue behind it.
  setup; release_job 1 completed cancelled "$DROP_NOTE"; release_run completed 1 main push 99
  run retry TARGET=release RUN_ID=77 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ -z "$(posted)" ] && [ "$(output retried)" = false ] && grep -q '99' "$WORK/out.txt"
}
t_release_retry_does_not_rerun_a_release_off_main() {
  setup; release_job 1 completed cancelled "$DROP_NOTE"; release_run completed 1 feature/x workflow_dispatch
  run retry TARGET=release RUN_ID=77 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && [ -z "$(posted)" ] && [ "$(output retried)" = false ]
}
t_release_retry_warns_how_to_rerun_a_second_drop_by_hand() {
  setup; release_job 2 completed cancelled "$DROP_NOTE"; release_run completed 2
  run retry TARGET=release RUN_ID=77 ATTEMPT=2
  [ "$(exit_code)" = 0 ] && [ -z "$(posted)" ] && [ "$(output retried)" = false ] &&
    grep -q '::warning title=TestFlight release retry::.*dropped again' "$WORK/out.txt" &&
    grep -q 'gh run rerun 77 --failed' "$WORK/out.txt" && grep -q 'Re-run failed jobs' "$WORK/out.txt"
}
t_retry_rejects_an_unknown_target() {
  setup; run retry TARGET=deploy RUN_ID=77 ATTEMPT=1; [ "$(exit_code)" = 2 ] && [ -z "$(posted)" ]
}

# ── explain: "iOS shell result" says why the compile did not pass ────────────────────────────────────────────────────
t_explain_a_first_drop_says_it_is_retried() {
  setup; compile_job 1 completed cancelled "$DROP_NOTE"; run explain RUN_ID=55 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && grep -q '::error title=iOS shell::GitHub found no xcode-27 macOS runner' "$WORK/out.txt" &&
    grep -q 're-run once automatically' "$WORK/out.txt" && grep -q 'not a build failure' "$GITHUB_STEP_SUMMARY"
}
t_explain_a_second_drop_says_it_is_not_retried_again() {
  setup; compile_job 2 completed cancelled "$DROP_NOTE"; run explain RUN_ID=55 ATTEMPT=2
  [ "$(exit_code)" = 0 ] && grep -q '::error.*dropped the iOS compile again' "$WORK/out.txt" &&
    grep -q 'not re-run automatically a second time' "$WORK/out.txt"
}
t_explain_a_build_failure_is_never_retried() {
  setup; compile_job 1 completed failure "Process completed with exit code 1."; run explain RUN_ID=55 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && grep -q '::error.*a real build failure' "$WORK/out.txt" && grep -q 'never re-run' "$WORK/out.txt"
}
t_explain_a_cancel_by_a_newer_push() {
  setup; compile_job 1 completed cancelled "Canceling since a higher priority waiting request exists"; run explain RUN_ID=55 ATTEMPT=1
  [ "$(exit_code)" = 0 ] && grep -q '::error.*was cancelled' "$WORK/out.txt"
}
t_explain_only_warns_when_github_cannot_be_read() {
  setup; run explain RUN_ID=55 ATTEMPT=1; [ "$(exit_code)" = 0 ] && grep -q '::warning' "$WORK/out.txt"
}

# ── wait-linux-build: no Mac for a push that does not build on Linux ─────────────────────────────────────────────────
RUNS="repos_${REPO/\//_}_actions_workflows_ci.yml_runs?head_sha=${SHA}&event=pull_request&per_page=20"
JOBS="repos_${REPO/\//_}_actions_runs_300_jobs?filter=latest&per_page=100"
ci_run() { printf '{"workflow_runs":[{"id":200,"status":"completed"},{"id":300,"status":"%s","html_url":"https://x/300"}]}\n' "$1" > "$API/$RUNS.json"; }
build_job() { # build_job <file suffix> <status> [conclusion]
  local c='null'; [ -z "${3:-}" ] || c="\"$3\""
  printf '{"jobs":[{"id":1,"name":"What changed","status":"completed","conclusion":"success"},{"id":2,"name":"Build & test","status":"%s","conclusion":%s}]}\n' \
    "$2" "$c" > "$API/$JOBS$1.json"
}
t_wait_passes_once_the_linux_build_passed() {
  setup; ci_run in_progress; build_job -1 queued; build_job -2 in_progress; build_job -3 completed success
  run wait-linux-build SHA="$SHA"
  [ "$(exit_code)" = 0 ] && [ "$(cat "$API/$JOBS.calls")" = 3 ] && grep -q 'passed' "$WORK/out.txt"
}
t_wait_fails_when_the_linux_build_failed() {
  setup; ci_run completed; build_job "" completed failure
  run wait-linux-build SHA="$SHA"
  [ "$(exit_code)" != 0 ] && grep -q "::error title=Linux build::'Build & test' ended failure" "$WORK/out.txt"
}
t_wait_fails_when_the_linux_build_was_cancelled() {
  setup; ci_run completed; build_job "" completed cancelled; run wait-linux-build SHA="$SHA"; [ "$(exit_code)" != 0 ]
}
t_wait_passes_when_ci_skipped_the_build() {
  setup; ci_run completed; build_job "" completed skipped; run wait-linux-build SHA="$SHA"; [ "$(exit_code)" = 0 ]
}
t_wait_passes_when_a_finished_ci_run_has_no_build_job() {
  setup; ci_run completed; echo '{"jobs":[{"id":1,"name":"What changed","status":"completed","conclusion":"success"}]}' > "$API/$JOBS.json"
  run wait-linux-build SHA="$SHA"; [ "$(exit_code)" = 0 ]
}
t_wait_waits_for_ci_to_start() {
  setup; echo '{"workflow_runs":[]}' > "$API/$RUNS-1.json"
  printf '{"workflow_runs":[{"id":300,"status":"in_progress"}]}\n' > "$API/$RUNS-2.json"
  build_job "" completed success
  run wait-linux-build SHA="$SHA"; [ "$(exit_code)" = 0 ]
}
t_wait_gives_up_at_the_deadline() {
  setup; ci_run in_progress; build_job "" in_progress
  run wait-linux-build SHA="$SHA" WAIT_SECONDS=0
  [ "$(exit_code)" != 0 ] && grep -q 'did not finish' "$WORK/out.txt"
}
t_wait_keeps_polling_through_api_errors() {
  setup; run wait-linux-build SHA="$SHA" WAIT_SECONDS=0
  [ "$(exit_code)" != 0 ] && grep -q '::warning' "$WORK/out.txt"
}
t_wait_rejects_a_short_sha() {
  setup; run wait-linux-build SHA=abc123; [ "$(exit_code)" != 0 ]
}

t_the_release_job_name_is_the_one_retry_looks_for() {
  setup; wf grep -qF "name: $RELEASE" "$ROOT/.github/workflows/ios-release.yml"
}
t_the_ios_simulator_compile_explicitly_disables_code_signing() {
  setup; local build; build="$(job "$ROOT/.github/workflows/ios-build.yml" compile)"
  grep -qF -- '-p:RuntimeIdentifier=iossimulator-arm64' <<<"$build" &&
    grep -qF -- '-p:EnableCodeSigning=false' <<<"$build"
}
# ── the workflows wire it as described ───────────────────────────────────────────────────────────────────────────────
# job <workflow> <job>: the lines of one top-level job.
job() { awk -v j="  $2:" '$0 == j { on = 1; next } on && /^  [A-Za-z0-9_-]+:[[:space:]]*$/ { on = 0 } on && /^[^ ]/ { on = 0 } on' "$1"; }
SHELL_WF="$ROOT/.github/workflows/ios-shell.yml"
RETRY_WF="$ROOT/.github/workflows/mac-runner-retry.yml"
wf() { : > "$WORK/out.txt"; "$@" || { echo "workflow check failed: $*" > "$WORK/out.txt"; return 1; }; }
# shellcheck disable=SC2016 # workflow expressions, not shell
t_shell_compile_waits_for_the_linux_build() {
  setup; wf job "$SHELL_WF" linux-build | grep -q 'mac-runner.sh wait-linux-build' &&
    job "$SHELL_WF" linux-build | grep -q 'runs-on: ubuntu-latest' &&
    job "$SHELL_WF" linux-build | grep -qF 'SHA: ${{ github.event.pull_request.head.sha }}' &&
    job "$SHELL_WF" compile | grep -q 'needs: \[changes, linux-build\]'
}
t_shell_result_explains_a_compile_that_did_not_pass() {
  setup; local r; r="$(job "$SHELL_WF" result)"
  wf grep -q 'needs: \[changes, linux-build, compile\]' <<<"$r" && grep -q 'mac-runner.sh explain' <<<"$r" &&
    grep -q 'actions: read' <<<"$r" && grep -q 'checks: read' <<<"$r" && ! grep -q 'actions: write' "$SHELL_WF"
}
# shellcheck disable=SC2016 # workflow expressions, not shell
t_retry_workflow_follows_ios_shell_and_the_release_with_the_least_permission() {
  setup; local r; r="$(job "$RETRY_WF" retry)"
  wf grep -qE '^  workflow_run:' "$RETRY_WF" && grep -qF 'workflows: [iOS shell, iOS release (TestFlight)]' "$RETRY_WF" &&
    [ "$(grep -c 'actions: write' "$RETRY_WF")" = 1 ] && [ "$(grep -cE '^  [A-Za-z0-9_-]+:[[:space:]]*$' "$RETRY_WF")" -le 2 ] &&
    grep -qF "github.event.workflow_run.head_branch == 'main'" <<<"$r" && grep -qF 'TARGET:' <<<"$r" &&
    ! grep -q 'secrets\.' "$RETRY_WF" && ! grep -q 'environment:' "$RETRY_WF" &&
    grep -q 'types: \[completed\]' "$RETRY_WF" && grep -qE '^permissions: \{\}' "$RETRY_WF" &&
    grep -q 'actions: write' <<<"$r" && grep -q 'checks: read' <<<"$r" && grep -q 'mac-runner.sh retry' <<<"$r" &&
    grep -qF 'ATTEMPT: ${{ github.event.workflow_run.run_attempt }}' <<<"$r" &&
    ! grep -q 'ref: \${{ github.event.workflow_run' "$RETRY_WF"
}
t_ci_runs_these_tests() {
  setup; wf grep -q 'bash tests/scripts/mac-runner.test.sh' "$ROOT/.github/workflows/ci.yml"
}

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "mac-runner: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
