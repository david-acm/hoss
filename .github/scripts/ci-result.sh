#!/usr/bin/env bash
# The "CI result" job of ci.yml (#121): the one check main's ruleset requires (docs/ci-merge-gate.md). It needs every
# other CI job and runs always; it fails unless each of them succeeded or was skipped, so a failed, cancelled or
# unfinished job can never leave the required check green, and adding a shard or a job changes no repo setting.
# With the `changes` job (ci-scope.sh, docs/ci-scope.md) among them, a skip is checked against what the change needs:
# a job it says is not needed passes skipped, a job it says is needed fails skipped (its `if` went wrong). On a push to
# main that ci-scope.sh found proven by the PR's own CI run on the same tree (its proven-pr/proven-run outputs), it says
# so, naming the PR and run, in its log and summary.
#
# Usage: NEEDS='${{ toJSON(needs) }}' ci-result.sh            (writes a table to $GITHUB_STEP_SUMMARY when set, headed
#                                                            $RESULT_TITLE, default "CI result"; ios-shell.yml's
#                                                            "iOS shell result" uses it too, with its `changes` job)
#        ci-result.sh --check-needs <workflow>               (fails unless the job named "CI result" needs every other job)
# Tested by tests/scripts/ci-result.test.sh.
set -euo pipefail

if [ "${1:-}" = --check-needs ]; then
  workflow="${2:?usage: ci-result.sh --check-needs <workflow>}"
  # Top-level jobs are the two-space-indented keys under `jobs:`; the result job is the one named "CI result".
  jobs="$(awk '/^jobs:/ { in_jobs = 1; next } in_jobs && /^[^ #]/ { in_jobs = 0 }
               in_jobs && /^  [A-Za-z0-9_-]+:[[:space:]]*$/ { sub(/:.*/, ""); sub(/^  /, ""); print }' "$workflow")"
  result="$(awk '/^  [A-Za-z0-9_-]+:[[:space:]]*$/ { job = $1; sub(/:$/, "", job) }
                 /^    name: CI result[[:space:]]*$/ { print job; exit }' "$workflow")"
  [ -n "$result" ] || { echo "ci-result: no job named \"CI result\" in $workflow" >&2; exit 1; }
  needed="$(awk -v job="$result" '/^  [A-Za-z0-9_-]+:[[:space:]]*$/ { current = $1; sub(/:$/, "", current) }
                 current == job && /^    needs:/ { sub(/^    needs:[[:space:]]*\[?/, ""); sub(/\].*/, ""); gsub(/[ ,]+/, "\n"); print }' "$workflow")"
  missing=()
  while IFS= read -r job; do
    [ "$job" = "$result" ] && continue
    grep -qx -- "$job" <<< "$needed" || missing+=("$job")
  done <<< "$jobs"
  if [ "${#missing[@]}" -gt 0 ]; then
    echo "ci-result: the \"CI result\" job ($result) does not need: ${missing[*]} (add them to its needs)" >&2; exit 1
  fi
  echo "ci-result: \"CI result\" needs every other job of $workflow"
  exit 0
fi

: "${NEEDS:?set NEEDS to the JSON of toJSON(needs)}"
rows="$(jq -r 'to_entries[] | "\(.key)\t\(.value.result)"' <<< "$NEEDS")"
# A push to main whose tree its PR's CI run already passed (ci-scope.sh's proof): name that PR and run.
proven_pr="$(jq -r '.changes.outputs["proven-pr"] // ""' <<< "$NEEDS")"
proven_run="$(jq -r '.changes.outputs["proven-run"] // ""' <<< "$NEEDS")"
proof=""
if [ -n "$proven_pr" ] && [ -n "$proven_run" ]; then
  proof="proven by PR #$proven_pr run $proven_run: that run passed on this exact tree, so its jobs were not rerun"
  echo "ci-result: $proof"
fi
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  { echo "### ${RESULT_TITLE:-CI result}"; echo
    [ -z "$proof" ] || { echo "Proven by PR #$proven_pr run $proven_run: that run passed on this exact tree, so its jobs were not rerun."; echo; }
    echo "| Job | Result |"; echo "|---|---|"
    [ -z "$rows" ] || while IFS=$'\t' read -r job outcome; do echo "| $job | $outcome |"; done <<< "$rows"
  } >> "$GITHUB_STEP_SUMMARY"
fi
[ -n "$rows" ] || { echo "ci-result: no needed job (the job must need every other CI job)" >&2; exit 1; }

bad=0; ran=0
while IFS=$'\t' read -r job outcome; do
  needed="$(jq -r --arg j "$job" '.changes.outputs[$j] // ""' <<< "$NEEDS")"
  case "$outcome" in
    success) echo "$job: $outcome"; ran=1 ;;
    skipped)
      if [ "$needed" = true ]; then
        bad=1; echo "$job: skipped although this change needs it"; echo "::error::$job: skipped although this change needs it"
      elif [ "$needed" = false ]; then echo "$job: skipped (not needed for this change)"
      else echo "$job: $outcome"; fi ;;
    *) echo "$job: $outcome"; bad=1; echo "::error::$job: $outcome" ;;
  esac
done <<< "$rows"
[ "$bad" = 0 ] || { echo "ci-result: not every CI job passed" >&2; exit 1; }
[ "$ran" = 1 ] || { echo "ci-result: no CI job ran" >&2; exit 1; }
echo "ci-result: every CI job passed"
