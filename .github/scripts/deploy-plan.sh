#!/usr/bin/env bash
# Deploy plan (deploy-azure.yml, job `plan`): does this deploy need the infrastructure steps (leave the free offer,
# Bicep, the app identity's database user), or only the image and the roll?
#
# Full, unless every one of these holds (when in doubt, full):
#   - the target is prod (dev and staging always deploy their infrastructure: dev holds whatever branch was deployed
#     last, staging is created afresh for each load run);
#   - not the weekly scheduled run, and not a manual run with full: true;
#   - an earlier run of this workflow on main recorded the infrastructure it applied (the infra job's artifact
#     infra-applied-prod-<fingerprint>), that run's commit is an ancestor of this one, and nothing under infra/ or in
#     the deploy workflows changed between the two;
#   - the inputs Bicep reads outside git (repository variables, the inbox key, the alert email: the fingerprint) are the same.
# The comparison is with the last deploy that recorded its infrastructure, not with the previous commit.
#
# Inputs (env): TARGET (prod|dev|staging), EVENT (github.event_name), FULL (true|false), REPO, RUN_ID (this run), SHA (this
#   commit; run from the checkout with full history), and the fingerprint's inputs: AZURE_LOCATION,
#   AZURE_RESOURCE_GROUP, AZURE_SUBSCRIPTION_ID, SQL_ADMIN_CLIENT_ID, MIN_REPLICAS, DATABASE_SKU, BUDGET_ALERT_EMAIL,
#   AVAILABILITY_TEST, FEEDBACK_INBOX_KEY; gh authenticated (GH_TOKEN with actions: read). ALERT_EMAIL_IS_A_VARIABLE
#   (true|false): the old repository variable is still set. Without the secret that replaced it, prod and dev stop here.
# Outputs: full=true|false, fingerprint (16 hex characters) on stdout and in $GITHUB_OUTPUT; the reason in the summary.
# Tested by tests/scripts/deploy-gate.test.sh (fake gh, a throwaway repository).
set -euo pipefail

TARGET="${TARGET:?TARGET is required (prod|dev|staging)}"
EVENT="${EVENT:-}"
FULL="${FULL:-false}"
REPO="${REPO:-}"
RUN_ID="${RUN_ID:-}"
SHA="${SHA:?SHA is required}"

if [ "$TARGET" != staging ] && [ -z "${BUDGET_ALERT_EMAIL:-}" ] && [ "${ALERT_EMAIL_IS_A_VARIABLE:-false}" = true ]; then
  echo "::error::BUDGET_ALERT_EMAIL is a repository secret now and only the old variable is set. Copy it: gh variable get BUDGET_ALERT_EMAIL -R ${REPO:-<repo>} | gh secret set BUDGET_ALERT_EMAIL -R ${REPO:-<repo>}"
  exit 1
fi

# What reaches Bicep from outside git. The inbox key and the alert email go in only through the hash, never printed.
fingerprint="$(printf '%s\n' "target=$TARGET" "location=${AZURE_LOCATION:-}" "resource_group=${AZURE_RESOURCE_GROUP:-}" \
  "subscription=${AZURE_SUBSCRIPTION_ID:-}" "sql_admin=${SQL_ADMIN_CLIENT_ID:-}" "min_replicas=${MIN_REPLICAS:-}" \
  "database_sku=${DATABASE_SKU:-}" "budget_email=${BUDGET_ALERT_EMAIL:-}" "availability_test=${AVAILABILITY_TEST:-}" \
  "inbox_key=${FEEDBACK_INBOX_KEY:-}" \
  | sha256sum | cut -c1-16)"
# The paths whose change means the infrastructure steps must run.
readonly INFRA_PATHS=(infra .github/workflows/deploy.yml .github/workflows/deploy-azure.yml)

emit() {
  echo "$1=$2"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$1=$2" >> "$GITHUB_OUTPUT"; fi
}
decide() { # decide <true|false> <reason>
  emit fingerprint "$fingerprint"
  emit full "$1"
  local what="infrastructure skipped (image and roll only)"
  [ "$1" = true ] && what="full deploy (infrastructure, then image and roll)"
  echo "Plan: $what: $2"
  if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then echo "**Plan:** $what. $2" >> "$GITHUB_STEP_SUMMARY"; fi
  exit 0
}

[ "$TARGET" = prod ] || decide true "$TARGET always deploys its infrastructure."
[ "$EVENT" != schedule ] || decide true "the weekly scheduled run always deploys the infrastructure."
[ "$FULL" != true ] || decide true "this run was started with full: true."
[ -n "$REPO" ] && [ -n "$RUN_ID" ] || decide true "no repository or run id to look up the last deploy."

# The newest earlier run of this workflow on main that recorded its infrastructure.
self="$(gh api "repos/$REPO/actions/runs/$RUN_ID" 2>/dev/null)" || decide true "could not read this run from GitHub."
workflow_id="$(jq -r '.workflow_id' <<<"$self")"
runs="$(gh api "repos/$REPO/actions/workflows/$workflow_id/runs?branch=main&status=completed&per_page=30" 2>/dev/null)" \
  || decide true "could not list the earlier deploys."
last_sha=""; last_fp=""; last_run=""
while read -r id head; do
  [ -n "$id" ] || continue
  artifacts="$(gh api "repos/$REPO/actions/runs/$id/artifacts?per_page=100" 2>/dev/null)" \
    || decide true "could not read the artifacts of run $id."
  name="$(jq -r '[.artifacts[].name | select(test("^infra-applied-prod-[0-9a-f]{16}$"))] | first // empty' <<<"$artifacts")"
  if [ -n "$name" ]; then last_sha="$head"; last_fp="${name##*-}"; last_run="$id"; break; fi
done < <(jq -r --arg self "$RUN_ID" '.workflow_runs[] | select(.event != "pull_request" and (.id | tostring) != $self)
                                     | "\(.id) \(.head_sha)"' <<<"$runs")

[ -n "$last_sha" ] || decide true "no earlier deploy on main recorded the infrastructure it applied."
[ "$last_fp" = "$fingerprint" ] \
  || decide true "a deploy variable (MIN_REPLICAS, DATABASE_SKU, AVAILABILITY_TEST, AZURE_LOCATION, ...), the alert email or the inbox key changed since run $last_run."
git cat-file -e "${last_sha}^{commit}" 2>/dev/null || decide true "the last deploy's commit ${last_sha:0:7} is not in this history."
git merge-base --is-ancestor "$last_sha" "$SHA" 2>/dev/null \
  || decide true "the last deploy's commit ${last_sha:0:7} is not an ancestor of ${SHA:0:7}."
changed="$(git diff --name-only "$last_sha" "$SHA" -- "${INFRA_PATHS[@]}")"
[ -z "$changed" ] || decide true "changed since the last deploy (${last_sha:0:7}, run $last_run): $(tr '\n' ' ' <<<"$changed")"
decide false "nothing under infra/ or in the deploy workflows changed since the last deploy (${last_sha:0:7}, run $last_run)."
