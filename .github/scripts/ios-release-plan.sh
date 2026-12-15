#!/usr/bin/env bash
# iOS release, step 1 (no secrets): refuse to build or upload unless every piece of the TestFlight gate is in place.
#
# GitHub creates an environment that a workflow names but that does not exist, on first use and WITHOUT protection. So
# before the job that is given the secrets runs, this reads its environment through the API and fails closed:
#   ios-signing  (the certificate, the profile and the .p8 upload key)  must deploy from main only
# and the three repository variables must be set and well-formed. docs/ios-release.md has the setup.
# There is no approval step: TestFlight builds reach only the owner's internal testers. An environment checked with
# "no" that still has a required reviewer is a warning, not a failure: the release waits for that approval before it
# gets a macOS runner, until the owner removes the reviewer.
#
# testflight-status.yml runs the same gate for its own environment: ENVIRONMENTS="testflight-status:no" (the processing
# check's copy of the key, no reviewer, main only).
#
# Inputs (env): REPO (owner/name), ASC_KEY_ID, ASC_ISSUER_ID, IOS_BUNDLE_ID; gh authenticated (GH_TOKEN);
#   ENVIRONMENTS: the environments to check, as name:yes|no (yes = needs a required reviewer), space-separated
#   (default "ios-signing:no").
# Outputs: bundle_id (stdout and $GITHUB_OUTPUT); a table in $GITHUB_STEP_SUMMARY.
set -euo pipefail

REPO="${REPO:?REPO is required (owner/name)}"
ASC_KEY_ID="${ASC_KEY_ID:-}"
ASC_ISSUER_ID="${ASC_ISSUER_ID:-}"
IOS_BUNDLE_ID="${IOS_BUNDLE_ID:-}"
ENVIRONMENTS="${ENVIRONMENTS:-ios-signing:no}"
readonly RUNBOOK="docs/ios-release.md"

problems=()
problem() { problems+=("$1"); echo "::error title=iOS release gate::$1 ($RUNBOOK)" >&2; }
warnings=()
warning() { warnings+=("$1"); echo "::warning title=iOS release gate::$1 ($RUNBOOK)" >&2; }

# ── Repository variables ───────────────────────────────────────────────────────────────────────────────────────────
for name in ASC_KEY_ID ASC_ISSUER_ID IOS_BUNDLE_ID; do
  [ -n "${!name}" ] || problem "Repository variable $name is not set"
done
if [ -n "$ASC_KEY_ID" ] && ! [[ "$ASC_KEY_ID" =~ ^[A-Z0-9]{8,12}$ ]]; then problem "ASC_KEY_ID is not an App Store Connect key id"; fi
if [ -n "$ASC_ISSUER_ID" ] && ! [[ "$ASC_ISSUER_ID" =~ ^[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}$ ]]; then
  problem "ASC_ISSUER_ID is not a UUID"
fi
if [ -n "$IOS_BUNDLE_ID" ] && ! [[ "$IOS_BUNDLE_ID" =~ ^[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)+$ ]]; then problem "IOS_BUNDLE_ID is not a bundle id"; fi

# ── Environments ───────────────────────────────────────────────────────────────────────────────────────────────────
# main_only <env>: 0 when the environment deploys from exactly one branch policy, the branch `main`.
main_only() {
  local env_json="$1" name="$2" custom policies
  if [ "$(jq -r '.deployment_branch_policy == null' <<<"$env_json")" = true ]; then return 1; fi
  custom="$(jq -r '.deployment_branch_policy.custom_branch_policies' <<<"$env_json")"
  [ "$custom" = true ] || return 1    # "protected branches" would admit any branch someone later protects
  policies="$(gh api "repos/$REPO/environments/$name/deployment-branch-policies" 2>/dev/null)" || return 1
  [ "$(jq -c '[.branch_policies[] | {name, type: (.type // "branch")}]' <<<"$policies")" = '[{"name":"main","type":"branch"}]' ]
}

# check_environment <name> <needs a reviewer: yes|no>
check_environment() {
  local name="$1" reviewer="$2" env_json reviewers
  if ! env_json="$(gh api "repos/$REPO/environments/$name" 2>/dev/null)"; then
    problem "Environment '$name' does not exist. Create it (with its protection) before setting its secrets"
    return
  fi
  reviewers="$(jq '[.protection_rules[]? | select(.type == "required_reviewers")] | length' <<<"$env_json")"
  if [ "$reviewer" = yes ]; then
    [ "$reviewers" -ge 1 ] || problem "Environment '$name' has no required reviewer, so an upload would not wait for approval"
  elif [ "$reviewers" -ge 1 ]; then
    warning "Environment '$name' still has a required reviewer: this run waits for that approval before it gets a runner. Remove the reviewer"
  fi
  main_only "$env_json" "$name" || problem "Environment '$name' must allow deployments from the branch main only (a custom branch policy: main)"
}

for entry in $ENVIRONMENTS; do
  [[ "$entry" =~ ^[a-z0-9-]+:(yes|no)$ ]] || { problem "ENVIRONMENTS entry '$entry' is not name:yes|no"; continue; }
  check_environment "${entry%%:*}" "${entry##*:}"
done

if [ "${#problems[@]}" -gt 0 ]; then
  if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
    { echo "### iOS release gate: not ready (environments checked: $ENVIRONMENTS)"; echo; for p in "${problems[@]}"; do echo "- $p"; done
      echo; echo "Setup: \`$RUNBOOK\`."; } >> "$GITHUB_STEP_SUMMARY"
  fi
  exit 1
fi

echo "bundle_id=$IOS_BUNDLE_ID"
if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "bundle_id=$IOS_BUNDLE_ID" >> "$GITHUB_OUTPUT"; fi
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  {
    echo "### iOS release plan"
    echo
    echo "| Check | |"
    echo "|---|---|"
    echo "| Bundle id | \`$IOS_BUNDLE_ID\` |"
    echo "| App Store Connect key | \`$ASC_KEY_ID\` |"
    for entry in $ENVIRONMENTS; do
      if [ "${entry##*:}" = yes ]; then echo "| \`${entry%%:*}\`: required reviewer, main only | ✅ |"
      else echo "| \`${entry%%:*}\`: main only | ✅ |"; fi
    done
    for w in "${warnings[@]}"; do echo "| ⚠️ $w | |"; done
    if [ "$ENVIRONMENTS" = "ios-signing:no" ]; then
      echo
      echo "One macOS job runs next: the render check (when needed, below), the signed build, then the TestFlight upload, each only if the"
      echo "step before it passed."
    fi
  } >> "$GITHUB_STEP_SUMMARY"
fi
