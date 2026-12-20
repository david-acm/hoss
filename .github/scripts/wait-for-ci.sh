#!/usr/bin/env bash
# Production deploy gate (deploy-azure.yml, job `ci`): wait for CI's verdict on the commit being deployed, so a red
# commit never reaches production. The deploy prepares in parallel (infrastructure, image) and rolls the app only when
# this prints verdict=green.
#
# CI's verdict is the job named $CI_JOB ("CI result", ci.yml's final aggregate job) in the latest push run of
# $CI_WORKFLOW for $SHA. Until ci.yml has that job, every job of that run must end success or skipped.
# While CI is still running, a newer run of this deploy workflow (queued behind this one on the deploy's concurrency
# group) takes over: this prints verdict=superseded and the app is not rolled, so the newest commit wins and prod is
# never half-rolled. A commit that is red stays red.
#
# Inputs (env): REPO (owner/name), SHA (full sha), RUN_ID (this deploy run), CI_WORKFLOW (default ci.yml),
#   CI_JOB (default "CI result"), WAIT_SECONDS (default 1200), POLL_SECONDS (default 20), SUPERSEDE (default true);
#   gh authenticated (GH_TOKEN with actions: read).
# Outputs: verdict=green|superseded (stdout and $GITHUB_OUTPUT); exits 1 when CI is red or never finished.
# Tested by tests/scripts/deploy-gate.test.sh (fake gh).
set -euo pipefail

REPO="${REPO:?REPO is required (owner/name)}"
SHA="${SHA:-}"
RUN_ID="${RUN_ID:-}"
CI_WORKFLOW="${CI_WORKFLOW:-ci.yml}"
CI_JOB="${CI_JOB:-CI result}"
WAIT_SECONDS="${WAIT_SECONDS:-1200}"
POLL_SECONDS="${POLL_SECONDS:-20}"
SUPERSEDE="${SUPERSEDE:-true}"

die() { echo "::error title=CI gate::$*" >&2; summary "❌ $*"; exit 1; }
summary() { if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then echo "$1" >> "$GITHUB_STEP_SUMMARY"; fi; }
emit() {
  echo "$1=$2"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$1=$2" >> "$GITHUB_OUTPUT"; fi
}

[[ "$SHA" =~ ^[0-9a-f]{40}$ ]] || die "SHA must be a full 40-character commit sha, got '$SHA' (a rollback's image_tag is the full sha of a main commit)"
[[ "$WAIT_SECONDS" =~ ^[0-9]+$ && "$POLL_SECONDS" =~ ^[0-9]+$ ]] || die "WAIT_SECONDS and POLL_SECONDS must be whole seconds"

short="${SHA:0:7}"
workflow_id=""
run_number=""

# superseded: 0 (and prints its URL) when a newer run of this deploy workflow on main is queued or running.
superseded() {
  [ "$SUPERSEDE" = true ] && [ -n "$RUN_ID" ] || return 1
  if [ -z "$workflow_id" ]; then
    local self
    self="$(gh api "repos/$REPO/actions/runs/$RUN_ID")" || return 1
    workflow_id="$(jq -r '.workflow_id' <<<"$self")"
    run_number="$(jq -r '.run_number' <<<"$self")"
  fi
  local newer
  newer="$(gh api "repos/$REPO/actions/workflows/$workflow_id/runs?branch=main&per_page=20" \
    | jq -r --argjson n "$run_number" '[.workflow_runs[]
        | select(.run_number > $n and .event != "pull_request" and .status != "completed")]
        | sort_by(.run_number) | last | if . == null then empty else (.html_url // "run \(.id)") end')" || return 1
  [ -n "$newer" ] && echo "$newer"
}

step_aside() {
  echo "A newer deploy ($1) is waiting: it deploys main's newest commit, so this one does not roll $short."
  summary "⏭️ Not rolled: CI on \`$short\` had not finished when a newer deploy queued ($1). That deploy rolls main's newest commit once its own CI is green."
  emit verdict superseded
  exit 0
}

deadline=$(( $(date -u +%s) + WAIT_SECONDS ))
state="no CI run for $short yet"
while :; do
  read_failed=""
  if ! runs="$(gh api "repos/$REPO/actions/workflows/$CI_WORKFLOW/runs?head_sha=$SHA&event=push&per_page=20")"; then
    read_failed="the CI runs of $short"; run=""
  else
    run="$(jq -c '[.workflow_runs[]] | max_by(.id) // empty' <<<"$runs")"
  fi
  if [ -n "$run" ]; then
    id="$(jq -r '.id' <<<"$run")"
    url="$(jq -r '.html_url // "run \(.id)"' <<<"$run")"
    status="$(jq -r '.status' <<<"$run")"
    verdict=""; reason=""; aggregate=""
    if ! jobs="$(gh api "repos/$REPO/actions/runs/$id/jobs?filter=latest&per_page=100")"; then
      read_failed="the jobs of CI run $url"
    else
      aggregate="$(jq -c --arg n "$CI_JOB" '[.jobs[] | select(.name == $n)] | max_by(.id) // empty' <<<"$jobs")"
    fi
    if [ -n "$read_failed" ]; then
      :
    elif [ -n "$aggregate" ]; then
      if [ "$(jq -r '.status' <<<"$aggregate")" = completed ]; then
        conclusion="$(jq -r '.conclusion' <<<"$aggregate")"
        if [ "$conclusion" = success ]; then verdict=green; else verdict=red; reason="'$CI_JOB' ended $conclusion"; fi
      else
        state="CI run $url: '$CI_JOB' is $(jq -r '.status' <<<"$aggregate")"
      fi
    elif [ "$status" = completed ]; then
      conclusion="$(jq -r '.conclusion' <<<"$run")"
      failed="$(jq -r '[.jobs[] | select((.conclusion // "") as $c | ["success","skipped","neutral"] | index($c) | not)
                 | "\(.name) (\(.conclusion))"] | join(", ")' <<<"$jobs")"
      if [ "$conclusion" = success ] && [ -z "$failed" ]; then verdict=green
      else verdict=red; reason="CI ended $conclusion${failed:+: $failed}"; fi
    else
      state="CI run $url is $status"
    fi

    if [ "$verdict" = green ]; then
      echo "CI is green on $short ($url)."
      summary "✅ CI is green on \`$short\` ($url)."
      emit verdict green
      exit 0
    fi
    if [ "$verdict" = red ]; then
      # A cancelled CI (a newer push cancelled it) says nothing about this commit: a newer deploy may take over.
      if [ "$conclusion" = cancelled ] && newer="$(superseded)"; then step_aside "$newer"; fi
      die "CI is not green on $short: $reason ($url). Not deploying. Once CI is green (re-run it if it was a flake), re-run this deploy's failed jobs."
    fi
  fi

  # A failed read (GitHub answered 5xx or not at all) says nothing about CI: poll again until the deadline.
  if [ -n "$read_failed" ]; then
    state="could not read $read_failed (GitHub API error)"
    echo "::warning title=CI gate::$state; trying again"
  fi
  if newer="$(superseded)"; then step_aside "$newer"; fi
  if [ "$(date -u +%s)" -ge "$deadline" ]; then
    if [ -n "$read_failed" ]; then
      die "could not read CI on $short within ${WAIT_SECONDS}s: GitHub kept failing ($state). Not deploying. Re-run this deploy's failed jobs."
    fi
    if [ -n "$run" ]; then
      die "CI did not finish on $short within ${WAIT_SECONDS}s ($state). Not deploying. Re-run this deploy's failed jobs once CI is green."
    fi
    die "no CI run reported on $short within ${WAIT_SECONDS}s. Not deploying. Check that $CI_WORKFLOW ran for this push, then re-run this deploy's failed jobs."
  fi
  echo "Waiting for CI on $short: $state..."
  sleep "$POLL_SECONDS"
done
