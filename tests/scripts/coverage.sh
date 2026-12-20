#!/usr/bin/env bash
# Reproduces CI's coverage gate in one command: build, collect coverage from the test suites, then run
# tests/scripts/coverage-gate.sh against a base ref. If this passes and CI's gate fails, the setup has a bug.
#
# Usage: bash tests/scripts/coverage.sh [base-ref]   (default origin/main)
# Env:   FAST=1 skips Hoss.WebTests (no Docker; the gate may then flag lines only WebTests cover),
#        FAIL_UNDER overrides the threshold. Reports: coverage-report/ (summary.md, diff.md, diff.html; js-diff.md for
#        the JS, here from the JS unit tests only: CI adds the E2E shards').
set -euo pipefail
cd "$(dirname "$0")/../.."

BASE="${1:-origin/main}"
COV="$(mktemp -d)"
trap 'rm -rf "$COV"' EXIT

dotnet build Hoss.sln -c Release --nologo -v q
for project in Hoss.Tests Hoss.UiTests Hoss.WebTests; do
  if [ "$project" = Hoss.WebTests ] && [ "${FAST:-}" = 1 ]; then
    echo "coverage: FAST=1, skipping Hoss.WebTests (Hoss.Web is then measured by no suite)"
    export EXPECT_ASSEMBLIES="${EXPECT_ASSEMBLIES:-Hoss,Hoss.Ui}"; continue
  fi
  dotnet test "tests/$project" --no-build -c Release --nologo --filter "Category!=ChaosExplore&Category!=BotStrength" \
    --collect:"XPlat Code Coverage" --settings coverage.runsettings --results-directory "$COV"
done

# The wwwroot scripts' unit tests (tests/Hoss.JsTests), their V8 coverage for the gate's JS report (report only).
mkdir -p "$COV/js"
NODE_V8_COVERAGE="$COV/js" node --test tests/Hoss.JsTests/*.test.mjs

JS_COVERAGE="$COV/js" bash tests/scripts/coverage-gate.sh "$COV" "$BASE"
