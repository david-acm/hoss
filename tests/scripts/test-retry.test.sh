#!/usr/bin/env bash
# Tests for test-retry.sh against a fake dotnet: each call follows the next entry of FAKE_RUNS (';'-separated):
#   pass | fail:<Ns.Class.Method>,... (prints those as failed, exit 1; a trailing ~ prints a theory's arguments) |
#   crash (a build error: exit 1, no failed test) |
#   hang:<Ns.Class.Method>,...:<running test> (what --blame-hang-timeout prints: the failed tests before the hang, then
#   the aborted run naming the test that was running; exit 1) |
#   abort:<Ns.Class.Method>,...:<running test> (a test host that crashed after those failures: the same, without the
#   inactivity message)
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
    for t in "${failed[@]}"; do echo "  Failed ${t//\~/(theme: \"wood\", n: 1)} [12 ms]"; echo "  Error Message:"; echo "   boom: ${t%\~}"; echo "   second line"; echo "  Stack Trace:"; echo "     at ${t%\~}() in Fake.cs:line 1"; done
    echo "Failed!  - Failed:     ${#failed[@]}, Passed:     2"
    exit 1 ;;
  crash) echo "error CS1002: ; expected"; exit 1 ;;
  hang:*|abort:*)
    rest=${run#*:}
    IFS=',' read -r -a failed <<< "${rest%%:*}"
    for t in "${failed[@]}"; do [[ -n $t ]] && echo "  Failed $t [12 ms]"; done
    echo "  Passed Ns.Other.Fine [1 ms]"
    echo "The active test run was aborted. Reason: Test host process crashed"
    [[ $run == hang:* ]] && echo "Data collector 'Blame' message: The specified inactivity time of 5 minutes has elapsed. Collecting hang dumps from testhost and its child processes."
    echo
    echo "Test Run Aborted."
    echo
    echo "The active Test Run was aborted because the host process exited unexpectedly. Please inspect the call stack above, if available, to get more information about where the exception originated from."
    echo "The test running when the crash occurred: "
    echo "${rest#*:}"
    echo
    echo "This test may, or may not be the source of the crash."
    exit 1 ;;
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
  # -u FLAKY_RECORDS: CI sets it for the whole job, and a fake retry must never become a real issue. -u QUARANTINE: CI
  # sets that for the job too; the cases below that need it pass their own.
  OUT=$(env -u FLAKY_RECORDS -u QUARANTINE PATH="$WORK/bin:$PATH" FAKE_RUNS="$runs" FAKE_LOG="$CASE/log" FAKE_COUNT="$CASE/count" \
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

# Quarantined tests (.github/scripts/quarantine.sh): the step leaves out those of its own project and says so.
Q=$'239\tHoss.E2eTests.MusicShould.Wait\n243\tHoss.WebTests.Chaos.DatabaseFaultsShould.Stall'
run quarantine "pass" "QUARANTINE=$Q" -- e2e dotnet test tests/Hoss.E2eTests --no-build --filter "Category=E2E"
check "a quarantined test is left out of its project's step" \
  has '--filter (Category=E2E)&FullyQualifiedName!~Hoss.E2eTests.MusicShould.Wait' "$CASE/log"
check "another project's quarantined test is not named" bash -c "! grep -qF 'DatabaseFaultsShould' '$CASE/log'"
check "the summary says which test is quarantined, and its issue" has '`Hoss.E2eTests.MusicShould.Wait`' "$CASE/summary"
check "the step says it too" says '::notice title=Quarantined tests::e2e leaves out Hoss.E2eTests.MusicShould.Wait (#239)'

run quarantine-nofilter "pass" "QUARANTINE=$Q" -- web dotnet test tests/Hoss.WebTests --no-build
check "without a filter the step filters out the quarantined tests alone" \
  has '--filter FullyQualifiedName!~Hoss.WebTests.Chaos.DatabaseFaultsShould.Stall' "$CASE/log"

run quarantine-retry "fail:Ns.A.First;pass" "QUARANTINE=$Q" -- e2e dotnet test tests/Hoss.E2eTests --filter=Category=E2E
check "the rerun keeps the quarantine out too" \
  has '--filter ((Category=E2E)&FullyQualifiedName!~Hoss.E2eTests.MusicShould.Wait)&(FullyQualifiedName~Ns.A.First)' "$CASE/log"

run quarantine-none "pass" "QUARANTINE=$Q" -- unit dotnet test tests/Hoss.Tests --no-build
check "a step with no quarantined test of its own is unchanged" bash -c "! grep -qF -- '--filter' '$CASE/log' && [ ! -s '$CASE/summary' ]"

run crash "crash" -- web dotnet test tests/Hoss.WebTests
check "a run that names no failed test (build error, crash) is not retried" test "$CODE" -ne 0 -a "$CALLS" -eq 1
check "it says why" says 'names no failed test: not retried'

# A hang caught by --blame-hang-timeout aborts the run. The tests that failed before it must not be retried: a passing
# rerun would turn the hang into a green step with a warning. A hang fails the step, with the hang dump as evidence.
run hang "hang:Ns.A.First:Ns.Z.Stuck;pass" -- chaos dotnet test tests/Hoss.WebTests --filter "Category=Chaos" \
  --blame-hang-timeout 5m --blame-hang-dump-type mini --results-directory coverage
check "a hang is not retried, even with failed tests before it" test "$CODE" -ne 0 -a "$CALLS" -eq 1
check "a hang is an error naming the test that was running and the limit" \
  says '::error title=Test hang::chaos: no test finished for 5 minutes; the test running: Ns.Z.Stuck'
check "it points at the hang dump" says '_hangdump.dmp'
check "the summary names the hang" has '### Test hang: chaos' "$CASE/summary"
check "the hung run's earlier failure is not listed as retried" bash -c "! grep -qF 'Retried tests' '$CASE/summary'"

run hangonly "hang::Ns.Z.Stuck" -- e2e dotnet test tests/Hoss.E2eTests --blame-hang-timeout 5m
check "a hang with no failed test before it fails the step, not retried" test "$CODE" -ne 0 -a "$CALLS" -eq 1
check "it is still reported as a hang" says '::error title=Test hang::e2e: no test finished for 5 minutes'

run abort "abort:Ns.A.First:Ns.Z.Boom;pass" -- web dotnet test tests/Hoss.WebTests
check "a crashed test host is not retried, even with failed tests before it" test "$CODE" -ne 0 -a "$CALLS" -eq 1
check "a crash is an error naming the test that was running" \
  says '::error title=Test host crashed::web: the test host crashed; the test running: Ns.Z.Boom'

run rerunhang "fail:Ns.A.First;hang::Ns.A.First" -- e2e dotnet test tests/Hoss.E2eTests --blame-hang-timeout 5m
check "a rerun that hangs fails the step" test "$CODE" -ne 0 -a "$CALLS" -eq 2
check "the rerun's hang is reported too" says '::error title=Test hang::e2e (rerun): no test finished for 5 minutes'

run blame "fail:Ns.A.First;pass" -- e2e dotnet test tests/Hoss.E2eTests --filter "Category=E2E" \
  --blame-hang-timeout 5m --blame-hang-dump-type mini --results-directory r
check "the rerun keeps the hang timeout and dump type" \
  bash -c "sed -n 2p '$CASE/log' | grep -qF -- '--blame-hang-timeout 5m --blame-hang-dump-type mini'"

run many "fail:N.A.a,N.A.b,N.A.c;pass" RETRY_MAX=2 -- web dotnet test tests/Hoss.WebTests
check "more failures than RETRY_MAX are a break, not retried" test "$CODE" -ne 0 -a "$CALLS" -eq 1
check "it says so" says 'more than 2'

# ── Records for the flaky-test issues (#222) ────────────────────────────────────────────────────────────────────────
# With FLAKY_RECORDS set (CI's test jobs), every retried test leaves one record there: the test, the step, the rerun's
# verdict and the first run's failure message. ci.yml's "Flaky test issues" job files them (.github/scripts/ci-issues.sh).
record_of() { grep -lF "test: $1" "$CASE/records"/* 2>/dev/null | head -1; }

run recflaky "fail:Ns.A.First;pass" FLAKY_RECORDS="$WORK/recflaky/records" -- e2e dotnet test tests/Hoss.E2eTests
check "a retried test that passes leaves one record" test "$(find "$CASE/records" -type f | wc -l)" -eq 1
REC=$(record_of Ns.A.First)
check "the record names the test, the step and the rerun's verdict" \
  bash -c "grep -qx 'test: Ns.A.First' '$REC' && grep -qx 'step: e2e' '$REC' && grep -qx 'rerun: passed' '$REC'"
check "the record holds the first run's failure message" bash -c "grep -qF 'boom: Ns.A.First' '$REC' && grep -qF 'second line' '$REC'"
check "the record leaves out the stack trace" bash -c "! grep -qF 'Stack Trace' '$REC'"

run recbroken "fail:Ns.A.First,Ns.B.Second;fail:Ns.B.Second" FLAKY_RECORDS="$WORK/recbroken/records" -- web dotnet test tests/Hoss.WebTests
check "every retried test leaves a record" test "$(find "$CASE/records" -type f | wc -l)" -eq 2
check "a test that failed its rerun too is recorded as failed" grep -qx 'rerun: failed' "$(record_of Ns.B.Second)"
check "each record holds its own test's message" bash -c "grep -qF 'boom: Ns.B.Second' '$(record_of Ns.B.Second)' && ! grep -qF 'boom: Ns.A.First' '$(record_of Ns.B.Second)'"
check "the flaky one is recorded as passed" grep -qx 'rerun: passed' "$(record_of Ns.A.First)"

run recnone "fail:Ns.A.First;pass" -- e2e dotnet test tests/Hoss.E2eTests
check "without FLAKY_RECORDS nothing is recorded (a local run)" test ! -e "$CASE/records"

run rechang "hang:Ns.A.First:Ns.Z.Stuck;pass" FLAKY_RECORDS="$WORK/rechang/records" -- chaos dotnet test tests/Hoss.WebTests
check "a hang retries nothing, so it records nothing" bash -c "[ -z \"\$(ls -A '$CASE/records' 2>/dev/null)\" ]"

run usage "pass" -- unit
check "no command is a usage error" test "$CODE" -eq 2 -a "$CALLS" -eq 0

# ── The workflows' wiring ───────────────────────────────────────────────────────────────────────────────────────────
# Every `dotnet test` step in CI (and the deploy's live browser smoke) bounds a hang twice: --blame-hang-timeout ends the
# run with a hang dump when no test finishes for 5 minutes, and the step's own timeout-minutes stops anything else that
# hangs (docs/ci-timeouts.md). A new test step without them is the 20-minute hang this guards against.
wiring() {
  python3 - "$ROOT/.github/workflows/$1" <<'PY'
import re, sys
lines = open(sys.argv[1]).read().split('\n')
steps, cur = [], None
for line in lines:
    m = re.match(r'^(\s*)- (name|uses|run):', line)
    if m:
        cur = {'indent': len(m.group(1)), 'text': []}
        steps.append(cur)
    elif cur is not None and line.strip() and (len(line) - len(line.lstrip())) <= cur['indent']:
        cur = None
    if cur is not None: cur['text'].append(line)
ok, seen = True, 0
for st in steps:
    body = '\n'.join(st['text'])
    if 'dotnet test' not in body: continue
    seen += 1
    name = re.search(r'name: (.*)', body)
    name = name.group(1) if name else body.split('\n')[0]
    if not re.search(r'^\s*timeout-minutes: \d+', body, re.M): ok = False; print(f'{name}: no step timeout-minutes')
    if '--blame-hang-timeout 5m' not in body or '--blame-hang-dump-type mini' not in body:
        ok = False; print(f'{name}: no --blame-hang-timeout 5m --blame-hang-dump-type mini')
if seen == 0: ok = False; print('no dotnet test step found')
sys.exit(0 if ok else 1)
PY
}
CODE=0; CALLS=0; OUT=$(wiring ci.yml 2>&1) || CODE=1
check "every dotnet test step in ci.yml has a step timeout and the hang timeout" test "$CODE" -eq 0
CODE=0; OUT=$(wiring deploy-azure.yml 2>&1) || CODE=1
check "the live browser smoke test has them too" test "$CODE" -eq 0

echo "test-retry.test.sh: $pass passed, $fail failed"
[[ $fail -eq 0 ]]
