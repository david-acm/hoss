#!/usr/bin/env bash
# The iOS app's version for one build (docs/ios-release.md#versioning).
#
#   build_number    = RUN_NUMBER (github.run_number of the release workflow): CFBundleVersion / ApplicationVersion.
#                     App Store Connect needs it to rise with every upload of the same version; the run number of one
#                     workflow only ever goes up. A re-run (same run number) is refused by Apple: dispatch a new run.
#   display_version = MARKETING_VERSION (default 1.0.1): CFBundleShortVersionString / ApplicationDisplayVersion.
#
# Inputs (env): RUN_NUMBER (required), MARKETING_VERSION (optional).
# Outputs: key=value lines on stdout, and appended to $GITHUB_OUTPUT when set.
set -euo pipefail

RUN_NUMBER="${RUN_NUMBER:-}"
MARKETING_VERSION="${MARKETING_VERSION:-1.0.1}"

die() { echo "::error title=iOS version::$*" >&2; exit 1; }
emit() {
  echo "$1=$2"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$1=$2" >> "$GITHUB_OUTPUT"; fi
}

[[ "$RUN_NUMBER" =~ ^[0-9]+$ ]] || die "RUN_NUMBER must be a whole number, got '$RUN_NUMBER'"
build_number=$((10#$RUN_NUMBER))
[ "$build_number" -ge 1 ] || die "RUN_NUMBER must be at least 1"
# Apple: "one to three period-separated integers".
[[ "$MARKETING_VERSION" =~ ^[0-9]+(\.[0-9]+){0,2}$ ]] || die "MARKETING_VERSION must be one to three period-separated integers, got '$MARKETING_VERSION'"

emit build_number "$build_number"
emit display_version "$MARKETING_VERSION"
