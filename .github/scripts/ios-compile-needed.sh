#!/usr/bin/env bash
# ios-shell.yml's first job (Linux): does this pull request need the iOS compile? Reads the PR's changed files, one per
# line, on stdin. ios-shell.yml runs on every PR (so its "iOS shell result" check, which main's ruleset can require,
# always appears); only a PR this says needs the compile spends macOS minutes.
#
#   compile  the 2-minute unsigned simulator compile ("iOS shell"), on GitHub's scarce xcode-27 runners: only a change
#            that can break the iOS build where the web build would not notice: the app shell (src/Hoss.Shell), the iOS
#            workflows, the macOS setup (.github/actions/setup-maui), the iOS composite actions (.github/actions/ios-*),
#            the iOS scripts, a project file (*.csproj), Directory.Build.* / Directory.Packages.props, global.json or
#            the NuGet config. Razor, CSS and C# in Hoss.Ui / Hoss.Shared, and the icons, are compiled for the web by
#            CI; their iOS build is checked on main by the TestFlight release (docs/ios-release.md#when-no-mac-runner-comes).
# No file list (the API could not be read) means compile: when unsure, check.
#
# Output: compile=true|false (stdout and $GITHUB_OUTPUT). Tested by tests/scripts/ios-release.test.sh.
set -euo pipefail

readonly IOS='^(src/Hoss\.Shell/|\.github/workflows/ios-|\.github/actions/(setup-maui|ios-[^/]+)/|\.github/scripts/(ios-|select-xcode\.sh$|testflight-upload\.sh$|asc-build-check\.sh$))'
readonly BUILD='(^|/)([^/]+\.csproj|Directory\.Build\.[^/]+|Directory\.Packages\.props|global\.json|[Nn][Uu][Gg][Ee][Tt]\.[Cc][Oo][Nn][Ff][Ii][Gg])$'

files="$(cat)"
compile=false
if [ -z "$(tr -d '[:space:]' <<<"$files")" ] || grep -qE -e "$IOS" -e "$BUILD" <<<"$files"; then compile=true; fi

echo "compile=$compile"
if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "compile=$compile" >> "$GITHUB_OUTPUT"; fi
