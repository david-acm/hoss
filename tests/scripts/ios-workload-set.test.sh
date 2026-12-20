#!/usr/bin/env bash
# Tests for .github/scripts/ios-workload-set.sh: picks the newest .NET workload set whose iOS SDK builds with an Xcode the
# runner has. Runs against a fake NuGet feed (file://, real curl and unzip), a fake `dotnet --version` and a fake
# /Applications, so it needs no macOS and no network.
# Run: bash tests/scripts/ios-workload-set.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
SCRIPT="$HERE/../../.github/scripts/ios-workload-set.sh"
PASS=0; FAILED=0

setup() { # setup <dotnet --version>
  WORK="$(mktemp -d)"; mkdir -p "$WORK/bin" "$WORK/feed" "$WORK/Applications"
  # shellcheck disable=SC2016 # $1 is the fake's own argument, written as is
  printf '#!/usr/bin/env bash\n[ "$1" = --version ] && echo %s\n' "${1:-10.0.405}" > "$WORK/bin/dotnet"
  chmod +x "$WORK/bin/dotnet"
}
# add_set <band> <package version> <iOS manifest version>: one workload set package, as NuGet's flat container holds it.
add_set() {
  local id="microsoft.net.workloads.$1" dir stage
  dir="$WORK/feed/$id/$2"; stage="$WORK/stage-$2"; mkdir -p "$dir" "$stage/data"
  printf '{\n  "Microsoft.NET.Sdk.Maui": "10.0.110/10.0.100",\n  "Microsoft.NET.Sdk.iOS": "%s/10.0.100",\n  "Microsoft.NET.Sdk.macOS": "26.3.1/10.0.100"\n}\n' "$3" \
    > "$stage/data/microsoft.net.workloads.workloadset.json"
  (cd "$stage" && zip -q -r "$dir/$id.$2.nupkg" data)
  local versions; versions="$(find "$WORK/feed/$id" -mindepth 1 -maxdepth 1 -type d -exec basename {} \; | sort -V | sed 's/.*/"&"/' | paste -sd, -)"
  printf '{ "versions": [ %s ] }\n' "$versions" > "$WORK/feed/$id/index.json"
}
# A listed version with no package behind it: fetching it fails, as it would for a set NuGet lists but will not serve.
list_only() { local f="$WORK/feed/microsoft.net.workloads.$1/index.json"; sed -i "s/\[ /[ \"$2\", /" "$f"; }
add_xcode() { mkdir -p "$WORK/Applications/$1/Contents/Developer"; }
run() {
  env PATH="$WORK/bin:$PATH" WORKLOAD_FEED="file://$WORK/feed" XCODE_APPLICATIONS_DIR="$WORK/Applications" "$@" \
    bash "$SCRIPT" > "$WORK/out.txt" 2> "$WORK/err.txt"; echo $? > "$WORK/exit"
}
chosen() { [ "$(cat "$WORK/exit")" = 0 ] && cat "$WORK/out.txt"; }
check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    out| /' "$WORK/out.txt"; sed 's/^/    err| /' "$WORK/err.txt"; fi
}

t_skips_a_set_whose_xcode_the_runner_lacks() { # the 2026-12 break: 10.0.405.2 brought iOS 27.3, the image had Xcode 27.2
  setup; add_set 10.0.400 10.405.1 27.2.10029; add_set 10.0.400 10.405.2 27.3.10074; add_xcode Xcode_26.4.app; add_xcode Xcode_27.2.app
  run
  [ "$(chosen)" = 10.0.405.1 ] && grep -q "27.3" "$WORK/err.txt"
}
t_takes_the_newest_set_when_its_xcode_is_installed() {
  setup; add_set 10.0.400 10.405.1 27.2.10029; add_set 10.0.400 10.405.2 27.3.10074; add_xcode Xcode_27.2.app; add_xcode Xcode_27.3.app
  run
  [ "$(chosen)" = 10.0.405.2 ]
}
t_names_a_set_without_a_revision_by_its_three_parts() {
  setup; add_set 10.0.400 10.404.0 27.2.10000; add_set 10.0.400 10.405.2 27.3.10074; add_xcode Xcode_27.2.app
  run
  [ "$(chosen)" = 10.0.404 ]
}
t_reads_the_feature_band_of_the_installed_sdk() {
  setup 10.0.203; add_set 10.0.200 10.204.1 26.4.10259; add_set 10.0.400 10.405.1 27.2.10029; add_xcode Xcode_26.4.app; add_xcode Xcode_27.2.app
  run
  [ "$(chosen)" = 10.0.204.1 ]
}
t_compares_versions_numerically() {
  setup; add_set 10.0.400 10.405.2 27.2.10029; add_set 10.0.400 10.405.10 27.2.10040; add_xcode Xcode_27.2.app
  run
  [ "$(chosen)" = 10.0.405.10 ]
}
t_ignores_prerelease_sets() {
  setup; add_set 10.0.400 10.405.1 27.2.10029; add_set 10.0.400 10.406.0-preview.1 27.2.10050; add_xcode Xcode_27.2.app
  run
  [ "$(chosen)" = 10.0.405.1 ]
}
t_accepts_a_patch_release_of_the_xcode() {
  setup; add_set 10.0.400 10.405.1 27.2.10029; add_xcode Xcode_27.2.1.app
  run
  [ "$(chosen)" = 10.0.405.1 ]
}
t_accepts_the_bare_major_name_for_an_x0_xcode() {
  setup; add_set 10.0.400 10.401.0 27.0.10722; add_set 10.0.400 10.403.0 27.1.10018; add_xcode Xcode_27.app
  run
  [ "$(chosen)" = 10.0.401 ]
}
t_does_not_take_xcode_27_10_for_27_1() {
  setup; add_set 10.0.400 10.403.0 27.1.10018; add_xcode Xcode_27.10.app
  run
  [ "$(cat "$WORK/exit")" != 0 ]
}
t_passes_over_a_set_it_cannot_fetch() {
  setup; add_set 10.0.400 10.405.1 27.2.10029; list_only 10.0.400 10.405.3; add_xcode Xcode_27.2.app
  run
  [ "$(chosen)" = 10.0.405.1 ]
}
t_fails_and_lists_the_installed_xcodes_when_no_set_matches() {
  setup; add_set 10.0.400 10.405.2 27.3.10074; add_xcode Xcode_26.4.app; add_xcode Xcode_27.2.app
  run
  [ "$(cat "$WORK/exit")" != 0 ] && [ ! -s "$WORK/out.txt" ] && grep -q "Xcode_27.2.app" "$WORK/err.txt"
}
t_fails_when_the_feed_has_no_sets_for_the_band() {
  setup 10.0.503; add_set 10.0.400 10.405.1 27.2.10029; add_xcode Xcode_27.2.app
  run
  [ "$(cat "$WORK/exit")" != 0 ] && [ ! -s "$WORK/out.txt" ] && grep -q "10.0.500" "$WORK/err.txt"
}
t_looks_at_no_more_than_max_sets() {
  setup; add_set 10.0.400 10.403.0 27.1.10018; add_set 10.0.400 10.404.0 27.3.1; add_set 10.0.400 10.405.0 27.3.2; add_xcode Xcode_27.1.app
  run MAX_SETS=2
  [ "$(cat "$WORK/exit")" != 0 ]
}

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "ios-workload-set: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
