#!/usr/bin/env bash
# Upload a signed .ipa to App Store Connect (it reaches TestFlight after Apple's processing) with Xcode's own altool and
# an App Store Connect API key. No third-party action sees the key.
#
# altool reads the key from ~/.appstoreconnect/private_keys/AuthKey_<KEY_ID>.p8: it is written there owner-only and
# deleted on exit, success or failure. The key is never printed. Tested by tests/scripts/ios-release.test.sh (fake xcrun).
#
# Inputs (env): ASC_KEY_ID, ASC_ISSUER_ID (repository variables), ASC_API_KEY_P8 (the `ios-signing` environment secret:
# the .p8 text with its BEGIN/END lines), IPA (path to the signed .ipa).
set -euo pipefail

die() { echo "::error title=TestFlight upload::$*" >&2; exit 1; }

ASC_KEY_ID="${ASC_KEY_ID:-}"
ASC_ISSUER_ID="${ASC_ISSUER_ID:-}"
ASC_API_KEY_P8="${ASC_API_KEY_P8:-}"
IPA="${IPA:-}"

[ -n "$ASC_API_KEY_P8" ] || die "ASC_API_KEY_P8 is empty: it is a secret of the 'ios-signing' environment (docs/ios-release.md)"
[[ "$ASC_KEY_ID" =~ ^[A-Za-z0-9]+$ ]] || die "ASC_KEY_ID must be alphanumeric"
[[ "$ASC_ISSUER_ID" =~ ^[A-Za-z0-9-]+$ ]] || die "ASC_ISSUER_ID must be a UUID"
[ -f "$IPA" ] || die "no .ipa at '$IPA'"

key_dir="$HOME/.appstoreconnect/private_keys"
key_file="$key_dir/AuthKey_${ASC_KEY_ID}.p8"
trap 'rm -f "$key_file"' EXIT
mkdir -p "$key_dir"
( umask 077 && printf '%s\n' "$ASC_API_KEY_P8" > "$key_file" )

echo "Uploading $(basename "$IPA") to App Store Connect (key $ASC_KEY_ID)..."
if ! out="$(xcrun altool --upload-app -f "$IPA" -t ios --apiKey "$ASC_KEY_ID" --apiIssuer "$ASC_ISSUER_ID" --output-format json 2>&1)"; then
  echo "$out" >&2
  die "altool refused the upload (above). A 'bundle version already used' error means this run number was uploaded before: start a new run"
fi
echo "$out"
echo "Uploaded. It appears in TestFlight once App Store Connect has processed it."
