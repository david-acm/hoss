#!/usr/bin/env bash
# Owner setup for deploying Hoss to Azure, from the command line.
#
# This script runs the steps in docs/azure-setup-walkthrough.md:
#   0. find or create a separate "Hoss" subscription in farkle's tenant
#   1. set AZURE_CLIENT_ID / AZURE_TENANT_ID (copied from farkle) and AZURE_SUBSCRIPTION_ID on the hoss repo
#   2. add the hoss-main federated credential to farkle's deploy app registration
#   3. give that identity rights on the new subscription
#   4. register the resource providers the Bicep uses
#   5. optional: the address the budget and the alerts email
#   6. set DEPLOY_ENABLED=true, run CD - Deploy and print the app URL
#
# With --dev it instead sets up the dev environment, after the steps above have been done once:
#   the GitHub environment `dev`, the federated credential repo:<repo>:environment:dev on the same app
#   registration (any branch deployed to dev logs in through it), then a first Deploy to dev of main.
#   Dev lives in the same subscription, so the roles and providers above already cover it.
#
# With --staging it instead sets up the staging environment the load tests create and delete for each run
#   (docs/staging.md, .github/workflows/load-test.yml), after the steps above have been done once: the GitHub environment
#   `staging` (no reviewers: a reviewer would hold the teardown that deletes it), the federated credential
#   repo:<repo>:environment:staging on the same app registration, and a monthly budget on the subscription filtered to
#   rg-hoss-staging (the group itself is deleted after every run, so a budget inside it would go with it before Azure
#   reports the run's cost). Staging lives in the same subscription, so the roles and providers above cover it too.
#
# With --inbox-key it instead makes the key of the owner's feedback inbox (/feedback-inbox): 48 random bytes from
#   openssl, stored as the repository secret FEEDBACK_INBOX_KEY (piped to gh, never on a command line or the screen)
#   and in a file only you can read (--key-file). The next deploy hands it to the app; see docs/deploy.md.
#
# Every step checks first and only changes what is missing, so re-running it is safe.
# It needs: az (signed in with `az login` to farkle's tenant) and gh (signed in as an admin of
# both repositories). It stops and says what to do wherever the browser is the only way.
#
# Usage: infra/scripts/owner-setup.sh [options]
#   --subscription-id ID      use this existing subscription instead of finding/creating one
#   --subscription-name NAME  name of the subscription to find or create (default: Hoss)
#   --billing-scope SCOPE     billing scope for a new subscription (an MCA invoice section or an EA
#                             enrollment account ID); found automatically when there is only one
#   --role ROLE               least-privilege (default: Contributor + RBAC Administrator that can
#                             only assign AcrPull and App Configuration Data Reader) or owner
#   --budget-email EMAIL      store it as the repository secret BUDGET_ALERT_EMAIL (no budget or alerts without it)
#   --dev                     set up the dev environment only (see above)
#   --staging                 set up the staging environment only (see above)
#   --staging-budget AMOUNT   staging's monthly budget, in the billing currency (default 20); needs --budget-email
#                             (a stored secret can't be read back)
#   --inbox-key               make the feedback inbox's key only (see above); needs gh and openssl, not az
#   --key-file PATH           where --inbox-key keeps your copy of the key (default: ~/.hoss-feedback-inbox-key)
#   --no-deploy               stop before setting DEPLOY_ENABLED and running the first deploy
#                             (with --dev: before running the first dev deploy)
#   --yes                     don't ask for confirmation
#   --repo OWNER/NAME         repository to configure (default: david-acm/hoss)
#   --source-repo OWNER/NAME  repository to copy the identity from (default: david-acm/farkle)
#   -h, --help                show this help
set -euo pipefail

REPO="david-acm/hoss"
SOURCE_REPO="david-acm/farkle"
SUB_ID=""
SUB_NAME="Hoss"
BILLING_SCOPE=""
ROLE_MODE="least-privilege"
BUDGET_EMAIL=""
DEPLOY=1
DEV=0
STAGING=0
STAGING_BUDGET=20
STAGING_GROUP=rg-hoss-staging
INBOX_KEY=0
KEY_FILE="${HOME}/.hoss-feedback-inbox-key"
ASSUME_YES=0
CRED_NAME="hoss-main"
ACR_PULL="7f951dda-4ed3-4680-a7ca-43fe172d538d"
# The app's identity reads the feature flags with App Configuration Data Reader (docs/feature-flags.md).
APP_CONFIG_READER="516239f1-63e1-4d78-a4de-a74fb236a071"
PROVIDERS=(Microsoft.Sql Microsoft.App Microsoft.ContainerRegistry Microsoft.OperationalInsights
  Microsoft.Insights Microsoft.ManagedIdentity Microsoft.Consumption Microsoft.AppConfiguration)
POLL_SECONDS="${OWNER_SETUP_POLL_SECONDS:-10}"

usage() { sed -n '2,/^set -euo/p' "$0" | sed '$d' | sed 's/^# \{0,1\}//'; }
step() { printf '\n==> %s\n' "$*"; }
info() { printf '    %s\n' "$*"; }
fail() { printf '\nERROR: %s\n' "$*" >&2; exit 1; }
GUID_RE='^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}$'
# require_guid VALUE WHAT: stop unless VALUE is a GUID; WHAT says where it came from.
require_guid() {
  [[ "$1" =~ $GUID_RE ]] || fail "$2 is not a GUID: '$1'. Fix it (for a repository variable: Settings -> Secrets and variables -> Actions -> Variables) and re-run."
}

while [ $# -gt 0 ]; do
  case "$1" in
    --subscription-id) SUB_ID="${2:?}"; shift 2 ;;
    --subscription-name) SUB_NAME="${2:?}"; shift 2 ;;
    --billing-scope) BILLING_SCOPE="${2:?}"; shift 2 ;;
    --role) ROLE_MODE="${2:?}"; shift 2 ;;
    --budget-email) BUDGET_EMAIL="${2:?}"; shift 2 ;;
    --dev) DEV=1; shift ;;
    --staging) STAGING=1; shift ;;
    --staging-budget) STAGING_BUDGET="${2:?}"; shift 2 ;;
    --inbox-key) INBOX_KEY=1; shift ;;
    --key-file) KEY_FILE="${2:?}"; shift 2 ;;
    --no-deploy) DEPLOY=0; shift ;;
    --yes|-y) ASSUME_YES=1; shift ;;
    --repo) REPO="${2:?}"; shift 2 ;;
    --source-repo) SOURCE_REPO="${2:?}"; shift 2 ;;
    -h|--help) usage; exit 0 ;;
    *) fail "unknown option: $1 (see --help)" ;;
  esac
done
case "$ROLE_MODE" in least-privilege|owner) ;; *) fail "--role must be least-privilege or owner" ;; esac
[ -z "$SUB_ID" ] || require_guid "$SUB_ID" "--subscription-id"
[[ "$STAGING_BUDGET" =~ ^[1-9][0-9]*$ ]] || fail "--staging-budget must be a whole amount, e.g. 20"
[ "$DEV" = 0 ] || [ "$STAGING" = 0 ] || fail "--dev and --staging set up one environment each; run them one at a time"

confirm() {
  [ "$ASSUME_YES" = 1 ] && return 0
  local answer
  read -r -p "    $1 [y/N] " answer
  [[ "$answer" =~ ^[Yy] ]]
}

# add_federated_credential NAME SUBJECT: let the deploy app ($CLIENT_ID) accept GitHub tokens for SUBJECT.
add_federated_credential() {
  if az ad app federated-credential list --id "$CLIENT_ID" --query "[].subject" -o tsv | grep -qxF "$2"; then
    info "a credential for $2 already exists"
  else
    az ad app federated-credential create --id "$CLIENT_ID" --parameters "{
    \"name\": \"$1\",
    \"issuer\": \"https://token.actions.githubusercontent.com\",
    \"subject\": \"$2\",
    \"audiences\": [\"api://AzureADTokenExchange\"]
  }" --only-show-errors >/dev/null
    info "created $1 ($2)"
  fi
}

# run_and_watch WORKFLOW: dispatch WORKFLOW on main and follow the run until it ends.
run_and_watch() {
  local started run_id=""
  started="$(date -u +%Y-%m-%dT%H:%M:%SZ)"
  gh workflow run "$1" -R "$REPO" --ref main
  for _ in $(seq 1 30); do
    run_id="$(gh run list -R "$REPO" --workflow "$1" --event workflow_dispatch -L 1 \
      --json databaseId,createdAt -q ".[] | select(.createdAt >= \"$started\") | .databaseId")"
    [ -n "$run_id" ] && break
    sleep "$POLL_SECONDS"
  done
  [ -n "$run_id" ] || fail "the deploy run did not show up; check Actions -> $1 on $REPO"
  info "run $run_id: https://github.com/$REPO/actions/runs/$run_id"
  gh run watch -R "$REPO" "$run_id" --exit-status \
    || fail "the deploy failed; see the run above and the Troubleshooting section of docs/azure-setup-walkthrough.md"
}

# --- --inbox-key: the feedback inbox's key, and nothing else -----------------------------------
if [ "$INBOX_KEY" = 1 ]; then
  step "Making the feedback inbox key for $REPO"
  command -v gh >/dev/null || fail "the GitHub CLI (gh) is not installed: https://cli.github.com"
  command -v openssl >/dev/null || fail "openssl is not installed"
  gh auth status >/dev/null 2>&1 || fail "gh is not signed in. Run: gh auth login"
  if gh secret list -R "$REPO" | cut -f1 | grep -qxF FEEDBACK_INBOX_KEY \
    && ! confirm "$REPO already has FEEDBACK_INBOX_KEY. Replace it? The old key stops opening the inbox at the next deploy."; then
    info "kept the existing key; nothing changed"
    exit 0
  fi
  # 48 random bytes, base64url without padding: 64 characters, safe in a URL fragment. It goes from openssl to the
  # file and to gh's stdin; it is never an argument (visible in ps) and never printed.
  ( umask 077; openssl rand -base64 48 | tr '+/' '-_' | tr -d '=\n' > "$KEY_FILE" )
  gh secret set FEEDBACK_INBOX_KEY -R "$REPO" < "$KEY_FILE"
  info "stored FEEDBACK_INBOX_KEY on $REPO; your copy is in $KEY_FILE (readable only by you)"
  step "Done. The next deploy turns the inbox on (gh workflow run deploy.yml -R $REPO --ref main). Then open:"
  info "https://<the app's address>/feedback-inbox#key=<the key in $KEY_FILE>"
  info "The key stays in that browser tab only; the address bar forgets it at once."
  exit 0
fi

# --- Preflight ---------------------------------------------------------------------------------
step "Checking tools and sign-ins"
command -v az >/dev/null || fail "the Azure CLI (az) is not installed: https://aka.ms/installazurecli"
command -v gh >/dev/null || fail "the GitHub CLI (gh) is not installed: https://cli.github.com"
az account show --query id -o tsv >/dev/null 2>&1 || fail "az is not signed in. Run: az login"
gh auth status >/dev/null 2>&1 || fail "gh is not signed in. Run: gh auth login"
info "az and gh are signed in"

# --- --dev: the dev environment, on top of the production setup ---------------------------------
if [ "$DEV" = 1 ]; then
  step "Reading the production setup from $REPO"
  CLIENT_ID="$(gh variable get AZURE_CLIENT_ID -R "$REPO" 2>/dev/null || true)"
  SUB_ID="$(gh variable get AZURE_SUBSCRIPTION_ID -R "$REPO" 2>/dev/null || true)"
  if ! [[ "$CLIENT_ID" =~ $GUID_RE && "$SUB_ID" =~ $GUID_RE ]]; then
    fail "$REPO has no AZURE_CLIENT_ID / AZURE_SUBSCRIPTION_ID yet. Run this script without --dev first."
  fi
  info "identity $CLIENT_ID, subscription $SUB_ID"

  step "Creating the GitHub environment dev on $REPO"
  if gh api "repos/$REPO/environments/dev" >/dev/null 2>&1; then
    info "the environment dev already exists"
  else
    gh api --method PUT "repos/$REPO/environments/dev" >/dev/null
    info "created the environment dev"
  fi

  step "Adding the federated credential for $REPO (environment dev, any branch)"
  add_federated_credential hoss-dev "repo:$REPO:environment:dev"

  if [ "$DEPLOY" = 0 ]; then
    step "Done (--no-deploy). Deploy a branch: gh workflow run deploy-dev.yml -R $REPO --ref <branch>"
    exit 0
  fi
  if [ "$(gh variable get DEPLOY_ENABLED -R "$REPO" 2>/dev/null || true)" != true ]; then
    step "Done. DEPLOY_ENABLED is not 'true' on $REPO, so Deploy to dev would skip; set it (it turns on production deploys too) and run: gh workflow run deploy-dev.yml -R $REPO --ref <branch>"
    exit 0
  fi
  step "Running the first Deploy to dev (main)"
  confirm "Start Deploy to dev from main now?" || { info "stopped before deploying; dev is set up"; exit 0; }
  run_and_watch deploy-dev.yml
  FQDN="$(az containerapp show --subscription "$SUB_ID" -g rg-hoss-dev -n ca-hoss-web-dev \
    --query properties.configuration.ingress.fqdn -o tsv 2>/dev/null || true)"
  step "Hoss dev is deployed${FQDN:+: https://$FQDN}"
  exit 0
fi

# --- --staging: the load tests' staging environment, on top of the production setup ------------------
if [ "$STAGING" = 1 ]; then
  step "Reading the production setup from $REPO"
  CLIENT_ID="$(gh variable get AZURE_CLIENT_ID -R "$REPO" 2>/dev/null || true)"
  SUB_ID="$(gh variable get AZURE_SUBSCRIPTION_ID -R "$REPO" 2>/dev/null || true)"
  if ! [[ "$CLIENT_ID" =~ $GUID_RE && "$SUB_ID" =~ $GUID_RE ]]; then
    fail "$REPO has no AZURE_CLIENT_ID / AZURE_SUBSCRIPTION_ID yet. Run this script without --staging first."
  fi
  info "identity $CLIENT_ID, subscription $SUB_ID"

  step "Creating the GitHub environment staging on $REPO"
  if gh api "repos/$REPO/environments/staging" >/dev/null 2>&1; then
    info "the environment staging already exists (give it no required reviewers: they would hold the teardown)"
  else
    gh api --method PUT "repos/$REPO/environments/staging" >/dev/null
    info "created the environment staging"
  fi

  step "Adding the federated credential for $REPO (environment staging, any branch)"
  add_federated_credential hoss-staging "repo:$REPO:environment:staging"

  # The identity's rights: none added. It already holds Contributor (plus an RBAC Administrator limited to AcrPull and
  # App Configuration Data Reader) on the subscription for prod and dev, which covers creating and deleting
  # rg-hoss-staging. A grant scoped to rg-hoss-staging alone can't work: the group is deleted after every run, its role
  # assignments with it, Azure refuses one on a group that does not exist yet, and the deploy is a subscription-level
  # deployment (it creates the group). What keeps a run off prod is load-test.yml's guards (docs/staging.md).
  step "Rights: the deploy identity's subscription roles already cover rg-hoss-staging (nothing to add)"

  step "Staging budget: $STAGING_BUDGET a month for $STAGING_GROUP, on the subscription"
  BUDGET_URL="/subscriptions/$SUB_ID/providers/Microsoft.Consumption/budgets/hoss-budget-staging?api-version=2024-08-01"
  if [ -z "$BUDGET_EMAIL" ]; then
    info "no budget: pass --budget-email and re-run to add one"
  elif az rest --method get --url "$BUDGET_URL" -o none >/dev/null 2>&1; then
    info "the budget hoss-budget-staging already exists"
  else
    BODY="$(mktemp)"; trap 'rm -f "$BODY"' EXIT
    jq -n --argjson amount "$STAGING_BUDGET" --arg start "$(date -u +%Y-%m-01T00:00:00Z)" --arg group "$STAGING_GROUP" \
      --arg email "$BUDGET_EMAIL" '{properties: {
        category: "Cost", amount: $amount, timeGrain: "Monthly", timePeriod: {startDate: $start},
        filter: {dimensions: {name: "ResourceGroupName", operator: "In", values: [$group]}},
        notifications: {
          actual80: {enabled: true, operator: "GreaterThanOrEqualTo", threshold: 80, thresholdType: "Actual", contactEmails: [$email]},
          actual100: {enabled: true, operator: "GreaterThanOrEqualTo", threshold: 100, thresholdType: "Actual", contactEmails: [$email]}}}}' \
      > "$BODY"
    az rest --method put --url "$BUDGET_URL" --body "@$BODY" -o none
    info "created hoss-budget-staging (emails at 80% and 100%)"
  fi

  step "Done. Start a load run (it deploys staging, runs, and deletes it):"
  info "gh workflow run load-test.yml -R $REPO -f scenario=S1 -f tables=10 -f duration=00:10:00"
  [ "$(gh variable get DEPLOY_ENABLED -R "$REPO" 2>/dev/null || true)" = true ] \
    || info "DEPLOY_ENABLED is not 'true' on $REPO yet: load runs stop at their guard until it is"
  exit 0
fi

# --- Step 1a: the identity, from farkle ---------------------------------------------------------
step "Reading the deploy identity from $SOURCE_REPO"
read_repo_var() { gh variable get "$1" -R "$SOURCE_REPO" 2>/dev/null || true; }
read_env_var() { gh variable get "$1" -R "$SOURCE_REPO" --env production 2>/dev/null || true; }
# read_source_var NAME: the repository variable, else the production environment's copy.
read_source_var() { local v; v="$(read_repo_var "$1")"; [ -n "$v" ] || v="$(read_env_var "$1")"; printf '%s' "$v"; }
is_guid() { [[ "$1" =~ $GUID_RE ]]; }

# repair_source_var NAME VALUE BAD: offer to put VALUE back into the source repository's variable.
repair_source_var() {
  if confirm "Fix $1 on $SOURCE_REPO (it holds '$3') with $2? Its own deploys read it too."; then
    gh variable set "$1" -R "$SOURCE_REPO" --body "$2"
    info "repaired $1 on $SOURCE_REPO"
  else
    info "left $1 on $SOURCE_REPO as it is; $SOURCE_REPO's own deploys will keep failing until it's fixed"
  fi
}

# find_deploy_app: the app registration whose federated credential is the source repo's production one.
find_deploy_app() {
  local subject="repo:$SOURCE_REPO:environment:production" release found=() id
  release="$(read_repo_var AZURE_APP_RELEASE_CLIENT_ID)"
  for id in $(az ad app list --all --query "[].appId" -o tsv); do
    [ "$id" = "$release" ] && continue
    az ad app federated-credential list --id "$id" --query "[].subject" -o tsv 2>/dev/null \
      | grep -qxF "$subject" && found+=("$id")
  done
  [ "${#found[@]}" -eq 1 ] \
    || fail "couldn't find exactly one app registration with the federated credential $subject (found ${#found[@]}: ${found[*]:-none}). Set AZURE_CLIENT_ID on $SOURCE_REPO to its Application (client) ID and re-run."
  printf '%s' "${found[0]}"
}

CLIENT_ID="$(read_source_var AZURE_CLIENT_ID)"
if ! is_guid "$CLIENT_ID"; then
  BAD_CLIENT_ID="$CLIENT_ID"
  info "AZURE_CLIENT_ID on $SOURCE_REPO is not a GUID: '$BAD_CLIENT_ID'. Looking for the right one."
  CLIENT_ID="$(read_env_var AZURE_CLIENT_ID)"
  if is_guid "$CLIENT_ID"; then
    info "found $CLIENT_ID in $SOURCE_REPO's production environment"
  else
    CLIENT_ID="$(find_deploy_app)"
    info "found $CLIENT_ID (the app with $SOURCE_REPO's production federated credential)"
  fi
  repair_source_var AZURE_CLIENT_ID "$CLIENT_ID" "$BAD_CLIENT_ID"
fi

SIGNED_IN_TENANT="$(az account show --query tenantId -o tsv)"
TENANT_ID="$(read_source_var AZURE_TENANT_ID)"
if ! is_guid "$TENANT_ID"; then
  BAD_TENANT_ID="$TENANT_ID"
  info "AZURE_TENANT_ID on $SOURCE_REPO is not a GUID: '$BAD_TENANT_ID'. Using the signed-in tenant $SIGNED_IN_TENANT."
  TENANT_ID="$SIGNED_IN_TENANT"
  repair_source_var AZURE_TENANT_ID "$TENANT_ID" "$BAD_TENANT_ID"
fi
SP_NAME="$(az ad sp show --id "$CLIENT_ID" --query displayName -o tsv 2>/dev/null)" \
  || fail "no service principal found for client ID $CLIENT_ID in the signed-in tenant"
info "identity: $SP_NAME ($CLIENT_ID)"

[ "$SIGNED_IN_TENANT" = "$TENANT_ID" ] \
  || fail "az is signed in to tenant $SIGNED_IN_TENANT, but $SOURCE_REPO deploys with tenant $TENANT_ID. Run: az login --tenant $TENANT_ID"

# --- Step 0: the subscription -------------------------------------------------------------------
step "Finding or creating the '$SUB_NAME' subscription"
if [ -z "$SUB_ID" ]; then
  SUB_ID="$(az account list --refresh --query "[?name=='$SUB_NAME' && tenantId=='$TENANT_ID'].id | [0]" -o tsv 2>/dev/null || true)"
  [ -n "$SUB_ID" ] && info "found existing subscription $SUB_ID"
fi

if [ -z "$SUB_ID" ]; then
  if [ -z "$BILLING_SCOPE" ]; then
    ACCOUNTS="$(az billing account list --query "[].[name, agreementType]" -o tsv)"
    [ -n "$ACCOUNTS" ] || fail "no billing account is visible to this login, so a subscription can't be created here. Create one in the portal (walkthrough step 0) and re-run with --subscription-id."
    [ "$(printf '%s\n' "$ACCOUNTS" | wc -l)" -eq 1 ] \
      || fail "more than one billing account; pick the scope yourself and re-run with --billing-scope. Accounts:
$ACCOUNTS"
    read -r ACCOUNT_NAME AGREEMENT <<<"$ACCOUNTS"
    case "$AGREEMENT" in
      MicrosoftCustomerAgreement)
        PROFILES="$(az billing profile list --account-name "$ACCOUNT_NAME" --query "[].name" -o tsv)"
        [ "$(printf '%s\n' "$PROFILES" | grep -c .)" -eq 1 ] \
          || fail "the billing account has several billing profiles; re-run with --billing-scope <invoice section ID>. Profiles:
$PROFILES"
        SECTIONS="$(az billing invoice section list --account-name "$ACCOUNT_NAME" --profile-name "$PROFILES" --query "[].id" -o tsv)"
        [ "$(printf '%s\n' "$SECTIONS" | grep -c .)" -eq 1 ] \
          || fail "the billing profile has several invoice sections; re-run with --billing-scope <one of these>:
$SECTIONS"
        BILLING_SCOPE="$SECTIONS"
        ;;
      EnterpriseAgreement)
        fail "Enterprise Agreement account: re-run with --billing-scope /providers/Microsoft.Billing/billingAccounts/<enrollment>/enrollmentAccounts/<account>"
        ;;
      *)
        fail "this is a $AGREEMENT (older pay-as-you-go) billing account. Azure only creates its subscriptions in the browser: Subscriptions -> + Add in the portal (walkthrough step 0). Then re-run with --subscription-id <new ID>."
        ;;
    esac
  fi
  info "billing scope: $BILLING_SCOPE"
  confirm "Create a new subscription named '$SUB_NAME' (billed from that scope)?" || fail "stopped: no subscription"
  az extension show --name account >/dev/null 2>&1 || az extension add --name account --only-show-errors
  ALIAS="$(printf '%s' "$SUB_NAME" | tr '[:upper:]' '[:lower:]' | tr -c 'a-z0-9-' '-')"
  az account alias create --name "$ALIAS" --billing-scope "$BILLING_SCOPE" \
    --display-name "$SUB_NAME" --workload Production --only-show-errors >/dev/null
  SUB_ID="$(az account alias show --name "$ALIAS" --query properties.subscriptionId -o tsv)"
  require_guid "$SUB_ID" "the subscription ID returned for alias '$ALIAS'"
  info "created subscription $SUB_ID; waiting for it to appear"
  for _ in $(seq 1 30); do
    az account list --refresh --query "[?id=='$SUB_ID'].id" -o tsv | grep -q . && break
    sleep "$POLL_SECONDS"
  done
fi

SUB_TENANT="$(az account show --subscription "$SUB_ID" --query tenantId -o tsv 2>/dev/null)" \
  || fail "subscription $SUB_ID is not visible to this login"
[ "$SUB_TENANT" = "$TENANT_ID" ] \
  || fail "subscription $SUB_ID is in tenant $SUB_TENANT, not farkle's tenant $TENANT_ID. Move it (portal: Subscriptions -> the subscription -> Change directory) or use another subscription."
SOURCE_SUB="$(read_source_var AZURE_SUBSCRIPTION_ID)"
if [ -n "$SOURCE_SUB" ] && [ "$SOURCE_SUB" = "$SUB_ID" ]; then
  info "note: this is the same subscription farkle deploys to"
fi
info "subscription: $SUB_ID"

# --- Step 1b: hoss repository variables ---------------------------------------------------------
step "Setting the Azure variables on $REPO"
set_var() {
  local current
  current="$(gh variable get "$1" -R "$REPO" 2>/dev/null || true)"
  if [ "$current" = "$2" ]; then info "$1 already set"; else gh variable set "$1" -R "$REPO" --body "$2"; info "$1 set"; fi
}
set_var AZURE_CLIENT_ID "$CLIENT_ID"
set_var AZURE_TENANT_ID "$TENANT_ID"
set_var AZURE_SUBSCRIPTION_ID "$SUB_ID"
# A secret, so GitHub masks it in every log; piped, so it is on no command line.
if [ -n "$BUDGET_EMAIL" ]; then
  printf '%s' "$BUDGET_EMAIL" | gh secret set BUDGET_ALERT_EMAIL -R "$REPO"
  info "BUDGET_ALERT_EMAIL stored as a secret"
  if gh variable get BUDGET_ALERT_EMAIL -R "$REPO" >/dev/null 2>&1; then
    info "it is also still a repository variable, which nothing reads: gh variable delete BUDGET_ALERT_EMAIL -R $REPO"
  fi
fi

# --- Step 2: federated credential ---------------------------------------------------------------
step "Adding the federated credential for $REPO (branch main)"
add_federated_credential "$CRED_NAME" "repo:$REPO:ref:refs/heads/main"

# --- Step 3: role assignments -------------------------------------------------------------------
step "Giving the identity rights on the subscription ($ROLE_MODE)"
SP_ID="$(az ad sp show --id "$CLIENT_ID" --query id -o tsv)"
SCOPE="/subscriptions/$SUB_ID"
ROLES="$(az role assignment list --assignee "$SP_ID" --scope "$SCOPE" --query "[].roleDefinitionName" -o tsv)"
has_role() { printf '%s\n' "$ROLES" | grep -qxF "$1"; }
assign() {
  if has_role "$1"; then info "$1 already assigned"; return; fi
  az role assignment create --assignee-object-id "$SP_ID" --assignee-principal-type ServicePrincipal \
    --role "$1" --scope "$SCOPE" "${@:2}" --only-show-errors >/dev/null
  info "$1 assigned"
}
if has_role Owner; then
  info "Owner already assigned"
elif [ "$ROLE_MODE" = owner ]; then
  assign Owner
else
  assign Contributor
  ALLOWED="$ACR_PULL, $APP_CONFIG_READER"
  CONDITION="((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {$ALLOWED})) AND ((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {$ALLOWED}))"
  if has_role "Role Based Access Control Administrator"; then
    # Set up before the feature flags: its condition allows AcrPull only. Widen it in place to the current one.
    EXISTING="$(az role assignment list --assignee "$SP_ID" --scope "$SCOPE" --role "Role Based Access Control Administrator" -o json)"
    if printf '%s' "$EXISTING" | jq -e --arg r "$APP_CONFIG_READER" 'length > 0 and (.[0].condition // "" | contains($r) | not)' >/dev/null; then
      az role assignment update --role-assignment "$(printf '%s' "$EXISTING" | jq -c --arg c "$CONDITION" '.[0] | .condition = $c | .conditionVersion = "2.0"')" \
        --only-show-errors >/dev/null
      info "Role Based Access Control Administrator may now also assign App Configuration Data Reader"
    fi
  fi
  assign "Role Based Access Control Administrator" --condition-version 2.0 --condition "$CONDITION"
fi

# --- Step 4: resource providers -----------------------------------------------------------------
step "Registering resource providers"
for p in "${PROVIDERS[@]}"; do
  state="$(az provider show --namespace "$p" --subscription "$SUB_ID" --query registrationState -o tsv 2>/dev/null || true)"
  if [ "$state" = Registered ]; then
    info "$p already registered"
  else
    az provider register --namespace "$p" --subscription "$SUB_ID" --wait >/dev/null
    info "$p registered"
  fi
done

# --- Step 6: turn it on and deploy --------------------------------------------------------------
if [ "$DEPLOY" = 0 ]; then
  step "Done (--no-deploy). To deploy later: re-run without --no-deploy, or set DEPLOY_ENABLED=true and run CD - Deploy."
  exit 0
fi

step "Turning on deploys and running the first one"
confirm "Set DEPLOY_ENABLED=true on $REPO and start CD - Deploy now? Later pushes to main will deploy too." \
  || { info "stopped before deploying; everything else is set up"; exit 0; }
set_var DEPLOY_ENABLED true
run_and_watch deploy.yml

RG="$(gh variable get AZURE_RESOURCE_GROUP -R "$REPO" 2>/dev/null || echo rg-hoss-prod)"
FQDN="$(az containerapp show --subscription "$SUB_ID" -g "$RG" -n ca-hoss-web-prod \
  --query properties.configuration.ingress.fqdn -o tsv 2>/dev/null || true)"
step "Hoss is deployed${FQDN:+: https://$FQDN}"
