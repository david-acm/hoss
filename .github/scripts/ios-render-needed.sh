#!/usr/bin/env bash
# ios-shell.yml: does this pull request need the slow "iOS app renders" check (a Release simulator build and a launch,
# about 25 minutes of macOS), or only the 2-minute compile? Reads the PR's changed files, one per line, on stdin.
#
# The render check runs on a PR when it changes the app shell itself, the iOS workflows, the macOS setup, the iOS
# composite actions (.github/actions/ios-*) or the render-check scripts. A change to Hoss.Ui, Hoss.Shared or the icons gets only the compile on its PR; the render check
# runs for it on main before every TestFlight build (ios-release.yml) and nightly (ios-render.yml).
# No file list (the API could not be read) means run it: when unsure, check.
#
# Output: render=true|false (stdout and $GITHUB_OUTPUT). Tested by tests/scripts/ios-release.test.sh.
set -euo pipefail

readonly PATTERN='^(src/Hoss\.Shell/|\.github/workflows/ios-|\.github/actions/(setup-maui|ios-[^/]+)/|\.github/scripts/(ios-|select-xcode\.sh$|testflight-upload\.sh$|asc-build-check\.sh$))'

files="$(cat)"
render=false
if [ -z "$(tr -d '[:space:]' <<<"$files")" ] || grep -qE "$PATTERN" <<<"$files"; then render=true; fi

echo "render=$render"
if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "render=$render" >> "$GITHUB_OUTPUT"; fi
