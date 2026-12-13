#!/usr/bin/env bash
# The new-code coverage gate over the Cobertura reports of `dotnet test --collect:"XPlat Code Coverage"
# --settings coverage.runsettings`. CI's build-test job and tests/scripts/coverage.sh both run it.
#
# 1. Guard: fails when there is no report, or when all reports together measure fewer than MIN_LINES lines.
#    A repeated <Include> in coverage.runsettings gives an empty report, which a diff gate reads as "covered".
# 2. Summary: line coverage per assembly, merged across the reports (a line counts once if any suite hits it).
# 3. With a base ref: diff-cover over the lines this branch adds or changes. Files absent from every report
#    (generated code, tests) are not counted.
#
# Usage: coverage-gate.sh <coverage-dir> [base-ref]
# Env:   FAIL_UNDER (changed-lines threshold, %), MIN_LINES, REPORT_DIR (summary.md, diff.md, diff.html)
set -euo pipefail

COV_DIR="${1:?usage: coverage-gate.sh <coverage-dir> [base-ref]}"
BASE="${2:-}"
FAIL_UNDER="${FAIL_UNDER:-90}"   # The one place the threshold lives. Razor markup lines are noisy; raise it later.
MIN_LINES="${MIN_LINES:-1000}"   # Hoss.Tests alone measures ~900 lines of src/Hoss; all suites together ~3000+.
REPORT_DIR="${REPORT_DIR:-coverage-report}"
DIFF_COVER_VERSION=12.0.0

reports=()
while IFS= read -r f; do reports+=("$f"); done < <(find "$COV_DIR" -name coverage.cobertura.xml 2>/dev/null | sort)
if [ "${#reports[@]}" -eq 0 ]; then
  echo "coverage-gate: no coverage.cobertura.xml under '$COV_DIR' (did the tests run with --collect:\"XPlat Code Coverage\"?)" >&2
  exit 1
fi
mkdir -p "$REPORT_DIR"

python3 - "$MIN_LINES" "$REPORT_DIR/summary.md" "${reports[@]}" <<'PY'
import os, sys, xml.etree.ElementTree as ET
min_lines, out, paths = int(sys.argv[1]), sys.argv[2], sys.argv[3:]
lines = {}  # package -> {(file, line): covered}
for path in paths:
    root = ET.parse(path).getroot()
    sources = [s.text or "" for s in root.iter("source")] or [""]
    for package in root.iter("package"):
        seen = lines.setdefault(package.get("name"), {})
        for cls in package.iter("class"):
            candidates = [os.path.join(s, cls.get("filename")) for s in sources]
            file = os.path.normpath(next((c for c in candidates if os.path.exists(c)), candidates[0]))
            for line in cls.iter("line"):
                key = (file, line.get("number"))
                seen[key] = seen.get(key, False) or int(line.get("hits", "0")) > 0
rows = ["| Assembly | Lines | Covered | Line coverage |", "|---|---:|---:|---:|"]
for name in sorted(lines):
    total, covered = len(lines[name]), sum(lines[name].values())
    rows.append(f"| {name} | {total} | {covered} | {100 * covered / max(total, 1):.1f}% |")
total = sum(len(v) for v in lines.values())
text = f"### Coverage by assembly ({len(paths)} report(s), merged)\n\n" + "\n".join(rows) + "\n"
open(out, "w").write(text)
print(text)
if total < min_lines:
    sys.exit(f"coverage-gate: near-empty coverage, {total} line(s) measured (MIN_LINES={min_lines}). "
             "A repeated <Include>/<Exclude> in coverage.runsettings does this: keep one comma-separated list per element.")
PY

[ -z "$BASE" ] && exit 0

# diff-cover in its own venv (pinned; no system pip, which PEP 668 may refuse).
VENV="${XDG_CACHE_HOME:-$HOME/.cache}/hoss-diff-cover-$DIFF_COVER_VERSION"
if [ ! -x "$VENV/bin/diff-cover" ]; then
  python3 -m venv "$VENV"
  "$VENV/bin/pip" install --quiet --disable-pip-version-check "diff-cover==$DIFF_COVER_VERSION"
fi

echo "coverage-gate: lines changed since '$BASE', fail-under ${FAIL_UNDER}%"
"$VENV/bin/diff-cover" "${reports[@]}" --compare-branch "$BASE" --fail-under "$FAIL_UNDER" \
  --format "html:$REPORT_DIR/diff.html,markdown:$REPORT_DIR/diff.md"
