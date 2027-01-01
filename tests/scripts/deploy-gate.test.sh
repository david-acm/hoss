#!/usr/bin/env bash
# Tests for the production deploy's decisions (.github/scripts/wait-for-ci.sh, .github/scripts/deploy-plan.sh) against a
# fake gh written into a temp dir and a throwaway git repository. No GitHub, no Azure. Run by deploy.yml's `scripts` job.
# Run: bash tests/scripts/deploy-gate.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
SCRIPTS="$HERE/../../.github/scripts"
PASS=0; FAILED=0
REPO=owner/hoss
SHA=1111111111111111111111111111111111111111

setup() {
  WORK="$(mktemp -d)"
  FAKES="$WORK/fakes"; mkdir -p "$FAKES" "$WORK/api"
  export FAKE_LOG="$WORK/calls.log" FAKE_API="$WORK/api" GITHUB_OUTPUT="$WORK/github_output" GITHUB_STEP_SUMMARY="$WORK/summary"
  : > "$FAKE_LOG"; : > "$GITHUB_OUTPUT"; : > "$GITHUB_STEP_SUMMARY"
  # gh api <path>?<query>: answers from $FAKE_API/<path with / as _>.json, or the next of <key>.1.json, <key>.2.json, ...
  # (the last one repeats); no file is a 404; an answer of !502 is a server error. FAKE_GH_FAIL=1 makes every call fail.
  cat > "$FAKES/gh" <<'SH'
#!/usr/bin/env bash
echo "gh $*" >> "$FAKE_LOG"
[ "$1" = api ] || { echo "fake gh: unexpected: $*" >&2; exit 99; }
[ -z "${FAKE_GH_FAIL:-}" ] || { echo "gh: HTTP 502" >&2; exit 1; }
key="$(printf '%s' "${2%%\?*}" | tr '/' '_')"
if [ -f "$FAKE_API/$key.json" ]; then cat "$FAKE_API/$key.json"; exit 0; fi
if ls "$FAKE_API/$key".*.json >/dev/null 2>&1; then
  n=$(( $(cat "$FAKE_API/$key.calls" 2>/dev/null || echo 0) + 1 )); echo "$n" > "$FAKE_API/$key.calls"
  f="$FAKE_API/$key.$n.json"; [ -f "$f" ] || f="$(ls "$FAKE_API/$key".*.json | sort -V | tail -1)"
  if [ "$(cat "$f")" = '!502' ]; then echo "gh: Server Error (HTTP 502)" >&2; exit 1; fi
  cat "$f"; exit 0
fi
echo "gh: Not Found (HTTP 404)" >&2; exit 1
SH
  chmod +x "$FAKES/gh"
}

answer() { # answer <api path> <json> [n]: what the fake gh returns for that path (the n-th call, when n is given)
  local key; key="$(printf '%s' "$1" | tr '/' '_')"
  if [ -n "${3:-}" ]; then printf '%s' "$2" > "$FAKE_API/$key.$3.json"; else printf '%s' "$2" > "$FAKE_API/$key.json"; fi
}

run() { # run <script> [env assignments...]: output in $WORK/out.txt, exit code in $WORK/exit
  local script="$1"; shift
  ( cd "${GIT_DIR_FOR_TEST:-$WORK}" && env PATH="$FAKES:$PATH" REPO="$REPO" "$@" bash "$SCRIPTS/$script" ) > "$WORK/out.txt" 2>&1
  echo $? > "$WORK/exit"
}
exit_code() { cat "$WORK/exit"; }
out() { cat "$WORK/out.txt"; }
output() { grep "^$1=" "$GITHUB_OUTPUT" | tail -1 | cut -d= -f2-; }

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/out.txt"; fi
}

# ── wait-for-ci.sh ───────────────────────────────────────────────────────────────────────────────────────────────────
CI_RUNS="repos/$REPO/actions/workflows/ci.yml/runs"
ci_run() { # ci_run <status> <conclusion> [n]: the push CI run (id 500) of $SHA
  answer "$CI_RUNS" "{\"workflow_runs\":[{\"id\":500,\"status\":\"$1\",\"conclusion\":${2:-null},\"html_url\":\"https://ci/500\",\"event\":\"push\"}]}" "${3:-}"
}
no_ci_run() { answer "$CI_RUNS" '{"workflow_runs":[]}' "${1:-}"; }
jobs() { # jobs '<json array of {name,status,conclusion}>' [n]
  answer "repos/$REPO/actions/runs/500/jobs" "{\"jobs\":$1}" "${2:-}"
}
aggregate() { jobs "[{\"id\":1,\"name\":\"Build & test\",\"status\":\"completed\",\"conclusion\":\"success\"},{\"id\":9,\"name\":\"CI result\",\"status\":\"$1\",\"conclusion\":${2:-null}}]" "${3:-}"; }
# This deploy is run 77 (run number 40) of workflow 9000; newer runs of it are listed by deploy_runs.
self_run() { answer "repos/$REPO/actions/runs/77" '{"id":77,"run_number":40,"workflow_id":9000}'; }
deploy_runs() { answer "repos/$REPO/actions/workflows/9000/runs" "{\"workflow_runs\":$1}"; }
wait_ci() { run wait-for-ci.sh SHA="$SHA" RUN_ID=77 POLL_SECONDS=0 "$@"; }

t_ci_green_when_the_aggregate_job_succeeded() {
  setup; self_run; deploy_runs '[]'; ci_run completed '"success"'; aggregate completed '"success"'; wait_ci
  [ "$(exit_code)" = 0 ] && [ "$(output verdict)" = green ]
}
t_ci_waits_while_ci_runs_then_goes_green() {
  setup; self_run; deploy_runs '[]'
  ci_run in_progress null 1; aggregate queued null 1
  ci_run in_progress null 2; aggregate in_progress null 2
  ci_run completed '"success"' 3; aggregate completed '"success"' 3
  wait_ci WAIT_SECONDS=600
  [ "$(exit_code)" = 0 ] && [ "$(output verdict)" = green ] && [ "$(grep -c "ci.yml/runs" "$FAKE_LOG")" = 3 ]
}
t_ci_asks_for_the_push_run_of_exactly_this_commit() {
  setup; self_run; deploy_runs '[]'; ci_run completed '"success"'; aggregate completed '"success"'; wait_ci
  grep -q "ci.yml/runs?head_sha=$SHA&event=push" "$FAKE_LOG"
}
t_ci_red_when_the_aggregate_job_failed() {
  setup; self_run; deploy_runs '[]'; ci_run completed '"failure"'; aggregate completed '"failure"'; wait_ci
  [ "$(exit_code)" != 0 ] && [ -z "$(output verdict)" ] && out | grep -q "CI result" && out | grep -q "https://ci/500"
}
t_ci_trusts_the_aggregate_over_other_jobs() {
  # A job the aggregate tolerates (say a flaky shard it retried) does not block the deploy.
  setup; self_run; deploy_runs '[]'; ci_run completed '"failure"'
  jobs '[{"id":1,"name":"E2E","status":"completed","conclusion":"failure"},{"id":9,"name":"CI result","status":"completed","conclusion":"success"}]'
  wait_ci
  [ "$(exit_code)" = 0 ] && [ "$(output verdict)" = green ]
}
t_ci_without_an_aggregate_needs_every_job_green() {
  setup; self_run; deploy_runs '[]'; ci_run completed '"success"'
  jobs '[{"id":1,"name":"Build & test","status":"completed","conclusion":"success"},{"id":2,"name":"Coverage","status":"completed","conclusion":"skipped"}]'
  wait_ci
  [ "$(exit_code)" = 0 ] && [ "$(output verdict)" = green ]
}
t_ci_without_an_aggregate_names_the_failed_job() {
  setup; self_run; deploy_runs '[]'; ci_run completed '"failure"'
  jobs '[{"id":1,"name":"Build & test","status":"completed","conclusion":"success"},{"id":2,"name":"E2E (Playwright)","status":"completed","conclusion":"failure"}]'
  wait_ci
  [ "$(exit_code)" != 0 ] && out | grep -q "E2E (Playwright) (failure)"
}
t_ci_red_when_ci_was_cancelled() {
  setup; self_run; deploy_runs '[]'; ci_run completed '"cancelled"'
  jobs '[{"id":1,"name":"Build & test","status":"completed","conclusion":"cancelled"}]'
  wait_ci
  [ "$(exit_code)" != 0 ] && out | grep -qi cancelled
}
t_ci_times_out_when_ci_never_reported() {
  setup; self_run; deploy_runs '[]'; no_ci_run; wait_ci WAIT_SECONDS=0
  [ "$(exit_code)" != 0 ] && out | grep -q "no CI run" && out | grep -q "Not deploying"
}
t_ci_times_out_while_ci_still_runs() {
  setup; self_run; deploy_runs '[]'; ci_run in_progress null; aggregate in_progress null; wait_ci WAIT_SECONDS=0
  [ "$(exit_code)" != 0 ] && out | grep -q "in_progress" && out | grep -q "Not deploying"
}
t_ci_steps_aside_for_a_newer_deploy_while_waiting() {
  setup; self_run; ci_run in_progress null; aggregate in_progress null
  deploy_runs '[{"id":78,"run_number":41,"event":"push","status":"in_progress","html_url":"https://deploy/78"}]'
  wait_ci WAIT_SECONDS=600
  [ "$(exit_code)" = 0 ] && [ "$(output verdict)" = superseded ] && grep -q "https://deploy/78" "$GITHUB_STEP_SUMMARY"
}
t_ci_ignores_older_finished_and_pull_request_runs() {
  setup; self_run; ci_run in_progress null; aggregate in_progress null
  deploy_runs '[{"id":70,"run_number":39,"event":"push","status":"queued"},
                {"id":79,"run_number":42,"event":"push","status":"completed"},
                {"id":80,"run_number":43,"event":"pull_request","status":"in_progress"}]'
  wait_ci WAIT_SECONDS=0
  [ "$(exit_code)" != 0 ] && [ "$(output verdict)" != superseded ]
}
t_ci_a_newer_deploy_takes_over_from_a_cancelled_ci() {
  setup; self_run; ci_run completed '"cancelled"'
  jobs '[{"id":1,"name":"Build & test","status":"completed","conclusion":"cancelled"}]'
  deploy_runs '[{"id":78,"run_number":41,"event":"push","status":"pending","html_url":"https://deploy/78"}]'
  wait_ci
  [ "$(exit_code)" = 0 ] && [ "$(output verdict)" = superseded ]
}
t_ci_a_red_commit_stays_red_even_when_superseded() {
  setup; self_run; ci_run completed '"failure"'; aggregate completed '"failure"'
  deploy_runs '[{"id":78,"run_number":41,"event":"push","status":"pending"}]'
  wait_ci
  [ "$(exit_code)" != 0 ]
}
t_ci_never_steps_aside_when_told_not_to() {
  setup; self_run; ci_run in_progress null; aggregate in_progress null
  deploy_runs '[{"id":78,"run_number":41,"event":"push","status":"pending"}]'
  wait_ci WAIT_SECONDS=0 SUPERSEDE=false
  [ "$(exit_code)" != 0 ] && [ "$(output verdict)" != superseded ]
}
t_ci_rejects_a_short_sha() {
  setup; run wait-for-ci.sh SHA=abc1234 RUN_ID=77 POLL_SECONDS=0
  [ "$(exit_code)" != 0 ] && out | grep -q "full 40-character" && [ ! -s "$FAKE_LOG" ]
}

# ── deploy-plan.sh ───────────────────────────────────────────────────────────────────────────────────────────────────
# A repository with three commits: base (infra + src), then a src-only change, then whatever a test adds.
make_repo() {
  GIT_DIR_FOR_TEST="$WORK/repo"; mkdir -p "$GIT_DIR_FOR_TEST"
  (
    cd "$GIT_DIR_FOR_TEST" && git init -q -b main && git config user.email t@t && git config user.name t
    mkdir -p infra/env src .github/workflows && echo a > infra/main.bicep && echo a > infra/env/prod.bicepparam
    echo a > src/app.cs && echo a > .github/workflows/deploy-azure.yml && git add -A && git commit -qm base
    echo b > src/app.cs && git commit -qam src
  )
  BASE="$(git -C "$GIT_DIR_FOR_TEST" rev-parse HEAD~1)"
}
commit() { (cd "$GIT_DIR_FOR_TEST" && mkdir -p "$(dirname "$1")" && echo "$RANDOM" >> "$1" && git add -A && git commit -qm "$1"); }
head_sha() { git -C "$GIT_DIR_FOR_TEST" rev-parse HEAD; }
# Earlier runs of this workflow (9000) on main, newest first; run 77 is this one.
earlier_runs() { answer "repos/$REPO/actions/workflows/9000/runs" "{\"workflow_runs\":$1}"; }
artifacts_of() { answer "repos/$REPO/actions/runs/$1/artifacts" "{\"artifacts\":$2}"; }
applied() { # applied <run id> <sha> [fingerprint]: that run recorded the infrastructure at <sha>
  artifacts_of "$1" "[{\"name\":\"infra-applied-prod-${3:-$FP}\",\"expired\":false}]"
}
plan() { run deploy-plan.sh TARGET=prod EVENT=push FULL=false RUN_ID=77 SHA="$(head_sha)" MIN_REPLICAS= DATABASE_SKU= "$@"; }
fingerprint() { # the fingerprint deploy-plan.sh computes for the default inputs
  run deploy-plan.sh TARGET=prod EVENT=schedule FULL=false RUN_ID=77 SHA="$(head_sha)" MIN_REPLICAS= DATABASE_SKU=
  output fingerprint
}
prod_setup() { setup; make_repo; self_run; FP="$(fingerprint)"; : > "$GITHUB_OUTPUT"; : > "$FAKE_LOG"; }

t_plan_dev_always_deploys_the_infrastructure() {
  setup; make_repo; run deploy-plan.sh TARGET=dev EVENT=workflow_dispatch FULL=false RUN_ID=77 SHA="$(head_sha)"
  [ "$(exit_code)" = 0 ] && [ "$(output full)" = true ] && [ ! -s "$FAKE_LOG" ]
}
t_plan_staging_always_deploys_the_infrastructure_and_says_so() {
  setup; make_repo; run deploy-plan.sh TARGET=staging EVENT=workflow_dispatch FULL=false RUN_ID=77 SHA="$(head_sha)"
  [ "$(exit_code)" = 0 ] && [ "$(output full)" = true ] && [ ! -s "$FAKE_LOG" ] && out | grep -q 'staging always deploys'
}
t_plan_the_weekly_run_is_full() {
  prod_setup; earlier_runs "[{\"id\":60,\"head_sha\":\"$BASE\",\"event\":\"push\"}]"; applied 60 "$BASE"
  plan EVENT=schedule
  [ "$(exit_code)" = 0 ] && [ "$(output full)" = true ] && out | grep -qi weekly
}
t_plan_a_manual_full_run_is_full() {
  prod_setup; earlier_runs "[{\"id\":60,\"head_sha\":\"$BASE\",\"event\":\"push\"}]"; applied 60 "$BASE"
  plan EVENT=workflow_dispatch FULL=true
  [ "$(output full)" = true ]
}
t_plan_skips_when_nothing_under_infra_changed() {
  prod_setup; earlier_runs "[{\"id\":60,\"head_sha\":\"$BASE\",\"event\":\"push\"}]"; applied 60 "$BASE"
  plan
  [ "$(exit_code)" = 0 ] && [ "$(output full)" = false ] && out | grep -q "${BASE:0:7}"
}
t_plan_full_when_infra_changed_since_the_last_deploy() {
  prod_setup; commit infra/modules/workload.bicep
  earlier_runs "[{\"id\":60,\"head_sha\":\"$BASE\",\"event\":\"push\"}]"; applied 60 "$BASE"
  plan
  [ "$(output full)" = true ] && out | grep -q infra/modules/workload.bicep
}
t_plan_full_when_the_deploy_workflow_changed() {
  prod_setup; commit .github/workflows/deploy-azure.yml
  earlier_runs "[{\"id\":60,\"head_sha\":\"$BASE\",\"event\":\"push\"}]"; applied 60 "$BASE"
  plan
  [ "$(output full)" = true ]
}
t_plan_compares_with_the_last_deploy_not_the_previous_commit() {
  # infra changed two commits ago; the deploy in between failed before its infrastructure was recorded.
  prod_setup; commit infra/main.bicep; local infra_commit; infra_commit="$(head_sha)"; commit src/other.cs
  earlier_runs "[{\"id\":62,\"head_sha\":\"$infra_commit\",\"event\":\"push\"},{\"id\":60,\"head_sha\":\"$BASE\",\"event\":\"push\"}]"
  artifacts_of 62 '[]'; applied 60 "$BASE"
  plan
  [ "$(output full)" = true ] && out | grep -q infra/main.bicep
}
t_plan_ignores_pull_request_runs_and_itself() {
  prod_setup; commit infra/main.bicep
  local now; now="$(head_sha)"
  earlier_runs "[{\"id\":77,\"head_sha\":\"$now\",\"event\":\"push\"},{\"id\":61,\"head_sha\":\"$now\",\"event\":\"pull_request\"},{\"id\":60,\"head_sha\":\"$BASE\",\"event\":\"push\"}]"
  applied 77 "$now"; applied 61 "$now"; applied 60 "$BASE"
  plan
  [ "$(output full)" = true ]
}
t_plan_full_when_no_deploy_recorded_its_infrastructure() {
  prod_setup; earlier_runs "[{\"id\":60,\"head_sha\":\"$BASE\",\"event\":\"push\"}]"; artifacts_of 60 '[]'
  plan
  [ "$(exit_code)" = 0 ] && [ "$(output full)" = true ]
}
t_plan_full_when_a_deploy_variable_changed() {
  prod_setup; earlier_runs "[{\"id\":60,\"head_sha\":\"$BASE\",\"event\":\"push\"}]"; applied 60 "$BASE"
  plan MIN_REPLICAS=1
  [ "$(output full)" = true ] && out | grep -qi variable
}
t_plan_full_when_the_availability_test_is_switched() {
  prod_setup; earlier_runs "[{\"id\":60,\"head_sha\":\"$BASE\",\"event\":\"push\"}]"; applied 60 "$BASE"
  plan AVAILABILITY_TEST=true
  [ "$(output full)" = true ] && out | grep -q AVAILABILITY_TEST
}
# The prod availability test is off unless AVAILABILITY_TEST is exactly true (owner's decision on #278). Needs the
# Bicep CLI, which is on the hosted runner's PATH: without it the check is skipped, but fails in CI.
no_bicep() { # no_bicep && return "$SKIPPED": 0 on a computer without the Bicep CLI, 1 in CI
  command -v bicep > /dev/null && return 1
  SKIPPED=0; [ "${CI:-}" != true ] || SKIPPED=1
  echo "bicep not on PATH: skipped"
}
availability_test_enabled() { # availability_test_enabled [AVAILABILITY_TEST value | unset]
  local root; root="$(cd "$HERE/../.." && pwd)"
  if [ "${1:-unset}" = unset ]; then
    env -u AVAILABILITY_TEST SQL_ADMIN_CLIENT_ID=0 bicep build-params "$root/infra/env/prod.bicepparam" --stdout
  else
    env AVAILABILITY_TEST="$1" SQL_ADMIN_CLIENT_ID=0 bicep build-params "$root/infra/env/prod.bicepparam" --stdout
  fi 2>/dev/null | jq -r '.parametersJson | fromjson | .parameters.availabilityTestEnabled.value'
}
t_prod_availability_test_is_off_unless_turned_on() {
  no_bicep && return "$SKIPPED"
  [ "$(availability_test_enabled unset)" = false ] && [ "$(availability_test_enabled false)" = false ] &&
    [ "$(availability_test_enabled '')" = false ] && [ "$(availability_test_enabled true)" = true ]
}
# Prod keeps its one server running, so its quiet minutes get Azure's idle rate (docs/deploy.md#always-on). MIN_REPLICAS=0,
# the repository variable, is the way back to scaling to zero. Needs the Bicep CLI, as above.
min_replicas() { # min_replicas [MIN_REPLICAS value | unset]
  local root; root="$(cd "$HERE/../.." && pwd)"
  if [ "${1-unset}" = unset ]; then
    env -u MIN_REPLICAS SQL_ADMIN_CLIENT_ID=0 bicep build-params "$root/infra/env/prod.bicepparam" --stdout
  else
    env MIN_REPLICAS="$1" SQL_ADMIN_CLIENT_ID=0 bicep build-params "$root/infra/env/prod.bicepparam" --stdout
  fi 2>/dev/null | jq -r '.parametersJson | fromjson | .parameters.minReplicas.value'
}
t_prod_keeps_one_server_running_unless_told_to_scale_to_zero() {
  no_bicep && return "$SKIPPED"
  [ "$(min_replicas unset)" = 1 ] && [ "$(min_replicas '')" = 1 ] && [ "$(min_replicas 0)" = 0 ]
}
t_plan_full_when_the_inbox_key_changed() {
  prod_setup; earlier_runs "[{\"id\":60,\"head_sha\":\"$BASE\",\"event\":\"push\"}]"; applied 60 "$BASE"
  plan FEEDBACK_INBOX_KEY=a-new-key-of-at-least-thirty-two-characters
  [ "$(output full)" = true ]
}
# The alert email is a repository secret (docs/azure-setup-walkthrough.md, step 5). Set only as a variable, as it once was,
# the deploy would go on without it, so the plan stops first.
t_plan_stops_while_the_alert_email_is_only_a_variable() {
  local target
  for target in prod dev; do
    setup; make_repo; self_run
    run deploy-plan.sh TARGET="$target" EVENT=push FULL=false RUN_ID=77 SHA="$(head_sha)" BUDGET_ALERT_EMAIL= ALERT_EMAIL_IS_A_VARIABLE=true
    [ "$(exit_code)" != 0 ] && [ -z "$(output full)" ] && out | grep -q '::error::.*gh secret set BUDGET_ALERT_EMAIL' || return 1
  done
}
t_plan_goes_on_with_the_alert_email_as_a_secret_or_nowhere() {
  prod_setup; earlier_runs "[{\"id\":60,\"head_sha\":\"$BASE\",\"event\":\"push\"}]"; applied 60 "$BASE"
  plan BUDGET_ALERT_EMAIL=ops@example.com ALERT_EMAIL_IS_A_VARIABLE=true
  [ "$(exit_code)" = 0 ] && ! out | grep -q ops@example.com || return 1
  plan BUDGET_ALERT_EMAIL= ALERT_EMAIL_IS_A_VARIABLE=false
  [ "$(exit_code)" = 0 ]
}
# Staging sends no alerts and is handed no secret.
t_plan_staging_needs_no_alert_email() {
  setup; make_repo
  run deploy-plan.sh TARGET=staging EVENT=workflow_dispatch FULL=false RUN_ID=77 SHA="$(head_sha)" BUDGET_ALERT_EMAIL= ALERT_EMAIL_IS_A_VARIABLE=true
  [ "$(exit_code)" = 0 ] && [ "$(output full)" = true ]
}
# No workflow reads the address from a variable, only whether one is still set; both deploys hand over the secret.
# shellcheck disable=SC2016 # the literal workflow text is the point
t_workflows_take_the_alert_email_from_the_secret() {
  local w="$HERE/../../.github/workflows"
  ! grep -rhE 'vars\.BUDGET_ALERT_EMAIL' "$w" | grep -vqF "ALERT_EMAIL_IS_A_VARIABLE: \${{ vars.BUDGET_ALERT_EMAIL != '' }}" &&
    grep -qF 'BUDGET_ALERT_EMAIL: ${{ secrets.BUDGET_ALERT_EMAIL }}' "$w/deploy-azure.yml" &&
    grep -qF 'BUDGET_ALERT_EMAIL: ${{ secrets.BUDGET_ALERT_EMAIL }}' "$w/deploy.yml" &&
    grep -qF 'BUDGET_ALERT_EMAIL: ${{ secrets.BUDGET_ALERT_EMAIL }}' "$w/deploy-dev.yml"
}
t_plan_fingerprint_never_shows_the_inbox_key() {
  setup; make_repo; local key=s3cret-inbox-key-of-at-least-32-chars
  run deploy-plan.sh TARGET=prod EVENT=schedule FULL=false RUN_ID=77 SHA="$(head_sha)" FEEDBACK_INBOX_KEY="$key"
  [[ "$(output fingerprint)" =~ ^[0-9a-f]{16}$ ]] && ! grep -q "$key" "$WORK/out.txt" "$GITHUB_OUTPUT" "$GITHUB_STEP_SUMMARY"
}
t_plan_full_when_the_last_deploy_is_not_in_history() {
  prod_setup; local gone=2222222222222222222222222222222222222222
  earlier_runs "[{\"id\":60,\"head_sha\":\"$gone\",\"event\":\"push\"}]"; applied 60 "$gone"
  plan
  [ "$(output full)" = true ]
}
t_ci_goes_on_after_a_failed_read_of_the_ci_jobs() {
  setup; self_run; deploy_runs '[]'; ci_run completed '"success"'
  answer "repos/$REPO/actions/runs/500/jobs" '!502' 1; aggregate completed '"success"' 2
  wait_ci WAIT_SECONDS=600
  [ "$(exit_code)" = 0 ] && [ "$(output verdict)" = green ]
}
t_ci_goes_on_after_a_failed_read_of_the_ci_runs() {
  setup; self_run; deploy_runs '[]'; aggregate completed '"success"'
  answer "$CI_RUNS" '!502' 1; ci_run completed '"success"' 2
  wait_ci WAIT_SECONDS=600
  [ "$(exit_code)" = 0 ] && [ "$(output verdict)" = green ]
}
t_ci_fails_when_github_cannot_be_read_until_the_deadline() {
  setup; self_run; deploy_runs '[]'; answer "$CI_RUNS" '!502' 1
  wait_ci WAIT_SECONDS=0
  [ "$(exit_code)" = 1 ] && out | grep -q "could not read CI" && [ -z "$(output verdict)" ]
}
t_plan_full_when_github_cannot_be_read() {
  prod_setup; plan FAKE_GH_FAIL=1
  [ "$(exit_code)" = 0 ] && [ "$(output full)" = true ]
}

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "deploy-gate: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
