#!/usr/bin/env bash
# Tests for test-retry.sh against a fake dotnet: each call follows the next entry of FAKE_RUNS (';'-separated):
#   pass | fail:<Ns.Class.Method>,... (a TRX with those failed, exit 1) | crash (exit 1, no TRX)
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
trx=""
for arg in "$@"; do
  # Like VSTest's TRX logger: LogFileName (an absolute one wins over the results directory); it has no LogFilePath.
  case $arg in trx\;LogFileName=*) trx=${arg#trx;LogFileName=} ;; esac
done
write_trx() {   # $1 = comma-separated failed tests ("" = one passing test)
  {
    echo '<?xml version="1.0" encoding="utf-8"?>'
    echo '<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>'
    i=0
    IFS=',' read -r -a failed <<< "$1"
    for t in "${failed[@]}"; do i=$((i + 1)); echo "<UnitTestResult testId=\"id$i\" testName=\"${t##*.}(x: 1)\" outcome=\"Failed\" />"; done
    echo '<UnitTestResult testId="ok" testName="Passing" outcome="Passed" />'
    echo '</Results><TestDefinitions>'
    i=0
    for t in "${failed[@]}"; do i=$((i + 1)); echo "<UnitTest id=\"id$i\"><TestMethod className=\"${t%.*}\" name=\"${t##*.}\" /></UnitTest>"; done
    echo '<UnitTest id="ok"><TestMethod className="Ns.Ok" name="Passing" /></UnitTest>'
    echo '</TestDefinitions></TestRun>'
  } > "$trx"
}
case $run in
  pass) [[ -n $trx ]] && write_trx ""; exit 0 ;;
  fail:*) write_trx "${run#fail:}"; exit 1 ;;
  crash) exit 1 ;;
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
    GITHUB_STEP_SUMMARY="$CASE/summary" RETRY_TRX_DIR="$CASE/trx" "${env[@]}" bash "$SCRIPT" "$@" 2>&1)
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
check "the first run writes its TRX where asked" test -f "$CASE/trx/unit.trx"

run flaky "fail:Ns.A.First;pass" -- e2e dotnet test tests/Hoss.E2eTests --no-build --filter "Category=E2E" \
  --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory out
check "a test that passes on the rerun exits 0" test "$CODE" -eq 0 -a "$CALLS" -eq 2
check "the rerun keeps the filter and adds only the failed test" \
  has '--filter (Category=E2E)&(FullyQualifiedName~Ns.A.First)' "$CASE/log"
check "the rerun drops coverage" bash -c "! sed -n 2p '$CASE/log' | grep -qE -- '--collect|--settings'"
check "the rerun keeps the other arguments" bash -c "sed -n 2p '$CASE/log' | grep -qF -- '--results-directory out'"
check "the rerun writes its own TRX" test -f "$CASE/trx/e2e-retry.trx"
check "a retried test is a warning" says '::warning title=Flaky test retried::Ns.A.First failed, then was rerun once (e2e)'
check "the summary lists it as passed on the rerun" has '| `Ns.A.First` | failed | passed |' "$CASE/summary"

run nofilter "fail:Ns.A.First,Ns.B.Second;pass" -- web dotnet test tests/Hoss.WebTests
check "without a filter the rerun filters on the failed tests alone" \
  has '--filter (FullyQualifiedName~Ns.A.First|FullyQualifiedName~Ns.B.Second)' "$CASE/log"

run equals "fail:Ns.A.First;pass" -- chaos dotnet test tests/Hoss.WebTests --filter=Category=Chaos --collect "XPlat Code Coverage"
check "--filter=X and --collect X forms are handled" \
  has '--filter (Category=Chaos)&(FullyQualifiedName~Ns.A.First)' "$CASE/log"
check "the separate --collect value is dropped too" bash -c "! sed -n 2p '$CASE/log' | grep -qF 'XPlat'"

run theory "fail:Ns.A.First,Ns.A.First;pass" -- ui dotnet test tests/Hoss.UiTests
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
check "a run with no TRX (build error, crash) is not retried" test "$CODE" -ne 0 -a "$CALLS" -eq 1
check "it says why" says 'lists no failed test: not retried'

run many "fail:N.A.a,N.A.b,N.A.c;pass" RETRY_MAX=2 -- web dotnet test tests/Hoss.WebTests
check "more failures than RETRY_MAX are a break, not retried" test "$CODE" -ne 0 -a "$CALLS" -eq 1
check "it says so" says 'more than 2'

run usage "pass" -- unit
check "no command is a usage error" test "$CODE" -eq 2 -a "$CALLS" -eq 0

echo "test-retry.test.sh: $pass passed, $fail failed"
[[ $fail -eq 0 ]]
