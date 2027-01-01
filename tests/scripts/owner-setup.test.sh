#!/usr/bin/env bash
# Tests for infra/scripts/owner-setup.sh against fake az/gh (tests/scripts/fakes). No Azure, no GitHub.
# Run: bash tests/scripts/owner-setup.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
SCRIPT="$HERE/../../infra/scripts/owner-setup.sh"
PASS=0; FAILED=0

setup() {
  WORK="$(mktemp -d)"
  export FAKE_LOG="$WORK/calls.log" FAKE_STATE="$WORK/state" OWNER_SETUP_POLL_SECONDS=0
  export FAKE_SIGNED_TENANT=11111111-1111-4111-8111-111111111111 FAKE_AGREEMENT=MicrosoftCustomerAgreement
  unset FAKE_SUB_TENANT FAKE_EXISTING_SUB FAKE_FED_SUBJECTS FAKE_ROLES FAKE_PROVIDER_STATE FAKE_APPS FAKE_RBAC_ASSIGNMENT
  : > "$FAKE_LOG"
  mkdir -p "$FAKE_STATE/vars/david-acm_farkle"
  printf 22222222-2222-4222-8222-222222222222 > "$FAKE_STATE/vars/david-acm_farkle/AZURE_CLIENT_ID"
  printf 11111111-1111-4111-8111-111111111111 > "$FAKE_STATE/vars/david-acm_farkle/AZURE_TENANT_ID"
  printf 66666666-6666-4666-8666-666666666666 > "$FAKE_STATE/vars/david-acm_farkle/AZURE_SUBSCRIPTION_ID"
}
run() { PATH="$HERE/fakes:$PATH" bash "$SCRIPT" "$@" > "$WORK/out.txt" 2>&1; echo $? > "$WORK/exit"; }
hoss_var() { cat "$FAKE_STATE/vars/david-acm_hoss/$1" 2>/dev/null; }
calls() { grep -c -- "$1" "$FAKE_LOG"; }

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/out.txt"; fi
}

t_existing_subscription_least_privilege() {
  setup; run --subscription-id 33333333-3333-4333-8333-333333333333 --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(hoss_var AZURE_CLIENT_ID)" = 22222222-2222-4222-8222-222222222222 ] && [ "$(hoss_var AZURE_TENANT_ID)" = 11111111-1111-4111-8111-111111111111 ] &&
  [ "$(hoss_var AZURE_SUBSCRIPTION_ID)" = 33333333-3333-4333-8333-333333333333 ] &&
  [ "$(calls 'federated-credential create')" = 1 ] &&
  grep -q 'repo:david-acm/hoss:ref:refs/heads/main' "$FAKE_LOG" &&
  [ "$(calls 'role assignment create.*--role Contributor')" = 1 ] &&
  [ "$(calls 'role assignment create.*Role Based Access Control Administrator.*7f951dda')" = 1 ] &&
  [ "$(calls 'role assignment create.*--role Owner')" = 0 ] &&
  [ "$(calls 'provider register')" = 8 ] && [ "$(calls 'provider register --namespace Microsoft.AppConfiguration')" = 1 ] &&
  [ "$(calls 'account alias create')" = 0 ] &&
  [ "$(calls 'workflow run')" = 0 ] && [ -z "$(hoss_var DEPLOY_ENABLED)" ]
}

t_rerun_changes_nothing() {
  setup
  mkdir -p "$FAKE_STATE/vars/david-acm_hoss"
  printf 22222222-2222-4222-8222-222222222222 > "$FAKE_STATE/vars/david-acm_hoss/AZURE_CLIENT_ID"
  printf 11111111-1111-4111-8111-111111111111 > "$FAKE_STATE/vars/david-acm_hoss/AZURE_TENANT_ID"
  printf 33333333-3333-4333-8333-333333333333 > "$FAKE_STATE/vars/david-acm_hoss/AZURE_SUBSCRIPTION_ID"
  export FAKE_FED_SUBJECTS='repo:david-acm/hoss:ref:refs/heads/main'
  export FAKE_ROLES='Contributor\nRole Based Access Control Administrator' FAKE_PROVIDER_STATE=Registered
  export FAKE_RBAC_ASSIGNMENT="[{\"id\":\"ra1\",\"condition\":\"GuidEquals {7f951dda-4ed3-4680-a7ca-43fe172d538d, 516239f1-63e1-4d78-a4de-a74fb236a071}\"}]"
  run --subscription-id 33333333-3333-4333-8333-333333333333 --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'variable set')" = 0 ] && [ "$(calls 'federated-credential create')" = 0 ] &&
  [ "$(calls 'role assignment create')" = 0 ] && [ "$(calls 'role assignment update')" = 0 ] && [ "$(calls 'provider register')" = 0 ]
}

# Feature flags (docs/feature-flags.md): the Bicep gives the app's identity App Configuration Data Reader, so the
# least-privilege deploy identity may assign that role too, and an identity set up before it gets its condition widened.
t_least_privilege_may_assign_acr_pull_and_the_app_configuration_reader() {
  setup; run --subscription-id 33333333-3333-4333-8333-333333333333 --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'role assignment create.*Role Based Access Control Administrator.*7f951dda.*516239f1-63e1-4d78-a4de-a74fb236a071')" = 1 ]
}

t_rerun_widens_an_older_condition_to_the_app_configuration_reader() {
  setup
  export FAKE_ROLES='Contributor\nRole Based Access Control Administrator' FAKE_PROVIDER_STATE=Registered
  export FAKE_RBAC_ASSIGNMENT="[{\"id\":\"ra1\",\"condition\":\"GuidEquals {7f951dda-4ed3-4680-a7ca-43fe172d538d}\",\"conditionVersion\":\"2.0\"}]"
  run --subscription-id 33333333-3333-4333-8333-333333333333 --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'role assignment create')" = 0 ] &&
  [ "$(calls 'role assignment update.*"id":"ra1".*516239f1-63e1-4d78-a4de-a74fb236a071')" = 1 ] &&
  grep -q 'App Configuration Data Reader' "$WORK/out.txt"
}

t_owner_role() {
  setup; run --subscription-id 33333333-3333-4333-8333-333333333333 --role owner --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'role assignment create.*--role Owner')" = 1 ] &&
  [ "$(calls 'role assignment create.*--role Contributor')" = 0 ]
}

t_creates_mca_subscription() {
  setup; run --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'account alias create --name hoss --billing-scope /providers/Microsoft.Billing/billingAccounts/acct1/billingProfiles/prof1/invoiceSections/sec1 --display-name Hoss')" = 1 ] &&
  [ "$(hoss_var AZURE_SUBSCRIPTION_ID)" = 44444444-4444-4444-8444-444444444444 ]
}

t_reuses_subscription_found_by_name() {
  setup; export FAKE_EXISTING_SUB=55555555-5555-4555-8555-555555555555; run --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(calls 'account alias create')" = 0 ] &&
  [ "$(hoss_var AZURE_SUBSCRIPTION_ID)" = 55555555-5555-4555-8555-555555555555 ]
}

t_legacy_payg_stops_with_portal_instructions() {
  setup; export FAKE_AGREEMENT=MicrosoftOnlineServicesProgram; run --no-deploy --yes
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q 'only creates its subscriptions in the browser' "$WORK/out.txt" &&
  [ "$(calls 'account alias create')" = 0 ] && [ "$(calls 'variable set')" = 0 ]
}

t_wrong_tenant_stops_before_changes() {
  setup; export FAKE_SIGNED_TENANT=99999999-9999-4999-8999-999999999999; run --subscription-id 33333333-3333-4333-8333-333333333333 --no-deploy --yes
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q 'az login --tenant 11111111-1111-4111-8111-111111111111' "$WORK/out.txt" &&
  [ "$(calls 'variable set')" = 0 ]
}

t_subscription_in_other_tenant_stops() {
  setup; export FAKE_SUB_TENANT=99999999-9999-4999-8999-999999999999; run --subscription-id 33333333-3333-4333-8333-333333333333 --no-deploy --yes
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q 'Change directory' "$WORK/out.txt" && [ "$(calls 'variable set')" = 0 ]
}

t_deploys_and_prints_url() {
  setup; run --subscription-id 33333333-3333-4333-8333-333333333333 --budget-email ops@example.com --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(hoss_var DEPLOY_ENABLED)" = true ] && [ "$(alert_email_secret)" = ops@example.com ] &&
  [ "$(calls 'gh workflow run deploy.yml -R david-acm/hoss --ref main')" = 1 ] &&
  [ "$(calls 'gh run watch -R david-acm/hoss 4242 --exit-status')" = 1 ] &&
  grep -q 'https://ca-hoss-web-prod.example.eastus2.azurecontainerapps.io' "$WORK/out.txt"
}

# The address the budget and the alerts email is a secret: never a variable, on a command line or on the screen.
alert_email_secret() { cat "$FAKE_STATE/secrets/david-acm_hoss/BUDGET_ALERT_EMAIL" 2>/dev/null; }
t_budget_email_is_stored_as_a_secret_and_never_printed() {
  setup; run --subscription-id 33333333-3333-4333-8333-333333333333 --budget-email ops@example.com --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(alert_email_secret)" = ops@example.com ] && [ -z "$(hoss_var BUDGET_ALERT_EMAIL)" ] &&
  ! grep -qF ops@example.com "$WORK/out.txt" && ! grep -qF ops@example.com "$FAKE_LOG"
}
t_an_alert_email_left_in_a_variable_is_pointed_out() {
  setup; mkdir -p "$FAKE_STATE/vars/david-acm_hoss"; printf 'old@example.com' > "$FAKE_STATE/vars/david-acm_hoss/BUDGET_ALERT_EMAIL"
  run --subscription-id 33333333-3333-4333-8333-333333333333 --budget-email ops@example.com --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(alert_email_secret)" = ops@example.com ] &&
  grep -q 'gh variable delete BUDGET_ALERT_EMAIL' "$WORK/out.txt" && ! grep -qF old@example.com "$WORK/out.txt"
}

t_failed_deploy_exits_non_zero() {
  setup; export FAKE_RUN_EXIT=1; run --subscription-id 33333333-3333-4333-8333-333333333333 --yes; unset FAKE_RUN_EXIT
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q 'the deploy failed' "$WORK/out.txt"
}

GOOD=22222222-2222-4222-8222-222222222222
RELEASE=77777777-7777-4777-8777-777777777777
farkle_var() { cat "$FAKE_STATE/vars/david-acm_farkle/$1" 2>/dev/null; }
break_farkle_client_id() {
  # shellcheck disable=SC2016 # the literal script text is the point
  printf 'set_var AZURE_TENANT_ID "$TENANT_ID"' > "$FAKE_STATE/vars/david-acm_farkle/AZURE_CLIENT_ID"
}

t_bad_client_id_is_taken_from_the_production_environment_and_repaired() {
  setup; break_farkle_client_id
  mkdir -p "$FAKE_STATE/vars/david-acm_farkle_production"
  printf '%s' "$GOOD" > "$FAKE_STATE/vars/david-acm_farkle_production/AZURE_CLIENT_ID"
  run --subscription-id 33333333-3333-4333-8333-333333333333 --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(hoss_var AZURE_CLIENT_ID)" = "$GOOD" ] &&
  [ "$(farkle_var AZURE_CLIENT_ID)" = "$GOOD" ] && [ "$(calls 'ad app list')" = 0 ]
}

t_bad_client_id_is_found_by_farkles_federated_credential_and_repaired() {
  setup; break_farkle_client_id
  printf '%s' "$RELEASE" > "$FAKE_STATE/vars/david-acm_farkle/AZURE_APP_RELEASE_CLIENT_ID"
  export FAKE_APPS="$RELEASE=repo:david-acm/farkle:ref:refs/heads/main 88888888-8888-4888-8888-888888888888=repo:someone/else:environment:production $GOOD=repo:david-acm/farkle:environment:production"
  run --subscription-id 33333333-3333-4333-8333-333333333333 --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(hoss_var AZURE_CLIENT_ID)" = "$GOOD" ] &&
  [ "$(farkle_var AZURE_CLIENT_ID)" = "$GOOD" ] &&
  grep -q "found $GOOD" "$WORK/out.txt"
}

t_bad_client_id_with_no_matching_app_stops_before_changes() {
  setup; break_farkle_client_id
  export FAKE_APPS="$RELEASE=repo:david-acm/farkle:ref:refs/heads/main"
  run --subscription-id 33333333-3333-4333-8333-333333333333 --no-deploy --yes
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q 'repo:david-acm/farkle:environment:production' "$WORK/out.txt" &&
  [ "$(calls 'variable set')" = 0 ]
}

t_bad_tenant_id_uses_the_signed_in_tenant_and_is_repaired() {
  setup; printf 'oops' > "$FAKE_STATE/vars/david-acm_farkle/AZURE_TENANT_ID"
  run --subscription-id 33333333-3333-4333-8333-333333333333 --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(hoss_var AZURE_TENANT_ID)" = 11111111-1111-4111-8111-111111111111 ] &&
  [ "$(farkle_var AZURE_TENANT_ID)" = 11111111-1111-4111-8111-111111111111 ]
}

t_subscription_id_option_that_is_not_a_guid_stops() {
  setup; run --subscription-id my-sub --no-deploy --yes
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q -- '--subscription-id is not a GUID' "$WORK/out.txt" &&
  [ "$(calls 'variable set')" = 0 ]
}

# --- --dev: the dev environment, on top of a finished production setup -------------------------
DEV_SUBJECT='repo:david-acm/hoss:environment:dev'
hoss_is_set_up() {
  mkdir -p "$FAKE_STATE/vars/david-acm_hoss"
  printf '%s' "$GOOD" > "$FAKE_STATE/vars/david-acm_hoss/AZURE_CLIENT_ID"
  printf 33333333-3333-4333-8333-333333333333 > "$FAKE_STATE/vars/david-acm_hoss/AZURE_SUBSCRIPTION_ID"
  printf true > "$FAKE_STATE/vars/david-acm_hoss/DEPLOY_ENABLED"
  export FAKE_FED_SUBJECTS='repo:david-acm/hoss:ref:refs/heads/main'
}

t_dev_creates_the_environment_and_its_credential_then_deploys_main_to_dev() {
  setup; hoss_is_set_up; run --dev --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'gh api --method PUT repos/david-acm/hoss/environments/dev')" = 1 ] &&
  [ "$(calls 'federated-credential create')" = 1 ] &&
  grep -qF '"name": "hoss-dev"' "$FAKE_LOG" && grep -qF "\"subject\": \"$DEV_SUBJECT\"" "$FAKE_LOG" &&
  [ "$(calls 'gh workflow run deploy-dev.yml -R david-acm/hoss --ref main')" = 1 ] &&
  [ "$(calls 'gh run watch -R david-acm/hoss 4242 --exit-status')" = 1 ] &&
  grep -q 'https://ca-hoss-web-dev.example.eastus2.azurecontainerapps.io' "$WORK/out.txt"
}

t_dev_touches_nothing_but_the_environment_and_the_credential() {
  setup; hoss_is_set_up; run --dev --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'variable set')" = 0 ] && [ "$(calls 'role assignment create')" = 0 ] &&
  [ "$(calls 'provider register')" = 0 ] && [ "$(calls 'account alias create')" = 0 ] &&
  [ "$(calls 'david-acm/farkle')" = 0 ] && [ "$(calls 'workflow run deploy.yml')" = 0 ]
}

t_dev_rerun_changes_nothing() {
  setup; hoss_is_set_up
  mkdir -p "$FAKE_STATE/envs"; touch "$FAKE_STATE/envs/dev"
  export FAKE_FED_SUBJECTS="repo:david-acm/hoss:ref:refs/heads/main
$DEV_SUBJECT"
  run --dev --no-deploy --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'api --method PUT')" = 0 ] && [ "$(calls 'federated-credential create')" = 0 ] &&
  [ "$(calls 'workflow run')" = 0 ]
}

t_dev_before_the_production_setup_stops_before_changes() {
  setup; run --dev --yes
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q 'without --dev first' "$WORK/out.txt" &&
  [ "$(calls 'api --method PUT')" = 0 ] && [ "$(calls 'federated-credential create')" = 0 ]
}

t_dev_with_deploys_off_sets_up_but_does_not_deploy() {
  setup; hoss_is_set_up; rm "$FAKE_STATE/vars/david-acm_hoss/DEPLOY_ENABLED"; run --dev --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'federated-credential create')" = 1 ] && [ "$(calls 'workflow run')" = 0 ] &&
  grep -q 'DEPLOY_ENABLED' "$WORK/out.txt" && [ "$(calls 'variable set')" = 0 ]
}

t_dev_failed_deploy_exits_non_zero() {
  setup; hoss_is_set_up; export FAKE_RUN_EXIT=1; run --dev --yes; unset FAKE_RUN_EXIT
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q 'the deploy failed' "$WORK/out.txt"
}

# --- --staging: the load tests' staging environment, on top of a finished production setup ------
STAGING_SUBJECT='repo:david-acm/hoss:environment:staging'

t_staging_creates_the_environment_its_credential_and_a_budget_on_the_subscription() {
  setup; hoss_is_set_up; run --staging --budget-email owner@example.com --yes
  local b="$FAKE_STATE/staging-budget.json"
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'gh api --method PUT repos/david-acm/hoss/environments/staging')" = 1 ] &&
  [ "$(calls 'federated-credential create')" = 1 ] &&
  grep -qF '"name": "hoss-staging"' "$FAKE_LOG" && grep -qF "\"subject\": \"$STAGING_SUBJECT\"" "$FAKE_LOG" &&
  [ "$(calls 'az rest --method put --url /subscriptions/33333333-3333-4333-8333-333333333333/providers/Microsoft.Consumption/budgets/hoss-budget-staging')" = 1 ] &&
  jq -e '.properties.amount == 20 and .properties.filter.dimensions.values == ["rg-hoss-staging"]
         and .properties.notifications.actual100.contactEmails == ["owner@example.com"]' "$b" >/dev/null &&
  grep -q 'gh workflow run load-test.yml' "$WORK/out.txt"
}

t_staging_takes_its_own_amount() {
  setup; hoss_is_set_up
  run --staging --staging-budget 35 --budget-email owner@example.com --yes
  [ "$(cat "$WORK/exit")" = 0 ] && jq -e '.properties.amount == 35' "$FAKE_STATE/staging-budget.json" >/dev/null
}

t_staging_touches_no_role_variable_provider_or_deploy() {
  setup; hoss_is_set_up; run --staging --budget-email owner@example.com --yes
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'variable set')" = 0 ] && [ "$(calls 'role assignment')" = 0 ] && [ "$(calls 'provider register')" = 0 ] &&
  [ "$(calls 'account alias create')" = 0 ] && [ "$(calls 'david-acm/farkle')" = 0 ] && [ "$(calls 'workflow run')" = 0 ] &&
  [ "$(calls 'group delete')" = 0 ]
}

t_staging_rerun_changes_nothing() {
  setup; hoss_is_set_up; mkdir -p "$FAKE_STATE/envs"; touch "$FAKE_STATE/envs/staging"
  export FAKE_FED_SUBJECTS="repo:david-acm/hoss:ref:refs/heads/main
$STAGING_SUBJECT" FAKE_STAGING_BUDGET=1
  run --staging --budget-email owner@example.com --yes; unset FAKE_STAGING_BUDGET
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [ "$(calls 'api --method PUT')" = 0 ] && [ "$(calls 'federated-credential create')" = 0 ] && [ "$(calls 'rest --method put')" = 0 ]
}

t_staging_without_an_email_skips_the_budget_and_says_how() {
  setup; hoss_is_set_up; run --staging --yes
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(calls 'az rest')" = 0 ] && grep -q -- '--budget-email' "$WORK/out.txt"
}

t_staging_before_the_production_setup_stops_before_changes() {
  setup; run --staging --yes
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q 'without --staging first' "$WORK/out.txt" &&
  [ "$(calls 'api --method PUT')" = 0 ] && [ "$(calls 'federated-credential create')" = 0 ]
}

t_staging_refuses_a_bad_budget_and_dev_at_once() {
  setup; hoss_is_set_up; run --staging --staging-budget ten --yes
  [ "$(cat "$WORK/exit")" != 0 ] || return 1
  run --staging --dev --yes
  [ "$(cat "$WORK/exit")" != 0 ] && [ "$(calls 'api --method PUT')" = 0 ]
}

# --- --inbox-key: the feedback inbox's key, generated here and stored as a repository secret --------------
inbox_secret() { cat "$FAKE_STATE/secrets/david-acm_hoss/FEEDBACK_INBOX_KEY" 2>/dev/null; }

t_inbox_key_is_generated_stored_as_a_secret_and_kept_in_a_private_file() {
  setup; run --inbox-key --key-file "$WORK/inbox-key" --yes
  local key; key="$(inbox_secret)"
  [ "$(cat "$WORK/exit")" = 0 ] &&
  [[ "$key" =~ ^[A-Za-z0-9_-]{64}$ ]] &&
  [ "$(cat "$WORK/inbox-key")" = "$key" ] &&
  [ "$(stat -c %a "$WORK/inbox-key")" = 600 ] &&
  grep -q "$WORK/inbox-key" "$WORK/out.txt" && grep -q '/feedback-inbox#key=' "$WORK/out.txt"
}

t_inbox_key_is_never_printed_nor_passed_on_a_command_line() {
  setup; run --inbox-key --key-file "$WORK/inbox-key" --yes
  local key; key="$(inbox_secret)"
  [ -n "$key" ] && ! grep -qF -- "$key" "$WORK/out.txt" && ! grep -qF -- "$key" "$FAKE_LOG"
}

t_inbox_key_needs_no_azure_and_touches_nothing_else() {
  setup; run --inbox-key --key-file "$WORK/inbox-key" --yes
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(calls '^az ')" = 0 ] &&
  [ "$(calls 'variable set')" = 0 ] && [ "$(calls 'workflow run')" = 0 ] && [ "$(calls 'david-acm/farkle')" = 0 ]
}

t_inbox_key_keeps_an_existing_key_unless_confirmed() {
  setup; mkdir -p "$FAKE_STATE/secrets/david-acm_hoss"; printf 'the-old-key' > "$FAKE_STATE/secrets/david-acm_hoss/FEEDBACK_INBOX_KEY"
  PATH="$HERE/fakes:$PATH" bash "$SCRIPT" --inbox-key --key-file "$WORK/inbox-key" < /dev/null > "$WORK/out.txt" 2>&1; echo $? > "$WORK/exit"
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(inbox_secret)" = the-old-key ] && [ ! -e "$WORK/inbox-key" ] &&
  grep -q 'kept the existing key' "$WORK/out.txt"
}

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "owner-setup: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
