#!/usr/bin/env bash
# Tests for .github/scripts/select-xcode.sh: picks the Xcode the installed .NET iOS workload requires. Runs against a fake
# dotnet packs dir, a fake /Applications and a stand-in for `sudo xcode-select -s`, so it needs no macOS.
# Run: bash tests/scripts/select-xcode.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
SELECT="$HERE/../../.github/scripts/select-xcode.sh"
PASS=0; FAILED=0

setup() {
  WORK="$(mktemp -d)"
  # Records the directory it is given (its last argument), as `sudo xcode-select -s <dir>` takes it.
  cat > "$WORK/record" <<'SH'
#!/usr/bin/env bash
for a; do last="$a"; done
printf %s "$last" > "$RECORD_TO"
SH
  chmod +x "$WORK/record"
  export RECORD_TO="$WORK/selected"
}
add_pack() { # add_pack <tfm_sdk> <pack version> <xcode> [underscore-only]
  local dir="$WORK/packs/Microsoft.iOS.Sdk.$1/$2/targets"; mkdir -p "$dir"
  if [ "${4:-}" = underscore-only ]; then   # how the 26.x packs spell it
    printf '<Project><PropertyGroup>\n\t\t<_RecommendedXcodeVersion>%s</_RecommendedXcodeVersion>\n</PropertyGroup></Project>\n' "$3" \
      > "$dir/Microsoft.iOS.Sdk.Versions.props"
  else                                      # how the 27.x packs spell it
    # shellcheck disable=SC2016 # $(RecommendedXcodeVersion) is MSBuild text, written as is
    printf '<Project><PropertyGroup>\n\t\t<RecommendedXcodeVersion>%s</RecommendedXcodeVersion>\n\t\t<_RecommendedXcodeVersion>$(RecommendedXcodeVersion)</_RecommendedXcodeVersion>\n</PropertyGroup></Project>\n' "$3" \
      > "$dir/Microsoft.iOS.Sdk.Versions.props"
  fi
}
add_xcode() { mkdir -p "$WORK/Applications/$1/Contents/Developer"; }
run() {
  env DOTNET_ROOT="$WORK" XCODE_APPLICATIONS_DIR="$WORK/Applications" XCODE_SELECT_CMD="$WORK/record" "$@" \
    bash "$SELECT" > "$WORK/out.txt" 2>&1; echo $? > "$WORK/exit"
}
selected() { cat "$WORK/selected" 2>/dev/null; }
check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/out.txt"; fi
}

t_selects_the_xcode_of_the_newest_pack_for_the_tfm() {
  setup; add_pack net10.0_26.0 26.0.11017 26.0; add_pack net10.0_27.2 27.2.10029 27.2; add_pack net9.0_27.5 27.5.1 27.5
  add_xcode Xcode_26.0.app; add_xcode Xcode_27.2.app; add_xcode Xcode_27.5.app
  run TARGET_FRAMEWORK=net10.0
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(selected)" = "$WORK/Applications/Xcode_27.2.app/Contents/Developer" ]
}
t_reads_the_underscore_only_spelling() {
  setup; add_pack net10.0_26.4 26.4.10259 26.4 underscore-only; add_xcode Xcode_26.4.app
  run
  [ "$(cat "$WORK/exit")" = 0 ] && [ "$(selected)" = "$WORK/Applications/Xcode_26.4.app/Contents/Developer" ]
}
t_compares_versions_numerically() {
  setup; add_pack net10.0_27.2 27.2.1 27.2; add_pack net10.0_27.10 27.10.1 27.10; add_xcode Xcode_27.2.app; add_xcode Xcode_27.10.app
  run
  [ "$(selected)" = "$WORK/Applications/Xcode_27.10.app/Contents/Developer" ]
}
t_accepts_a_patch_release_of_the_required_xcode() {
  setup; add_pack net10.0_26.4 26.4.1 26.4; add_xcode Xcode_26.4.1.app; add_xcode Xcode_26.5.app
  run
  [ "$(selected)" = "$WORK/Applications/Xcode_26.4.1.app/Contents/Developer" ]
}
t_accepts_the_bare_major_name_for_an_x0_release() {
  setup; add_pack net10.0_27.0 27.0.1 27.0; add_xcode Xcode_27.app
  run
  [ "$(selected)" = "$WORK/Applications/Xcode_27.app/Contents/Developer" ]
}
t_fails_and_lists_the_installed_xcodes_when_none_matches() {
  setup; add_pack net10.0_27.2 27.2.1 27.2; add_xcode Xcode_26.4.app
  run
  [ "$(cat "$WORK/exit")" != 0 ] && [ -z "$(selected)" ] && grep -q "27.2" "$WORK/out.txt" && grep -q "Xcode_26.4.app" "$WORK/out.txt"
}
t_fails_without_an_ios_pack() {
  setup; add_xcode Xcode_27.2.app
  run
  [ "$(cat "$WORK/exit")" != 0 ] && [ -z "$(selected)" ] && grep -q "maui-ios" "$WORK/out.txt"
}

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "select-xcode: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
