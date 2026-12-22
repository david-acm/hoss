#!/usr/bin/env bash
# The load-test workflow's steps (.github/workflows/load-test.yml, docs/staging.md): the guards that keep a run on
# staging, the runner's command line, the platform metrics and saved queries of the run window, the job summary, and
# the teardown that deletes the staging resource group. Everything that touches Azure goes through `az`, so the logic
# is tested without Azure by tests/scripts/load-test.test.sh (fake az and dotnet).
#
# Usage: load-test.sh <command> [args]
#   inputs                       check the run's inputs (env SCENARIO, TABLES, DURATION, SIZE, RAMP_PER_MINUTE,
#                                BOT_SHARE) and the target group (env RESOURCE_GROUP, PROD_RESOURCE_GROUP)
#   group <resource-group>       refuse anything but the staging group, and prod's group above all (env PROD_RESOURCE_GROUP)
#   fqdn <fqdn>                  refuse anything but the staging app's Container Apps address (env PROD_FQDN: prod's
#                                address as Azure reports it, PROD_DOMAIN: prod's custom domain, default playhoss.app)
#   run <fqdn> <out-dir>         run tools/Hoss.Load against https://<fqdn> (env SCENARIO, TABLES, DURATION, RUN_ID,
#                                RAMP_PER_MINUTE, BOT_SHARE; DOTNET overrides the dotnet command)
#   metrics <rg> <start> <end> <out-dir>   the platform metrics of the window (ISO 8601 UTC) into <out-dir>/metrics/
#   queries <rg> <start> <end> <out-dir>   the saved telemetry queries (docs/telemetry/*.kql) into <out-dir>/queries/
#                                (env QUERY_DELAY_SECONDS: wait for ingestion first, default 0)
#   summary <out-dir>            markdown for the job summary from <out-dir>/summary.json and <out-dir>/metrics/
#   teardown <rg>                delete the staging group (after the same guard) and check it is gone or deleting
#   wait-gone <rg>               before a deploy: wait for a group the last run left deleting to go (after the same guard)
#                                (env TEARDOWN_POLLS x TEARDOWN_POLL_SECONDS, default 40 x 15 s)
set -euo pipefail

readonly STAGING_GROUP=rg-hoss-staging
readonly STAGING_APP=ca-hoss-web-staging
# Names from infra/modules/workload.bicep with environmentName 'staging'.
readonly STAGING_DATABASE=sqldb-hoss
readonly STAGING_APPINSIGHTS=appi-hoss-staging
readonly SCENARIOS="S1 S2 S6"
readonly SIZES="prod-shape s0 s1 s2 bigger-cpu s1-bigger-cpu"
# Longest run the workflow accepts: its load job's timeout leaves room for the build and the captures after it.
readonly MAX_DURATION_SECONDS=3600
readonly MAX_TABLES=1000
# Never deleted or targeted, whatever the inputs say.
readonly PROTECTED_GROUPS="rg-hoss-prod rg-hoss-dev rg-hoss-shared"
# Saved queries copied into the artifact before the workspace goes with the group.
readonly QUERIES="slow-requests request-failures rejections turn-duration"
# Platform metrics of the run window: name:aggregations.
readonly SQL_METRICS="dtu_consumption_percent cpu_percent workers_percent sessions_percent log_write_percent physical_data_read_percent connection_failed deadlock"
readonly APP_METRICS="UsageNanoCores WorkingSetBytes RestartCount Requests Replicas"

HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"

err() { echo "::error::$*" >&2; exit 1; }
warn() { echo "::warning::$*"; }
# az's own reason from a file of its stderr: its ERROR line, else its last line, 300 characters at most.
az_reason() {
  local reason
  reason="$(grep -m1 '^ERROR' "$1" || grep . "$1" | tail -n1 || true)"
  tr -d '\r' <<<"${reason:-no reason given}" | cut -c1-300
}

guard_group() {
  local group="$1" prod="${PROD_RESOURCE_GROUP:-rg-hoss-prod}" p
  [ -n "$group" ] || err "no resource group given"
  for p in $PROTECTED_GROUPS "$prod"; do
    [ "${group,,}" != "${p,,}" ] || err "refusing resource group $group: it is prod's or a shared one. A load run only ever targets $STAGING_GROUP."
  done
  [ "$group" = "$STAGING_GROUP" ] || err "refusing resource group $group: a load run only ever targets $STAGING_GROUP."
  echo "resource group $group: staging, not prod ($prod)"
}

guard_fqdn() {
  local fqdn="${1,,}" prod="${PROD_FQDN:-}" domain="${PROD_DOMAIN:-playhoss.app}"
  [ -n "$fqdn" ] || err "no app address given (did the deploy roll the app?)"
  fqdn="${fqdn%.}"
  [ -z "$prod" ] || [ "$fqdn" != "${prod,,}" ] || err "refusing $fqdn: it is prod's app address."
  [ "$fqdn" != "${domain,,}" ] && [[ "$fqdn" != *".${domain,,}" ]] || err "refusing $fqdn: it is prod's domain ($domain)."
  [[ "$fqdn" =~ ^${STAGING_APP}\.[a-z0-9-]+\.[a-z0-9-]+\.azurecontainerapps\.io$ ]] \
    || err "refusing $fqdn: not the staging app's address ($STAGING_APP.<environment>.<region>.azurecontainerapps.io)."
  echo "app address $fqdn: staging, not prod"
}

# duration_seconds HH:MM:SS (a .NET TimeSpan without days or fractions) -> seconds, or nothing when malformed.
duration_seconds() {
  [[ "$1" =~ ^([0-9]{1,2}):([0-5][0-9]):([0-5][0-9])$ ]] || return 0
  echo $(( 10#${BASH_REMATCH[1]} * 3600 + 10#${BASH_REMATCH[2]} * 60 + 10#${BASH_REMATCH[3]} ))
}

check_inputs() {
  local scenario="${SCENARIO:-}" tables="${TABLES:-}" duration="${DURATION:-}" size="${SIZE:-prod-shape}"
  local ramp="${RAMP_PER_MINUTE:-}" share="${BOT_SHARE:-}" seconds
  guard_group "${RESOURCE_GROUP:-}"
  [[ " $SCENARIOS " == *" $scenario "* ]] || err "scenario '$scenario' is not one of: $SCENARIOS"
  [[ "$tables" =~ ^[1-9][0-9]*$ ]] && [ "$tables" -le "$MAX_TABLES" ] || err "tables '$tables' must be a whole number from 1 to $MAX_TABLES"
  seconds="$(duration_seconds "$duration")"
  [ -n "$seconds" ] && [ "$seconds" -gt 0 ] || err "duration '$duration' must be a time span hh:mm:ss, e.g. 00:10:00"
  [ "$seconds" -le "$MAX_DURATION_SECONDS" ] || err "duration $duration is over an hour: the job's timeout would cut it off"
  [[ " $SIZES " == *" $size "* ]] || err "size '$size' is not one of: $SIZES"
  [ -z "$ramp" ] || { [[ "$ramp" =~ ^[1-9][0-9]*$ ]] && [ "$ramp" -le "$MAX_TABLES" ]; } || err "ramp-per-minute '$ramp' must be a whole number from 1 to $MAX_TABLES"
  [ -z "$share" ] || [[ "$share" =~ ^(0(\.[0-9]+)?|1(\.0+)?)$ ]] || err "bot-share '$share' must be a number from 0 to 1"
  echo "inputs: scenario $scenario, $tables tables, $duration, size $size${ramp:+, ramp $ramp/min}${share:+, bot share $share}"
}

run_load() {
  local fqdn="$1" out="$2"
  guard_fqdn "$fqdn"
  local args=(run --project "$ROOT/tools/Hoss.Load" -c Release --
    --target "https://${fqdn,,}" --scenario "${SCENARIO:?}" --run-id "${RUN_ID:?}"
    --tables "${TABLES:?}" --duration "${DURATION:?}")
  [ -z "${RAMP_PER_MINUTE:-}" ] || args+=(--ramp-per-minute "$RAMP_PER_MINUTE")
  [ -z "${BOT_SHARE:-}" ] || args+=(--bot-share "$BOT_SHARE")
  args+=(--out "$out")
  mkdir -p "$out"
  echo "${DOTNET:-dotnet} ${args[*]}"
  "${DOTNET:-dotnet}" "${args[@]}"
}

capture_metrics() {
  local group="$1" start="$2" end="$3" out="$4/metrics" db app m
  guard_group "$group"
  mkdir -p "$out"
  # The server's name has a random suffix, new with every staging, so ask `az sql` for the group's server, then its
  # database. Not the generic resource list: it lags a rebuilt group, naming the deleted run's database (load run
  # 51072619090: few metrics, no DTU) or none at all.
  local server
  server="$(az sql server list -g "$group" --query "[0].name" -o tsv 2>/dev/null || true)"
  db=""
  [ -z "$server" ] || db="$(az sql db show -g "$group" --server "$server" --name "$STAGING_DATABASE" --query id -o tsv 2>/dev/null || true)"
  app="$(az containerapp show -g "$group" -n "$STAGING_APP" --query id -o tsv 2>/dev/null || true)"
  [ -n "$db" ] || warn "no database $STAGING_DATABASE in $group: no SQL metrics"
  [ -n "$app" ] || warn "no container app $STAGING_APP in $group: no app metrics"
  # Which metrics Azure offers depends on the database (load run 51072619090 on S2 was refused five of them), so record
  # its tier and that list, ask only for what it offers and name the rest. Without the list, ask for every one.
  local offered="" sql_metrics="$SQL_METRICS" skipped="" sku=""
  if [ -n "$db" ]; then
    az resource show --ids "$db" --query sku -o json > "$out/database.json" 2>/dev/null || rm -f "$out/database.json"
    [ -f "$out/database.json" ] && sku="$(jq -r '"\(.tier // "?") \(.name // "?"), \(.capacity // "?")"' "$out/database.json" 2>/dev/null || true)"
    echo "database: ${sku:-tier unknown}"
    if az monitor metrics list-definitions --resource "$db" -o json > "$out/sqldefinitions.json" 2> "$out/sqldefinitions.err"; then
      offered=" $(jq -r '[.[].name.value] | join(" ")' "$out/sqldefinitions.json" 2>/dev/null || true) "
    else
      warn "the database's metric list could not be read: $(az_reason "$out/sqldefinitions.err")"
      rm -f "$out/sqldefinitions.json"
    fi
    rm -f "$out/sqldefinitions.err"
  fi
  if [ -n "${offered// /}" ]; then
    sql_metrics=""
    for m in $SQL_METRICS; do
      if [[ "$offered" == *" $m "* ]]; then sql_metrics="$sql_metrics $m"; else skipped="$skipped $m"; fi
    done
    [ -z "$skipped" ] || warn "SQL metrics not offered for this database (${sku:-tier unknown}):$skipped"
  fi
  for m in $sql_metrics; do
    [ -n "$db" ] || break
    az monitor metrics list --resource "$db" --metric "$m" --start-time "$start" --end-time "$end" \
      --interval PT1M --aggregation Average Maximum Total -o json > "$out/sql-$m.json" 2> "$out/sql-$m.err" \
      || { warn "SQL metric $m could not be read: $(az_reason "$out/sql-$m.err")"; rm -f "$out/sql-$m.json"; }
    rm -f "$out/sql-$m.err"
  done
  for m in $APP_METRICS; do
    [ -n "$app" ] || break
    az monitor metrics list --resource "$app" --metric "$m" --start-time "$start" --end-time "$end" \
      --interval PT1M --aggregation Average Maximum Total -o json > "$out/app-$m.json" 2> "$out/app-$m.err" \
      || { warn "app metric $m could not be read: $(az_reason "$out/app-$m.err")"; rm -f "$out/app-$m.json"; }
    rm -f "$out/app-$m.err"
  done
  printf '{"resourceGroup":"%s","start":"%s","end":"%s"}\n' "$group" "$start" "$end" > "$out/window.json"
  echo "metrics: $(find "$out" -name '*-*.json' | wc -l) series in $out"
}

capture_queries() {
  local group="$1" start="$2" end="$3" out="$4/queries" appid q
  guard_group "$group"
  mkdir -p "$out"
  appid="$(az monitor app-insights component show -g "$group" --app "$STAGING_APPINSIGHTS" --query appId -o tsv 2>/dev/null || true)"
  [ -n "$appid" ] || { warn "no Application Insights $STAGING_APPINSIGHTS in $group: no saved queries"; return 0; }
  sleep "${QUERY_DELAY_SECONDS:-0}"
  for q in $QUERIES; do
    if ! az monitor app-insights query --app "$appid" --analytics-query "$(cat "$ROOT/docs/telemetry/$q.kql")" \
      --start-time "$start" --end-time "$end" -o json > "$out/$q.json" 2> "$out/$q.err"; then
      warn "query $q could not be run: $(az_reason "$out/$q.err")"
      rm -f "$out/$q.json"
    fi
    rm -f "$out/$q.err"
  done
  echo "queries: $(find "$out" -name '*.json' | wc -l) results in $out"
}

# The runner's summary.json, whatever its exact shape: its plain values as one table, each object of plain values as a
# table, each list of objects as a table (at most 30 rows). Then the peak of every captured platform metric.
summary() {
  local out="$1" json="$1/summary.json" f
  echo "### Load test"
  if [ -f "$json" ] && jq -e . "$json" >/dev/null 2>&1; then
    jq -r '
      def cell: if type == "number" then (. * 1000 | round / 1000 | tostring)
                elif type == "string" then gsub("\\|"; "\\|") else tostring end;
      def plain: type != "object" and type != "array";
      ([to_entries[] | select(.value | plain)]) as $flat
      | (if ($flat | length) > 0 then
           ["| | |", "|---|---|"] + [$flat[] | "| \(.key) | \(.value | cell) |"] + [""]
         else [] end),
        ([to_entries[] | select(.value | type == "object")] | map(
           . as $o | [$o.value | to_entries[] | select(.value | plain)] as $kv
           | if ($kv | length) > 0 then ["**\($o.key)**", "", "| | |", "|---|---|"] + [$kv[] | "| \(.key) | \(.value | cell) |"] + [""] else [] end
         ) | add // []),
        ([to_entries[] | select(.value | type == "array" and length > 0 and (.[0] | type == "object"))] | map(
           . as $a | [$a.value[0] | to_entries[] | select(.value | plain) | .key] as $cols
           | ["**\($a.key)**", "", "| \($cols | join(" | ")) |", "|\($cols | map("---") | join("|"))|"]
             + [$a.value[:30][] | . as $row | "| \($cols | map(($row[.] // "") | cell) | join(" | ")) |"] + [""]
         ) | add // [])
      | .[]' "$json"
  else
    echo "No \`summary.json\`: the runner did not finish (see the run's log and the artifact)."
    echo
  fi
  if compgen -G "$out/metrics/*-*.json" >/dev/null; then
    echo "**Platform metrics (per minute, the run's window)**"
    echo
    if [ -f "$out/metrics/database.json" ]; then
      jq -r '"Database: \(.tier // "?") \(.name // "?"), \(.capacity // "?")"' "$out/metrics/database.json" 2>/dev/null || true
      echo
    fi
    echo "| Metric | Peak | Average |"
    echo "|---|---|---|"
    for f in "$out"/metrics/*-*.json; do
      jq -r --arg name "$(basename "$f" .json)" '
        def r: if . == null then "" else (. * 100 | round / 100 | tostring) end;
        [.value[]?.timeseries[]?.data[]?] as $d
        | ([$d[] | .maximum // empty] | max) as $peak
        | ([$d[] | .average // empty]) as $avg
        | "| \($name) | \($peak | r) | \(if ($avg | length) > 0 then ($avg | add / length | r) else "" end) |"' "$f"
    done
    echo
  fi
}

teardown() {
  local group="$1" polls="${TEARDOWN_POLLS:-40}" interval="${TEARDOWN_POLL_SECONDS:-15}" apps other ws state
  guard_group "$group"
  if [ "$(az group exists --name "$group")" != true ]; then
    echo "$group does not exist: nothing to delete"
    return 0
  fi
  # A last look inside: the group holds the staging app and nothing that looks like another environment's.
  apps="$(az containerapp list -g "$group" --query '[].name' -o tsv 2>/dev/null || true)"
  other="$(grep -vx "$STAGING_APP" <<<"$apps" | grep . || true)"
  [ -z "$other" ] || err "refusing to delete $group: it holds container apps other than $STAGING_APP ($(tr '\n' ' ' <<<"$other"))"
  # The workspace goes for good (no 14-day soft delete), so the next run's workspace starts empty, with its own cap.
  for ws in $(az monitor log-analytics workspace list -g "$group" --query '[].name' -o tsv 2>/dev/null || true); do
    az monitor log-analytics workspace delete -g "$group" -n "$ws" --force true --yes -o none 2>/dev/null \
      || warn "could not purge workspace $ws; it goes with the group (soft-deleted for 14 days)"
  done
  az group delete -n "$group" --yes --no-wait
  echo "deleting $group"
  for _ in $(seq 1 "$polls"); do
    if [ "$(az group exists --name "$group")" != true ]; then
      echo "$group is gone"
      [ -z "${GITHUB_STEP_SUMMARY:-}" ] || echo "Deleted \`$group\`: it is gone." >> "$GITHUB_STEP_SUMMARY"
      return 0
    fi
    sleep "$interval"
  done
  state="$(az group show -n "$group" --query properties.provisioningState -o tsv 2>/dev/null || true)"
  if [ "$(az group exists --name "$group")" != true ]; then
    echo "$group is gone"; return 0
  fi
  if [ "$state" = Deleting ]; then
    echo "::notice::$group is still deleting; Azure finishes it on its own."
    [ -z "${GITHUB_STEP_SUMMARY:-}" ] || echo "\`$group\` is still deleting; Azure finishes it on its own." >> "$GITHUB_STEP_SUMMARY"
    return 0
  fi
  err "$group is still there (state: ${state:-unknown}), so it keeps costing money. Delete it: az group delete -n $group --yes"
}

# A run queued behind another starts as soon as that run's teardown step ends, which may be while Azure is still
# deleting the group: wait for it to go (WAIT_POLLS x WAIT_POLL_SECONDS, 30 min by default). A group in any other state
# (kept by a run with keep) is deployed over, as before.
wait_gone() {
  local group="$1" polls="${WAIT_POLLS:-120}" interval="${WAIT_POLL_SECONDS:-15}" state i
  guard_group "$group"
  for i in $(seq 1 "$polls"); do
    if [ "$(az group exists --name "$group")" != true ]; then
      [ "$i" = 1 ] && echo "$group does not exist: nothing to wait for" || echo "$group is gone"
      return 0
    fi
    state="$(az group show -n "$group" --query properties.provisioningState -o tsv 2>/dev/null || true)"
    if [ "$state" != Deleting ]; then
      echo "::notice::$group exists (state: ${state:-unknown}); deploying over it."
      return 0
    fi
    [ "$i" = 1 ] && echo "$group is still deleting from the last run; waiting for it to go"
    sleep "$interval"
  done
  err "$group is still deleting after $(( polls * interval / 60 )) min; try again once it is gone (az group exists -n $group)"
}

cmd="${1:-}"; shift || true
case "$cmd" in
  inputs) check_inputs ;;
  group) guard_group "${1:-}" ;;
  fqdn) guard_fqdn "${1:-}" ;;
  run) [ $# -eq 2 ] || err "usage: load-test.sh run <fqdn> <out-dir>"; run_load "$@" ;;
  metrics) [ $# -eq 4 ] || err "usage: load-test.sh metrics <rg> <start> <end> <out-dir>"; capture_metrics "$@" ;;
  queries) [ $# -eq 4 ] || err "usage: load-test.sh queries <rg> <start> <end> <out-dir>"; capture_queries "$@" ;;
  summary) [ $# -eq 1 ] || err "usage: load-test.sh summary <out-dir>"; summary "$1" ;;
  teardown) [ $# -eq 1 ] || err "usage: load-test.sh teardown <rg>"; teardown "$1" ;;
  wait-gone) [ $# -eq 1 ] || err "usage: load-test.sh wait-gone <rg>"; wait_gone "$1" ;;
  *) echo "usage: load-test.sh inputs|group|fqdn|run|metrics|queries|summary|teardown|wait-gone ... (see the header)" >&2; exit 2 ;;
esac
