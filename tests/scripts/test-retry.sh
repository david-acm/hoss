#!/usr/bin/env bash
# Runs a `dotnet test` command and, if tests fail, reruns ONLY the failed tests once (the flaky-test policy, CLAUDE.md).
#
#   bash tests/scripts/test-retry.sh <label> dotnet test <project> [args...]
#
# - The failed tests are read from the run's console output ("  Failed Ns.Class.Method(args) [12 ms]", printed at every
#   verbosity). The wrapper adds no logger: a TRX logger copies the run's attachments (the coverage report) into its own
#   folder, which would double the reports the coverage gate counts.
# - The rerun keeps the command's own --filter and ANDs it with the failed tests
#   ("(<filter>)&(FullyQualifiedName~Ns.Class.Method|...)"), drops --collect/--settings (no second coverage report) and
#   names a TRX logger's file <name>-retry.trx, so the first run's TRX stays.
# - A rerun that passes: exit 0, one ::warning:: per retried test, and a table in $GITHUB_STEP_SUMMARY. A rerun that fails:
#   the job fails, with the same table. Either way the retried tests are listed, so a flake is never silent.
# - No retry when the output names no failed test (a build error, a crashed host) or more than $RETRY_MAX (default 5)
#   failed: that is a break, not a flake. The first run's exit code is returned.
set -uo pipefail

if [[ $# -lt 3 || $2 != dotnet ]]; then
  echo "usage: test-retry.sh <label> dotnet test <project> [args...]" >&2
  exit 2
fi
label=$1
shift
max=${RETRY_MAX:-5}
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

"$@" 2>&1 | tee "$work/first.log"
code=${PIPESTATUS[0]}
[[ $code -eq 0 ]] && exit 0

# Failed tests as Namespace.Class.Method, one per line, deduplicated (a theory's cases share one method).
failed_tests() {
  sed -nE 's/^[[:space:]]*Failed ([A-Za-z_][A-Za-z0-9_.]*)(\(.*\))? \[[^]]*\][[:space:]]*$/\1/p' "$1" | awk '!seen[$0]++'
}

mapfile -t failed < <(failed_tests "$work/first.log")
if [[ ${#failed[@]} -eq 0 ]]; then
  echo "test-retry: $label failed (exit $code) and names no failed test: not retried" >&2
  exit "$code"
fi
if [[ ${#failed[@]} -gt $max ]]; then
  echo "test-retry: $label: ${#failed[@]} tests failed (more than $max): not retried, that is a break, not a flake" >&2
  exit "$code"
fi

only=""
for t in "${failed[@]}"; do only+="${only:+|}FullyQualifiedName~$t"; done

# The same command, minus coverage, with the filter narrowed to the failed tests.
rerun=()
filter=""
skip=0
for arg in "$@"; do
  if [[ $skip -eq 1 ]]; then skip=0; continue; fi
  if [[ $skip -eq 2 ]]; then filter=$arg; skip=0; continue; fi
  case $arg in
    --collect|--settings|-s) skip=1 ;;
    --collect:*|--collect=*|--settings:*|--settings=*) ;;
    --filter) skip=2 ;;
    --filter=*|--filter:*) filter=${arg#--filter?} ;;
    *LogFileName=*.trx*) rerun+=("${arg/.trx/-retry.trx}") ;;   # keep the first run's TRX
    *) rerun+=("$arg") ;;
  esac
done
narrowed="($only)"
[[ -n $filter ]] && narrowed="($filter)&$narrowed"

echo "test-retry: $label: retrying ${#failed[@]} failed test(s) once: ${failed[*]}" >&2
"${rerun[@]}" --filter "$narrowed" 2>&1 | tee "$work/rerun.log"
rerun_code=${PIPESTATUS[0]}
mapfile -t still < <(failed_tests "$work/rerun.log")

summary=${GITHUB_STEP_SUMMARY:-/dev/null}
{
  echo "### Retried tests: $label"
  echo
  echo "| Test | First run | Rerun |"
  echo "|---|---|---|"
  for t in "${failed[@]}"; do
    verdict=passed
    if [[ $rerun_code -ne 0 ]]; then
      verdict=failed
      if [[ ${#still[@]} -gt 0 ]]; then
        verdict=passed
        for s in "${still[@]}"; do [[ $s == "$t" ]] && verdict=failed; done
      fi
    fi
    echo "| \`$t\` | failed | $verdict |"
  done
  echo
  echo "A test that needed a retry twice in a week moves to the nightly run with an issue (CLAUDE.md, flaky tests)."
} >> "$summary"

for t in "${failed[@]}"; do
  echo "::warning title=Flaky test retried::$t failed, then was rerun once ($label)"
done

if [[ $rerun_code -ne 0 ]]; then
  echo "test-retry: $label: the rerun failed too (exit $rerun_code)" >&2
  exit "$rerun_code"
fi
echo "test-retry: $label: the rerun passed; the job goes on with a warning" >&2
exit 0
