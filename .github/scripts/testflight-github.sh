#!/usr/bin/env bash
# A TestFlight build on GitHub (docs/release-notes.md), run by testflight-status.yml after the release run uploaded it:
#
#   announce   the pre-release "TestFlight <version> (build <N>)", tag testflight-build-<N> on the commit it was built
#              from, its body the state line, the range and the notes (release-notes.sh's notes.md); then each pull
#              request in it (and the issues they close) gets its TestFlight line and the released:testflight label
#              (release-links.sh). State: uploaded, Apple is processing it. Running it again updates the same release.
#   state      once the processing check has ended: the state line of the release and of every linked comment
#              becomes ready for testers / processing failed / held for export compliance / still processing /
#              unknown, from CHECK_RESULT (the check job's result) and the check's processing_state and beta_state.
#
# GitHub refusing anything is a warning: the build was uploaded already, and this never fails it.
# Inputs (env): REPO, BUILD_NUMBER, DISPLAY_VERSION, PRS (space-separated), RUN_URL (this workflow run);
#   announce: HEAD_SHA, NOTES_FILE, PREVIOUS_BUILD (optional); state: CHECK_RESULT, PROCESSING_STATE, BETA_STATE.
#   gh authenticated (GH_TOKEN with contents: write, issues: write, pull-requests: write).
# Outputs: release_url (stdout and $GITHUB_OUTPUT). Tested by tests/scripts/release-links.test.sh (fake gh).
set -euo pipefail

die() { echo "::error title=TestFlight on GitHub::$*" >&2; exit 1; }
warn() { echo "::warning title=TestFlight on GitHub::$*"; }
emit() {
  echo "$1=$2"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$1=$2" >> "$GITHUB_OUTPUT"; fi
}

MODE="${1:-}"
REPO="${REPO:-}"
BUILD_NUMBER="${BUILD_NUMBER:-}"
DISPLAY_VERSION="${DISPLAY_VERSION:-1.0.1}"
PRS="${PRS:-}"
RUN_URL="${RUN_URL:-}"
[[ "$REPO" =~ ^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$ ]] || die "REPO must be owner/name, got '$REPO'"
[[ "$BUILD_NUMBER" =~ ^[0-9]+$ ]] || die "BUILD_NUMBER must be a whole number, got '$BUILD_NUMBER'"
[[ "$DISPLAY_VERSION" =~ ^[0-9]+(\.[0-9]+){0,2}$ ]] || die "DISPLAY_VERSION must be like 1.0, got '$DISPLAY_VERSION'"

readonly STATE_MARKER="<!-- testflight-state -->"
tag="testflight-build-$BUILD_NUMBER"
name="TestFlight $DISPLAY_VERSION (build $BUILD_NUMBER)"
now="$(date -u '+%Y-%m-%d %H:%M UTC')"
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
here="$(dirname "${BASH_SOURCE[0]}")"

state_text() {
  local result="${CHECK_RESULT:-}" ps="${PROCESSING_STATE:-}" beta="${BETA_STATE:-}"
  if [ "$result" = success ]; then echo "✅ ready for testers"; return; fi
  case "$ps" in FAILED|INVALID) echo "❌ processing failed at Apple ($ps)"; return ;; esac
  if [ "$beta" = MISSING_EXPORT_COMPLIANCE ]; then echo "⚠️ processed, held for export compliance"; return; fi
  if [ -n "$beta" ]; then echo "⚠️ processed, TestFlight says $beta"; return; fi
  case "$ps" in
    PROCESSING|NOT_LISTED_YET) echo "⏳ still processing at Apple after the wait ($ps): TestFlight usually offers it on its own"; return ;;
  esac
  echo "❔ unknown: the processing check did not report a state"
}
state_line() { # state_line <state text>
  printf '%s**State:** %s · %s%s' "$STATE_MARKER" "$1" "$now" "${RUN_URL:+ · [run]($RUN_URL)}"
}

link() { # link <state text> <release url>
  REPO="$REPO" CHANNEL=testflight PRS="$PRS" LINE="[$DISPLAY_VERSION (build $BUILD_NUMBER)]($2) · $1 · $now" \
    bash "$here/release-links.sh" || warn "the pull request links failed (above)"
}

release=""
if ! release="$(gh api "repos/$REPO/releases/tags/$tag" 2>"$work/err")"; then
  grep -q '404' "$work/err" || warn "could not read the release $tag: $(cat "$work/err")"
  release=""
fi
url=""; [ -z "$release" ] || url="$(jq -r '.html_url // empty' <<<"$release")"

case "$MODE" in
  announce)
    HEAD_SHA="${HEAD_SHA:-}"; NOTES_FILE="${NOTES_FILE:-}"; PREVIOUS_BUILD="${PREVIOUS_BUILD:-}"
    [[ "$HEAD_SHA" =~ ^[0-9a-f]{40}$ ]] || die "HEAD_SHA must be a full commit sha"
    state="⏳ uploaded, Apple is processing it"
    {
      state_line "$state"; echo; echo
      echo "Built from \`${HEAD_SHA:0:7}\`$([ -z "$PREVIOUS_BUILD" ] || echo " · the changes since build $PREVIOUS_BUILD")."
      echo "Internal testers get it in the TestFlight app once Apple has processed it."
      echo
      if [ -f "$NOTES_FILE" ]; then cat "$NOTES_FILE"; else echo "(no notes)"; fi
    } > "$work/body.md"
    out=""
    if [ -n "$release" ]; then
      jq -n --rawfile b "$work/body.md" --arg n "$name" '{name: $n, body: $b}' > "$work/release.json"
      out="$(gh api -X PATCH "repos/$REPO/releases/$(jq -r .id <<<"$release")" --input "$work/release.json" 2>"$work/err")" \
        || warn "could not update the release $tag: $(cat "$work/err")"
    else
      jq -n --rawfile b "$work/body.md" --arg n "$name" --arg t "$tag" --arg sha "$HEAD_SHA" \
        '{tag_name: $t, target_commitish: $sha, name: $n, body: $b, prerelease: true, make_latest: "false"}' > "$work/release.json"
      out="$(gh api -X POST "repos/$REPO/releases" --input "$work/release.json" 2>"$work/err")" \
        || warn "could not create the release $tag: $(cat "$work/err")"
    fi
    url=""; [ -z "${out:-}" ] || url="$(jq -r '.html_url // empty' <<<"$out" 2>/dev/null || true)"
    url="${url:-${RUN_URL:-https://github.com/$REPO/releases}}"
    emit release_url "$url"
    link "$state" "$url"
    ;;
  state)
    state="$(state_text)"
    if [ -n "$release" ]; then
      jq -r '.body // ""' <<<"$release" > "$work/old.md"
      { state_line "$state"; echo; } > "$work/line.md"
      awk -v m="$STATE_MARKER" -v f="$work/line.md" 'index($0, m) == 1 { while ((getline l < f) > 0) print l; next } { print }' \
        "$work/old.md" > "$work/body.md"
      jq -n --rawfile b "$work/body.md" '{body: $b}' > "$work/release.json"
      gh api -X PATCH "repos/$REPO/releases/$(jq -r .id <<<"$release")" --input "$work/release.json" >/dev/null 2>"$work/err" \
        || warn "could not update the release $tag: $(cat "$work/err")"
    else
      warn "no release $tag to update (did the announce job run?)"
    fi
    url="${url:-${RUN_URL:-https://github.com/$REPO/releases}}"
    emit release_url "$url"
    link "$state" "$url"
    ;;
  *) die "usage: testflight-github.sh announce|state" ;;
esac
echo "$name: $state"
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then echo "**$name:** $state · [release]($url)" >> "$GITHUB_STEP_SUMMARY"; fi
