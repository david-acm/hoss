#!/usr/bin/env bash
# Select the Xcode that the installed .NET iOS workload requires.
#
# The .NET iOS SDK builds only with the Xcode whose major.minor matches its own ("This version of .NET for iOS (27.2.x)
# requires Xcode 27.2"). The workload floats with `dotnet workload install` and a runner image's default Xcode moves on
# its own schedule, so read the requirement from the SDK pack just installed and select the matching Xcode the runner
# has. Adapted from david-acm/farkle; tested by tests/scripts/select-xcode.test.sh.
#
# Environment:
#   DOTNET_ROOT             the .NET root (set by actions/setup-dotnet); its packs/ holds the iOS SDK packs.
#   TARGET_FRAMEWORK        default net10.0: only that TFM's packs count (the workload also installs older ones).
#   XCODE_APPLICATIONS_DIR  where Xcode_<version>.app lives (default /Applications).
#   XCODE_SELECT_CMD        receives the chosen Developer dir (default: sudo xcode-select -s). A seam for the tests.
set -euo pipefail

TARGET_FRAMEWORK="${TARGET_FRAMEWORK:-net10.0}"
APPS="${XCODE_APPLICATIONS_DIR:-/Applications}"
XCODE_SELECT_CMD="${XCODE_SELECT_CMD:-sudo xcode-select -s}"
DOTNET_ROOT="${DOTNET_ROOT:-$(dirname "$(command -v dotnet)")}"

installed_xcodes() { find "$APPS" -maxdepth 1 -name 'Xcode*.app' -exec basename {} \; 2>/dev/null | sort -V | tr '\n' ' '; }

# The newest pack for this TFM is the one an unversioned net10.0-ios target framework resolves to.
props="$(find "$DOTNET_ROOT/packs" -maxdepth 4 \
           -path "*/Microsoft.iOS.Sdk.${TARGET_FRAMEWORK}_*/targets/Microsoft.iOS.Sdk.Versions.props" 2>/dev/null \
         | sort -V | tail -1 || true)"
if [ -z "$props" ]; then
  echo "::error title=No iOS SDK pack::Found no Microsoft.iOS.Sdk.${TARGET_FRAMEWORK}_* pack under $DOTNET_ROOT/packs. Install the maui-ios workload first." >&2
  exit 1
fi
version_dir="$(dirname "$(dirname "$props")")"
pack="$(basename "$(dirname "$version_dir")") $(basename "$version_dir")"

# 27.x packs declare <RecommendedXcodeVersion>; 26.x packs only <_RecommendedXcodeVersion>. Take the first literal one.
required="$(sed -n 's:.*<_\{0,1\}RecommendedXcodeVersion>\([0-9][0-9.]*\)</_\{0,1\}RecommendedXcodeVersion>.*:\1:p' "$props" | head -1)"
if [ -z "$required" ]; then
  echo "::error title=Xcode requirement not found::$props declares no RecommendedXcodeVersion." >&2
  exit 1
fi
major="${required%%.*}"; rest="${required#*.}"; minor="${rest%%.*}"

# Runner images name an install by its full version: Xcode_27.2.app, Xcode_26.4.1.app, and an x.0 release Xcode_27.app.
chosen=""
for candidate in "$APPS/Xcode_${major}.${minor}.app" "$APPS/Xcode_${major}.${minor}".*.app; do
  if [ -d "$candidate/Contents/Developer" ]; then chosen="$candidate"; break; fi
done
if [ -z "$chosen" ] && [ "$minor" = "0" ] && [ -d "$APPS/Xcode_${major}.app/Contents/Developer" ]; then
  chosen="$APPS/Xcode_${major}.app"
fi

if [ -z "$chosen" ]; then
  echo "::error title=Required Xcode not installed::The .NET iOS SDK ($pack) requires Xcode ${major}.${minor}, which this runner does not have. Installed: $(installed_xcodes). Use a runner image with Xcode ${major}.${minor} (docs/ios-release.md#troubleshooting)." >&2
  exit 1
fi

echo "The .NET iOS SDK $pack requires Xcode ${major}.${minor}; selecting $chosen."
# Deliberately unquoted: the command is "sudo xcode-select -s" plus the directory as its argument.
# shellcheck disable=SC2086
$XCODE_SELECT_CMD "$chosen/Contents/Developer"
