#!/usr/bin/env bash
# The range a release covers (docs/release-notes.md): the commit it ships (head) and the commit the previous release of
# the same kind shipped (base). release-notes.sh then reads base..head.
#
#   MODE=testflight  head: the commit of the iOS release run whose run number is BUILD_NUMBER (= CFBundleVersion);
#                    base: the newest earlier successful run of that workflow on main (a successful release run is an
#                    uploaded build). Runs from pull requests never count.
#   MODE=prod        head: HEAD_SHA; base: the commit of the newest earlier run of the deploy workflow on main whose
#                    prod roll job ("Deploy to Azure (prod)") succeeded. A run that was superseded, skipped or failed
#                    before rolling does not count.
# When no earlier release is found, or its commit is not in this history or not an ancestor of head, base falls back
# to the commit FALLBACK_COMMITS (default 20) first-parent steps before head (or the first commit), and says so.
#
# Inputs (env): MODE, REPO, BUILD_NUMBER (testflight) or HEAD_SHA + RUN_ID (prod), WORKFLOW (default ios-release.yml /
#   deploy.yml), FALLBACK_COMMITS; gh authenticated (actions: read). Run from a checkout with full history.
# Outputs: head, base, base_from (a phrase: "build 41", "deploy run 12", "fallback: ..."), previous_build (testflight)
#   on stdout and in $GITHUB_OUTPUT. Tested by tests/scripts/release-notes.test.sh (fake gh).
set -euo pipefail

die() { echo "::error title=Release range::$*" >&2; exit 1; }
emit() {
  echo "$1=$2"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$1=$2" >> "$GITHUB_OUTPUT"; fi
}

MODE="${MODE:-}"
REPO="${REPO:?REPO is required (owner/name)}"
FALLBACK_COMMITS="${FALLBACK_COMMITS:-20}"
[[ "$FALLBACK_COMMITS" =~ ^[0-9]+$ ]] || die "FALLBACK_COMMITS must be a whole number"

head=""; base=""; base_from=""; previous_build=""
case "$MODE" in
  testflight)
    BUILD_NUMBER="${BUILD_NUMBER:-}"
    [[ "$BUILD_NUMBER" =~ ^[0-9]+$ ]] || die "BUILD_NUMBER must be a whole number, got '$BUILD_NUMBER'"
    WORKFLOW="${WORKFLOW:-ios-release.yml}"
    runs="$(gh api "repos/$REPO/actions/workflows/$WORKFLOW/runs?branch=main&per_page=100")" || die "could not list the runs of $WORKFLOW"
    head="$(jq -r --argjson n "$BUILD_NUMBER" '[.workflow_runs[] | select(.run_number == $n and .event != "pull_request")][0].head_sha // empty' <<<"$runs")"
    [ -n "$head" ] || die "no run $BUILD_NUMBER of $WORKFLOW on main: is $BUILD_NUMBER the build number of a release run?"
    read -r previous_build base < <(jq -r --argjson n "$BUILD_NUMBER" '[.workflow_runs[]
        | select(.run_number < $n and .event != "pull_request" and .conclusion == "success")]
        | sort_by(.run_number) | last | if . == null then "" else "\(.run_number) \(.head_sha)" end' <<<"$runs") || true
    [ -z "$base" ] || base_from="build $previous_build"
    ;;
  prod)
    HEAD_SHA="${HEAD_SHA:-}"; RUN_ID="${RUN_ID:-}"
    [[ "$HEAD_SHA" =~ ^[0-9a-f]{40}$ ]] || die "HEAD_SHA must be a full commit sha"
    head="$HEAD_SHA"
    WORKFLOW="${WORKFLOW:-deploy.yml}"
    JOB_PATTERN="${JOB_PATTERN:-Deploy to Azure \\(prod\\)$}"
    runs="$(gh api "repos/$REPO/actions/workflows/$WORKFLOW/runs?branch=main&per_page=100")" || die "could not list the runs of $WORKFLOW"
    self_number="$(jq -r --arg id "$RUN_ID" '[.workflow_runs[] | select((.id | tostring) == $id)][0].run_number // empty' <<<"$runs")"
    while read -r id number sha; do
      [ -n "$id" ] || continue
      jobs="$(gh api "repos/$REPO/actions/runs/$id/jobs?per_page=100" 2>/dev/null)" || continue
      if jq -e --arg p "$JOB_PATTERN" '[.jobs[] | select((.name | test($p)) and .conclusion == "success")] | length > 0' <<<"$jobs" >/dev/null; then
        base="$sha"; base_from="deploy run $number"; break
      fi
    done < <(jq -r --arg id "$RUN_ID" --arg self "${self_number:-}" '.workflow_runs | sort_by(-.run_number)[]
        | select((.id | tostring) != $id and .event != "pull_request" and .status == "completed"
                 and ($self == "" or .run_number < ($self | tonumber)))
        | "\(.id) \(.run_number) \(.head_sha)"' <<<"$runs")
    ;;
  *) die "MODE must be testflight or prod, got '$MODE'" ;;
esac

git cat-file -e "${head}^{commit}" 2>/dev/null || die "the release's commit ${head:0:7} is not in this checkout (fetch-depth: 0?)"
fallback_reason=""
if [ -z "$base" ]; then fallback_reason="no earlier release found"
elif ! git cat-file -e "${base}^{commit}" 2>/dev/null; then fallback_reason="the previous release's commit ${base:0:7} is not in this history"
elif ! git merge-base --is-ancestor "$base" "$head"; then fallback_reason="the previous release's commit ${base:0:7} is not an ancestor of ${head:0:7}"
fi
if [ -n "$fallback_reason" ]; then
  base="$(git rev-list --first-parent --max-count=$((FALLBACK_COMMITS + 1)) "$head" | tail -1)"
  base_from="fallback: the last $FALLBACK_COMMITS commits ($fallback_reason)"
  echo "::warning title=Release range::$fallback_reason: the notes cover the last $FALLBACK_COMMITS commits before ${head:0:7}"
fi

emit head "$head"
emit base "$base"
emit base_from "$base_from"
[ "$MODE" != testflight ] || emit previous_build "$previous_build"
echo "Range: ${base:0:7}..${head:0:7} ($base_from)"
