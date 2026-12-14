#!/usr/bin/env bash
# Sourced by the App Store Connect API scripts (asc-build-check.sh, asc-test-info.sh): asc_token <key file> prints a
# short-lived ES256 token (20 minutes, Apple's cap) for the API key ASC_KEY_ID of issuer ASC_ISSUER_ID, signed with the
# .p8 in <key file>. openssl + python3, on every runner. Never prints the key; callers pass the token in a file, never on a
# command line. Tested through tests/scripts/ios-release.test.sh (the signature is verified) and release-links.test.sh.

asc_b64url() { openssl base64 -A | tr '+/' '-_' | tr -d '='; }

asc_token() {
  local key="$1" now header claims sig
  now="$(date -u +%s)"
  header="$(printf '{"alg":"ES256","kid":"%s","typ":"JWT"}' "$ASC_KEY_ID" | asc_b64url)"
  claims="$(printf '{"iss":"%s","iat":%d,"exp":%d,"aud":"appstoreconnect-v1"}' "$ASC_ISSUER_ID" "$now" "$((now + 1200))" | asc_b64url)"
  # openssl signs in ASN.1 DER; a JWS ES256 signature is the raw 64-byte r||s.
  sig="$(printf '%s.%s' "$header" "$claims" | openssl dgst -sha256 -sign "$key" -binary \
    | python3 -c '
import sys
d = sys.stdin.buffer.read()
i = 2 if d[1] < 0x80 else 2 + (d[1] & 0x7f)
out = b""
for _ in range(2):
    assert d[i] == 2; n = d[i + 1]; v = d[i + 2:i + 2 + n]; i += 2 + n
    out += v.lstrip(b"\0").rjust(32, b"\0")
sys.stdout.buffer.write(out)' | asc_b64url)" || return 1
  [ -n "$sig" ] || return 1
  printf '%s.%s.%s' "$header" "$claims" "$sig"
}
