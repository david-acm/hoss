#!/usr/bin/env bash
# Print the newest .NET workload set whose iOS SDK builds with an Xcode this runner has.
#
# A floating `dotnet workload install maui-ios` takes the newest workload set, and a new iOS SDK can ship before the
# runner image has its Xcode (December 2026: set 10.0.405.2 brought iOS SDK 27.3 while xcode-27 had Xcode 27.2, so
# select-xcode.sh failed). The .NET iOS SDK builds only with the Xcode of its own major.minor. So read the workload sets
# of the installed SDK's feature band from NuGet, newest first, and print the first whose iOS SDK major.minor matches an
# installed Xcode; the caller installs it with `dotnet workload install maui-ios --version <set>`. Prints nothing and
# exits 1 when none matches or the feed can't be read (the caller then installs the newest, and select-xcode.sh says
# which Xcode is missing). Tested by tests/scripts/ios-workload-set.test.sh; docs/ios-release.md#troubleshooting.
#
# Environment:
#   WORKLOAD_FEED           NuGet flat container (default https://api.nuget.org/v3-flatcontainer). A seam for the tests.
#   XCODE_APPLICATIONS_DIR  where Xcode_<version>.app lives (default /Applications).
#   MAX_SETS                how many sets to look at before giving up (default 15; one download each).
set -euo pipefail

FEED="${WORKLOAD_FEED:-https://api.nuget.org/v3-flatcontainer}"
APPS="${XCODE_APPLICATIONS_DIR:-/Applications}"
MAX_SETS="${MAX_SETS:-15}"

installed_xcodes() { find "$APPS" -maxdepth 1 -name 'Xcode*.app' -exec basename {} \; 2>/dev/null | sort -V | tr '\n' ' '; }

# Same naming as select-xcode.sh: Xcode_27.2.app, Xcode_27.2.1.app, and an x.0 release as Xcode_27.app.
has_xcode() { # has_xcode <major> <minor>
  local candidate
  for candidate in "$APPS/Xcode_$1.$2.app" "$APPS/Xcode_$1.$2".*.app; do
    [ -d "$candidate/Contents/Developer" ] && return 0
  done
  [ "$2" = 0 ] && [ -d "$APPS/Xcode_$1.app/Contents/Developer" ]
}

sdk="$(dotnet --version)"                                      # 10.0.405
major="${sdk%%.*}"; rest="${sdk#*.}"; minor="${rest%%.*}"; patch="${rest#*.}"; patch="${patch%%[-.]*}"
band="$major.$minor.$((patch / 100))00"                       # 10.0.400
id="microsoft.net.workloads.$band"

work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
if ! curl -fsSL --retry 3 --max-time 60 "$FEED/$id/index.json" -o "$work/index.json"; then
  echo "::warning title=Workload sets not read::Could not list the workload sets of SDK band $band ($FEED/$id/index.json)." >&2
  exit 1
fi
# Stable package versions only (10.405.2), newest first. A set's package version is <major>.<band+patch>.<revision>.
# (A file and a while-read loop, not mapfile: the macOS runner's /bin/bash is 3.2.)
grep -oE '"[0-9]+\.[0-9]+\.[0-9]+"' "$work/index.json" | tr -d '"' | sort -rV > "$work/versions" || true
if [ ! -s "$work/versions" ]; then
  echo "::warning title=No workload sets::NuGet lists no stable workload set for SDK band $band." >&2
  exit 1
fi

looked=0
while read -r v; do
  [ "$looked" -ge "$MAX_SETS" ] && break
  looked=$((looked + 1))
  # 10.405.2 is workload set 10.0.405.2; 10.405.0 is 10.0.405.
  set_major="${v%%.*}"; r="${v#*.}"; set_patch="${r%%.*}"; revision="${r#*.}"
  name="$set_major.0.$set_patch"; [ "$revision" = 0 ] || name="$name.$revision"
  if ! curl -fsSL --retry 3 --max-time 120 "$FEED/$id/$v/$id.$v.nupkg" -o "$work/set.nupkg"; then
    echo "Workload set $name: could not fetch its package; passing over it." >&2
    continue
  fi
  ios="$(unzip -p "$work/set.nupkg" 'data/*.json' 2>/dev/null \
         | sed -n 's|.*"Microsoft.NET.Sdk.iOS"[[:space:]]*:[[:space:]]*"\([0-9][0-9.]*\)/.*|\1|p' | head -1)"
  if [ -z "$ios" ]; then
    echo "Workload set $name: no iOS SDK listed; passing over it." >&2
    continue
  fi
  ios_major="${ios%%.*}"; r="${ios#*.}"; ios_minor="${r%%.*}"
  if has_xcode "$ios_major" "$ios_minor"; then
    echo "Workload set $name: iOS SDK $ios, built with Xcode $ios_major.$ios_minor, which this runner has." >&2
    echo "$name"
    exit 0
  fi
  echo "Workload set $name: iOS SDK $ios needs Xcode $ios_major.$ios_minor, which this runner does not have; trying an older set." >&2
done < "$work/versions"

echo "::warning title=No workload set matches an installed Xcode::None of the newest $looked workload sets of SDK band $band has an iOS SDK whose Xcode is installed. Installed: $(installed_xcodes)." >&2
exit 1
