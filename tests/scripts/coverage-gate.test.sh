#!/usr/bin/env bash
# Tests for tests/scripts/coverage-gate.sh (the new-code coverage gate) on hand-written Cobertura reports
# in a throwaway git repo. No .NET. The diff cases need diff-cover, which the gate installs itself.
# Run: bash tests/scripts/coverage-gate.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
GATE="$HERE/coverage-gate.sh"
PASS=0; FAILED=0

# A repo with one source file on main and a branch that adds two lines to it (lines 3 and 4).
setup() {
  WORK="$(mktemp -d)"; REPO="$WORK/repo"; COV="$WORK/cov"
  mkdir -p "$REPO/src/Hoss" "$COV"
  git -C "$REPO" init -q -b main
  printf 'a\nb\n' > "$REPO/src/Hoss/Thing.cs"
  git -C "$REPO" add . && git -C "$REPO" -c user.name=t -c user.email=t@t commit -qm base
  git -C "$REPO" checkout -qb feature
  printf 'a\nb\nc\nd\n' > "$REPO/src/Hoss/Thing.cs"
  git -C "$REPO" -c user.name=t -c user.email=t@t commit -qam change
}

# report <dir> <package> <filename> <line:hits[:covered/branches]>... : a minimal Coverlet-shaped Cobertura file; a
# third field makes the line a branch point, as Coverlet writes it (condition-coverage="50% (1/2)").
report() {
  local dir="$COV/$1" package="$2" file="$3" lines="" pair number hits branches; shift 3
  for pair in "$@"; do
    IFS=: read -r number hits branches <<< "$pair"
    if [ -n "$branches" ]; then
      lines+="<line number=\"$number\" hits=\"$hits\" branch=\"True\" condition-coverage=\"$(( 100 * ${branches%/*} / ${branches#*/} ))% ($branches)\"><conditions><condition number=\"0\" type=\"jump\" coverage=\"0%\" /></conditions></line>"
    else
      lines+="<line number=\"$number\" hits=\"$hits\" branch=\"False\" />"
    fi
  done
  mkdir -p "$dir"
  cat > "$dir/coverage.cobertura.xml" <<XML
<?xml version="1.0" encoding="utf-8"?>
<coverage version="1.9"><sources><source>$REPO/src/</source></sources><packages>
<package name="$package"><classes><class name="X" filename="$file"><methods /><lines>$lines</lines></class></classes></package>
</packages></coverage>
XML
}

# What a repeated <Include> in coverage.runsettings produces: a valid report that measures nothing.
empty_report() {
  mkdir -p "$COV/empty"
  printf '<?xml version="1.0" encoding="utf-8"?>\n<coverage version="1.9"><sources /><packages /></coverage>\n' \
    > "$COV/empty/coverage.cobertura.xml"
}

# The fake reports measure only Hoss; the cases below that check the expected list override it.
gate() { (cd "$REPO" && env REPORT_DIR="$WORK/out" EXPECT_ASSEMBLIES=Hoss "$@" bash "$GATE" "$COV" ${BASE:+"$BASE"}) > "$WORK/log" 2>&1; echo $? > "$WORK/exit"; }
exit_is() { [ "$(cat "$WORK/exit")" = "$1" ]; }
says() { grep -q -- "$1" "$WORK/log"; }

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/log" 2>/dev/null; fi
  rm -rf "$WORK"
}

t_no_reports_fails() {
  setup; BASE='' gate MIN_LINES=1
  exit_is 1 && says 'no coverage.cobertura.xml'
}

t_empty_report_fails() {
  setup; empty_report; BASE='' gate MIN_LINES=1
  exit_is 1 && says 'near-empty'
}

t_too_few_lines_fails() {
  setup; report a Hoss Hoss/Thing.cs 1:1 2:1 3:1 4:1; BASE='' gate MIN_LINES=5
  exit_is 1 && says 'near-empty'
}

t_missing_assembly_fails() {
  # Coverlet 10 keeps only the first of repeated <Include> elements: the report is not empty, an assembly is gone.
  setup; report a Hoss Hoss/Thing.cs 1:1; BASE='' gate MIN_LINES=1 EXPECT_ASSEMBLIES=Hoss,Hoss.Ui
  exit_is 1 && says 'Hoss.Ui'
}

t_expected_assemblies_default_to_the_runsettings_include() {
  setup; report a Hoss Hoss/Thing.cs 1:1; BASE='' gate MIN_LINES=1 EXPECT_ASSEMBLIES=
  exit_is 1 && says 'Hoss.Web'
}

t_summary_merges_reports_per_assembly() {
  # Line 3 is covered only by the second report, line 4 by neither: Hoss is 3 of 4 lines.
  setup; report a Hoss Hoss/Thing.cs 1:1 2:1 3:0 4:0; report b Hoss Hoss/Thing.cs 1:0 2:0 3:2 4:0
  BASE='' gate MIN_LINES=4
  exit_is 0 && says '| Hoss | 4 | 3 | 75.0% |' && grep -q '| Hoss | 4 | 3 | 75.0% |' "$WORK/out/summary.md"
}

t_summary_shows_branch_coverage_beside_line_coverage() {
  # Line 2 has two branches, line 4 four; the first report covers 1 of line 2's, the second 2 of line 2's and 1 of
  # line 4's. Merged, each line counts the report that covers most of its branches: 2 + 1 of 6.
  setup; report a Hoss Hoss/Thing.cs 1:1 2:1:1/2 3:1 4:0:0/4; report b Hoss Hoss/Thing.cs 1:0 2:2:2/2 3:0 4:1:1/4
  BASE='' gate MIN_LINES=4
  exit_is 0 && says '| Assembly | Lines | Covered | Line coverage | Branches | Covered | Branch coverage |' &&
    grep -q '| Hoss | 4 | 4 | 100.0% | 6 | 3 | 50.0% |' "$WORK/out/summary.md"
}

t_an_assembly_without_branches_shows_a_dash() {
  setup; report a Hoss Hoss/Thing.cs 1:1 2:1 3:1 4:0; BASE='' gate MIN_LINES=4
  exit_is 0 && says '| Hoss | 4 | 3 | 75.0% | 0 | 0 | – |'
}

t_summary_shows_each_changed_file() {
  # The branch changes src/Hoss/Thing.cs, not src/Hoss/Other.cs: one row, the whole file's lines and branches.
  setup; report a Hoss Hoss/Thing.cs 1:1 2:1:1/2 3:1 4:0; report b Hoss Hoss/Other.cs 1:1
  BASE=main gate MIN_LINES=5 FAIL_UNDER=0
  exit_is 0 && grep -q '### Coverage of the changed files' "$WORK/out/summary.md" &&
    grep -q '| src/Hoss/Thing.cs | 4 | 3 | 75.0% | 2 | 1 | 50.0% |' "$WORK/out/summary.md" &&
    ! grep -q 'Other.cs' "$WORK/out/summary.md"
}

t_changed_lines_below_threshold_fail() {
  # The branch adds lines 3 and 4; only line 3 is covered: 50% of the changed lines.
  setup; report a Hoss Hoss/Thing.cs 1:1 2:1 3:1 4:0; BASE=main gate MIN_LINES=4
  exit_is 1 && says '50%' && [ -s "$WORK/out/diff.html" ] && [ -s "$WORK/out/diff.md" ]
}

t_fail_under_overrides_threshold() {
  setup; report a Hoss Hoss/Thing.cs 1:1 2:1 3:1 4:0; BASE=main gate MIN_LINES=4 FAIL_UNDER=50
  exit_is 0
}

t_changed_lines_covered_pass() {
  setup; report a Hoss Hoss/Thing.cs 1:0 2:0 3:1 4:1; BASE=main gate MIN_LINES=4
  exit_is 0 && says '100%'
}

t_fewer_reports_than_expected_fail() {
  # CI's coverage job merges every shard's report: a shard whose upload went missing must not read as "covered".
  setup; report a Hoss Hoss/Thing.cs 1:1; report b Hoss Hoss/Thing.cs 2:1; BASE='' gate MIN_LINES=1 EXPECT_REPORTS=3
  exit_is 1 && says '2 report(s), expected 3'
}

t_more_reports_than_expected_fail() {
  setup; report a Hoss Hoss/Thing.cs 1:1; report b Hoss Hoss/Thing.cs 2:1; BASE='' gate MIN_LINES=1 EXPECT_REPORTS=1
  exit_is 1 && says '2 report(s), expected 1'
}

t_the_expected_report_count_passes() {
  setup; report a Hoss Hoss/Thing.cs 1:1; report b Hoss Hoss/Thing.cs 2:1; BASE='' gate MIN_LINES=1 EXPECT_REPORTS=2
  exit_is 0
}

t_a_report_that_covers_nothing_fails_with_a_count() {
  # The other reports measure enough together, but one shard ran no test (a filter that selects nothing).
  setup; report a Hoss Hoss/Thing.cs 1:1 2:1; report b Hoss Hoss/Thing.cs 1:0 2:0; BASE='' gate MIN_LINES=1 EXPECT_REPORTS=2
  exit_is 1 && says 'covers no line' && says '/b/coverage.cobertura.xml'
}

t_an_empty_shard_report_fails_with_a_count() {
  setup; report a Hoss Hoss/Thing.cs 1:1 2:1; empty_report; BASE='' gate MIN_LINES=1 EXPECT_REPORTS=2
  exit_is 1 && says 'covers no line' && says '/empty/coverage.cobertura.xml'
}

t_without_a_count_a_report_that_covers_nothing_is_merged() {
  # Locally (tests/scripts/coverage.sh) the count is not set and the merged guards apply as before.
  setup; report a Hoss Hoss/Thing.cs 1:1 2:1; report b Hoss Hoss/Thing.cs 1:0 2:0; BASE='' gate MIN_LINES=1
  exit_is 0
}

# JS (JS_COVERAGE): the branch adds src/Hoss.Ui/wwwroot/hoss-one.js (two code lines); a V8 coverage file ran line 1 only.
js_setup() {
  setup; report a Hoss Hoss/Thing.cs 1:1 2:1 3:1 4:1
  mkdir -p "$REPO/src/Hoss.Ui/wwwroot" "$WORK/js"
  printf 'let a = 1;\nfunction f() { return 2; }\n' > "$REPO/src/Hoss.Ui/wwwroot/hoss-one.js"
  git -C "$REPO" add . && git -C "$REPO" -c user.name=t -c user.email=t@t commit -qm js
  printf '{"result":[{"url":"http://localhost/_content/Hoss.Ui/hoss-one.js","functions":[{"ranges":[{"startOffset":0,"endOffset":38,"count":1}]},{"ranges":[{"startOffset":11,"endOffset":37,"count":0}]}]}]}' \
    > "$WORK/js/page-1.json"
}

t_js_summary_lists_each_script() {
  js_setup; BASE='' gate MIN_LINES=1 JS_COVERAGE="$WORK/js"
  exit_is 0 && grep -q 'JS coverage by script' "$WORK/out/summary.md" && grep -q '| hoss-one.js | 2 | 1 | 50.0% |' "$WORK/out/summary.md"
}

t_js_changed_lines_are_reported_not_gated() {
  js_setup; BASE=main gate MIN_LINES=1 JS_COVERAGE="$WORK/js"
  exit_is 0 && grep -q "hoss-one" "$WORK/out/js-diff.md" && grep -q "Coverage\*\*: 50%" "$WORK/out/js-diff.md"
}

t_js_fail_under_gates_the_js() {
  js_setup; BASE=main gate MIN_LINES=1 JS_COVERAGE="$WORK/js" JS_FAIL_UNDER=90
  exit_is 1
}

t_js_coverage_with_nothing_measured_warns() {
  js_setup; rm "$WORK/js/page-1.json"; BASE='' gate MIN_LINES=1 JS_COVERAGE="$WORK/js"
  exit_is 0 && says '::warning title=JS coverage::'
}

t_runsettings_keeps_one_list_per_element() {
  # The gotcha itself: a second <Include>/<Exclude> silently empties the report.
  WORK="$(mktemp -d)"; : > "$WORK/log"
  [ "$(grep -c '<Include>' "$ROOT/coverage.runsettings")" = 1 ] &&
  [ "$(grep -c '<Exclude>' "$ROOT/coverage.runsettings")" -le 1 ] &&
  [ "$(grep -c '<ExcludeByFile>' "$ROOT/coverage.runsettings")" = 1 ]
}

check "no reports fails" t_no_reports_fails
check "an empty report (repeated <Include>) fails" t_empty_report_fails
check "a report below MIN_LINES fails" t_too_few_lines_fails
check "an expected assembly missing from every report fails" t_missing_assembly_fails
check "the expected assemblies default to the coverage.runsettings Include" t_expected_assemblies_default_to_the_runsettings_include
check "the summary merges reports per assembly" t_summary_merges_reports_per_assembly
check "the summary shows branch coverage beside line coverage" t_summary_shows_branch_coverage_beside_line_coverage
check "an assembly without branches shows a dash" t_an_assembly_without_branches_shows_a_dash
check "with a base, the summary shows each changed file's lines and branches" t_summary_shows_each_changed_file
check "changed lines below the threshold fail, with HTML and markdown reports" t_changed_lines_below_threshold_fail
check "FAIL_UNDER overrides the threshold" t_fail_under_overrides_threshold
check "fully covered changed lines pass" t_changed_lines_covered_pass
check "fewer reports than EXPECT_REPORTS fail" t_fewer_reports_than_expected_fail
check "more reports than EXPECT_REPORTS fail" t_more_reports_than_expected_fail
check "the EXPECT_REPORTS count passes" t_the_expected_report_count_passes
check "with EXPECT_REPORTS, a report that covers nothing fails and is named" t_a_report_that_covers_nothing_fails_with_a_count
check "with EXPECT_REPORTS, an empty report fails and is named" t_an_empty_shard_report_fails_with_a_count
check "without EXPECT_REPORTS, a report that covers nothing is merged as before" t_without_a_count_a_report_that_covers_nothing_is_merged
check "coverage.runsettings keeps one list per element" t_runsettings_keeps_one_list_per_element
check "JS_COVERAGE adds line coverage per script to the summary" t_js_summary_lists_each_script
check "JS changed lines are reported, not gated" t_js_changed_lines_are_reported_not_gated
check "JS_FAIL_UNDER makes the JS a gate" t_js_fail_under_gates_the_js
check "JS_COVERAGE with nothing measured warns and passes" t_js_coverage_with_nothing_measured_warns

echo "coverage-gate.test.sh: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
