#!/usr/bin/env bash
# iOS release, the macOS job's first step: every secret the job needs is set, before about 40 minutes of macOS go into
# the render check and the signed build. GitHub gives an unset secret as an empty string, so a missing one would
# otherwise surface only at the step that uses it (the upload key at the very end).
#
# Names each missing secret and the environment it belongs in; never prints a value.
# Inputs (env): IOS_DIST_CERT_P12_BASE64, IOS_DIST_CERT_PASSWORD, IOS_PROVISIONING_PROFILE_BASE64, ASC_API_KEY_P8 (the
#   `ios-signing` environment's secrets). Tested by tests/scripts/ios-release.test.sh.
set -euo pipefail

readonly ENVIRONMENT=ios-signing RUNBOOK="docs/ios-release.md"
missing=()
for name in IOS_DIST_CERT_P12_BASE64 IOS_DIST_CERT_PASSWORD IOS_PROVISIONING_PROFILE_BASE64 ASC_API_KEY_P8; do
  [ -n "${!name:-}" ] || missing+=("$name")
done

if [ "${#missing[@]}" -gt 0 ]; then
  for name in "${missing[@]}"; do
    echo "::error title=iOS release secrets::$name is not set: it is a secret of the '$ENVIRONMENT' environment ($RUNBOOK)" >&2
  done
  if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
    { echo "### iOS release: secrets missing from the '$ENVIRONMENT' environment"; echo
      for name in "${missing[@]}"; do echo "- \`$name\`"; done
      echo; echo "Nothing was built or uploaded. Setup: \`$RUNBOOK\`."; } >> "$GITHUB_STEP_SUMMARY"
  fi
  exit 1
fi
echo "All four secrets of the '$ENVIRONMENT' environment are set."
