#!/usr/bin/env bash
# The new-code coverage gate over the Cobertura reports of `dotnet test --collect:"XPlat Code Coverage"
# --settings coverage.runsettings`. CI's build-test job and tests/scripts/coverage.sh both run it.
#
# 1. Guard: fails when there is no report, when an expected assembly is in no report, or when all reports
#    together measure fewer than MIN_LINES lines. With EXPECT_REPORTS (CI's coverage job, which merges the reports of
#    parallel jobs and shards) it also fails unless there are exactly that many reports and each covers a line: a shard
#    whose upload went missing, or whose filter selected no test, must not read as "covered". A repeated <Include> in coverage.runsettings silently drops
#    assemblies (Coverlet 10 keeps the first) or empties the report, and a diff gate reads missing as "covered".
# 2. Summary: line and branch coverage per assembly, merged across the reports (a line counts once if any suite hits
#    it; a branch point counts the report that covers most of its branches, since Cobertura names no branch). With a
#    base ref, the same two numbers for each changed file the reports measure (the whole file, not only its changed
#    lines; diff-cover's table below gives those).
# 3. With a base ref: diff-cover over the lines this branch adds or changes. Files absent from every report
#    (generated code, tests) are not counted.
#
# 4. JS (JS_COVERAGE: folders of V8 coverage files, the E2E shards' and node --test's): tests/scripts/js-coverage.mjs
#    turns them into js.cobertura.xml, line coverage per script joins the summary, and with a base ref diff-cover
#    reports the JS lines this branch adds or changes (js-diff.md). Report only, unless JS_FAIL_UNDER is set; no JS
#    measured is a warning. It runs before step 3's gate, so a failing .NET gate still leaves the JS report.
#
# Usage: coverage-gate.sh <coverage-dir> [base-ref]
# Env:   FAIL_UNDER (changed-lines threshold, %), MIN_LINES, REPORT_DIR (summary.md, diff.md, diff.html),
#        EXPECT_ASSEMBLIES (comma list; default: the [Name]* entries of coverage.runsettings' Include),
#        EXPECT_REPORTS (the number of reports; unset: any number, merged),
#        JS_COVERAGE (space-separated folders of V8 coverage JSON), JS_FAIL_UNDER (unset: the JS is reported, not gated)
set -euo pipefail

COV_DIR="${1:?usage: coverage-gate.sh <coverage-dir> [base-ref]}"
BASE="${2:-}"
FAIL_UNDER="${FAIL_UNDER:-90}"   # The one place the threshold lives. Razor markup lines are noisy; raise it later.
MIN_LINES="${MIN_LINES:-1000}"   # Hoss.Tests alone measures ~900 lines of src/Hoss; all suites together ~3000+.
REPORT_DIR="${REPORT_DIR:-coverage-report}"
DIFF_COVER_VERSION=12.0.0
RUNSETTINGS="$(cd "$(dirname "$0")/../.." && pwd)/coverage.runsettings"
if [ -z "${EXPECT_ASSEMBLIES:-}" ]; then
  EXPECT_ASSEMBLIES="$(sed -n 's/.*<Include>\(.*\)<\/Include>.*/\1/p' "$RUNSETTINGS" | head -n 1 | sed 's/\[\([^]]*\)\]\*/\1/g')"
fi

reports=()
while IFS= read -r f; do reports+=("$f"); done < <(find "$COV_DIR" -name coverage.cobertura.xml 2>/dev/null | sort)
if [ "${#reports[@]}" -eq 0 ]; then
  echo "coverage-gate: no coverage.cobertura.xml under '$COV_DIR' (did the tests run with --collect:\"XPlat Code Coverage\"?)" >&2
  exit 1
fi
if [ -n "${EXPECT_REPORTS:-}" ] && [ "${#reports[@]}" != "$EXPECT_REPORTS" ]; then
  echo "coverage-gate: ${#reports[@]} report(s), expected $EXPECT_REPORTS (EXPECT_REPORTS): a test job or shard uploaded none, or one too many:" >&2
  printf '  %s\n' "${reports[@]}" >&2
  exit 1
fi
mkdir -p "$REPORT_DIR"

# The files this branch changes (as diff-cover sees them: from the merge base, staged and unstaged too), absolute.
CHANGED="$REPORT_DIR/changed-files.txt"
: > "$CHANGED"
top=""
if [ -n "$BASE" ]; then
  top="$(git rev-parse --show-toplevel)"
  git diff --name-only "$(git merge-base "$BASE" HEAD)" | sed "s#^#$top/#" > "$CHANGED"
fi

python3 - "$MIN_LINES" "$EXPECT_ASSEMBLIES" "$REPORT_DIR/summary.md" "${EXPECT_REPORTS:-}" "$CHANGED" "$top" "${reports[@]}" <<'PY'
import os, re, sys, xml.etree.ElementTree as ET
min_lines, expected, out, counted = int(sys.argv[1]), sys.argv[2].split(","), sys.argv[3], sys.argv[4]
changed_list, top, paths = sys.argv[5], sys.argv[6], sys.argv[7:]
changed = [line.strip() for line in open(changed_list) if line.strip()]
lines = {}     # package -> {(file, line): covered}
branches = {}  # package -> {(file, line): (covered, total)}, the report covering most of the line's branches
idle = []      # reports that cover no line
for path in paths:
    root = ET.parse(path).getroot()
    if not any(int(line.get("hits", "0")) > 0 for line in root.iter("line")):
        idle.append(path)
    sources = [s.text or "" for s in root.iter("source")] or [""]
    for package in root.iter("package"):
        seen = lines.setdefault(package.get("name"), {})
        for cls in package.iter("class"):
            candidates = [os.path.join(s, cls.get("filename")) for s in sources]
            file = os.path.normpath(next((c for c in candidates if os.path.exists(c)), candidates[0]))
            for line in cls.iter("line"):
                key = (file, line.get("number"))
                seen[key] = seen.get(key, False) or int(line.get("hits", "0")) > 0
                points = re.search(r"\((\d+)/(\d+)\)", line.get("condition-coverage", ""))
                if line.get("branch") == "True" and points:
                    hit, total = int(points.group(1)), int(points.group(2))
                    known = branches.setdefault(package.get("name"), {})
                    known[key] = max(known.get(key, (0, total)), (hit, total))

def percent(covered, total):
    return f"{100 * covered / total:.1f}%" if total else "–"

def row(name, measured, points):
    line_total, line_covered = len(measured), sum(measured.values())
    branch_total, branch_covered = sum(t for _, t in points.values()), sum(c for c, _ in points.values())
    return (f"| {name} | {line_total} | {line_covered} | {percent(line_covered, line_total)} "
            f"| {branch_total} | {branch_covered} | {percent(branch_covered, branch_total)} |")

header = ["| {} | Lines | Covered | Line coverage | Branches | Covered | Branch coverage |", "|---|---:|---:|---:|---:|---:|---:|"]
rows = [header[0].format("Assembly"), header[1]]
for name in sorted(lines):
    rows.append(row(name, lines[name], branches.get(name, {})))
total = sum(len(v) for v in lines.values())
text = f"### Coverage by assembly ({len(paths)} report(s), merged)\n\n" + "\n".join(rows) + "\n"
files = sorted({file for measured in lines.values() for file, _ in measured} & set(map(os.path.normpath, changed)))
if files:
    rows = [header[0].format("Changed file"), header[1]]
    for file in files:
        measured = {k: v for package in lines.values() for k, v in package.items() if k[0] == file}
        points = {k: v for package in branches.values() for k, v in package.items() if k[0] == file}
        rows.append(row(os.path.relpath(file, top), measured, points))
    text += "\n### Coverage of the changed files (whole files)\n\n" + "\n".join(rows) + "\n"
open(out, "w").write(text)
print(text)
if total < min_lines:
    sys.exit(f"coverage-gate: near-empty coverage, {total} line(s) measured (MIN_LINES={min_lines}). "
             "A repeated <Include>/<Exclude> in coverage.runsettings does this: keep one comma-separated list per element.")
if counted and idle:
    sys.exit("coverage-gate: " + ", ".join(idle) + " covers no line: its tests did not run (a shard filter that "
             "selects nothing?) or Coverlet measured nothing.")
missing = [name for name in expected if name and name not in lines]
if missing:
    sys.exit(f"coverage-gate: {', '.join(missing)} measured by no report. Check coverage.runsettings has one "
             "<Include> element (Coverlet keeps only the first) and that a suite loads the assembly.")
PY

JS_REPORT=""
if [ -n "${JS_COVERAGE:-}" ]; then
  # shellcheck disable=SC2086 # one word per folder
  if node "$(dirname "$0")/js-coverage.mjs" --root "$(git rev-parse --show-toplevel)" "$REPORT_DIR" $JS_COVERAGE; then
    JS_REPORT="$REPORT_DIR/js.cobertura.xml"
    { echo; cat "$REPORT_DIR/js-summary.md"; } >> "$REPORT_DIR/summary.md"
  else
    echo "::warning title=JS coverage::no coverage of src/Hoss.Ui/wwwroot/hoss-*.js in JS_COVERAGE ($JS_COVERAGE)"
  fi
fi

[ -z "$BASE" ] && exit 0

# diff-cover in its own venv (pinned; no system pip, which PEP 668 may refuse).
VENV="${XDG_CACHE_HOME:-$HOME/.cache}/hoss-diff-cover-$DIFF_COVER_VERSION"
if [ ! -x "$VENV/bin/diff-cover" ]; then
  python3 -m venv "$VENV"
  "$VENV/bin/pip" install --quiet --disable-pip-version-check "diff-cover==$DIFF_COVER_VERSION"
fi

js_status=0
if [ -n "$JS_REPORT" ]; then
  echo "coverage-gate: JS lines changed since '$BASE', ${JS_FAIL_UNDER:+fail-under ${JS_FAIL_UNDER}%}${JS_FAIL_UNDER:-report only}"
  "$VENV/bin/diff-cover" "$JS_REPORT" --compare-branch "$BASE" --fail-under "${JS_FAIL_UNDER:-0}" \
    --format "html:$REPORT_DIR/js-diff.html,markdown:$REPORT_DIR/js-diff.md" || js_status=$?
  sed -i '1s/.*/### JS diff coverage'"${JS_FAIL_UNDER:+ (gate: ${JS_FAIL_UNDER}%)}${JS_FAIL_UNDER:- (report only)}"'/' "$REPORT_DIR/js-diff.md"
fi

echo "coverage-gate: lines changed since '$BASE', fail-under ${FAIL_UNDER}%"
"$VENV/bin/diff-cover" "${reports[@]}" --compare-branch "$BASE" --fail-under "$FAIL_UNDER" \
  --format "html:$REPORT_DIR/diff.html,markdown:$REPORT_DIR/diff.md"
exit "$js_status"
