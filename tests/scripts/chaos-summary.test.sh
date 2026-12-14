#!/usr/bin/env bash
# Tests for .github/scripts/chaos-summary.sh (the Chaos nightly's summary job): it tables the seeds run, passed and
# failed from the shards' seed-<n>.txt files, and fails the run when a seed failed or a planned seed left no outcome.
# The first nightly (run 49368447526) failed all 200 seeds and still reported success. No GitHub, no dotnet.
# Run: bash tests/scripts/chaos-summary.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SCRIPT="$ROOT/.github/scripts/chaos-summary.sh"
PASS=0; FAILED=0

# seed <shard> <n> PASS|FAIL [invariant]: one seed's outcome file, as ExploreShould writes it.
seed() {
  mkdir -p "$WORK/shards/chaos-shard-$1-7"
  if [ "$3" = PASS ]; then
    printf 'PASS 0123456789ABCDEF v120, 3 hand(s) scored, won: no, 4 checks, 9.1s\nschedule: seed %s\n' "$2" > "$WORK/shards/chaos-shard-$1-7/seed-$2.txt"
  else
    printf 'FAIL seed %s after 15.0s, 0 checks\ninvariant: %s\nschedule: seed %s\n' "$2" "${4:-XunitException: boom}" "$2" > "$WORK/shards/chaos-shard-$1-7/seed-$2.txt"
  fi
}

begin() { WORK="$(mktemp -d)"; mkdir -p "$WORK/shards"; }
run() { GITHUB_STEP_SUMMARY="$WORK/summary.md" bash "$SCRIPT" "$WORK/shards" "$1" > "$WORK/log" 2>&1; echo $? > "$WORK/exit"; }
exit_is() { [ "$(cat "$WORK/exit")" = "$1" ]; }
summary_has() { grep -qF -- "$1" "$WORK/summary.md"; }
says() { grep -qF -- "$1" "$WORK/log"; }

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/log" "$WORK/summary.md" 2>/dev/null; fi
  rm -rf "$WORK"
}

t_every_seed_passed_passes() {
  begin; seed 1 10001 PASS; seed 1 10002 PASS; seed 2 10003 PASS
  run 3
  exit_is 0 && summary_has '| 3 | 3 | 0 |'
}

t_a_failed_seed_fails_the_run_and_is_tabled() {
  begin; seed 1 10001 PASS; seed 2 10002 FAIL 'InvalidOperationException: No stuck table'
  run 2
  exit_is 1 && summary_has '| 2 | 1 | 1 |' && summary_has '| 10002 | InvalidOperationException: No stuck table |' \
    && summary_has 'CHAOS_SEED=10002 dotnet test' && says '::error::'
}

t_a_pipe_in_the_invariant_does_not_break_the_table() {
  begin; seed 1 10001 FAIL 'a | b'
  run 1
  exit_is 1 && summary_has '| 10001 | a / b |'
}

t_a_missing_seed_fails_the_run() {
  # A shard that crashed or never built leaves no outcome for its seeds: no evidence is not a pass.
  begin; seed 1 10001 PASS
  run 3
  exit_is 1 && summary_has '| 1 | 1 | 0 |' && says '2 of 3 planned seeds left no outcome'
}

t_no_shard_results_fails_the_run() {
  begin
  run 200
  exit_is 1 && says '200 of 200 planned seeds left no outcome'
}

t_a_bad_planned_count_is_refused() {
  begin; seed 1 10001 PASS
  run abc
  exit_is 1 && says 'not a number'
}

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "chaos-summary: $PASS passed, $FAILED failed"
[ "$FAILED" -eq 0 ]
