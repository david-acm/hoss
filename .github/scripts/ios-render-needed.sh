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
# MODE=release (ios-release-render.sh, for the TestFlight release): stdin is every file changed since the previous
# successful release, and render is true only when one of them can break the app's startup: the PR render paths above,
# the app's JS (src/Hoss.Ui/wwwroot/**/*.js), what loads it (index.html, App.razor, Routes.razor, _Imports.razor,
# HossUi.cs), Hoss.Ui/Layout (MainLayout and the host relays), the Ui/Shared project files, the package and SDK pins
# (Directory.Packages.props, Directory.Build.*, global.json), the site icons and the TestFlight scripts. A change to the
# Ui's pages, components or C# alone skips it there (the nightly run still renders main). The matching files are in
# `triggers` (comma-separated, at most 20).
#
# Output: compile=true|false and render=true|false (stdout and $GITHUB_OUTPUT); in release mode render and triggers.
# Tested by tests/scripts/ios-release.test.sh.
set -euo pipefail

readonly RENDER='^(src/Hoss\.Shell/|\.github/workflows/ios-|\.github/actions/(setup-maui|ios-[^/]+)/|\.github/scripts/(ios-|select-xcode\.sh$|testflight-upload\.sh$|asc-build-check\.sh$))'
readonly APP='^src/(Hoss\.(Ui|Shared)/|Hoss\.Web/wwwroot/icons/)'
readonly STARTUP='^(src/Hoss\.Ui/wwwroot/.*\.js$|src/Hoss\.Ui/Layout/|src/Hoss\.Ui/(Routes\.razor|_Imports\.razor|HossUi\.cs|Hoss\.Ui\.csproj)$|src/Hoss\.Shared/Hoss\.Shared\.csproj$|src/Hoss\.Web/Components/App\.razor$|(.*/)?index\.html$|Directory\.Packages\.props$|Directory\.Build\.|global\.json$|src/Hoss\.Web/wwwroot/icons/|\.github/scripts/testflight-)'

emit() {
  echo "$1"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$1" >> "$GITHUB_OUTPUT"; fi
}

files="$(cat)"
if [ "${MODE:-pr}" = release ]; then
  if [ -z "$(tr -d '[:space:]' <<<"$files")" ]; then
    emit "render=true"; emit "triggers=(no file list)"
  else
    triggers="$(grep -E -e "$RENDER" -e "$STARTUP" <<<"$files" | sort -u | head -20 | paste -sd, -)" || true
    if [ -n "$triggers" ]; then emit "render=true"; else emit "render=false"; fi
    emit "triggers=$triggers"
  fi
  exit 0
fi
render=false compile=false
if [ -z "$(tr -d '[:space:]' <<<"$files")" ]; then
  render=true compile=true
else
  if grep -qE "$RENDER" <<<"$files"; then render=true compile=true; fi
  if grep -qE "$APP" <<<"$files"; then compile=true; fi
fi

emit "compile=$compile"
emit "render=$render"
