#!/usr/bin/env bash
# The saved telemetry queries live once, as docs/telemetry/*.kql, and are loaded by both docs/telemetry.md (each one
# embedded verbatim in a ```kusto block) and the Grafana dashboard (infra/modules/telemetry-dashboard.bicep, through
# loadTextContent). This fails when they drift: a query file the dashboard does not load, a dashboard load of a missing
# file, a doc block that is not exactly a query file (or a query file the doc does not show), the panels the owner asked
# for missing, or the dashboard not wired into the workload. With bicep on PATH it also builds the module and checks
# every query reaches the compiled template. No Azure.
# Run: bash tests/scripts/telemetry-queries.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
QUERIES="$ROOT/docs/telemetry"
DOC="$ROOT/docs/telemetry.md"
DASHBOARD="$ROOT/infra/modules/telemetry-dashboard.bicep"
WORKLOAD="$ROOT/infra/modules/workload.bicep"
PASS=0; FAILED=0
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT

check() {
  local name="$1"; shift
  if "$@" > "$WORK/out" 2>&1; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/out"; fi
}

# The ```kusto blocks of the doc, one file each (block-1.kql, ...), without the fences.
split_doc() {
  [ -f "$DOC" ] || return 0
  awk -v dir="$WORK/doc" 'BEGIN { n = 0; inside = 0 }
    /^```kusto[[:space:]]*$/ { n++; inside = 1; f = sprintf("%s/block-%d.kql", dir, n); printf "" > f; next }
    /^```[[:space:]]*$/ && inside { inside = 0; close(f); next }
    inside { print >> f }' "$DOC"
}
mkdir -p "$WORK/doc"; split_doc

loaded() { grep -o "loadTextContent('[^']*')" "$DASHBOARD" 2>/dev/null | sed "s/loadTextContent('\(.*\)')/\1/"; }

queries_exist() { compgen -G "$QUERIES/*.kql" > /dev/null || { echo "no docs/telemetry/*.kql"; return 1; }; }

dashboard_loads_every_query() {
  [ -f "$DASHBOARD" ] || { echo "missing $DASHBOARD"; return 1; }
  local q ok=0
  for q in "$QUERIES"/*.kql; do
    loaded | grep -qx "../../docs/telemetry/$(basename "$q")" || { echo "the dashboard does not load $(basename "$q")"; ok=1; }
  done
  return $ok
}

every_dashboard_load_exists() {
  [ -f "$DASHBOARD" ] || { echo "missing $DASHBOARD"; return 1; }
  local p ok=0
  while IFS= read -r p; do
    [ -n "$p" ] || continue
    [ -f "$(dirname "$DASHBOARD")/$p" ] || { echo "the dashboard loads $p, which does not exist"; ok=1; }
  done < <(loaded)
  [ -n "$(loaded)" ] || { echo "the dashboard loads no query"; ok=1; }
  return $ok
}

doc_shows_every_query() {
  local q b ok=0 found
  for q in "$QUERIES"/*.kql; do
    found=0
    for b in "$WORK"/doc/block-*.kql; do [ -f "$b" ] && cmp -s "$q" "$b" && found=1; done
    [ $found = 1 ] || { echo "docs/telemetry.md does not show $(basename "$q") verbatim"; ok=1; }
  done
  return $ok
}

every_doc_block_is_a_query_file() {
  local q b ok=0 found
  for b in "$WORK"/doc/block-*.kql; do
    [ -f "$b" ] || continue
    found=0
    for q in "$QUERIES"/*.kql; do cmp -s "$q" "$b" && found=1; done
    [ $found = 1 ] || { echo "a kusto block in docs/telemetry.md is no query file:"; head -3 "$b"; ok=1; }
  done
  return $ok
}

the_owners_panels_are_there() {
  local q ok=0
  for q in game-funnel where-games-stop note-to-game game-to-notes learn-funnel rejections launch-scorecard bots-against-people; do
    [ -f "$QUERIES/$q.kql" ] || { echo "missing docs/telemetry/$q.kql"; ok=1; }
  done
  return $ok
}

the_dashboard_shows_in_app_insights() {
  grep -q "GrafanaDashboardResourceType: 'microsoft.insights/components'" "$DASHBOARD" 2>/dev/null \
    || { echo "the dashboard lacks the GrafanaDashboardResourceType tag"; return 1; }
  grep -q "Microsoft.Dashboard/dashboards/dashboardDefinitions@" "$DASHBOARD" \
    || { echo "the dashboard has no dashboardDefinitions"; return 1; }
}

the_workload_deploys_the_dashboard() {
  grep -q "module telemetryDashboard 'telemetry-dashboard.bicep'" "$WORKLOAD" \
    || { echo "workload.bicep does not deploy telemetry-dashboard.bicep"; return 1; }
}

# The launch scorecard reads 90 days of AppEvents (#310): the workload must keep that table that long.
the_scorecard_history_is_kept() {
  grep -q "name: 'AppEvents'" <<< "$(grep -A6 "Microsoft.OperationalInsights/workspaces/tables@" "$WORKLOAD")" \
    || { echo "workload.bicep does not set AppEvents' retention"; return 1; }
  grep -q "retentionInDays: 90" <<< "$(grep -A8 "name: 'AppEvents'" "$WORKLOAD")" \
    || { echo "AppEvents does not keep 90 days in workload.bicep"; return 1; }
}

# The privacy policy says diagnostics are kept 30 days. Azure keeps every Application Insights table 90 days whatever the
# workspace says, so each one but AppEvents must be set to 30 by name. The list is Microsoft's:
# https://learn.microsoft.com/azure/azure-monitor/logs/data-retention-configure#log-tables-with-90-day-default-retention
the_diagnostics_are_kept_30_days() {
  local tables listed t ok=0
  tables="$(sed -n '/^var diagnosticsTables = \[/,/^\]/p' "$WORKLOAD")"
  for t in AppAvailabilityResults AppBrowserTimings AppDependencies AppExceptions AppGenAIContent AppMetrics \
    AppPageViews AppPerformanceCounters AppRequests AppSystemEvents AppTraces; do
    grep -qx "  '$t'" <<< "$tables" || { echo "workload.bicep leaves $t at Azure's 90 days"; ok=1; }
  done
  if grep -q "'AppEvents'" <<< "$tables"; then echo "AppEvents is in the 30-day list: the scorecard needs its 90"; ok=1; fi
  listed="$(grep -A12 "in diagnosticsTables: {" "$WORKLOAD")"
  grep -q " retentionInDays: 30$" <<< "$listed" || { echo "the listed tables do not keep 30 days"; ok=1; }
  # Without it Azure would only move the older rows to long-term retention, not delete them.
  grep -q " totalRetentionInDays: 30$" <<< "$listed" || { echo "the listed tables keep rows longer in long-term retention"; ok=1; }
  return $ok
}

# The live smoke run's browsers hold one device id (tests/Hoss.E2eTests/SmokeDevice.cs) so the scorecard can leave them
# out: the query must name that same id.
the_scorecard_leaves_out_the_smoke_run() {
  local id
  id="$(grep -o 'Id = "[0-9a-f-]*"' "$ROOT/tests/Hoss.E2eTests/SmokeDevice.cs" | sed 's/Id = "\(.*\)"/\1/')"
  [ -n "$id" ] || { echo "no Id in tests/Hoss.E2eTests/SmokeDevice.cs"; return 1; }
  grep -q "let leftOut = dynamic(\[\"$id\"" "$QUERIES/launch-scorecard.kql" \
    || { echo "launch-scorecard.kql does not leave out the smoke device $id"; return 1; }
}

the_compiled_dashboard_carries_every_query() {
  command -v bicep > /dev/null || { echo "(bicep not on PATH: skipped)"; return 0; }
  bicep build "$DASHBOARD" --outfile "$WORK/dashboard.json" || return 1
  python3 - "$WORK/dashboard.json" "$QUERIES" <<'PY'
import json, pathlib, sys
template = json.load(open(sys.argv[1]))
text = json.dumps(template)
missing = [q.name for q in sorted(pathlib.Path(sys.argv[2]).glob("*.kql")) if json.dumps(q.read_text())[1:-1] not in text]
if missing:
    print("not in the compiled template:", ", ".join(missing)); sys.exit(1)
PY
}

check "there are saved queries" queries_exist
check "the dashboard loads every query file" dashboard_loads_every_query
check "every file the dashboard loads exists" every_dashboard_load_exists
check "docs/telemetry.md shows every query verbatim" doc_shows_every_query
check "every kusto block in docs/telemetry.md is a query file" every_doc_block_is_a_query_file
check "the owner's panels have their queries" the_owners_panels_are_there
check "the dashboard is tagged for Application Insights" the_dashboard_shows_in_app_insights
check "the workload deploys the dashboard" the_workload_deploys_the_dashboard
check "the scorecard's 90 days of AppEvents are kept" the_scorecard_history_is_kept
check "every other Application Insights table keeps 30 days" the_diagnostics_are_kept_30_days
check "the scorecard leaves out the live smoke run" the_scorecard_leaves_out_the_smoke_run
check "the compiled dashboard carries every query" the_compiled_dashboard_carries_every_query

echo "telemetry-queries: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
