#!/usr/bin/env bash
# hoss-owner.sh: every Hoss setup step only the repository owner can do, self-contained.
# Runs on macOS (bash 3.2+) or Linux. Fetches what it needs: Homebrew packages (asks first) and its own copy of the
# repo (~/.cache/hoss-owner/hoss, kept up to date) for the steps that need repo files.
#
#   bash infra/scripts/hoss-owner.sh status            what is done and what is left (read-only; run this first)
#   bash infra/scripts/hoss-owner.sh <step> [options]  run one step; every step is safe to run again
#   bash infra/scripts/hoss-owner.sh all               every open step in order, asking before each
#
# Steps:
#   release-key     the App Store Connect key (ASC_API_KEY_P8, from your .p8 file) in ios-signing, where the one
#                   macOS release job uploads (PR #155), and in testflight-status (main only), which waits for
#                   Apple's processing
#                     --p8 PATH       the AuthKey_<id>.p8 file (default: searched in ~/Downloads, ~/private_keys,
#                                     ~/.private_keys, ~/.appstoreconnect/private_keys)
#                     --new-key-id ID only for a NEW key: also updates the ASC_KEY_ID variable
#   old-env         after PR #155 is merged: delete the unused 'testflight' environment (its reviewer gated uploads)
#   shots-branch    delete the leftover branch claude/hoss-trump-mark-shots
#   security        Dependabot alerts on, CodeQL "default setup" off
#   dev             dev environment rg-hoss-dev (Azure sign-in; first dev deploy ~15-25 min)
#   inbox-key       feedback inbox key (no Azure sign-in), then a production redeploy
#   privacy         the 8 facts for /privacy and /support; opens a PR (facts from prompts or HOSS_FACT_* variables)
#
# Lines starting "HUMAN:" mean a person has to act (sign in, approve, type personal details). Lines starting
# "BROWSER:" name a page an agent with browser access can open to get there first. The script never prints a secret.
set -euo pipefail

REPO=david-acm/hoss
CACHE="${HOSS_OWNER_CACHE:-$HOME/.cache/hoss-owner}"
CHECKOUT="$CACHE/hoss"
YES="${HOSS_YES:-}"            # HOSS_YES=1 answers yes to every "Run this step?" (agents); never to destructive ones

step()  { printf '\n\033[1m== %s ==\033[0m\n' "$1"; }
human() { printf '\033[33mHUMAN:\033[0m %s\n' "$1"; }
browse(){ printf '\033[36mBROWSER:\033[0m %s\n' "$1"; }
ok()    { printf '  \033[32mok\033[0m  %s\n' "$1"; }
todo()  { printf '  \033[31mto do\033[0m  %s\n' "$1"; }
die()   { printf '\033[31mERROR:\033[0m %s\n' "$1" >&2; exit 1; }
ask()   { [ -n "$YES" ] && return 0; printf '%s [y/N] ' "$1"; read -r a; [ "$a" = y ] || [ "$a" = Y ]; }
ask_strict() { printf '%s [y/N] ' "$1"; read -r a; [ "$a" = y ] || [ "$a" = Y ]; }

# ---------------------------------------------------------------- prerequisites
need_tool() { # need_tool CMD BREW_FORMULA
  command -v "$1" >/dev/null && return 0
  if command -v brew >/dev/null; then
    ask "Missing '$1'. Install it with 'brew install $2'?" || die "'$1' is needed for this step."
    brew install "$2"
  else
    die "'$1' is missing. Install Homebrew (https://brew.sh) or $2, then run again."
  fi
}

need_gh() {
  need_tool gh gh
  if ! gh auth status >/dev/null 2>&1; then
    human "Sign in to GitHub as the owner of $REPO (device code flow)."
    browse "https://github.com/login/device  (enter the code gh prints; the owner approves)"
    gh auth login --hostname github.com --git-protocol https --web --scopes repo,workflow
  fi
  local scopes
  scopes="$(gh auth status 2>&1 | grep -i 'token scopes' || true)"
  case "$scopes" in *workflow*) ;; *)
    human "gh needs the 'workflow' scope."; browse "https://github.com/login/device"
    gh auth refresh --hostname github.com --scopes repo,workflow ;;
  esac
  [ "$(gh api "repos/$REPO" --jq .permissions.admin 2>/dev/null)" = true ] || die "This gh account is not an admin of $REPO."
}

need_az() {
  need_tool az azure-cli
  if ! az account show >/dev/null 2>&1; then
    human "Sign in to Azure with the account that owns the Hoss subscription."
    browse "https://microsoft.com/devicelogin  (enter the code az prints; the owner signs in and approves MFA)"
    az login --use-device-code >/dev/null
  fi
}

need_checkout() {
  need_tool git git
  if [ -d "$CHECKOUT/.git" ]; then
    git -C "$CHECKOUT" fetch -q origin main
    git -C "$CHECKOUT" checkout -q main
    git -C "$CHECKOUT" reset -q --hard origin/main   # the cache is this script's own copy, never your work
  else
    mkdir -p "$CACHE"
    gh repo clone "$REPO" "$CHECKOUT" -- -q
  fi
}

# ---------------------------------------------------------------- helpers
env_exists()   { gh api "repos/$REPO/environments/$1" >/dev/null 2>&1; }
env_reviewers(){ gh api "repos/$REPO/environments/$1" --jq '[.protection_rules[]? | select(.type=="required_reviewers") | .reviewers[].reviewer.login] | join(",")' 2>/dev/null; }
env_branches() { gh api "repos/$REPO/environments/$1/deployment-branch-policies" --jq '[.branch_policies[].name] | join(",")' 2>/dev/null || true; }
env_has_secret(){ gh api "repos/$REPO/environments/$1/secrets" --jq '.secrets[].name' 2>/dev/null | grep -qx "$2"; }

make_env() { # make_env NAME REVIEWERS_JSON  -> main-only environment
  gh api --method PUT "repos/$REPO/environments/$1" --input - >/dev/null <<JSON
{"reviewers": $2, "deployment_branch_policy": {"protected_branches": false, "custom_branch_policies": true}}
JSON
  env_branches "$1" | tr ',' '\n' | grep -qx main ||
    gh api --method POST "repos/$REPO/environments/$1/deployment-branch-policies" -f name=main -f type=branch >/dev/null
  echo "  $1: reviewers [$(env_reviewers "$1")], branches [$(env_branches "$1")]"
}

find_p8() { # find_p8 KEY_ID -> path or empty
  local d
  for d in "$HOME/Downloads" "$HOME/private_keys" "$HOME/.private_keys" "$HOME/.appstoreconnect/private_keys" .; do
    [ -f "$d/AuthKey_$1.p8" ] && { echo "$d/AuthKey_$1.p8"; return; }
  done
}

# ---------------------------------------------------------------- steps
do_status() {
  need_gh
  step "Status of the owner items for $REPO"
  if env_has_secret ios-signing ASC_API_KEY_P8 && env_exists testflight-status && [ "$(env_branches testflight-status)" = main ] \
     && env_has_secret testflight-status ASC_API_KEY_P8
  then ok "release key set in ios-signing and testflight-status (main only)"
  else todo "release key                -> bash infra/scripts/hoss-owner.sh release-key"; fi
  if [ -n "$(env_reviewers ios-signing)" ]; then todo "ios-signing has a required reviewer: every release would wait for it (remove it in Settings > Environments)"; fi
  local merged; merged="$(gh api "repos/$REPO/pulls/155" --jq .merged 2>/dev/null || echo false)"
  if env_exists testflight; then
    if [ "$merged" = true ]; then todo "unused environment 'testflight' -> bash infra/scripts/hoss-owner.sh old-env"
    else echo "  wait   old-env: only after PR #155 is merged (it is not yet)"; fi
  else ok "old 'testflight' environment gone"; fi
  if gh api "repos/$REPO/git/ref/heads/claude/hoss-trump-mark-shots" >/dev/null 2>&1
  then todo "branch claude/hoss-trump-mark-shots -> bash infra/scripts/hoss-owner.sh shots-branch"
  else ok "branch claude/hoss-trump-mark-shots deleted"; fi
  if gh api "repos/$REPO/vulnerability-alerts" >/dev/null 2>&1; then ok "Dependabot alerts on"
  else todo "Dependabot alerts           -> bash infra/scripts/hoss-owner.sh security"; fi
  if env_exists dev; then ok "GitHub environment 'dev' exists (dev setup ran)"
  else todo "dev environment (optional) -> bash infra/scripts/hoss-owner.sh dev"; fi
  if gh secret list -R "$REPO" | cut -f1 | grep -qx FEEDBACK_INBOX_KEY; then ok "feedback inbox key set (FEEDBACK_INBOX_KEY)"
  else todo "feedback inbox (optional)  -> bash infra/scripts/hoss-owner.sh inbox-key"; fi
  local nulls
  nulls="$(gh api "repos/$REPO/contents/src/Hoss.Ui/Pages/Legal/OwnerDetails.cs" --jq .content | base64 --decode | grep -c '= null;' || true)"
  if [ "${nulls:-0}" = 0 ]; then ok "privacy page facts filled in"
  else todo "privacy page facts ($nulls of 8 missing; needed before a public store release) -> bash infra/scripts/hoss-owner.sh privacy"; fi
}

do_release_key() {
  need_gh
  local p8="" new_id=""
  while [ $# -gt 0 ]; do case "$1" in
    --p8) p8="${2:?}"; shift 2 ;; --new-key-id) new_id="${2:?}"; shift 2 ;; *) die "release-key: unknown option $1" ;;
  esac; done
  step "Release key: ASC_API_KEY_P8 in ios-signing (uploads) and testflight-status (processing check)"
  local key_id; key_id="${new_id:-$(gh variable get ASC_KEY_ID -R "$REPO" 2>/dev/null || true)}"
  [ -n "$key_id" ] || die "Repository variable ASC_KEY_ID is not set; the TestFlight setup isn't finished."
  [ -n "$p8" ] || p8="$(find_p8 "$key_id")"
  if [ -z "$p8" ] || [ ! -f "$p8" ]; then
    echo "  No AuthKey_$key_id.p8 found. Apple lets you download a key only once, and GitHub can't give it back."
    echo "  Either find the file (password manager, backup) and run:  bash infra/scripts/hoss-owner.sh release-key --p8 /path/AuthKey_$key_id.p8"
    echo "  or make a new key, which then replaces the key in both places:"
    browse "https://appstoreconnect.apple.com/access/integrations/api  -> Team Keys -> + -> name 'hoss-ci', the same role as"
    echo "           key $key_id (shown in the list) -> Generate -> Download API Key (one time only) -> note its Key ID"
    human "If App Store Connect asks you to confirm or accept terms, do that; the download is one-time."
    echo "  Then run:  bash infra/scripts/hoss-owner.sh release-key --p8 ~/Downloads/AuthKey_<NEWID>.p8 --new-key-id <NEWID>"
    exit 2
  fi
  grep -q 'BEGIN PRIVATE KEY' "$p8" || die "$p8 doesn't look like an App Store Connect .p8 key."
  env_exists ios-signing || die "Environment ios-signing doesn't exist; the TestFlight signing setup isn't finished."
  ask "Set ASC_API_KEY_P8 from $(basename "$p8") in ios-signing and testflight-status?" || { echo "Skipped."; return; }
  gh secret set ASC_API_KEY_P8 --env ios-signing -R "$REPO" < "$p8"
  echo "  ios-signing: ASC_API_KEY_P8 set."
  make_env testflight-status "[]"
  gh secret set ASC_API_KEY_P8 --env testflight-status -R "$REPO" < "$p8"
  echo "  testflight-status: ASC_API_KEY_P8 set."
  [ -z "$(env_reviewers ios-signing)" ] || echo "  NOTE: ios-signing has a required reviewer; every release will wait for it. Remove it in Settings > Environments."
  if [ -n "$new_id" ]; then
    gh variable set ASC_KEY_ID -R "$REPO" --body "$new_id"
    echo "  ASC_KEY_ID is now $new_id."
    echo "  You may revoke the old key in App Store Connect once a release has uploaded with the new one."
  fi
  echo "  Keep the .p8 in your password manager; then delete the file: rm -P '$p8'"
}

do_old_env() {
  need_gh
  step "Delete the unused 'testflight' environment (releases upload from ios-signing since PR #155)"
  [ "$(gh api "repos/$REPO/pulls/155" --jq .merged)" = true ] || die "PR #155 isn't merged yet; do this after it is."
  env_has_secret ios-signing ASC_API_KEY_P8 || die "Set the key in ios-signing first: bash infra/scripts/hoss-owner.sh release-key"
  env_exists testflight || { echo "  Already gone."; return; }
  waiting=$(gh api "repos/$REPO/actions/runs?status=waiting&per_page=20" --jq '.workflow_runs[].id' | while read -r id; do
    gh api "repos/$REPO/actions/runs/$id/pending_deployments" --jq '.[].environment.name' | grep -qx testflight && echo "$id"; done)
  [ -z "$waiting" ] || die "A release is still waiting to upload through 'testflight' (run $waiting): approve or reject it first."
  ask_strict "Delete the 'testflight' environment and its secret copy? (no workflow uses it any more)" || { echo "Skipped."; return; }
  gh api --method DELETE "repos/$REPO/environments/testflight" && echo "  Deleted."
}

do_shots_branch() {
  need_gh
  step "Delete branch claude/hoss-trump-mark-shots (only #143's PR screenshots)"
  gh api "repos/$REPO/git/ref/heads/claude/hoss-trump-mark-shots" >/dev/null 2>&1 || { echo "  Already gone."; return; }
  ask_strict "Delete it? (#143's PR page loses its screenshots)" || { echo "Skipped."; return; }
  gh api --method DELETE "repos/$REPO/git/refs/heads/claude/hoss-trump-mark-shots" && echo "  Deleted."
}

do_security() {
  need_gh
  step "Repo security settings"
  ask "Turn on Dependabot alerts and make sure CodeQL 'default setup' is off?" || { echo "Skipped."; return; }
  gh api -X PUT "repos/$REPO/vulnerability-alerts" >/dev/null && echo "  Dependabot alerts: on."
  local state; state="$(gh api "repos/$REPO/code-scanning/default-setup" --jq .state 2>/dev/null || echo unknown)"
  if [ "$state" = configured ]; then
    gh api -X PATCH "repos/$REPO/code-scanning/default-setup" -f state=not-configured >/dev/null
    echo "  CodeQL default setup: turned off (the repo's own workflow does the scanning)."
  else echo "  CodeQL default setup: '$state', nothing to change."; fi
}

do_dev() {
  need_gh; need_az; need_checkout
  step "Dev environment (rg-hoss-dev, deployed by hand from any branch)"
  ask "Set it up now? (GitHub 'dev' environment + Azure identity; the first dev deploy takes ~15-25 min)" || { echo "Skipped."; return; }
  (cd "$CHECKOUT" && infra/scripts/owner-setup.sh --dev)
}

do_inbox_key() {
  need_gh; need_checkout; need_tool openssl openssl
  step "Feedback inbox key (/feedback-inbox)"
  ask "Create the inbox key and redeploy production so the inbox turns on?" || { echo "Skipped."; return; }
  (cd "$CHECKOUT" && infra/scripts/owner-setup.sh --inbox-key)
  gh workflow run deploy.yml -R "$REPO" --ref main
  echo "  Production redeploy started (watch: gh run watch -R $REPO)."
  echo "  The key is in ~/.hoss-feedback-inbox-key (never shown here). Open the inbox at /feedback-inbox#key=<that key>."
}

do_privacy() {
  need_gh; need_checkout; need_tool perl perl
  step "Privacy and support page facts (src/Hoss.Ui/Pages/Legal/OwnerDetails.cs)"
  human "These are the owner's legal details: only the owner types or confirms them."
  ask "Enter the 8 facts now? (opens a PR; nothing goes live until it's merged)" || { echo "Skipped."; return; }
  local file="$CHECKOUT/src/Hoss.Ui/Pages/Legal/OwnerDetails.cs" name prompt def v branch changed=0
  while IFS='|' read -r name prompt def; do
    eval "v=\${HOSS_FACT_$name:-}"
    if [ -z "$v" ]; then
      [ "$def" = TODAY ] && def="$(date +'%B %e, %Y' | tr -s ' ')"
      printf '%s%s: ' "$prompt" "${def:+ [$def]}"; read -r v </dev/tty; v="${v:-$def}"
    fi
    [ -n "$v" ] || { echo "  ($name left as a placeholder)"; continue; }
    NAME="$name" VALUE="$v" perl -0pi -e '
      my ($n, $v) = ($ENV{NAME}, $ENV{VALUE}); $v =~ s/\\/\\\\/g; $v =~ s/"/\\"/g;
      s/(public static readonly string\? \Q$n\E = )(?:null|"(?:[^"\\]|\\.)*");/$1"$v";/ or die "no field $n\n";' "$file"
    changed=1
  done <<'FACTS'
OperatorName|Operator or legal entity name|
ContactEmail|Contact email for support and privacy requests|
Jurisdiction|Governing jurisdiction (country, and state if it matters)|
HostingRegion|Hosting region|Central US (Microsoft Azure)
GameDataRetention|How long games, names and feedback are kept|Until deleted on request
TelemetryRetention|How long diagnostics and logs are kept|30 days (the game and usage events, 90 days)
Audience|Intended audience, incl. whether children are intended|Adults and teenagers 13 and over; Hoss is not directed at children under 13
EffectiveDate|Effective date|TODAY
FACTS
  [ "$changed" = 1 ] || { echo "  Nothing entered."; return; }
  git -C "$CHECKOUT" --no-pager diff
  ask_strict "Commit, push and open a PR with these facts?" || { git -C "$CHECKOUT" checkout -q -- .; echo "  Discarded."; return; }
  branch="owner/privacy-facts-$(date +%s)"
  git -C "$CHECKOUT" checkout -q -b "$branch"
  git -C "$CHECKOUT" commit -q -am "Owner facts for the privacy and support pages"
  git -C "$CHECKOUT" push -q -u origin "$branch"
  gh api "repos/$REPO/pulls" -f title="Owner facts for the privacy and support pages" -f head="$branch" -f base=main \
    -f body="The owner's facts for /privacy and /support (OwnerDetails.cs). Placeholders left empty stay highlighted." --jq .html_url
  git -C "$CHECKOUT" checkout -q main
}

do_all() {
  do_status
  do_release_key || true; do_shots_branch; do_security
  [ "$(gh api "repos/$REPO/pulls/155" --jq .merged)" = true ] && do_old_env
  do_dev; do_inbox_key; do_privacy
  do_status
}

cmd="${1:-status}"; [ $# -gt 0 ] && shift
case "$cmd" in
  status) do_status ;; all) do_all ;;
  release-key) do_release_key "$@" ;; old-env) do_old_env ;;
  shots-branch) do_shots_branch ;; security) do_security ;; dev) do_dev ;; inbox-key) do_inbox_key ;;
  privacy) do_privacy ;;
  -h|--help|help) sed -n '2,/^set -euo/p' "$0" | sed '$d' ;;
  *) die "Unknown step '$cmd'. Run: bash infra/scripts/hoss-owner.sh help" ;;
esac
