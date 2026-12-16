#!/usr/bin/env bash
# Tests for tests/scripts/prepush.sh (the one pre-push command) against the fake dotnet (tests/scripts/fakes) in a
# throwaway git repo shaped like this one, with a stub coverage gate and a fake node (it logs its call). Real git
# and real shellcheck. No .NET, no Docker.
# Run: bash tests/scripts/prepush.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
SCRIPT="$HERE/prepush.sh"
PASS=0; FAILED=0
# A shell script shellcheck flags (unquoted $1, SC2086) and a clean one; the $1 stays literal on purpose.
# shellcheck disable=SC2016
BAD_SCRIPT='#!/usr/bin/env bash\necho $1\n'
# shellcheck disable=SC2016
GOOD_SCRIPT='#!/usr/bin/env bash\necho "$1"\n'

# A repo with the script, a committed generated file, a clean shell script, one test class per slow project, and a
# stub coverage gate that logs its arguments and environment. `main` is the base; the work happens on `feature`.
setup() {
  WORK="$(mktemp -d)"; REPO="$WORK/repo"
  export FAKE_LOG="$WORK/calls.log"; : > "$FAKE_LOG"
  unset FAKE_DOTNET_FAIL FAKE_CODEGEN_DRIFT FAKE_NODE_EXIT
  mkdir -p "$REPO/tests/scripts" "$REPO/src/Hoss.Web/Internal/Generated" "$REPO/tests/Hoss.WebTests/Slices" \
    "$REPO/tests/Hoss.E2eTests" "$REPO/tests/Hoss.JsTests" "$REPO/infra/scripts" "$WORK/bin"
  cat > "$WORK/bin/node" <<'SH'
#!/usr/bin/env bash
echo "node $* NODE_V8_COVERAGE=${NODE_V8_COVERAGE:-}" >> "$FAKE_LOG"
exit "${FAKE_NODE_EXIT:-0}"
SH
  chmod +x "$WORK/bin/node"
  touch "$REPO/tests/Hoss.JsTests/music.test.mjs"
  cp "$SCRIPT" "$REPO/tests/scripts/prepush.sh"
  cat > "$REPO/tests/scripts/coverage-gate.sh" <<'SH'
#!/usr/bin/env bash
echo "gate $* EXPECT_ASSEMBLIES=${EXPECT_ASSEMBLIES:-} FAIL_UNDER=${FAIL_UNDER:-} JS_COVERAGE=${JS_COVERAGE:-}" >> "$FAKE_LOG"
exit "${FAKE_GATE_EXIT:-0}"
SH
  echo "// generated" > "$REPO/src/Hoss.Web/Internal/Generated/Handler.cs"
  printf '#!/usr/bin/env bash\necho ok\n' > "$REPO/infra/scripts/clean.sh"
  printf 'namespace Hoss.WebTests.Slices;\npublic class PlayCardShould { }\n' > "$REPO/tests/Hoss.WebTests/Slices/PlayCardShould.cs"
  printf 'namespace Hoss.E2eTests;\npublic sealed class SmokeShould(HossAppFixture app) { }\n' > "$REPO/tests/Hoss.E2eTests/SmokeShould.cs"
  touch "$REPO/Hoss.sln"
  git -C "$REPO" init -q -b main
  git -C "$REPO" add . && git -C "$REPO" -c user.name=t -c user.email=t@t commit -qm base
  git -C "$REPO" update-ref refs/remotes/origin/main main   # the default base, as after a fetch
  git -C "$REPO" checkout -qb feature
}

run() { (cd "$REPO" && PATH="$WORK/bin:$HERE/fakes:$PATH" bash tests/scripts/prepush.sh "$@") > "$WORK/out.txt" 2>&1; echo $? > "$WORK/exit"; }
exit_is() { [ "$(cat "$WORK/exit")" = "$1" ]; }
says() { grep -q -- "$1" "$WORK/out.txt"; }
called() { grep -q -- "$1" "$FAKE_LOG"; }
# The line number of the first call matching $1 (for order checks).
at() { grep -n -- "$1" "$FAKE_LOG" | head -n 1 | cut -d: -f1; }

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/out.txt" "$FAKE_LOG"; fi
  rm -rf "$WORK"
}

t_runs_the_fast_tier_in_order() {
  setup; run
  exit_is 0 && says 'prepush: all passed' &&
  [ "$(at 'build Hoss.sln')" -lt "$(at 'test tests/Hoss.Tests')" ] &&
  [ "$(at 'test tests/Hoss.Tests')" -lt "$(at 'test tests/Hoss.UiTests')" ] &&
  [ "$(at 'test tests/Hoss.UiTests')" -lt "$(at '^node --test')" ] &&
  [ "$(at '^node --test')" -lt "$(at 'codegen write')" ] &&
  [ "$(at 'codegen write')" -lt "$(at '^gate ')" ]
}

t_builds_once_and_tests_that_build() {
  setup; run
  [ "$(grep -c '^dotnet build' "$FAKE_LOG")" = 1 ] && called 'build Hoss.sln -c Release' &&
  called 'test tests/Hoss.Tests --no-build -c Release' && called 'test tests/Hoss.UiTests --no-build -c Release' &&
  called 'run --project src/Hoss.Web --no-build -c Release --no-launch-profile -- codegen write'
}

t_never_runs_the_slow_suites_by_default() {
  setup; run
  exit_is 0 && ! called 'Hoss.WebTests' && ! called 'Hoss.E2eTests'
}

t_collects_coverage_and_gates_it_without_webtests() {
  # FAST=1's gate: only Hoss and Hoss.Ui are expected (no suite here loads Hoss.Web), against origin/main by default.
  setup; run
  called 'test tests/Hoss.Tests .*--collect:XPlat Code Coverage --settings coverage.runsettings' &&
  called '^gate .* origin/main EXPECT_ASSEMBLIES=Hoss,Hoss.Ui'
}

t_runs_the_js_unit_tests_with_coverage_for_the_gate() {
  # tests/Hoss.JsTests under plain node --test; their V8 coverage is the gate's JS_COVERAGE.
  setup; run
  exit_is 0 && called '^node --test tests/Hoss.JsTests/music.test.mjs NODE_V8_COVERAGE=/' &&
  dir="$(grep '^node --test' "$FAKE_LOG" | sed 's/.*NODE_V8_COVERAGE=//')" &&
  called "^gate .* JS_COVERAGE=$dir\$"
}

t_failing_js_unit_tests_fail() {
  setup; FAKE_NODE_EXIT=1 run
  exit_is 1 && says 'prepush: FAILED: JS unit tests' && ! called 'codegen write' && ! called '^gate '
}

t_base_and_fail_under_pass_through() {
  setup; FAIL_UNDER=80 run --base main
  exit_is 0 && called '^gate .* main EXPECT_ASSEMBLIES=Hoss,Hoss.Ui FAIL_UNDER=80 '
}

t_a_failing_build_stops_everything() {
  setup; FAKE_DOTNET_FAIL='build Hoss.sln' run
  exit_is 1 && says 'prepush: FAILED: build' && ! called 'test tests/' && ! called '^gate '
}

t_a_failing_test_project_fails() {
  setup; FAKE_DOTNET_FAIL='tests/Hoss.UiTests' run
  exit_is 1 && says 'prepush: FAILED: Hoss.UiTests' && ! called '^gate '
}

t_codegen_drift_fails() {
  setup; FAKE_CODEGEN_DRIFT=1 run
  exit_is 1 && says 'prepush: FAILED: codegen' && says 'Handler.cs'
}

t_a_failing_coverage_gate_fails() {
  setup; FAKE_GATE_EXIT=1 run
  exit_is 1 && says 'prepush: FAILED: coverage gate'
}

t_shellcheck_runs_on_changed_scripts() {
  # A committed change and an uncommitted one are both checked; an unchanged script is not.
  setup
  printf '%b' "$BAD_SCRIPT" > "$REPO/infra/scripts/new.sh"
  git -C "$REPO" add . && git -C "$REPO" -c user.name=t -c user.email=t@t commit -qm new
  run
  exit_is 1 && says 'prepush: FAILED: shellcheck' && says 'new.sh' && ! says 'clean.sh'
}

t_shellcheck_sees_uncommitted_scripts() {
  setup; printf '%b' "$BAD_SCRIPT" > "$REPO/infra/scripts/wip.sh"
  run
  exit_is 1 && says 'wip.sh'
}

t_shellcheck_passes_clean_changed_scripts() {
  setup; printf '%b' "$GOOD_SCRIPT" > "$REPO/infra/scripts/new.sh"
  git -C "$REPO" add . && git -C "$REPO" -c user.name=t -c user.email=t@t commit -qm new
  run
  exit_is 0 && says 'new.sh'
}

t_a_deleted_script_is_not_shellchecked() {
  setup; git -C "$REPO" rm -q infra/scripts/clean.sh && git -C "$REPO" -c user.name=t -c user.email=t@t commit -qm rm
  run
  exit_is 0
}

t_slow_runs_a_webtests_class() {
  setup; run --slow PlayCardShould
  exit_is 0 && called 'test tests/Hoss.WebTests --no-build -c Release --filter FullyQualifiedName~.PlayCardShould.'
}

t_slow_runs_an_e2e_class() {
  setup; run --slow SmokeShould
  exit_is 0 && called 'test tests/Hoss.E2eTests --no-build -c Release --filter FullyQualifiedName~.SmokeShould.'
}

t_slow_takes_several_classes() {
  setup; run --slow PlayCardShould --slow SmokeShould
  exit_is 0 && called 'Hoss.WebTests .*PlayCardShould' && called 'Hoss.E2eTests .*SmokeShould'
}

t_slow_runs_after_the_fast_tier() {
  setup; run --slow PlayCardShould
  [ "$(at '^gate ')" -lt "$(at 'Hoss.WebTests')" ]
}

t_slow_with_an_unknown_class_fails_before_building() {
  setup; run --slow NoSuchShould
  exit_is 2 && says 'NoSuchShould' && ! called 'build'
}

t_a_failing_slow_class_fails() {
  setup; FAKE_DOTNET_FAIL='Hoss.WebTests' run --slow PlayCardShould
  exit_is 1 && says 'prepush: FAILED: PlayCardShould'
}

t_an_unknown_base_fails_before_building() {
  # Without it, "changed since the base" would quietly be nothing.
  setup; run --base origin/nope
  exit_is 2 && says 'origin/nope' && ! called 'build'
}

t_unknown_option_is_a_usage_error() {
  setup; run --fast
  exit_is 2 && says 'usage' && ! called 'build'
}

check "runs build, unit, bUnit, JS, codegen, then the coverage gate" t_runs_the_fast_tier_in_order
check "builds once in Release and tests that build" t_builds_once_and_tests_that_build
check "never runs WebTests or E2E by default" t_never_runs_the_slow_suites_by_default
check "collects coverage and gates it without WebTests (FAST=1)" t_collects_coverage_and_gates_it_without_webtests
check "runs the JS unit tests and gives the gate their coverage" t_runs_the_js_unit_tests_with_coverage_for_the_gate
check "failing JS unit tests fail before codegen and the gate" t_failing_js_unit_tests_fail
check "--base and FAIL_UNDER pass through to the gate" t_base_and_fail_under_pass_through
check "a failing build stops everything" t_a_failing_build_stops_everything
check "a failing test project fails" t_a_failing_test_project_fails
check "codegen drift fails and names the file" t_codegen_drift_fails
check "a failing coverage gate fails" t_a_failing_coverage_gate_fails
check "shellcheck runs on scripts changed since the base" t_shellcheck_runs_on_changed_scripts
check "shellcheck sees uncommitted scripts" t_shellcheck_sees_uncommitted_scripts
check "clean changed scripts pass shellcheck" t_shellcheck_passes_clean_changed_scripts
check "a deleted script is not shellchecked" t_a_deleted_script_is_not_shellchecked
check "--slow runs a WebTests class" t_slow_runs_a_webtests_class
check "--slow runs an E2E class" t_slow_runs_an_e2e_class
check "--slow takes several classes" t_slow_takes_several_classes
check "--slow runs after the fast tier" t_slow_runs_after_the_fast_tier
check "--slow with an unknown class fails before building" t_slow_with_an_unknown_class_fails_before_building
check "a failing --slow class fails" t_a_failing_slow_class_fails
check "an unknown base fails before building" t_an_unknown_base_fails_before_building
check "an unknown option is a usage error" t_unknown_option_is_a_usage_error

echo "prepush.test.sh: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
