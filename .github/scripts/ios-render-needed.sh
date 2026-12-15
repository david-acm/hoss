#!/usr/bin/env bash
# ios-shell.yml's first job (Linux): which iOS checks does this pull request need? Reads the PR's changed files, one per
# line, on stdin. ios-shell.yml runs on every PR (so its "iOS shell result" check, which main's ruleset can require,
# always appears); only what this says is needed spends macOS minutes.
#
#   compile  the 2-minute unsigned simulator compile ("iOS shell"): a change the app builds from (src/Hoss.Shell,
#            Hoss.Ui, Hoss.Shared, the site icons) or anything that decides a render check (below).
#   render   the slow "iOS app renders" check (a Release simulator build and a launch, about 20 minutes of macOS): when it
#            changes the app shell itself, the iOS workflows, the macOS setup, the iOS composite actions
#            (.github/actions/ios-*) or the iOS scripts. A change to Hoss.Ui, Hoss.Shared or the icons gets only the
#            compile on its PR; the render check runs for it on main before every TestFlight build (ios-release.yml) and
#            nightly (ios-render.yml).
# No file list (the API could not be read) means both: when unsure, check.
#
# Output: compile=true|false and render=true|false (stdout and $GITHUB_OUTPUT). Tested by tests/scripts/ios-release.test.sh.
set -euo pipefail

readonly RENDER='^(src/Hoss\.Shell/|\.github/workflows/ios-|\.github/actions/(setup-maui|ios-[^/]+)/|\.github/scripts/(ios-|select-xcode\.sh$|testflight-upload\.sh$|asc-build-check\.sh$))'
readonly APP='^src/(Hoss\.(Ui|Shared)/|Hoss\.Web/wwwroot/icons/)'

files="$(cat)"
render=false compile=false
if [ -z "$(tr -d '[:space:]' <<<"$files")" ]; then
  render=true compile=true
else
  if grep -qE "$RENDER" <<<"$files"; then render=true compile=true; fi
  if grep -qE "$APP" <<<"$files"; then compile=true; fi
fi

for line in "compile=$compile" "render=$render"; do
  echo "$line"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$line" >> "$GITHUB_OUTPUT"; fi
done
