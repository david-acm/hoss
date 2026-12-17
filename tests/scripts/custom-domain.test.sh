#!/usr/bin/env bash
# Tests for infra/scripts/custom-domain.sh against the fake az (tests/scripts/fakes). No Azure.
# Run: bash tests/scripts/custom-domain.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
SCRIPT="$HERE/../../infra/scripts/custom-domain.sh"
PASS=0; FAILED=0
CERT=/subscriptions/s/resourceGroups/rg-hoss-prod/providers/Microsoft.App/managedEnvironments/cae-hoss-prod/managedCertificates/mc-playhoss-app

setup() {
  WORK="$(mktemp -d)"
  export FAKE_LOG="$WORK/calls.log" FAKE_STATE="$WORK/state"
  unset FAKE_BIND_FAILS
  : > "$FAKE_LOG"; mkdir -p "$FAKE_STATE"
}
# The prod app with playhoss.app added but no certificate yet (what the Bicep does on the first deploy).
added_not_bound() { printf 'playhoss.app\tDisabled\n' > "$FAKE_STATE/custom_domains"; }
# The certificate issued and bound.
bound() {
  printf 'playhoss.app\tSniEnabled\n' > "$FAKE_STATE/custom_domains"
  printf 'playhoss.app\t%s\n' "$CERT" > "$FAKE_STATE/managed_certs"
}
run() { PATH="$HERE/fakes:$PATH" bash "$SCRIPT" "$@" > "$WORK/out.txt" 2>&1; echo $? > "$WORK/exit"; }
calls() { grep -c -- "$1" "$FAKE_LOG"; }

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/out.txt"; fi
}

t_certificate_prints_the_issued_certificate_for_the_bicep() {
  setup; bound; run certificate rg-hoss-prod cae-hoss-prod playhoss.app
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(cat "$WORK/out.txt")" = "$CERT" ]
}

t_certificate_prints_nothing_before_one_is_issued() {
  setup; added_not_bound; run certificate rg-hoss-prod cae-hoss-prod playhoss.app
  [ "$(cat "$WORK/exit")" = 0 ] && [ ! -s "$WORK/out.txt" ]
}

t_certificate_prints_nothing_for_an_environment_that_does_not_exist_yet() {
  setup; export FAKE_NO_ENV=1; run certificate rg-hoss-prod cae-hoss-prod playhoss.app
  unset FAKE_NO_ENV
  [ "$(cat "$WORK/exit")" = 0 ] && [ ! -s "$WORK/out.txt" ]
}

t_bind_issues_a_managed_certificate_and_binds_it() {
  setup; added_not_bound; run bind rg-hoss-prod ca-hoss-web-prod cae-hoss-prod playhoss.app
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'containerapp hostname bind -g rg-hoss-prod -n ca-hoss-web-prod --hostname playhoss.app --environment cae-hoss-prod --validation-method HTTP')" = 1 ] &&
  grep -q 'https://playhoss.app' "$WORK/out.txt"
}

t_bind_leaves_a_bound_domain_alone() {
  setup; bound; run bind rg-hoss-prod ca-hoss-web-prod cae-hoss-prod playhoss.app
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(calls 'hostname bind')" = 0 ]
}

t_no_domain_does_nothing() {
  setup; run bind rg-hoss-dev ca-hoss-web-dev cae-hoss-dev ""
  [ "$(cat "$WORK/exit")" = 0 ] && [ ! -s "$FAKE_LOG" ]
}

t_a_bind_that_does_not_take_fails_the_deploy_and_says_what_to_check() {
  setup; added_not_bound; export FAKE_BIND_FAILS=1; run bind rg-hoss-prod ca-hoss-web-prod cae-hoss-prod playhoss.app
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q 'asuid.playhoss.app' "$WORK/out.txt"
}

t_missing_arguments_stop_before_any_call() {
  setup; run bind rg-hoss-prod
  [ "$(cat "$WORK/exit")" != 0 ] && [ ! -s "$FAKE_LOG" ] && grep -q 'usage:' "$WORK/out.txt"
}

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "custom-domain: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
