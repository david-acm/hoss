#!/usr/bin/env bash
# The PR compile (ios-shell.yml) and the TestFlight release (ios-release.yml) on GitHub's scarce `xcode-27` macOS runners
# (docs/ios-release.md#when-no-mac-runner-comes):
#
#   wait-linux-build   ios-shell.yml's `linux-build` job (Linux): waits for CI's "Build & test" on the PR's head commit
#                      and passes when it succeeded or was skipped (the change did not need it), so a push that fails to
#                      build on Linux never takes a Mac. Env: REPO, SHA (the PR's head sha), CI_WORKFLOW (default
#                      ci.yml), BUILD_JOB (default "Build & test"), WAIT_SECONDS (default 2700), POLL_SECONDS (default 20).
#   explain            ios-shell.yml's "iOS shell result" job, when the compile did not pass: says why, as a ::error::
#                      and in the job summary (dropped for want of a runner and retried once, dropped again, or a real
#                      build failure that is never retried). Informational: exits 0; ci-result.sh decides the colour.
#   retry              mac-runner-retry.yml (workflow_run, after an "iOS shell" or "iOS release (TestFlight)" run ends):
#                      re-runs the Mac job once, and only when GitHub dropped it for want of a runner, on the run's first
#                      attempt, and the run is still the newest one of its branch (a release: on main, of any event). A
#                      real failure, a cancel (a newer push or release), a run off main (a release) or a second drop is
#                      never re-run; a second drop warns how to re-run it by hand. Output retried=true|false.
#   (explain, retry)   Env: REPO, RUN_ID, ATTEMPT (the run attempt), TARGET: compile (default) or release, which sets
#                      the Mac job's name, how to re-run it and which runs count as newer:
#                        compile  "iOS shell / Compile (simulator, unsigned)" (COMPILE_JOB overrides), re-run with the
#                                 job (and "iOS shell result" after it), newer = the branch's newest pull_request run;
#                        release  "Render, build and upload to TestFlight", re-run with the run's failed jobs, only on
#                                 main, newer = main's newest release run, push or dispatch (one concurrency group).
#
# "Dropped" is GitHub's own verdict, read from the job's check-run annotations: a job no runner picked up within 15
# minutes ends with "The job was not acquired by Runner of type hosted even after multiple attempts" and no step run.
# Anything else, or an annotation that could not be read, is not a drop.
# gh must be authenticated (GH_TOKEN: actions read for wait/explain, actions write for retry, checks read for both).
# Tested by tests/scripts/mac-runner.test.sh (fake gh).
set -euo pipefail

readonly DROPPED='was not acquired by Runner'
TARGET="${TARGET:-compile}"
case "$TARGET" in
  compile) JOB_NAME="${COMPILE_JOB:-iOS shell / Compile (simulator, unsigned)}"; WHAT="iOS compile"; BRANCH=""
           NEWER_EVENT=pull_request ;;
  release) JOB_NAME="Render, build and upload to TestFlight"; WHAT="TestFlight release"; BRANCH=main; NEWER_EVENT="" ;;
  *) echo "mac-runner: TARGET must be compile or release, got '$TARGET'" >&2; exit 2 ;;
esac
readonly JOB_NAME WHAT BRANCH NEWER_EVENT

emit() {
  echo "$1=$2"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$1=$2" >> "$GITHUB_OUTPUT"; fi
}
summary() { if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then echo "$1" >> "$GITHUB_STEP_SUMMARY"; fi; }

# mac_job: the Mac job's JSON in this run attempt (empty when it is not there).
mac_job() {
  gh api "repos/$REPO/actions/runs/$RUN_ID/attempts/$ATTEMPT/jobs?per_page=100" \
    | jq -c --arg n "$JOB_NAME" '[.jobs[] | select(.name == $n)] | max_by(.id) // empty'
}

# verdict <job json>: success | skipped | dropped | failed | cancelled | <status> (not finished) | unknown
verdict() {
  local job="$1" status conclusion id notes
  status="$(jq -r '.status' <<<"$job")"
  [ "$status" = completed ] || { echo "$status"; return; }
  conclusion="$(jq -r '.conclusion // ""' <<<"$job")"
  case "$conclusion" in
    success|skipped) echo "$conclusion"; return ;;
    failure|cancelled|timed_out) ;;
    *) echo unknown; return ;;
  esac
  id="$(jq -r '.id' <<<"$job")"
  if ! notes="$(gh api "repos/$REPO/check-runs/$id/annotations?per_page=100" --jq '.[].message')"; then
    echo unknown; return
  fi
  if grep -qF "$DROPPED" <<<"$notes"; then echo dropped
  elif [ "$conclusion" = cancelled ]; then echo cancelled
  else echo failed; fi
}

need_run_env() {
  : "${REPO:?REPO is required (owner/name)}" "${RUN_ID:?RUN_ID is required}" "${ATTEMPT:?ATTEMPT is required}"
  [[ "$RUN_ID" =~ ^[0-9]+$ && "$ATTEMPT" =~ ^[0-9]+$ ]] || { echo "mac-runner: RUN_ID and ATTEMPT must be numbers" >&2; exit 2; }
}

explain() {
  need_run_env
  local job v msg
  if ! job="$(mac_job)" || [ -z "$job" ]; then
    echo "::warning title=iOS shell::could not read the compile job ($JOB_NAME) of this run"; return 0
  fi
  v="$(verdict "$job")"
  case "$v" in
    dropped)
      if [ "$ATTEMPT" -le 1 ]; then
        msg="GitHub found no xcode-27 macOS runner for the iOS compile within 15 minutes and dropped it: not a build failure. It is re-run once automatically when this run ends (mac-runner-retry.yml), unless a newer push has replaced this run."
      else
        msg="GitHub dropped the iOS compile again for want of an xcode-27 macOS runner (attempt $ATTEMPT): it is not re-run automatically a second time. Re-run the failed jobs from the Checks tab later, or push again."
      fi ;;
    failed) msg="The iOS compile failed: a real build failure, see its log. It is never re-run automatically." ;;
    cancelled) msg="The iOS compile was cancelled (a newer push replaced this run, or someone cancelled it). Not re-run automatically." ;;
    success|skipped) echo "compile: $v"; return 0 ;;
    *) msg="The iOS compile ended $v and could not be classified (its annotations could not be read). Not re-run automatically." ;;
  esac
  echo "::error title=iOS shell::$msg"
  summary "**iOS compile:** $msg"
}

retry() {
  need_run_env
  local title="$WHAT retry" run job v workflow_id branch newest id
  if [ "$ATTEMPT" -gt 1 ]; then
    if job="$(mac_job)" && [ -n "$job" ] && [ "$(verdict "$job")" = dropped ]; then
      echo "::warning title=$title::The $WHAT was dropped again: GitHub found no xcode-27 macOS runner for it (attempt $ATTEMPT). It has had its one automatic re-run and is not re-run again. Re-run it by hand once runners are free: the run's page, Re-run failed jobs, or gh run rerun $RUN_ID --failed -R $REPO."
      summary "⚠️ Not re-run: the $WHAT was dropped again (attempt $ATTEMPT). Re-run it by hand: Re-run failed jobs on the run, or \`gh run rerun $RUN_ID --failed -R $REPO\`."
    else
      echo "Attempt $ATTEMPT: the $WHAT has had its one automatic re-run; not again."
      summary "Not re-run: attempt $ATTEMPT already was the automatic re-run."
    fi
    emit retried false; return 0
  fi
  job="$(mac_job)" || { echo "::error title=$title::could not read the jobs of run $RUN_ID" >&2; exit 1; }
  if [ -z "$job" ]; then
    echo "No $WHAT job ($JOB_NAME) in run $RUN_ID: nothing to re-run."; emit retried false; return 0
  fi
  v="$(verdict "$job")"
  if [ "$v" != dropped ]; then
    echo "The $WHAT ended $v, not dropped for want of a runner: not re-run."
    summary "Not re-run: the $WHAT ended \`$v\` (only a job GitHub dropped for want of a runner is re-run)."
    emit retried false; return 0
  fi
  run="$(gh api "repos/$REPO/actions/runs/$RUN_ID")" || { echo "::error title=$title::could not read run $RUN_ID" >&2; exit 1; }
  if [ "$(jq -r '.status' <<<"$run")" != completed ] || [ "$(jq -r '.run_attempt' <<<"$run")" != "$ATTEMPT" ]; then
    echo "Run $RUN_ID has moved on (re-run by hand, or still running): not re-run."
    summary "Not re-run: run $RUN_ID is already being re-run or has not ended."
    emit retried false; return 0
  fi
  workflow_id="$(jq -r '.workflow_id' <<<"$run")"
  branch="$(jq -r '.head_branch' <<<"$run")"
  if [ -n "$BRANCH" ] && [ "$branch" != "$BRANCH" ]; then
    echo "Run $RUN_ID is on $branch, not $BRANCH: not re-run."
    summary "Not re-run: the $WHAT runs from $BRANCH only (run $RUN_ID is on \`$branch\`)."
    emit retried false; return 0
  fi
  newest="$(gh api "repos/$REPO/actions/workflows/$workflow_id/runs?branch=$branch${NEWER_EVENT:+&event=$NEWER_EVENT}&per_page=1" \
    --jq '.workflow_runs[0].id // empty')" || { echo "::error title=$title::could not list the runs of $branch" >&2; exit 1; }
  if [ "$newest" != "$RUN_ID" ]; then
    echo "A newer run ($newest) of $branch replaces run $RUN_ID: not re-run (it would only queue behind or cancel the newer one)."
    summary "Not re-run: a newer run, $newest, replaces it."
    emit retried false; return 0
  fi
  id="$(jq -r '.id' <<<"$job")"
  if [ "$TARGET" = release ]; then
    gh api -X POST "repos/$REPO/actions/runs/$RUN_ID/rerun-failed-jobs" > /dev/null ||
      { echo "::error title=$title::GitHub refused to re-run the failed jobs of run $RUN_ID" >&2; exit 1; }
    echo "The $WHAT was dropped for want of a runner: re-running run $RUN_ID's failed jobs once."
  else
    gh api -X POST "repos/$REPO/actions/jobs/$id/rerun" > /dev/null ||
      { echo "::error title=$title::GitHub refused to re-run the compile job $id" >&2; exit 1; }
    echo "The $WHAT was dropped for want of a runner: re-running it once (job $id, and the iOS shell result after it)."
  fi
  summary "🔁 Re-ran the $WHAT once: GitHub had dropped it for want of an xcode-27 runner."
  emit retried true
}

wait_linux_build() {
  : "${REPO:?REPO is required (owner/name)}"
  local sha="${SHA:-}" workflow="${CI_WORKFLOW:-ci.yml}" build="${BUILD_JOB:-Build & test}"
  local wait="${WAIT_SECONDS:-2700}" poll="${POLL_SECONDS:-20}"
  [[ "$sha" =~ ^[0-9a-f]{40}$ ]] || { echo "::error title=Linux build::SHA must be a full commit sha, got '$sha'" >&2; exit 2; }
  [[ "$wait" =~ ^[0-9]+$ && "$poll" =~ ^[0-9]+$ ]] || { echo "mac-runner: WAIT_SECONDS and POLL_SECONDS must be whole seconds" >&2; exit 2; }
  local short="${sha:0:7}" deadline state runs run id url jobs job status conclusion
  deadline=$(( $(date -u +%s) + wait ))
  state="no CI run for $short yet"
  while :; do
    if runs="$(gh api "repos/$REPO/actions/workflows/$workflow/runs?head_sha=$sha&event=pull_request&per_page=20")"; then
      run="$(jq -c '[.workflow_runs[]] | max_by(.id) // empty' <<<"$runs")"
      if [ -n "$run" ]; then
        id="$(jq -r '.id' <<<"$run")"; url="$(jq -r '.html_url // "run \(.id)"' <<<"$run")"
        if jobs="$(gh api "repos/$REPO/actions/runs/$id/jobs?filter=latest&per_page=100")"; then
          job="$(jq -c --arg n "$build" '[.jobs[] | select(.name == $n)] | max_by(.id) // empty' <<<"$jobs")"
          if [ -n "$job" ]; then
            status="$(jq -r '.status' <<<"$job")"
            if [ "$status" = completed ]; then
              conclusion="$(jq -r '.conclusion' <<<"$job")"
              case "$conclusion" in
                success) echo "'$build' passed on $short ($url): the Mac may build it."; return 0 ;;
                skipped) echo "'$build' was not needed for $short ($url): the Mac may build it."; return 0 ;;
                *) echo "::error title=Linux build::'$build' ended $conclusion on $short ($url): no Mac is spent on a commit that does not build on Linux. Fix it and push again."
                   summary "❌ '$build' ended \`$conclusion\` on \`$short\`: the iOS compile did not run."
                   exit 1 ;;
              esac
            fi
            state="'$build' is $status ($url)"
          elif [ "$(jq -r '.status' <<<"$run")" = completed ]; then
            echo "CI run $url ended without a '$build' job (not needed for this change): the Mac may build it."; return 0
          else
            state="CI run $url has no '$build' job yet"
          fi
        else
          echo "::warning title=Linux build::could not read the jobs of $url; trying again"
        fi
      fi
    else
      echo "::warning title=Linux build::could not read the CI runs of $short; trying again"
    fi
    if [ "$(date -u +%s)" -ge "$deadline" ]; then
      echo "::error title=Linux build::'$build' did not finish on $short within ${wait}s ($state). Re-run this workflow's failed jobs once CI has."
      exit 1
    fi
    echo "Waiting for '$build' on $short: $state..."
    sleep "$poll"
  done
}

case "${1:-}" in
  wait-linux-build) wait_linux_build ;;
  explain) explain ;;
  retry) retry ;;
  *) echo "usage: mac-runner.sh wait-linux-build|explain|retry" >&2; exit 2 ;;
esac
