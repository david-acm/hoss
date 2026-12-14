#!/usr/bin/env bash
# Tests for infra/scripts/leave-free-tier.sh against the fake az (tests/scripts/fakes). No Azure.
# Run: bash tests/scripts/leave-free-tier.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
SCRIPT="$HERE/../../infra/scripts/leave-free-tier.sh"
PASS=0; FAILED=0

setup() {
  WORK="$(mktemp -d)"
  export FAKE_LOG="$WORK/calls.log" FAKE_STATE="$WORK/state"
  unset FAKE_GROUP_EXISTS FAKE_SQL_SERVER FAKE_FREE_LIMIT_STICKS
  : > "$FAKE_LOG"; mkdir -p "$FAKE_STATE"
}
# The prod database as it is today: the free offer, on the group's one SQL server.
free_database() {
  export FAKE_GROUP_EXISTS=true FAKE_SQL_SERVER=sql-hoss-prod-abc123
  printf true > "$FAKE_STATE/use_free_limit"
}
run() { PATH="$HERE/fakes:$PATH" bash "$SCRIPT" "$@" > "$WORK/out.txt" 2>&1; echo $? > "$WORK/exit"; }
calls() { grep -c -- "$1" "$FAKE_LOG"; }

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/out.txt"; fi
}

t_a_free_database_leaves_the_offer_before_the_tier_changes() {
  setup; free_database; run rg-hoss-prod Basic
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'sql db update -g rg-hoss-prod -s sql-hoss-prod-abc123 -n sqldb-hoss --use-free-limit false')" = 1 ] &&
  [ "$(cat "$FAKE_STATE/use_free_limit")" = false ] &&
  grep -q 'left the free offer' "$WORK/out.txt"
}

t_staying_on_the_free_offer_touches_nothing() {
  setup; free_database; run rg-hoss-dev FreeServerless
  [ "$(cat "$WORK/exit")" = 0 ] && [ ! -s "$FAKE_LOG" ]
}

t_a_database_already_off_the_offer_is_left_alone() {
  setup; free_database; printf false > "$FAKE_STATE/use_free_limit"; run rg-hoss-prod Basic
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(calls 'sql db update')" = 0 ]
}

t_a_first_deploy_has_nothing_to_change() {
  setup; export FAKE_GROUP_EXISTS=false; run rg-hoss-prod Basic
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(calls 'sql db')" = 0 ]
}

t_a_group_without_a_database_yet_has_nothing_to_change() {
  setup; export FAKE_GROUP_EXISTS=true FAKE_SQL_SERVER=sql-hoss-prod-abc123; run rg-hoss-prod Basic
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(calls 'sql db update')" = 0 ]
}

t_an_update_that_does_not_take_stops_the_deploy() {
  setup; free_database; export FAKE_FREE_LIMIT_STICKS=1; run rg-hoss-prod Basic
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q 'still on the free offer' "$WORK/out.txt"
}

t_missing_arguments_stop_before_any_call() {
  setup; run rg-hoss-prod
  [ "$(cat "$WORK/exit")" != 0 ] && [ ! -s "$FAKE_LOG" ] && grep -q 'usage:' "$WORK/out.txt"
}

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "leave-free-tier: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
