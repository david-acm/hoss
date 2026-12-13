#!/usr/bin/env bash
# Owner setup for deploying Hoss to Azure, from the command line.
#
# This script runs the steps in docs/azure-setup-walkthrough.md:
#   0. find or create a separate "Hoss" subscription in farkle's tenant
#   1. set AZURE_CLIENT_ID / AZURE_TENANT_ID (copied from farkle) and AZURE_SUBSCRIPTION_ID on the hoss repo
#   2. add the hoss-main federated credential to farkle's deploy app registration
#   3. give that identity rights on the new subscription
#   4. register the resource providers the Bicep uses
#   5. optional variables (budget email)
#   6. set DEPLOY_ENABLED=true, run CD - Deploy and print the app URL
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
#                             only assign AcrPull) or owner
#   --budget-email EMAIL      set BUDGET_ALERT_EMAIL (no budget is created without it)
#   --no-deploy               stop before setting DEPLOY_ENABLED and running the first deploy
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
ASSUME_YES=0
CRED_NAME="hoss-main"
ACR_PULL="7f951dda-4ed3-4680-a7ca-43fe172d538d"
PROVIDERS=(Microsoft.Sql Microsoft.App Microsoft.ContainerRegistry Microsoft.OperationalInsights
  Microsoft.Insights Microsoft.ManagedIdentity Microsoft.Consumption)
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

confirm() {
  [ "$ASSUME_YES" = 1 ] && return 0
  local answer
  read -r -p "    $1 [y/N] " answer
  [[ "$answer" =~ ^[Yy] ]]
}

# --- Preflight ---------------------------------------------------------------------------------
step "Checking tools and sign-ins"
command -v az >/dev/null || fail "the Azure CLI (az) is not installed: https://aka.ms/installazurecli"
command -v gh >/dev/null || fail "the GitHub CLI (gh) is not installed: https://cli.github.com"
az account show --query id -o tsv >/dev/null 2>&1 || fail "az is not signed in. Run: az login"
gh auth status >/dev/null 2>&1 || fail "gh is not signed in. Run: gh auth login"
info "az and gh are signed in"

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
[ -n "$BUDGET_EMAIL" ] && set_var BUDGET_ALERT_EMAIL "$BUDGET_EMAIL"

# --- Step 2: federated credential ---------------------------------------------------------------
step "Adding the federated credential for $REPO (branch main)"
SUBJECT="repo:$REPO:ref:refs/heads/main"
if az ad app federated-credential list --id "$CLIENT_ID" --query "[].subject" -o tsv | grep -qxF "$SUBJECT"; then
  info "a credential for $SUBJECT already exists"
else
  az ad app federated-credential create --id "$CLIENT_ID" --parameters "{
    \"name\": \"$CRED_NAME\",
    \"issuer\": \"https://token.actions.githubusercontent.com\",
    \"subject\": \"$SUBJECT\",
    \"audiences\": [\"api://AzureADTokenExchange\"]
  }" --only-show-errors >/dev/null
  info "created $CRED_NAME ($SUBJECT)"
fi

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
  CONDITION="((!(ActionMatches{'Microsoft.Authorization/roleAssignments/write'})) OR (@Request[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {$ACR_PULL})) AND ((!(ActionMatches{'Microsoft.Authorization/roleAssignments/delete'})) OR (@Resource[Microsoft.Authorization/roleAssignments:RoleDefinitionId] ForAnyOfAnyValues:GuidEquals {$ACR_PULL}))"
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
STARTED="$(date -u +%Y-%m-%dT%H:%M:%SZ)"
gh workflow run deploy.yml -R "$REPO" --ref main
RUN_ID=""
for _ in $(seq 1 30); do
  RUN_ID="$(gh run list -R "$REPO" --workflow deploy.yml --event workflow_dispatch -L 1 \
    --json databaseId,createdAt -q ".[] | select(.createdAt >= \"$STARTED\") | .databaseId")"
  [ -n "$RUN_ID" ] && break
  sleep "$POLL_SECONDS"
done
[ -n "$RUN_ID" ] || fail "the deploy run did not show up; check Actions -> CD - Deploy on $REPO"
info "run $RUN_ID: https://github.com/$REPO/actions/runs/$RUN_ID"
gh run watch -R "$REPO" "$RUN_ID" --exit-status \
  || fail "the deploy failed; see the run above and the Troubleshooting section of docs/azure-setup-walkthrough.md"

RG="$(gh variable get AZURE_RESOURCE_GROUP -R "$REPO" 2>/dev/null || echo rg-hoss-prod)"
FQDN="$(az containerapp show --subscription "$SUB_ID" -g "$RG" -n ca-hoss-web-prod \
  --query properties.configuration.ingress.fqdn -o tsv 2>/dev/null || true)"
step "Hoss is deployed${FQDN:+: https://$FQDN}"
