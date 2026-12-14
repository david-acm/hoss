#!/usr/bin/env bash
# Tests for test-retry.sh against a fake dotnet: each call follows the next entry of FAKE_RUNS (';'-separated):
#   pass | fail:<Ns.Class.Method>,... (prints those as failed, exit 1; a trailing ~ prints a theory's arguments) |
#   crash (a build error: exit 1, no failed test)
# and logs its arguments, one call per line, to FAKE_LOG.
# shellcheck disable=SC2016  # the expected summary lines hold literal backticks
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
SCRIPT="$ROOT/tests/scripts/test-retry.sh"
pass=0
fail=0

WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
mkdir -p "$WORK/bin"
cat > "$WORK/bin/dotnet" <<'FAKE'
#!/usr/bin/env bash
n=$(( $(cat "$FAKE_COUNT" 2>/dev/null || echo 0) + 1 ))
echo "$n" > "$FAKE_COUNT"
printf '%s\n' "$*" >> "$FAKE_LOG"
IFS=';' read -r -a runs <<< "$FAKE_RUNS"
run=${runs[$((n - 1))]:-pass}
# Prints what `dotnet test` prints: one "  Failed <display name> [time]" line per failed case (a theory's display name
# carries its arguments), then the totals.
echo "Test run for Fake.dll"
case $run in
  pass) echo "Passed!  - Failed:     0, Passed:     3"; exit 0 ;;
  fail:*)
    IFS=',' read -r -a failed <<< "${run#fail:}"
    for t in "${failed[@]}"; do echo "  Failed ${t//\~/(theme: \"wood\", n: 1)} [12 ms]"; echo "  Error Message:"; echo "   boom"; done
    echo "Failed!  - Failed:     ${#failed[@]}, Passed:     2"
    exit 1 ;;
  crash) echo "error CS1002: ; expected"; exit 1 ;;
esac
FAKE
chmod +x "$WORK/bin/dotnet"

# run <name> <FAKE_RUNS> [extra env...] -- <args to test-retry.sh>
run() {
  local name=$1 runs=$2
  shift 2
  local env=()
  while [[ $1 != -- ]]; do env+=("$1"); shift; done
  shift
  CASE="$WORK/$name"
  mkdir -p "$CASE"
  : > "$CASE/summary"
  OUT=$(env PATH="$WORK/bin:$PATH" FAKE_RUNS="$runs" FAKE_LOG="$CASE/log" FAKE_COUNT="$CASE/count" \
    GITHUB_STEP_SUMMARY="$CASE/summary" "${env[@]}" bash "$SCRIPT" "$@" 2>&1)
  CODE=$?
  CALLS=$(cat "$CASE/count" 2>/dev/null || echo 0)
}

check() {   # check <description> <condition...>
  local what=$1
  shift
  if "$@"; then pass=$((pass + 1)); else fail=$((fail + 1)); echo "FAIL: $what"; echo "  exit $CODE, calls $CALLS"; echo "  | ${OUT//$'\n'/$'\n'  | }"; fi
}
has() { grep -qF -- "$1" "$2"; }
says() { grep -qF -- "$1" <<< "$OUT"; }

run green "pass" -- unit dotnet test tests/Hoss.Tests --no-build
check "a passing run exits 0 and runs once" test "$CODE" -eq 0 -a "$CALLS" -eq 1
check "a passing run writes no summary" test ! -s "$CASE/summary"
check "the wrapper adds no logger (a TRX logger copies the coverage report)" bash -c "! grep -qF -- '--logger' '$CASE/log'"

run flaky "fail:Ns.A.First;pass" -- e2e dotnet test tests/Hoss.E2eTests --no-build --filter "Category=E2E" \
  --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory out
check "a test that passes on the rerun exits 0" test "$CODE" -eq 0 -a "$CALLS" -eq 2
check "the rerun keeps the filter and adds only the failed test" \
  has '--filter (Category=E2E)&(FullyQualifiedName~Ns.A.First)' "$CASE/log"
check "the rerun drops coverage" bash -c "! sed -n 2p '$CASE/log' | grep -qE -- '--collect|--settings'"
check "the rerun keeps the other arguments" bash -c "sed -n 2p '$CASE/log' | grep -qF -- '--results-directory out'"
check "the rerun adds no logger either" bash -c "! grep -qF -- '--logger' '$CASE/log'"
check "the test output is shown" says 'Failed Ns.A.First [12 ms]'
check "a retried test is a warning" says '::warning title=Flaky test retried::Ns.A.First failed, then was rerun once (e2e)'
check "the summary lists it as passed on the rerun" has '| `Ns.A.First` | failed | passed |' "$CASE/summary"

run trx "fail:Ns.A.First;pass" -- e2e dotnet test tests/Hoss.E2eTests --logger "trx;LogFileName=e2e.trx" --results-directory r
check "the rerun's own TRX does not overwrite the first run's" \
  bash -c "sed -n 2p '$CASE/log' | grep -qF 'trx;LogFileName=e2e-retry.trx'"

run nofilter "fail:Ns.A.First,Ns.B.Second;pass" -- web dotnet test tests/Hoss.WebTests
check "without a filter the rerun filters on the failed tests alone" \
  has '--filter (FullyQualifiedName~Ns.A.First|FullyQualifiedName~Ns.B.Second)' "$CASE/log"

run equals "fail:Ns.A.First;pass" -- chaos dotnet test tests/Hoss.WebTests --filter=Category=Chaos --collect "XPlat Code Coverage"
check "--filter=X and --collect X forms are handled" \
  has '--filter (Category=Chaos)&(FullyQualifiedName~Ns.A.First)' "$CASE/log"
check "the separate --collect value is dropped too" bash -c "! sed -n 2p '$CASE/log' | grep -qF 'XPlat'"

run theory "fail:Ns.A.First~,Ns.A.First~;pass" -- ui dotnet test tests/Hoss.UiTests
check "a theory's failed cases rerun the method once" \
  has '--filter (FullyQualifiedName~Ns.A.First)' "$CASE/log"

run broken "fail:Ns.A.First;fail:Ns.A.First" -- e2e dotnet test tests/Hoss.E2eTests --filter "Category=E2E"
check "a test that fails twice fails the step" test "$CODE" -ne 0 -a "$CALLS" -eq 2
check "the summary lists it as failed on the rerun" has '| `Ns.A.First` | failed | failed |' "$CASE/summary"
check "it says the rerun failed" says 'the rerun failed too'

run mixed "fail:Ns.A.First,Ns.B.Second;fail:Ns.B.Second" -- e2e dotnet test tests/Hoss.E2eTests
check "one flaky, one broken: the step fails" test "$CODE" -ne 0
check "the flaky one is listed as passed" has '| `Ns.A.First` | failed | passed |' "$CASE/summary"
check "the broken one is listed as failed" has '| `Ns.B.Second` | failed | failed |' "$CASE/summary"

run crash "crash" -- web dotnet test tests/Hoss.WebTests
check "a run that names no failed test (build error, crash) is not retried" test "$CODE" -ne 0 -a "$CALLS" -eq 1
check "it says why" says 'names no failed test: not retried'

run many "fail:N.A.a,N.A.b,N.A.c;pass" RETRY_MAX=2 -- web dotnet test tests/Hoss.WebTests
check "more failures than RETRY_MAX are a break, not retried" test "$CODE" -ne 0 -a "$CALLS" -eq 1
check "it says so" says 'more than 2'

run usage "pass" -- unit
check "no command is a usage error" test "$CODE" -eq 2 -a "$CALLS" -eq 0

echo "test-retry.test.sh: $pass passed, $fail failed"
[[ $fail -eq 0 ]]
