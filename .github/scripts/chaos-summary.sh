#!/usr/bin/env bash
# The Chaos nightly's summary (chaos-nightly.yml): tables the seeds run, passed and failed from the shards' seed-<n>.txt
# outcome files (written by tests/Hoss.WebTests/Chaos/ExploreShould.cs), with each failing seed's invariant and repro,
# into the job summary. Exits 1 when any seed failed or a planned seed left no outcome (a shard that crashed or never
# built), so the nightly run is red; the shards themselves stay continue-on-error so each still uploads its results.
# Usage: chaos-summary.sh <shards dir> <planned seed count>
# Tested by tests/scripts/chaos-summary.test.sh.
set -uo pipefail
shopt -s nullglob globstar

dir="${1:?usage: chaos-summary.sh <shards dir> <planned seed count>}"
planned="${2:?usage: chaos-summary.sh <shards dir> <planned seed count>}"
[[ "$planned" =~ ^[0-9]+$ ]] || { echo "::error::planned seed count is not a number: $planned"; exit 1; }
summary="${GITHUB_STEP_SUMMARY:-/dev/stdout}"

files=("$dir"/**/seed-*.txt)
passed=0; failed=0
for file in "${files[@]}"; do
  case "$(head -1 "$file")" in
    PASS*) passed=$((passed + 1)) ;;
    FAIL*) failed=$((failed + 1)) ;;
  esac
done
missing=$(( planned > ${#files[@]} ? planned - ${#files[@]} : 0 ))

{
  echo "### Seeded chaos run"
  echo
  echo "| Seeds run | Passed | Failed |"
  echo "|---|---|---|"
  echo "| ${#files[@]} | $passed | $failed |"
  echo
  if [ "$missing" -gt 0 ]; then
    echo "**$missing of $planned planned seeds left no outcome** (a shard crashed or did not build: see its job log)."
    echo
  fi
  if [ "$failed" -gt 0 ]; then
    echo "| Seed | Broken invariant | Repro |"
    echo "|---|---|---|"
    for file in "${files[@]}"; do
      head -1 "$file" | grep -q '^FAIL' || continue
      seed=$(basename "$file" .txt); seed=${seed#seed-}
      invariant=$(sed -n '2s/^invariant: //p' "$file" | cut -c1-300 | tr '|' '/')
      echo "| $seed | $invariant | \`CHAOS_SEED=$seed dotnet test tests/Hoss.WebTests --filter Category=ChaosExplore\` |"
    done
  fi
} >> "$summary"

status=0
if [ "$failed" -gt 0 ]; then
  echo "::error::$failed seed(s) broke an invariant: each is a finding to file (see the summary for its repro)"
  status=1
fi
if [ "$missing" -gt 0 ]; then
  echo "::error::$missing of $planned planned seeds left no outcome"
  status=1
fi
[ "$status" -eq 0 ] && echo "All $planned seeds passed."
exit "$status"
