#!/usr/bin/env bash
# TestFlight's test information for a build, through the App Store Connect API (docs/release-notes.md), run by
# testflight-status.yml's check job (environment testflight-status, the key's copy):
#   - the build's "What to Test" (betaBuildLocalizations.whatsNew, locale LOCALE): release-notes.sh's whats-new.txt,
#     at most 4000 characters. Waits up to WAIT_SECONDS for Apple to list the build (it does a few minutes after the
#     upload, while still processing). Created, or edited when it differs.
#   - the app's beta description (betaAppLocalizations.description: what testers see about testing Hoss, from
#     DESCRIPTION_FILE) and, when FEEDBACK_EMAIL is set, the feedback email. Written only when they differ.
# Running it twice is harmless. It never fails: the build was uploaded already, so anything Apple refuses (a key role
# that cannot edit test information, a build not listed yet) is a warning, and the outputs say what was set.
#
# Inputs (env): ASC_KEY_ID, ASC_ISSUER_ID, ASC_API_KEY_P8, BUNDLE_ID, BUILD_NUMBER, WHATS_NEW_B64 (base64 of the
#   text; empty: leave What to Test alone), DESCRIPTION_FILE (default .github/testflight/beta-app-description.txt),
#   FEEDBACK_EMAIL (optional), LOCALE (default en-US), WAIT_SECONDS (default 900), POLL_SECONDS (default 30).
# Outputs: whats_new_set, app_info_set (true|false; stdout and $GITHUB_OUTPUT), a line in $GITHUB_STEP_SUMMARY.
# The key is copied owner-only to a temp dir deleted on exit; the token goes to curl in a file. Never printed.
# Tested by tests/scripts/release-links.test.sh (fake curl).
set -uo pipefail
export LC_ALL=C.UTF-8

warn() { echo "::warning title=TestFlight test information::$*"; }
emit() {
  echo "$1=$2"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$1=$2" >> "$GITHUB_OUTPUT"; fi
}

ASC_KEY_ID="${ASC_KEY_ID:-}"
ASC_ISSUER_ID="${ASC_ISSUER_ID:-}"
ASC_API_KEY_P8="${ASC_API_KEY_P8:-}"
BUNDLE_ID="${BUNDLE_ID:-}"
BUILD_NUMBER="${BUILD_NUMBER:-}"
WHATS_NEW_B64="${WHATS_NEW_B64:-}"
DESCRIPTION_FILE="${DESCRIPTION_FILE:-.github/testflight/beta-app-description.txt}"
FEEDBACK_EMAIL="${FEEDBACK_EMAIL:-}"
LOCALE="${LOCALE:-en-US}"
WAIT_SECONDS="${WAIT_SECONDS:-900}"
POLL_SECONDS="${POLL_SECONDS:-30}"
readonly API="https://api.appstoreconnect.apple.com/v1"
readonly ROLE_HINT="if Apple answers 403, the API key's role cannot edit test information: give the key the App Manager role (docs/release-notes.md#owner-steps)"

whats_new_set=false; app_info_set=false
finish() {
  emit whats_new_set "$whats_new_set"; emit app_info_set "$app_info_set"
  if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
    echo "TestFlight test information for build **${BUILD_NUMBER:-?}**: What to Test $([ "$whats_new_set" = true ] && echo set || echo 'not set'), beta description $([ "$app_info_set" = true ] && echo current || echo 'not set')." >> "$GITHUB_STEP_SUMMARY"
  fi
  exit 0
}

[ -n "$ASC_API_KEY_P8" ] || { warn "ASC_API_KEY_P8 is empty: no test information written"; finish; }
if [[ ! "$ASC_KEY_ID" =~ ^[A-Za-z0-9]+$ || ! "$ASC_ISSUER_ID" =~ ^[A-Za-z0-9-]+$ || ! "$BUNDLE_ID" =~ ^[A-Za-z0-9.-]+$ \
      || ! "$BUILD_NUMBER" =~ ^[0-9]+$ || ! "$WAIT_SECONDS" =~ ^[0-9]+$ || ! "$POLL_SECONDS" =~ ^[0-9]+$ || ! "$LOCALE" =~ ^[A-Za-z-]+$ ]]; then
  warn "ASC_KEY_ID, ASC_ISSUER_ID, BUNDLE_ID, BUILD_NUMBER, LOCALE, WAIT_SECONDS or POLL_SECONDS is missing or malformed"; finish
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
( umask 077 && printf '%s\n' "$ASC_API_KEY_P8" > "$work/key.p8" )
# shellcheck source=.github/scripts/asc-token.sh
source "$(dirname "${BASH_SOURCE[0]}")/asc-token.sh"

asc() { # asc <METHOD> <path> [json file]: prints the body; non-zero (and the API's error in $work/error) on failure
  local method="$1" url="$API/$2" token body
  token="$(asc_token "$work/key.p8")" || { echo "could not sign the token (is ASC_API_KEY_P8 a valid .p8?)" > "$work/error"; return 1; }
  ( umask 077 && printf 'Authorization: Bearer %s\n' "$token" > "$work/auth" )
  local args=(-sS -g --fail-with-body -X "$method" -H "@$work/auth")
  [ -z "${3:-}" ] || args+=(-H "Content-Type: application/json" --data "@$3")
  if ! body="$(curl "${args[@]}" "$url" 2>&1)"; then
    jq -r '.errors[0] | "\(.status // "") \(.detail // .title // "")"' <<<"$body" > "$work/error" 2>/dev/null || echo "request failed" > "$work/error"
    return 1
  fi
  printf '%s' "$body"
}
error() { cat "$work/error" 2>/dev/null; }

app="$(asc GET "apps?filter[bundleId]=$BUNDLE_ID&fields[apps]=bundleId&limit=1")" || { warn "could not read the app $BUNDLE_ID: $(error)"; finish; }
app_id="$(jq -r '.data[0].id // empty' <<<"$app")"
[ -n "$app_id" ] || { warn "App Store Connect has no app with bundle id $BUNDLE_ID (or the key cannot see it)"; finish; }

# The beta app description and feedback email.
if [ -f "$DESCRIPTION_FILE" ]; then
  description="$(cat "$DESCRIPTION_FILE")"
  if locs="$(asc GET "apps/$app_id/betaAppLocalizations?limit=50")"; then
    loc="$(jq -c --arg l "$LOCALE" '[.data[] | select(.attributes.locale == $l)][0] // empty' <<<"$locs")"
    jq -n --arg d "$description" --arg e "$FEEDBACK_EMAIL" '{description: $d} + (if $e == "" then {} else {feedbackEmail: $e} end)' > "$work/want.json"
    if [ -z "$loc" ]; then
      jq -n --slurpfile w "$work/want.json" --arg l "$LOCALE" --arg app "$app_id" \
        '{data: {type: "betaAppLocalizations", attributes: ($w[0] + {locale: $l}), relationships: {app: {data: {type: "apps", id: $app}}}}}' > "$work/req.json"
      if asc POST betaAppLocalizations "$work/req.json" >/dev/null; then app_info_set=true
      else warn "could not create the beta app description ($LOCALE): $(error); $ROLE_HINT"; fi
    elif jq -e --slurpfile w "$work/want.json" '.attributes as $a | all($w[0] | to_entries[]; $a[.key] == .value)' <<<"$loc" >/dev/null; then
      app_info_set=true; echo "The beta app description is current."
    else
      jq -n --slurpfile w "$work/want.json" --arg id "$(jq -r .id <<<"$loc")" \
        '{data: {type: "betaAppLocalizations", id: $id, attributes: $w[0]}}' > "$work/req.json"
      if asc PATCH "betaAppLocalizations/$(jq -r .id <<<"$loc")" "$work/req.json" >/dev/null; then app_info_set=true
      else warn "could not update the beta app description ($LOCALE): $(error); $ROLE_HINT"; fi
    fi
  else
    warn "could not read the beta app description: $(error); $ROLE_HINT"
  fi
else
  warn "no $DESCRIPTION_FILE: the beta app description is left as it is"
fi

# The build's What to Test.
[ -n "$WHATS_NEW_B64" ] || { echo "No notes for this build: What to Test is left as it is."; finish; }
base64 -d <<<"$WHATS_NEW_B64" > "$work/whats-new.txt" 2>/dev/null || { warn "WHATS_NEW_B64 is not base64"; finish; }
python3 - "$work/whats-new.txt" <<'PY'
import sys
p = sys.argv[1]; t = open(p, encoding="utf-8").read().rstrip("\n")
open(p, "w", encoding="utf-8").write(t[:4000])
PY

deadline=$(( $(date -u +%s) + WAIT_SECONDS ))
build_id=""
while :; do
  if builds="$(asc GET "builds?filter[app]=$app_id&filter[version]=$BUILD_NUMBER&fields[builds]=version,processingState&limit=1")"; then
    build_id="$(jq -r '.data[0].id // empty' <<<"$builds")"
    [ -z "$build_id" ] || break
  else
    warn "could not read build $BUILD_NUMBER: $(error)"
  fi
  if [ "$(date -u +%s)" -ge "$deadline" ]; then
    warn "Apple has not listed build $BUILD_NUMBER after ${WAIT_SECONDS}s: What to Test not set yet (the check sets it again once processed)"
    finish
  fi
  echo "Build $BUILD_NUMBER is not listed yet, waiting ${POLL_SECONDS}s..."
  sleep "$POLL_SECONDS"
done

if ! locs="$(asc GET "builds/$build_id/betaBuildLocalizations?limit=50")"; then
  warn "could not read What to Test of build $BUILD_NUMBER: $(error); $ROLE_HINT"; finish
fi
loc_id="$(jq -r --arg l "$LOCALE" '[.data[] | select(.attributes.locale == $l)][0].id // empty' <<<"$locs")"
current="$(jq -r --arg l "$LOCALE" '[.data[] | select(.attributes.locale == $l)][0].attributes.whatsNew // ""' <<<"$locs")"
if [ -n "$loc_id" ] && [ "$current" = "$(cat "$work/whats-new.txt")" ]; then
  whats_new_set=true; echo "What to Test of build $BUILD_NUMBER is current."
elif [ -n "$loc_id" ]; then
  jq -n --rawfile w "$work/whats-new.txt" --arg id "$loc_id" '{data: {type: "betaBuildLocalizations", id: $id, attributes: {whatsNew: $w}}}' > "$work/req.json"
  if asc PATCH "betaBuildLocalizations/$loc_id" "$work/req.json" >/dev/null; then whats_new_set=true
  else warn "could not update What to Test of build $BUILD_NUMBER: $(error); $ROLE_HINT"; fi
else
  jq -n --rawfile w "$work/whats-new.txt" --arg l "$LOCALE" --arg b "$build_id" \
    '{data: {type: "betaBuildLocalizations", attributes: {locale: $l, whatsNew: $w}, relationships: {build: {data: {type: "builds", id: $b}}}}}' > "$work/req.json"
  if asc POST betaBuildLocalizations "$work/req.json" >/dev/null; then whats_new_set=true
  else warn "could not set What to Test of build $BUILD_NUMBER: $(error); $ROLE_HINT"; fi
fi
[ "$whats_new_set" != true ] || echo "What to Test of build $BUILD_NUMBER is set."
finish
