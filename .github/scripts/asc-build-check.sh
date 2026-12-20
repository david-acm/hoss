#!/usr/bin/env bash
# After testflight-upload.sh (testflight-status.yml, on Linux, once the release run has uploaded): wait until App Store Connect has processed the build and TestFlight can give it to testers.
# altool succeeding only means Apple received the file. Uses the App Store Connect API with a short-lived ES256 token
# minted from the same API key (openssl + python3, on every runner). Adapted from david-acm/farkle.
#
# Inputs (env):
#   ASC_KEY_ID, ASC_ISSUER_ID, ASC_API_KEY_P8   the App Store Connect API key, as for the upload
#   BUNDLE_ID      the app's bundle id (IOS_BUNDLE_ID)
#   BUILD_NUMBER   CFBundleVersion of the upload
#   WAIT_SECONDS   how long to wait for processing (default 1800); POLL_SECONDS between reads (default 60)
#   KEY_ENVIRONMENT  the GitHub environment that holds ASC_API_KEY_P8, for the error message (default testflight-status)
# Outputs: processing_state, beta_state (stdout and $GITHUB_OUTPUT; when it fails, the states it reached, for
#   testflight-status.yml's report job); a line in $GITHUB_STEP_SUMMARY. The token comes from asc-token.sh.
# The key is copied owner-only to a temp dir that is deleted on exit. Tested by tests/scripts/ios-release.test.sh
# (fake curl; a throwaway key, and the token's signature is verified).
set -euo pipefail

die() { echo "::error title=TestFlight check::$*" >&2; exit 1; }

ASC_KEY_ID="${ASC_KEY_ID:-}"
ASC_ISSUER_ID="${ASC_ISSUER_ID:-}"
ASC_API_KEY_P8="${ASC_API_KEY_P8:-}"
BUNDLE_ID="${BUNDLE_ID:-}"
BUILD_NUMBER="${BUILD_NUMBER:-}"
WAIT_SECONDS="${WAIT_SECONDS:-1800}"
KEY_ENVIRONMENT="${KEY_ENVIRONMENT:-testflight-status}"
POLL_SECONDS="${POLL_SECONDS:-60}"

[ -n "$ASC_API_KEY_P8" ] || die "ASC_API_KEY_P8 is empty: set it as a secret of the '$KEY_ENVIRONMENT' environment (docs/ios-release.md#the-processing-check)"
[[ "$ASC_KEY_ID" =~ ^[A-Za-z0-9]+$ ]] || die "ASC_KEY_ID must be alphanumeric"
[[ "$ASC_ISSUER_ID" =~ ^[A-Za-z0-9-]+$ ]] || die "ASC_ISSUER_ID must be a UUID"
[[ "$BUNDLE_ID" =~ ^[A-Za-z0-9.-]+$ ]] || die "invalid BUNDLE_ID '$BUNDLE_ID'"
[[ "$BUILD_NUMBER" =~ ^[0-9]+$ ]] || die "BUILD_NUMBER must be a whole number, got '$BUILD_NUMBER'"
[[ "$WAIT_SECONDS" =~ ^[0-9]+$ && "$POLL_SECONDS" =~ ^[0-9]+$ ]] || die "WAIT_SECONDS and POLL_SECONDS must be whole seconds"

readonly API="https://api.appstoreconnect.apple.com/v1"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT
( umask 077 && printf '%s\n' "$ASC_API_KEY_P8" > "$work/key.p8" )

# shellcheck source=.github/scripts/asc-token.sh
source "$(dirname "${BASH_SOURCE[0]}")/asc-token.sh"
# A fresh token per request: Apple caps a token at 20 minutes and the wait can be longer.
jwt() { asc_token "$work/key.p8" || die "could not sign the App Store Connect token (is ASC_API_KEY_P8 a valid .p8?)"; }

api() { # api <url>: GET with a fresh token (passed in a file, never on the command line); prints the body
  local body
  ( umask 077 && printf 'Authorization: Bearer %s\n' "$(jwt)" > "$work/auth" )
  if ! body="$(curl -sS -g --fail-with-body -H "@$work/auth" "$1")"; then
    die "GET ${1#"$API"} failed: $(jq -r '.errors[0].detail // .' <<<"$body" 2>/dev/null || echo "$body")"
  fi
  printf '%s' "$body"
}

emit() {
  echo "$1=$2"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$1=$2" >> "$GITHUB_OUTPUT"; fi
}

app_id="$(api "$API/apps?filter[bundleId]=$BUNDLE_ID&fields[apps]=bundleId&limit=1" | jq -r '.data[0].id // empty')"
[ -n "$app_id" ] || die "App Store Connect has no app with bundle id $BUNDLE_ID (or the API key cannot see it)"

deadline=$(( $(date -u +%s) + WAIT_SECONDS ))
state="NOT_LISTED_YET"
build_id=""
while :; do
  build="$(api "$API/builds?filter[app]=$app_id&filter[version]=$BUILD_NUMBER&fields[builds]=version,processingState&limit=1")"
  build_id="$(jq -r '.data[0].id // empty' <<<"$build")"
  if [ -n "$build_id" ]; then state="$(jq -r '.data[0].attributes.processingState' <<<"$build")"; fi
  case "$state" in
    VALID) break ;;
    FAILED|INVALID) emit processing_state "$state"; die "App Store Connect processing of build $BUILD_NUMBER ended $state: see Apple's email and the build in App Store Connect" ;;
  esac
  if [ "$(date -u +%s)" -ge "$deadline" ]; then
    emit processing_state "$state"
    die "build $BUILD_NUMBER was uploaded and is still $state at Apple after ${WAIT_SECONDS}s. Apple usually finishes on its own and TestFlight then offers it to the testers: look in TestFlight, and do not re-run the release for this (Apple refuses the same build number again)"
  fi
  echo "Build $BUILD_NUMBER: $state, waiting ${POLL_SECONDS}s..."
  sleep "$POLL_SECONDS"
done

beta="$(api "$API/builds/$build_id/buildBetaDetail" | jq -r '.data.attributes.internalBuildState // empty')"
emit processing_state "$state"
emit beta_state "$beta"
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  echo "App Store Connect: build **$BUILD_NUMBER** is \`$state\`; TestFlight (internal): \`${beta:-unknown}\`." >> "$GITHUB_STEP_SUMMARY"
fi

case "$beta" in
  READY_FOR_BETA_TESTING|IN_BETA_TESTING) echo "Build $BUILD_NUMBER is processed and ready for TestFlight's internal testers." ;;
  MISSING_EXPORT_COMPLIANCE) die "build $BUILD_NUMBER is held for export compliance: src/Hoss.Shell/Platforms/iOS/Info.plist must declare ITSAppUsesNonExemptEncryption = false (or answer it in App Store Connect)" ;;
  *) die "build $BUILD_NUMBER is processed but TestFlight reports '$beta', not ready for testers" ;;
esac
