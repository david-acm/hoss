#!/usr/bin/env bash
# Runs docs/telemetry/launch-scorecard.kql over the sample telemetry in tests/telemetry/launch-scorecard.sample.kql on a
# Kusto engine and compares the rows with tests/telemetry/launch-scorecard.expected.csv (#310): rematch seats, the live
# smoke run, iOS launches without a device id, week edges. It needs a Kusto engine, so it runs only with KUSTO_URL set:
# the free Kusto emulator works (docker run -e ACCEPT_EULA=Y -p 8080:8080
# mcr.microsoft.com/azuredataexplorer/kustainer-linux, then KUSTO_URL=http://localhost:8080; its licence is Microsoft's,
# accepted by whoever runs it). Without it the test says it was skipped and passes; CI does not run it.
# Run: KUSTO_URL=http://localhost:8080 bash tests/scripts/launch-scorecard.test.sh
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
if [ -z "${KUSTO_URL:-}" ]; then
  echo "launch-scorecard: skipped (no KUSTO_URL)"; exit 0
fi
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
# "now" is fixed, so the open weeks and the shown-once-over percentages do not move with the calendar.
{ cat "$ROOT/tests/telemetry/launch-scorecard.sample.kql"
  sed 's/now()/datetime(2027-01-20T12:00:00Z)/g' "$ROOT/docs/telemetry/launch-scorecard.kql"; } > "$WORK/query.kql"
python3 - "$WORK/query.kql" "${KUSTO_DATABASE:-NetDefaultDB}" > "$WORK/body.json" <<'PY'
import json, sys
print(json.dumps({"db": sys.argv[2], "csl": open(sys.argv[1]).read()}))
PY
curl -sS --fail-with-body -X POST "$KUSTO_URL/v1/rest/query" -H 'Content-Type: application/json' --data-binary @"$WORK/body.json" > "$WORK/answer.json"
python3 - "$WORK/answer.json" > "$WORK/actual.csv" <<'PY'
import json, sys
table = json.load(open(sys.argv[1]))["Tables"][0]
cell = lambda v: "" if v is None else (("%g" % v) if isinstance(v, float) else str(v))
print(",".join(c["ColumnName"] for c in table["Columns"]))
for row in table["Rows"]:
    print(",".join(cell(v) for v in row))
PY
if diff -u "$ROOT/tests/telemetry/launch-scorecard.expected.csv" "$WORK/actual.csv"; then
  echo "launch-scorecard: the sample's rows are as expected"
else
  echo "launch-scorecard: FAILED (expected - , got +)"; exit 1
fi
