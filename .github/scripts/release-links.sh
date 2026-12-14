#!/usr/bin/env bash
# Where a change shipped, on GitHub (docs/release-notes.md): for each pull request, and each issue it closes
# (closingIssuesReferences: "Closes #N" and the issues linked by hand), ONE comment the release workflows keep up to
# date, and a label. The comment holds one line per channel; a channel only ever replaces its own line:
#
#   <!-- hoss-release-status -->
#   **Where this shipped** (kept up to date by the release workflows)
#
#   - **Production:** deployed by [CD - Deploy run 88](...) · 2026-12-14 15:02 UTC · `abc1234` <!-- release:prod -->
#   - **TestFlight:** [1.0 (build 42)](...) · ✅ ready for testers · 2026-12-14 15:40 UTC <!-- release:testflight -->
#
# The comment is found by its marker among comments written by a bot (the workflow's GITHUB_TOKEN), edited in place.
# Labels: released:prod, released:testflight (created once, if missing).
# A link GitHub refuses is a warning: this never fails the release it describes. Bad inputs fail.
#
# Inputs (env): REPO, CHANNEL (prod|testflight), LINE (the line's text after its label; markdown), PRS (space-separated
#   pull request numbers), SKIP_LABELLED (true: leave a pull request that already has the label alone, default false);
#   gh authenticated (GH_TOKEN with issues: write and pull-requests: write).
# Tested by tests/scripts/release-links.test.sh (fake gh).
set -euo pipefail

die() { echo "::error title=Release links::$*" >&2; exit 1; }
warn() { echo "::warning title=Release links::$*"; }

REPO="${REPO:-}"
CHANNEL="${CHANNEL:-}"
LINE="${LINE:-}"
PRS="${PRS:-}"
SKIP_LABELLED="${SKIP_LABELLED:-false}"
[[ "$REPO" =~ ^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$ ]] || die "REPO must be owner/name, got '$REPO'"
case "$CHANNEL" in
  prod) channel_label="Production" ;;
  testflight) channel_label="TestFlight" ;;
  *) die "CHANNEL must be prod or testflight, got '$CHANNEL'" ;;
esac
read -r -a prs <<<"$PRS" || true
for n in "${prs[@]}"; do [[ "$n" =~ ^[0-9]+$ ]] || die "PRS must be pull request numbers, got '$n'"; done
[ -n "$LINE" ] || [ "${#prs[@]}" = 0 ] || die "LINE is required"

readonly MARKER="<!-- hoss-release-status -->"
readonly LABEL="released:$CHANNEL"
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
summary=()

if [ "${#prs[@]}" = 0 ]; then
  echo "No pull requests to link."
  if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then echo "No pull requests to link ($channel_label)." >> "$GITHUB_STEP_SUMMARY"; fi
  exit 0
fi

# render <old body> <new line>: the comment with this channel's line replaced, the other channel's kept, prod first.
render() {
  local old="$1" mine="- **$channel_label:** $2 <!-- release:$CHANNEL -->" prod tf
  prod="$(grep -F '<!-- release:prod -->' <<<"$old" | head -1 || true)"
  tf="$(grep -F '<!-- release:testflight -->' <<<"$old" | head -1 || true)"
  if [ "$CHANNEL" = prod ]; then prod="$mine"; else tf="$mine"; fi
  printf '%s\n**Where this shipped** (kept up to date by the release workflows)\n\n' "$MARKER"
  [ -z "$prod" ] || printf '%s\n' "$prod"
  [ -z "$tf" ] || printf '%s\n' "$tf"
}

upsert() { # upsert <issue or PR number> <line>: 0 when written
  local n="$1" line="$2" comments id old
  if ! comments="$(gh api --paginate "repos/$REPO/issues/$n/comments" 2>"$work/err" | jq -s 'add // []')"; then
    warn "could not read the comments of #$n: $(cat "$work/err")"; return 1
  fi
  id="$(jq -r --arg m "$MARKER" '[.[] | select(.user.type == "Bot" and (.body // "" | contains($m)))][0].id // empty' <<<"$comments")"
  old="$(jq -r --arg m "$MARKER" '[.[] | select(.user.type == "Bot" and (.body // "" | contains($m)))][0].body // ""' <<<"$comments")"
  jq -n --arg b "$(render "$old" "$line")" '{body: $b}' > "$work/body.json"
  if [ -n "$id" ]; then
    gh api -X PATCH "repos/$REPO/issues/comments/$id" --input "$work/body.json" >/dev/null 2>"$work/err" \
      || { warn "could not update the release comment on #$n: $(cat "$work/err")"; return 1; }
  else
    gh api -X POST "repos/$REPO/issues/$n/comments" --input "$work/body.json" >/dev/null 2>"$work/err" \
      || { warn "could not comment on #$n: $(cat "$work/err")"; return 1; }
  fi
}

label() { # label <number>
  jq -n --arg l "$LABEL" '{labels: [$l]}' > "$work/labels.json"
  gh api -X POST "repos/$REPO/issues/$1/labels" --input "$work/labels.json" >/dev/null 2>"$work/err" \
    || warn "could not label #$1 $LABEL: $(cat "$work/err")"
}

# The label, once.
if ! gh api "repos/$REPO/labels/${LABEL/:/%3A}" >/dev/null 2>&1; then
  color=0e8a16; [ "$CHANNEL" = prod ] || color=1d76db
  jq -n --arg n "$LABEL" --arg c "$color" --arg d "Shipped: $channel_label (set by the release workflows)" \
    '{name: $n, color: $c, description: $d}' > "$work/label.json"
  gh api -X POST "repos/$REPO/labels" --input "$work/label.json" >/dev/null 2>"$work/err" \
    || warn "could not create the label $LABEL: $(cat "$work/err")"
fi

# shellcheck disable=SC2016 # GraphQL variables, not shell ones
readonly QUERY='query($owner: String!, $name: String!, $number: Int!) {
  repository(owner: $owner, name: $name) { pullRequest(number: $number) {
    closingIssuesReferences(first: 25) { nodes { number } } } } }'

for n in "${prs[@]}"; do
  if [ "$SKIP_LABELLED" = true ]; then
    if labels="$(gh api "repos/$REPO/issues/$n/labels" 2>/dev/null)" && jq -e --arg l "$LABEL" 'any(.[]; .name == $l)' <<<"$labels" >/dev/null; then
      echo "#$n already has $LABEL: left as it is."; continue
    fi
  fi
  if upsert "$n" "$LINE"; then summary+=("#$n"); fi
  label "$n"
  if ! closes="$(gh api graphql -f query="$QUERY" -f owner="${REPO%%/*}" -f name="${REPO#*/}" -F number="$n" 2>"$work/err")"; then
    warn "could not read the issues #$n closes: $(cat "$work/err")"; continue
  fi
  for issue in $(jq -r '.data.repository.pullRequest.closingIssuesReferences.nodes[]?.number' <<<"$closes"); do
    if upsert "$issue" "$LINE (via #$n)"; then summary+=("#$issue (via #$n)"); fi
    label "$issue"
  done
done

echo "$channel_label links: ${summary[*]:-none}"
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  { echo "### Where this shipped: $channel_label"; echo
    echo "$LINE"; echo
    if [ "${#summary[@]}" -gt 0 ]; then printf -- '- %s\n' "${summary[@]}"; else echo "No comment written."; fi
  } >> "$GITHUB_STEP_SUMMARY"
fi
