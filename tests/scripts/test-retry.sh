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
# - No retry when the run was aborted: a hang caught by --blame-hang-timeout ("The specified inactivity time of ... has
#   elapsed", CI's test steps pass 5m) or a crashed test host. Tests that failed before the abort are NOT retried: a
#   passing rerun of those would turn the hang into a green step with a warning. The step fails with a ::error:: naming
#   the test that was running and a section in $GITHUB_STEP_SUMMARY; the hang dump (*_hangdump.dmp, under the
#   --results-directory) is in the job's uploaded artifact (docs/ci-timeouts.md). A rerun that aborts is reported alike.
# - No retry when the output names no failed test (a build error, a crashed host) or more than $RETRY_MAX (default 5)
#   failed: that is a break, not a flake. The first run's exit code is returned.
# - With $QUARANTINE set (CI's test jobs: the `changes` job's list, "<issue>\t<test>" lines from
#   .github/scripts/quarantine.sh), the quarantined tests of this step's project are left out of its --filter (ANDed,
#   or a filter of their own), on the first run and the rerun alike, with a ::notice:: and a section in
#   $GITHUB_STEP_SUMMARY naming each test and its issue. They run in quarantine-nightly.yml instead.
# - With $FLAKY_RECORDS set (CI's test jobs), each retried test leaves one record file there: its name, the step's
#   label, the rerun's verdict and the first run's failure message. ci.yml's "Flaky test issues" job turns the reruns
#   that passed, in a job where none failed, into one GitHub issue per test (.github/scripts/ci-issues.sh, #222). Unset (a local run), nothing is written.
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
summary=${GITHUB_STEP_SUMMARY:-/dev/null}

# The quarantined tests of this project (the word after `dotnet test`) leave the command's filter.
if [[ -n ${QUARANTINE:-} ]]; then
  quarantine="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)/.github/scripts/quarantine.sh"
  printf '%s\n' "$QUARANTINE" > "$work/quarantine"
  project=$(basename "${3%.csproj}")
  out=$(bash "$quarantine" exclude "$work/quarantine" "$project")
  if [[ -n $out ]]; then
    args=()
    filtered=0
    while [[ $# -gt 0 ]]; do
      case $1 in
        --filter) args+=(--filter "($2)&$out"); filtered=1; shift 2 ;;
        --filter=*|--filter:*) args+=(--filter "(${1#--filter?})&$out"); filtered=1; shift ;;
        *) args+=("$1"); shift ;;
      esac
    done
    [[ $filtered -eq 1 ]] || args+=(--filter "$out")
    set -- "${args[@]}"
    left=$(awk -F'\t' -v p="$project." 'index($2, p) == 1 { printf "%s%s (#%s)", (n++ ? ", " : ""), $2, $1 }' "$work/quarantine")
    echo "::notice title=Quarantined tests::$label leaves out $left"
    bash "$quarantine" summary "$work/quarantine" "$project" >> "$summary"
  fi
fi

"$@" 2>&1 | tee "$work/first.log"
code=${PIPESTATUS[0]}
[[ $code -eq 0 ]] && exit 0

# Failed tests as Namespace.Class.Method, one per line, deduplicated (a theory's cases share one method).
failed_tests() {
  sed -nE 's/^[[:space:]]*Failed ([A-Za-z_][A-Za-z0-9_.]*)(\(.*\))? \[[^]]*\][[:space:]]*$/\1/p' "$1" | awk '!seen[$0]++'
}

# An aborted run (a hang or a crashed test host): reports it and returns 0; returns 1 when the run was not aborted.
reported_abort() {   # reported_abort <log> <label>
  local log=$1 name=$2 limit running
  grep -qE '^Test Run Aborted|The active test run was aborted' "$log" || return 1
  # The tests VSTest names after "The test(s) running when the crash occurred:", up to the blank line.
  running=$(awk '/^The tests? running when the crash occurred:/{f=1; next} f && /^[[:space:]]*$/{exit}
    f {gsub(/^[[:space:]]+|[[:space:]]+$/, ""); printf "%s%s", (n++ ? ", " : ""), $0}' "$log")
  running=${running:-unknown}
  limit=$(sed -nE 's/.*The specified inactivity time of (.*) has elapsed.*/\1/p' "$log" | head -1)
  if [[ -n $limit ]]; then
    echo "::error title=Test hang::$name: no test finished for $limit; the test running: $running. Not retried: a hang fails the step; the hang dump (*_hangdump.dmp) is in the job's uploaded test results"
    { echo "### Test hang: $name"; echo; echo "No test finished for $limit (\`--blame-hang-timeout\`): the run was aborted with a hang dump."
      echo "The test running: \`$running\`. Not retried. The dump (\`*_hangdump.dmp\`) is in the job's test-results artifact."; echo; } >> "$summary"
  else
    echo "::error title=Test host crashed::$name: the test host crashed; the test running: $running. Not retried"
    { echo "### Test host crashed: $name"; echo; echo "The test running: \`$running\`. Not retried."; echo; } >> "$summary"
  fi
  return 0
}

if reported_abort "$work/first.log" "$label"; then exit "$code"; fi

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
[[ $rerun_code -ne 0 ]] && reported_abort "$work/rerun.log" "$label (rerun)"
mapfile -t still < <(failed_tests "$work/rerun.log")

# The rerun's verdict on one retried test: failed when the rerun failed and named it (or named no test at all).
verdict_of() {
  local s
  [[ $rerun_code -eq 0 ]] && { echo passed; return; }
  [[ ${#still[@]} -eq 0 ]] && { echo failed; return; }
  for s in "${still[@]}"; do [[ $s == "$1" ]] && { echo failed; return; }; done
  echo passed
}

{
  echo "### Retried tests: $label"
  echo
  echo "| Test | First run | Rerun |"
  echo "|---|---|---|"
  for t in "${failed[@]}"; do
    verdict=$(verdict_of "$t")
    echo "| \`$t\` | failed | $verdict |"
  done
  echo
  echo "CI files a test whose rerun passed, in a job where no rerun failed, as a \`flaky\` issue (the Flaky test issues job); a test that needed a retry twice in a week is quarantined: left out of CI and run nightly (CLAUDE.md, flaky tests)."
} >> "$summary"

# The first run's message for <test>: the lines under "Error Message:" after its first "Failed <test>" line, up to its
# stack trace or output (at most 60 lines).
first_message() {   # first_message <log> <test>
  awk -v t="$2" '
    !found { line = $0; sub(/^[[:space:]]+/, "", line)
             if (index(line, "Failed " t " [") == 1 || index(line, "Failed " t "(") == 1) found = 1; next }
    !inmsg { if ($0 ~ /^[[:space:]]*Error Message:[[:space:]]*$/) { inmsg = 1; next } else exit }
    /^[[:space:]]*(Stack Trace:|Standard Output Messages:|Standard Error Messages:|Failed |Passed |Skipped )/ { exit }
    /^[^[:space:]]/ { exit }
    { sub(/^[[:space:]]+/, ""); print; if (++n == 60) exit }' "$1"
}

if [[ -n ${FLAKY_RECORDS:-} ]] && mkdir -p "$FLAKY_RECORDS"; then
  for t in "${failed[@]}"; do
    verdict=$(verdict_of "$t")
    record=$(mktemp "$FLAKY_RECORDS/retry-XXXXXX.txt") || continue
    { echo "test: $t"; echo "step: $label"; echo "rerun: $verdict"; echo "message:"; first_message "$work/first.log" "$t"; } > "$record"
  done
fi

for t in "${failed[@]}"; do
  echo "::warning title=Flaky test retried::$t failed, then was rerun once ($label)"
done

if [[ $rerun_code -ne 0 ]]; then
  echo "test-retry: $label: the rerun failed too (exit $rerun_code)" >&2
  exit "$rerun_code"
fi
echo "test-retry: $label: the rerun passed; the job goes on with a warning" >&2
exit 0
