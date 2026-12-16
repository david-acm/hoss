#!/usr/bin/env bash
# What runs before a push (CLAUDE.md), in one command: build Hoss.sln (Release, once), Hoss.Tests and Hoss.UiTests with
# coverage, the JS unit tests (tests/Hoss.JsTests, node --test, with V8 coverage), the codegen drift check, shellcheck on the shell scripts changed since the base, and the coverage gate on
# those two suites (as `FAST=1 tests/scripts/coverage.sh`: no WebTests, no Docker). Stops at the first failure.
# The slow tiers run only for the classes named with --slow (each a WebTests or E2E class, run with its own filter);
# the full WebTests and E2E suites are left to CI.
#
# Usage: bash tests/scripts/prepush.sh [--base <ref>] [--slow <TestClass>]...
#   --base   what "changed" means for shellcheck and the coverage gate (default origin/main; fetch it first)
#   --slow   a test class in tests/Hoss.WebTests or tests/Hoss.E2eTests, e.g. --slow PlayCardShould --slow SmokeShould
#            (E2E needs Docker and a browser: PLAYWRIGHT_CHROMIUM_EXECUTABLE_PATH=/usr/bin/microsoft-edge)
# Env:   FAIL_UNDER (the gate's threshold), EXPECT_ASSEMBLIES (default Hoss,Hoss.Ui)
# Tested by tests/scripts/prepush.test.sh (fake dotnet).
set -euo pipefail
cd "$(dirname "$0")/../.."

usage() { echo "usage: bash tests/scripts/prepush.sh [--base <ref>] [--slow <TestClass>]..." >&2; exit 2; }

BASE=origin/main
slow=()   # "<project> <class>" pairs
while [ "$#" -gt 0 ]; do
  case "$1" in
    --base) [ "$#" -ge 2 ] || usage; BASE="$2"; shift 2 ;;
    --slow)
      [ "$#" -ge 2 ] || usage
      project=""
      for candidate in Hoss.WebTests Hoss.E2eTests; do
        if grep -rqE --include='*.cs' --exclude-dir=bin --exclude-dir=obj "class $2([^A-Za-z0-9_]|$)" "tests/$candidate"; then
          project="$candidate"; break
        fi
      done
      [ -n "$project" ] || { echo "prepush: no test class '$2' in tests/Hoss.WebTests or tests/Hoss.E2eTests" >&2; exit 2; }
      slow+=("$project $2"); shift 2 ;;
    *) usage ;;
  esac
done

git rev-parse --verify -q "$BASE^{commit}" > /dev/null ||
  { echo "prepush: base '$BASE' is not a commit here (git fetch origin main, or pass --base <ref>)" >&2; exit 2; }

step() { echo; echo "== prepush: $1"; }
fail() { echo; echo "prepush: FAILED: $1" >&2; exit 1; }

COV="$(mktemp -d)"
trap 'rm -rf "$COV"' EXIT

step build
dotnet build Hoss.sln -c Release --nologo -v q || fail build

for project in Hoss.Tests Hoss.UiTests; do
  step "$project"
  # The bots' strength matches (Category=BotStrength) run nightly, not per push (bot-strength-nightly.yml).
  dotnet test "tests/$project" --no-build -c Release --nologo --filter "Category!=BotStrength" \
    --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory "$COV" || fail "$project"
done

# The wwwroot scripts' own tests: plain Node, under a second. Their coverage goes to the gate's JS report.
step "JS unit tests (tests/Hoss.JsTests)"
mkdir -p "$COV/js"
NODE_V8_COVERAGE="$COV/js" node --test tests/Hoss.JsTests/*.test.mjs || fail "JS unit tests"

# Always (it takes seconds): a changed endpoint needs its generated code committed, and CI fails on any drift.
step "codegen (write + drift check)"
ConnectionStrings__Hoss="Server=localhost;Database=unused;TrustServerCertificate=true" \
  dotnet run --project src/Hoss.Web --no-build -c Release --no-launch-profile -- codegen write || fail codegen
drift="$(git status --porcelain -- src/Hoss.Web/Internal/Generated)"
if [ -n "$drift" ]; then
  echo "$drift"
  fail "codegen: src/Hoss.Web/Internal/Generated differs from the commit; review and commit it"
fi

# Shell scripts added or changed since the base, committed or not (deleted ones excluded).
step "shellcheck (scripts changed since $BASE)"
scripts=()
while IFS= read -r file; do
  [ -f "$file" ] || continue
  if [[ "$file" == *.sh ]] || head -n 1 "$file" | grep -qE '^#!.*\b(ba)?sh\b'; then scripts+=("$file"); fi
done < <({ git diff --name-only --diff-filter=d "$BASE"...HEAD; git diff --name-only --diff-filter=d HEAD
           git ls-files --others --exclude-standard; } | sort -u)
if [ "${#scripts[@]}" -eq 0 ]; then
  echo "no shell script changed"
else
  printf '%s\n' "${scripts[@]}"
  shellcheck "${scripts[@]}" || fail "shellcheck"
fi

step "coverage gate (changed lines since $BASE, without WebTests)"
EXPECT_ASSEMBLIES="${EXPECT_ASSEMBLIES:-Hoss,Hoss.Ui}" JS_COVERAGE="$COV/js" bash tests/scripts/coverage-gate.sh "$COV" "$BASE" ||
  fail "coverage gate (WebTests did not run here: a line only they cover reads as uncovered; CI runs them)"

for entry in ${slow[@]+"${slow[@]}"}; do
  project="${entry% *}" class="${entry#* }"
  step "$class ($project)"
  dotnet test "tests/$project" --no-build -c Release --filter "FullyQualifiedName~.$class." || fail "$class"
done

echo
echo "prepush: all passed (the full WebTests and E2E suites are left to CI)"
