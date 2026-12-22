#!/usr/bin/env bash
# Tests for .github/scripts/load-test.sh (the load-test workflow's steps) against a fake az and dotnet written here.
# No Azure, no runner. Run: bash tests/scripts/load-test.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
SCRIPT="$HERE/../../.github/scripts/load-test.sh"
PASS=0; FAILED=0
STAGING_FQDN=ca-hoss-web-staging.kindbay-1a2b3c4d.eastus2.azurecontainerapps.io

setup() {
  WORK="$(mktemp -d)"; mkdir -p "$WORK/bin" "$WORK/out"
  export FAKE_LOG="$WORK/calls.log" FAKE_STATE="$WORK/state"; mkdir -p "$FAKE_STATE"; : > "$FAKE_LOG"
  unset FAKE_GROUP_GONE_AFTER FAKE_GROUP_STATE FAKE_APPS FAKE_NO_DB FAKE_METRIC_FAILS FAKE_SQL_METRICS FAKE_DEFINITIONS_FAIL FAKE_STALE_LIST FAKE_LIST_EMPTY FAKE_METRIC_REFUSALS FAKE_QUERY_FAILS PROD_FQDN PROD_RESOURCE_GROUP
  export METRIC_RETRY_SECONDS=0 TEARDOWN_POLLS=3 TEARDOWN_POLL_SECONDS=0 QUERY_DELAY_SECONDS=0 WAIT_POLLS=5 WAIT_POLL_SECONDS=0
  # The fake az: the group exists until FAKE_GROUP_GONE_AFTER `group exists` calls after the delete (never, unset).
  cat > "$WORK/bin/az" <<'FAKE'
#!/usr/bin/env bash
echo "az $*" >> "$FAKE_LOG"
case "$*" in
  "group exists"*)
    if [ -f "$FAKE_STATE/deleted" ] && [ -n "${FAKE_GROUP_GONE_AFTER:-}" ]; then
      n=$(( $(cat "$FAKE_STATE/polls" 2>/dev/null || echo 0) + 1 )); echo "$n" > "$FAKE_STATE/polls"
      [ "$n" -ge "$FAKE_GROUP_GONE_AFTER" ] && { echo false; exit 0; }
    fi
    [ -f "$FAKE_STATE/absent" ] && echo false || echo true ;;
  "group show"*) echo "${FAKE_GROUP_STATE:-Deleting}" ;;
  "group delete"*) touch "$FAKE_STATE/deleted" ;;
  "containerapp list"*) printf '%b\n' "${FAKE_APPS:-ca-hoss-web-staging}" ;;
  "containerapp show"*) echo "/subscriptions/s/resourceGroups/rg-hoss-staging/providers/Microsoft.App/containerApps/ca-hoss-web-staging" ;;
  # As the real CLI: `sql db list` lists one server's databases, so without --server it fails (load run 50948788773
  # found no database that way). The database is found among the group's resources instead.
  "sql db list"*) case "$*" in *"--server "*|*" -s "*) ;; *) echo "ERROR: (--server) the following arguments are required" >&2; exit 2 ;; esac ;;
  # The generic resource list lags a rebuilt group: it can name nothing, or the deleted run's database
  # (FAKE_STALE_LIST). `az sql` answers for what exists now.
  "resource list"*"Microsoft.Sql/servers/databases"*)
    [ -n "${FAKE_NO_DB:-}" ] || [ -n "${FAKE_LIST_EMPTY:-}" ] || {
      [ -n "${FAKE_STALE_LIST:-}" ] && echo "/subscriptions/s/resourceGroups/rg-hoss-staging/providers/Microsoft.Sql/servers/sql-hoss-staging-old/databases/sqldb-hoss" ||
      echo "/subscriptions/s/resourceGroups/rg-hoss-staging/providers/Microsoft.Sql/servers/sql-hoss-staging-abc/databases/sqldb-hoss"; } ;;
  "sql server list"*) [ -n "${FAKE_NO_DB:-}" ] || echo "sql-hoss-staging-abc" ;;
  "sql db show"*"--server sql-hoss-staging-abc"*"--name sqldb-hoss"*)
    echo "/subscriptions/s/resourceGroups/rg-hoss-staging/providers/Microsoft.Sql/servers/sql-hoss-staging-abc/databases/sqldb-hoss" ;;
  "sql db show"*) echo "ERROR: (ResourceNotFound) no such database" >&2; exit 3 ;;
  "monitor log-analytics workspace list"*) echo "log-hoss-staging" ;;
  "monitor log-analytics workspace delete"*) exit 0 ;;
  # The metrics Azure offers for the database (FAKE_SQL_METRICS; every one the script asks for by default).
  "monitor metrics list-definitions"*)
    [ -z "${FAKE_DEFINITIONS_FAIL:-}" ] || { echo "ERROR: (AuthorizationFailed) no access" >&2; exit 1; }
    names="${FAKE_SQL_METRICS:-dtu_consumption_percent cpu_percent workers_percent sessions_percent log_write_percent physical_data_read_percent connection_failed deadlock}"
    printf '%s\n' $names | jq -R '{name: {value: .}}' | jq -s . ;;
  "resource show"*) echo '{"name":"S2","tier":"Standard","capacity":50}' ;;
  "monitor metrics list"*)
    case "$*" in *"--metric ${FAKE_METRIC_FAILS:-none} "*) echo "ERROR: (BadRequest) Failed to find metric configuration" >&2; exit 1 ;; esac
    # As Azure on load run 51072619090's database: a valid metric is refused, with a short list, the first
    # FAKE_METRIC_REFUSALS times it is asked for.
    if [ -n "${FAKE_METRIC_REFUSALS:-}" ]; then
      key="$(sed 's/.*--metric \([^ ]*\).*/\1/' <<<"$*")"; n=$(( $(cat "$FAKE_STATE/asked-$key" 2>/dev/null || echo 0) + 1 ))
      echo "$n" > "$FAKE_STATE/asked-$key"
      [ "$n" -gt "$FAKE_METRIC_REFUSALS" ] || { echo "ERROR: (BadRequest) Failed to find metric configuration, Valid metrics: cpu_percent" >&2; exit 1; }
    fi
    echo '{"value":[{"timeseries":[{"data":[{"average":10,"maximum":40},{"average":30,"maximum":95.5}]}]}]}' ;;
  "monitor app-insights component show"*) echo "app-id-1" ;;
  "monitor app-insights query"*)
    [ -z "${FAKE_QUERY_FAILS:-}" ] || { echo "WARNING: a line az prints first" >&2; echo "ERROR: (PathNotFoundError) The requested path does not exist" >&2; exit 1; }
    echo '{"tables":[]}' ;;
  *) echo "fake az: unexpected: $*" >&2; exit 99 ;;
esac
FAKE
  cat > "$WORK/bin/dotnet" <<'FAKE'
#!/usr/bin/env bash
printf '%s\n' "$@" > "$FAKE_STATE/dotnet-args"
exit "${FAKE_DOTNET_EXIT:-0}"
FAKE
  chmod +x "$WORK/bin/az" "$WORK/bin/dotnet"
}
run() { env PATH="$WORK/bin:$PATH" "$@" bash "$SCRIPT" "${ARGS[@]}" > "$WORK/stdout" 2>&1; echo $? > "$WORK/exit"; }
lt() { ARGS=("$@"); }
exit_code() { cat "$WORK/exit"; }
out() { cat "$WORK/stdout"; }
calls() { grep -c -- "$1" "$FAKE_LOG"; }
GOOD=(RESOURCE_GROUP=rg-hoss-staging SCENARIO=S1 TABLES=10 DURATION=00:10:00 SIZE=prod-shape)

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/stdout"; fi
}

# --- inputs ----------------------------------------------------------------------------------------------------------
t_inputs_accepts_a_staging_run() { setup; lt inputs; run "${GOOD[@]}"; [ "$(exit_code)" = 0 ]; }
t_inputs_accepts_every_size_and_optional_knob() {
  setup; local s
  for s in prod-shape s0 s1 s2 bigger-cpu s1-bigger-cpu; do
    lt inputs; run "${GOOD[@]}" SIZE="$s" RAMP_PER_MINUTE=5 BOT_SHARE=0.75; [ "$(exit_code)" = 0 ] || return 1
  done
}
t_inputs_refuses_prods_group() { setup; lt inputs; run "${GOOD[@]}" RESOURCE_GROUP=rg-hoss-prod; [ "$(exit_code)" = 1 ] && out | grep -q "prod's"; }
t_inputs_refuses_a_renamed_prod_group() {
  setup; lt inputs; run "${GOOD[@]}" RESOURCE_GROUP=rg-hoss-staging PROD_RESOURCE_GROUP=rg-hoss-staging
  [ "$(exit_code)" = 1 ] && out | grep -q "prod's"
}
t_inputs_refuses_any_other_group() { setup; lt inputs; run "${GOOD[@]}" RESOURCE_GROUP=rg-hoss-dev; [ "$(exit_code)" = 1 ]; }
t_inputs_refuses_an_unknown_scenario() { setup; lt inputs; run "${GOOD[@]}" SCENARIO=S9; [ "$(exit_code)" = 1 ] && out | grep -q scenario; }
t_inputs_refuses_bad_tables() {
  setup; local t
  for t in 0 -3 abc 1001 ''; do lt inputs; run "${GOOD[@]}" TABLES="$t"; [ "$(exit_code)" = 1 ] || return 1; done
}
t_inputs_refuses_a_bad_or_long_duration() {
  setup; local d
  for d in 10m 00:00:00 01:00:01 2:61:00 ''; do lt inputs; run "${GOOD[@]}" DURATION="$d"; [ "$(exit_code)" = 1 ] || return 1; done
  lt inputs; run "${GOOD[@]}" DURATION=01:00:00; [ "$(exit_code)" = 0 ]
}
t_inputs_refuses_an_unknown_size() { setup; lt inputs; run "${GOOD[@]}" SIZE=p1; [ "$(exit_code)" = 1 ] && out | grep -q size; }
t_inputs_refuses_a_bot_share_outside_0_to_1() {
  setup; local b
  for b in 1.5 -0.1 x; do lt inputs; run "${GOOD[@]}" BOT_SHARE="$b"; [ "$(exit_code)" = 1 ] || return 1; done
}

# --- fqdn --------------------------------------------------------------------------------------------------------------
t_fqdn_accepts_the_staging_app() { setup; lt fqdn "$STAGING_FQDN"; run; [ "$(exit_code)" = 0 ]; }
t_fqdn_refuses_prods_domain() {
  setup; local f
  for f in playhoss.app www.playhoss.app PlayHoss.App.; do lt fqdn "$f"; run; [ "$(exit_code)" = 1 ] || return 1; done
}
t_fqdn_refuses_prods_app_address() {
  setup; lt fqdn ca-hoss-web-prod.bluebay-1.eastus2.azurecontainerapps.io; run; [ "$(exit_code)" = 1 ]
}
t_fqdn_refuses_an_address_that_resolves_to_prods() {
  setup; lt fqdn "$STAGING_FQDN"; run PROD_FQDN="$STAGING_FQDN"; [ "$(exit_code)" = 1 ] && out | grep -q "prod's app address"
}
t_fqdn_refuses_an_empty_address() { setup; lt fqdn ""; run; [ "$(exit_code)" = 1 ]; }

# --- run ---------------------------------------------------------------------------------------------------------------
t_run_passes_the_contract_to_the_runner() {
  setup; lt run "$STAGING_FQDN" "$WORK/out/load"; run SCENARIO=S2 TABLES=20 DURATION=00:15:00 RUN_ID=77-1 RAMP_PER_MINUTE=4 BOT_SHARE=0.5
  local a; a="$(tr '\n' ' ' < "$FAKE_STATE/dotnet-args")"
  [ "$(exit_code)" = 0 ] &&
  [[ "$a" == "run --project "*"/tools/Hoss.Load -c Release -- --target https://$STAGING_FQDN --scenario S2 --run-id 77-1 --tables 20 --duration 00:15:00 --ramp-per-minute 4 --bot-share 0.5 --out $WORK/out/load " ]] &&
  [ -d "$WORK/out/load" ]
}
t_run_leaves_out_the_optional_knobs() {
  setup; lt run "$STAGING_FQDN" "$WORK/out/load"; run SCENARIO=S1 TABLES=5 DURATION=00:05:00 RUN_ID=1
  [ "$(exit_code)" = 0 ] && ! grep -q -- '--ramp-per-minute\|--bot-share' "$FAKE_STATE/dotnet-args"
}
t_run_never_starts_the_runner_against_prod() {
  setup; lt run playhoss.app "$WORK/out/load"; run SCENARIO=S1 TABLES=5 DURATION=00:05:00 RUN_ID=1
  [ "$(exit_code)" = 1 ] && [ ! -f "$FAKE_STATE/dotnet-args" ]
}
t_run_fails_when_the_runner_fails() {
  setup; lt run "$STAGING_FQDN" "$WORK/out/load"; run SCENARIO=S1 TABLES=5 DURATION=00:05:00 RUN_ID=1 FAKE_DOTNET_EXIT=2
  [ "$(exit_code)" = 2 ]
}

# --- metrics and queries ---------------------------------------------------------------------------------------------------
t_metrics_saves_every_series_of_the_window() {
  setup; lt metrics rg-hoss-staging 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"; run
  [ "$(exit_code)" = 0 ] && [ -f "$WORK/out/metrics/sql-dtu_consumption_percent.json" ] &&
  [ -f "$WORK/out/metrics/app-UsageNanoCores.json" ] && [ -f "$WORK/out/metrics/app-Replicas.json" ] &&
  [ "$(calls 'monitor metrics list --resource')" = 13 ] &&
  [ "$(calls 'start-time 2026-12-21T10:00:00Z --end-time 2026-12-21T10:30:00Z')" = 13 ] &&
  jq -e '.resourceGroup == "rg-hoss-staging"' "$WORK/out/metrics/window.json" >/dev/null
}
t_metrics_finds_the_database_without_knowing_its_server() {
  setup; lt metrics rg-hoss-staging 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"; run
  [ "$(exit_code)" = 0 ] && ! out | grep -q 'no database' &&
  grep -q -- '--resource /subscriptions/s/resourceGroups/rg-hoss-staging/providers/Microsoft.Sql/servers/sql-hoss-staging-abc/databases/sqldb-hoss --metric' "$FAKE_LOG"
}
# Load run 51072619090 asked a group rebuilt minutes before; the resource list still named the deleted run's database,
# whose few metrics refused DTU, workers, sessions, log write and deadlocks. Later it named none at all.
t_metrics_reads_the_database_that_exists_now_not_the_stale_list() {
  local live=/subscriptions/s/resourceGroups/rg-hoss-staging/providers/Microsoft.Sql/servers/sql-hoss-staging-abc/databases/sqldb-hoss
  local f
  for f in FAKE_STALE_LIST=1 FAKE_LIST_EMPTY=1; do
    setup; lt metrics rg-hoss-staging 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"; run "$f"
    [ "$(exit_code)" = 0 ] && ! out | grep -q 'no database' && ! grep -q 'sql-hoss-staging-old' "$FAKE_LOG" &&
    [ "$(calls "monitor metrics list --resource $live ")" = 8 ] || return 1
  done
}
t_metrics_a_missing_series_warns_and_goes_on() {
  setup; lt metrics rg-hoss-staging 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"; run FAKE_METRIC_FAILS=deadlock FAKE_NO_DB=
  [ "$(exit_code)" = 0 ] && [ ! -f "$WORK/out/metrics/sql-deadlock.json" ] && out | grep -q '::warning::SQL metric deadlock'
}
# Load run 5 warned "SQL metric dtu_consumption_percent could not be read" (and two more) without az's reason.
t_metrics_a_missing_series_warns_with_az_s_reason() {
  setup; lt metrics rg-hoss-staging 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"; run FAKE_METRIC_FAILS=deadlock
  [ "$(exit_code)" = 0 ] &&
  out | grep -q '::warning::SQL metric deadlock could not be read: ERROR: (BadRequest) Failed to find metric configuration' &&
  [ -z "$(find "$WORK/out/metrics" -name '*.err')" ]
}
# Load run 51072619090 (size s2): Azure refused five valid SQL metrics with a short list of "valid metrics"; asked again
# with the namespace they came within 1-3 tries. The list it gives can be short too, so it never decides what is read.
t_metrics_asks_again_with_the_namespace_when_a_metric_is_refused() {
  setup; lt metrics rg-hoss-staging 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"; run FAKE_METRIC_REFUSALS=2
  [ "$(exit_code)" = 0 ] && [ "$(find "$WORK/out/metrics" -name '*-*.json' | wc -l)" = 13 ] && ! out | grep -q '::warning::' &&
  [ "$(calls 'Microsoft.Sql/servers/sql-hoss-staging-abc/databases/sqldb-hoss --metric')" = 24 ] &&
  [ "$(calls 'monitor metrics list --resource /subscriptions/s/resourceGroups/rg-hoss-staging/providers/Microsoft.Sql.* --namespace Microsoft.Sql/servers/databases ')" = 24 ]
}
t_metrics_asks_for_every_sql_metric_whatever_the_list_says() {
  setup; lt metrics rg-hoss-staging 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"
  run FAKE_SQL_METRICS="cpu_percent physical_data_read_percent connection_failed"
  [ "$(exit_code)" = 0 ] && [ -f "$WORK/out/metrics/sql-dtu_consumption_percent.json" ] &&
  [ "$(calls 'monitor metrics list --resource /subscriptions/s/resourceGroups/rg-hoss-staging/providers/Microsoft.Sql')" = 8 ] &&
  ! out | grep -q 'not offered'
}
t_metrics_saves_the_database_s_tier_and_its_metric_list() {
  setup; lt metrics rg-hoss-staging 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"; run
  [ "$(exit_code)" = 0 ] && out | grep -q 'database: Standard S2, 50' &&
  jq -e '.name == "S2"' "$WORK/out/metrics/database.json" >/dev/null &&
  jq -e 'length == 8' "$WORK/out/metrics/sqldefinitions.json" >/dev/null
}
t_metrics_without_the_metric_list_asks_for_every_one() {
  setup; lt metrics rg-hoss-staging 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"; run FAKE_DEFINITIONS_FAIL=1
  [ "$(exit_code)" = 0 ] && [ "$(calls 'monitor metrics list --resource')" = 13 ] &&
  out | grep -q "::warning::the database's metric list could not be read: ERROR: (AuthorizationFailed)" &&
  [ ! -f "$WORK/out/metrics/sqldefinitions.json" ]
}
t_metrics_never_reads_another_group() {
  setup; lt metrics rg-hoss-prod 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"; run
  [ "$(exit_code)" = 1 ] && [ "$(calls 'monitor')" = 0 ]
}
t_queries_saves_the_saved_queries() {
  setup; lt queries rg-hoss-staging 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"; run
  [ "$(exit_code)" = 0 ] && [ -f "$WORK/out/queries/slow-requests.json" ] && [ -f "$WORK/out/queries/rejections.json" ] &&
  [ "$(calls 'monitor app-insights query --app app-id-1')" = 4 ]
}
# Load run 50955861121 warned "query slow-requests could not be run" for all four queries and kept az's reason to itself.
t_queries_a_failed_query_warns_with_az_s_reason_and_goes_on() {
  setup; lt queries rg-hoss-staging 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"; run FAKE_QUERY_FAILS=1
  [ "$(exit_code)" = 0 ] && [ "$(calls 'monitor app-insights query')" = 4 ] &&
  out | grep -q '::warning::query slow-requests could not be run: ERROR: (PathNotFoundError) The requested path does not exist' &&
  [ ! -e "$WORK/out/queries/slow-requests.json" ]
}

# --- summary -----------------------------------------------------------------------------------------------------------
t_summary_tables_the_runners_summary_and_the_metric_peaks() {
  setup; mkdir -p "$WORK/out/metrics"
  cat > "$WORK/out/summary.json" <<'JSON'
{"scenario":"S1","tables":10,"okRate":0.99871,"latency":{"p50":12.5,"p95":120},
 "routes":[{"name":"GET /api/games/{id}","p95":80,"count":1200},{"name":"POST cards","p95":140,"count":300}]}
JSON
  echo '{"value":[{"timeseries":[{"data":[{"average":10,"maximum":40},{"average":30,"maximum":95.5}]}]}]}' > "$WORK/out/metrics/sql-dtu_consumption_percent.json"
  lt summary "$WORK/out"; run
  [ "$(exit_code)" = 0 ] && out | grep -qx '| scenario | S1 |' && out | grep -qx '| okRate | 0.999 |' &&
  out | grep -qx '| p95 | 120 |' && out | grep -qx '| name | p95 | count |' &&
  out | grep -qx '| GET /api/games/{id} | 80 | 1200 |' &&
  out | grep -qx '| sql-dtu_consumption_percent | 95.5 | 20 |'
}
# The database's tier and metric list sit beside the series: counted and tabled as neither.
t_summary_names_the_database_and_tables_only_the_series() {
  setup; lt metrics rg-hoss-staging 2026-12-21T10:00:00Z 2026-12-21T10:30:00Z "$WORK/out"; run
  out | grep -q 'metrics: 13 series' || return 1
  lt summary "$WORK/out"; run
  [ "$(exit_code)" = 0 ] && out | grep -qx 'Database: Standard S2, 50' &&
  out | grep -qx '| sql-cpu_percent | 95.5 | 20 |' &&
  [ "$(out | grep -c '^| sql-\|^| app-')" = 13 ]
}
t_summary_says_so_when_the_runner_left_no_summary() {
  setup; lt summary "$WORK/out"; run
  [ "$(exit_code)" = 0 ] && out | grep -qF "No \`summary.json\`"
}

# --- the run's comment on #99 (#412) -------------------------------------------------------------------------------------
# What the report job passes: the measured ref and commit, the inputs, the jobs' results and the run's link.
REPORT=(REF=claude/hoss-push-payload-whatif SHA=0123456789abcdef0123456789abcdef01234567 SCENARIO=S2 TABLES=5
  RAMP_PER_MINUTE=5 BOT_SHARE= DURATION=00:20:00 SIZE=s1 KEEP=false DEPLOY_RESULT=success LOAD_RESULT=success
  TEARDOWN_RESULT=success RUN_URL=https://github.com/david-acm/hoss/actions/runs/51115927509)

# summary.json as the runner writes it (tools/Hoss.Load/Summary.cs, docs/load-testing.md#reading-summaryjson).
finished_run() {
  mkdir -p "$WORK/out/metrics"
  cat > "$WORK/out/summary.json" <<'JSON'
{"parameters":{"target":"https://x/","scenario":"S2","runId":"51115927509-1","tables":5,"duration":"00:20:00",
  "rampPerMinute":5,"botShare":0.5,"think":1,"plan":[],"startedAt":"2026-12-22T17:01:00+00:00",
  "endedAt":"2026-12-22T17:21:00+00:00","stoppedBecause":null},
 "tables":{"Finished":96,"Stopped":4,"SetupFailed":0,"Stalled":0,"Stuck":0},
 "games":100,
 "routes":{"GET /api/games/{id}":{"count":20000,"errors":2,"outcomes":{},"p50Ms":41.2,"p95Ms":310,"p99Ms":900,"maxMs":2000},
           "POST /api/games/{id}/players/{playerId}/cards":{"count":5178,"errors":1,"outcomes":{},"p50Ms":80,"p95Ms":400,"p99Ms":1000,"maxMs":3000}},
 "steps":{"play-card":{"count":5000,"errors":1,"outcomes":{},"p50Ms":687,"p95Ms":1500,"p99Ms":2500,"maxMs":4000},
          "bid":{"count":900,"errors":0,"outcomes":{},"p50Ms":500,"p95Ms":1200,"p99Ms":2000,"maxMs":3000}},
 "hub":{},
 "pushToReread":{"count":15840,"errors":0,"outcomes":{},"p50Ms":120,"p95Ms":800,"p99Ms":1500,"maxMs":3000},
 "botMoves":{"expectedMaxMs":1500,"gapMs":{"count":1,"errors":0,"outcomes":{},"p50Ms":2500,"p95Ms":6900,"p99Ms":8000,"maxMs":9000},
   "latenessMs":{"count":3000,"errors":0,"outcomes":{},"p50Ms":1000,"p95Ms":5400,"p99Ms":8000,"maxMs":9000}}}
JSON
  printf 'Load run S2\npush payload: applied when safe (#405)\nDone: 100 games\n' > "$WORK/out/runner.log"
  echo '{"name":"S1","tier":"Standard","capacity":20}' > "$WORK/out/metrics/database.json"
  local m
  for m in sql-dtu_consumption_percent sql-cpu_percent sql-log_write_percent; do
    echo '{"value":[{"timeseries":[{"data":[{"average":50,"maximum":61},{"average":80,"maximum":89.4}]}]}]}' > "$WORK/out/metrics/$m.json"
  done
  echo '{"value":[{"timeseries":[{"data":[{"average":1.2e8,"maximum":2.1e8},{"average":3e8,"maximum":3.3e8}]}]}]}' > "$WORK/out/metrics/app-UsageNanoCores.json"
  echo '{"value":[{"timeseries":[{"data":[{"average":4e8,"maximum":5.24288e8}]}]}]}' > "$WORK/out/metrics/app-WorkingSetBytes.json"
  echo '{"value":[{"timeseries":[{"data":[{"average":0,"maximum":0,"total":0}]}]}]}' > "$WORK/out/metrics/app-RestartCount.json"
}

# shellcheck disable=SC2016 # backticks and $ here are the comment's markdown and the workflow's text
t_comment_for_a_finished_run_names_what_was_measured_and_its_numbers() {
  setup; finished_run; lt comment "$WORK/out"; run "${REPORT[@]}"
  [ "$(exit_code)" = 0 ] &&
  out | grep -qF 'claude/hoss-push-payload-whatif' && out | grep -qF '0123456' &&
  out | grep -qF '0123456789abcdef0123456789abcdef01234567' &&
  out | grep -qF 'push payload: applied when safe (#405)' &&
  out | grep -qF 'S2, 5 tables, +5 tables a minute, 00:20:00, size s1 (S1 database, 0.5 vCPU)' &&
  out | grep -qF 'ran the full duration' &&
  out | grep -qF '100 games, 96 tables finished' &&
  out | grep -qF '3 of 25178 calls' &&
  out | grep -qx '| Card play | 5000 | 687 ms | 1.5 s | 1 |' &&
  out | grep -qx '| Game re-read (`GET /api/games/{id}`) | 20000 | 41 ms | 310 ms | 2 |' &&
  out | grep -qx '| Push to re-read | 15840 | 120 ms | 800 ms | 0 |' &&
  out | grep -qx '| Bot lateness | 3000 | 1.0 s | 5.4 s | |' &&
  out | grep -qx '| Database DTU | 89.4% |' && out | grep -qx '| App CPU | 0.33 cores |' &&
  out | grep -qx '| App memory | 500 MiB |' && out | grep -qx '| App restarts | 0 |' &&
  out | grep -qF 'Database: Standard S1, 20' &&
  out | grep -qF '**Staging:** deleted' &&
  out | grep -qF 'https://github.com/david-acm/hoss/actions/runs/51115927509' &&
  ! out | grep -qF 'not read'
}
# shellcheck disable=SC2016 # backticks and $ here are the comment's markdown and the workflow's text
t_comment_for_a_failed_run_still_names_the_commit_and_says_what_failed() {
  setup; lt comment "$WORK/out"; run "${REPORT[@]}" LOAD_RESULT=failure
  [ "$(exit_code)" = 0 ] &&
  out | grep -qF 'claude/hoss-push-payload-whatif' && out | grep -qF '0123456' &&
  out | grep -qF 'load: failure' &&
  out | grep -qF 'No `summary.json`' &&
  out | grep -qF 'No platform metrics were read'
}
t_comment_names_a_metric_it_could_not_read() {
  setup; finished_run; rm "$WORK/out/metrics/sql-dtu_consumption_percent.json"
  echo '{"value":[]}' > "$WORK/out/metrics/app-UsageNanoCores.json"
  lt comment "$WORK/out"; run "${REPORT[@]}"
  [ "$(exit_code)" = 0 ] && out | grep -qF 'Could not be read: Database DTU, App CPU' &&
  out | grep -qx '| Database CPU | 89.4% |' && ! out | grep -q '^| Database DTU'
}
t_comment_says_when_staging_was_kept_or_its_delete_failed() {
  setup; finished_run; lt comment "$WORK/out"; run "${REPORT[@]}" KEEP=true TEARDOWN_RESULT=skipped
  out | grep -qF '**Staging:** kept' || return 1
  run "${REPORT[@]}" TEARDOWN_RESULT=failure
  out | grep -qF '**Staging:** the delete failed'
}
t_comment_says_when_the_run_stopped_early_and_why() {
  setup; finished_run
  jq '.parameters.stoppedBecause = "p95 over 5 s at minute 8"' "$WORK/out/summary.json" > "$WORK/s" && mv "$WORK/s" "$WORK/out/summary.json"
  lt comment "$WORK/out"; run "${REPORT[@]}"
  out | grep -qF 'stopped early: p95 over 5 s at minute 8'
}
t_comment_without_a_switch_line_says_none_was_printed() {
  setup; finished_run; printf 'Done\n' > "$WORK/out/runner.log"; lt comment "$WORK/out"; run "${REPORT[@]}"
  out | grep -qF '**Switches:** none printed'
}
# shellcheck disable=SC2016 # backticks and $ here are the comment's markdown and the workflow's text
t_comment_carries_one_row_for_the_wiki_summary() {
  setup; finished_run; lt comment "$WORK/out"; run "${REPORT[@]}"
  out | grep -qx '| 2026-12-22 | \[51115927509\](https://github.com/david-acm/hoss/actions/runs/51115927509) | `claude/hoss-push-payload-whatif` @ `0123456` | push payload: applied when safe (#405) | S2 | s1 | 5, +5/min | 00:20:00 | full | 89.4% | 687 ms / 1.5 s | 1.0 s / 5.4 s | 3 of 25178 |'
}

# post: one comment on #99 through the GitHub API (fake gh), and a refused call warns without failing the run.
fake_gh() {
  cat > "$WORK/bin/gh" <<'FAKE'
#!/usr/bin/env bash
echo "gh $*" >> "$FAKE_LOG"
[ -z "${FAKE_GH_FAILS:-}" ] || { echo "HTTP 403: Resource not accessible by integration" >&2; exit 1; }
for a in "$@"; do case "$prev" in --input) cp "$a" "$FAKE_STATE/gh-input.json" ;; esac; prev="$a"; done
echo '{"html_url":"https://github.com/david-acm/hoss/issues/99#issuecomment-1"}'
FAKE
  chmod +x "$WORK/bin/gh"
}
t_post_comments_on_issue_99_of_the_repository() {
  setup; fake_gh; printf 'hello | body\n' > "$WORK/body.md"; lt post "$WORK/body.md"
  run GH_TOKEN=t GITHUB_REPOSITORY=david-acm/hoss
  [ "$(exit_code)" = 0 ] && grep -qF 'gh api -X POST repos/david-acm/hoss/issues/99/comments' "$FAKE_LOG" &&
  [ "$(jq -r .body "$FAKE_STATE/gh-input.json")" = 'hello | body' ] && out | grep -qF 'issuecomment-1'
}
t_post_a_refused_comment_warns_and_does_not_fail() {
  setup; fake_gh; echo body > "$WORK/body.md"; lt post "$WORK/body.md"
  run GH_TOKEN=t GITHUB_REPOSITORY=david-acm/hoss FAKE_GH_FAILS=1
  [ "$(exit_code)" = 0 ] && out | grep -qF '::warning::' && out | grep -qF '403'
}

# Only the job that comments may write to issues (#412); the rest keep the workflow's read-only token.
t_workflow_gives_issues_write_to_the_report_job_alone() {
  local wf="$HERE/../../.github/workflows/load-test.yml"
  [ "$(grep -c 'issues: write' "$wf")" = 1 ] || return 1
  awk '/^  [a-z-]+:$/ {job=$1} /issues: write/ {print job}' "$wf" | grep -qx 'report:' &&
  ! sed -n '/^permissions:/,/^[a-z]/p' "$wf" | grep -q issues
}
# The runner's own lines (the switches it prints, such as `push payload: ...`) are kept for the comment, whatever ref ran.
# shellcheck disable=SC2016 # backticks and $ here are the comment's markdown and the workflow's text
t_workflow_keeps_the_runners_output_for_the_comment() {
  local wf="$HERE/../../.github/workflows/load-test.yml"
  grep -q 'load-test.sh run "$FQDN" "$OUT" 2>&1 | tee "$OUT/runner.log"' "$wf"
}

# --- teardown ----------------------------------------------------------------------------------------------------------
t_teardown_purges_the_workspace_then_deletes_the_group() {
  setup; lt teardown rg-hoss-staging; run FAKE_GROUP_GONE_AFTER=2
  [ "$(exit_code)" = 0 ] && [ "$(calls 'workspace delete -g rg-hoss-staging -n log-hoss-staging --force true')" = 1 ] &&
  [ "$(calls 'group delete -n rg-hoss-staging --yes --no-wait')" = 1 ] && out | grep -q 'is gone'
}
t_teardown_accepts_a_group_still_deleting() {
  setup; lt teardown rg-hoss-staging; run
  [ "$(exit_code)" = 0 ] && out | grep -q 'still deleting'
}
t_teardown_fails_when_the_group_stays() {
  setup; lt teardown rg-hoss-staging; run FAKE_GROUP_STATE=Succeeded
  [ "$(exit_code)" = 1 ] && out | grep -q 'az group delete -n rg-hoss-staging'
}
t_teardown_with_nothing_there_does_nothing() {
  setup; touch "$FAKE_STATE/absent"; lt teardown rg-hoss-staging; run
  [ "$(exit_code)" = 0 ] && [ "$(calls 'group delete')" = 0 ]
}
t_teardown_never_deletes_prods_group() {
  setup; local g
  for g in rg-hoss-prod RG-HOSS-PROD rg-hoss-dev rg-hoss-shared rg-other ''; do
    lt teardown "$g"; run; [ "$(exit_code)" = 1 ] || return 1
  done
  [ "$(calls 'group delete')" = 0 ] && [ "$(calls 'group exists')" = 0 ]
}
t_teardown_refuses_a_group_holding_another_app() {
  setup; lt teardown rg-hoss-staging; run FAKE_APPS='ca-hoss-web-staging\nca-hoss-web-prod'
  [ "$(exit_code)" = 1 ] && [ "$(calls 'group delete')" = 0 ] && out | grep -q 'ca-hoss-web-prod'
}

# wait-gone: a run queued behind another starts as soon as that one's teardown step ends, which can be while Azure is
# still deleting the group (run 50953898353 failed with ResourceGroupBeingDeleted), so it waits for the group to go.
t_wait_gone_waits_for_a_group_still_deleting() {
  setup; touch "$FAKE_STATE/deleted"; lt wait-gone rg-hoss-staging; run FAKE_GROUP_GONE_AFTER=3
  [ "$(exit_code)" = 0 ] && [ "$(calls 'group exists')" = 3 ] && out | grep -q 'is gone' && [ "$(calls 'group delete')" = 0 ]
}
t_wait_gone_with_nothing_there_goes_on_at_once() {
  setup; touch "$FAKE_STATE/absent"; lt wait-gone rg-hoss-staging; run
  [ "$(exit_code)" = 0 ] && [ "$(calls 'group exists')" = 1 ] && [ "$(calls 'group delete')" = 0 ]
}
t_wait_gone_goes_on_over_a_kept_group() {
  setup; lt wait-gone rg-hoss-staging; run FAKE_GROUP_STATE=Succeeded
  [ "$(exit_code)" = 0 ] && [ "$(calls 'group exists')" = 1 ] && [ "$(calls 'group delete')" = 0 ] && out | grep -q 'Succeeded'
}
t_wait_gone_fails_when_the_delete_never_ends() {
  setup; touch "$FAKE_STATE/deleted"; lt wait-gone rg-hoss-staging; run
  [ "$(exit_code)" = 1 ] && [ "$(calls 'group exists')" = 5 ] && out | grep -q 'still deleting'
}
t_wait_gone_never_looks_at_prods_group() {
  setup; local g
  for g in rg-hoss-prod rg-hoss-dev rg-other ''; do
    lt wait-gone "$g"; run; [ "$(exit_code)" = 1 ] || return 1
  done
  [ "$(calls 'group ')" = 0 ]
}

# The OIDC assertion azure/login hands az is good for 5 minutes, and a token for a new service (Log Analytics) needs a
# fresh one: load run 50975469028's queries failed with AADSTS700024 14 min after the job's first login. So the load job
# signs in again after the load, before the metrics and the saved queries.
t_workflow_signs_in_again_after_the_load() {
  local wf="$HERE/../../.github/workflows/load-test.yml" load login metrics
  load=$(grep -n -- '- name: Run the load' "$wf" | cut -d: -f1)
  metrics=$(grep -n -- '- name: Platform metrics of the window' "$wf" | cut -d: -f1)
  login=$(grep -n 'uses: azure/login@' "$wf" | cut -d: -f1 | awk -v a="$load" -v b="$metrics" '$1>a && $1<b' | head -n1)
  [ -n "$load" ] && [ -n "$metrics" ] && [ -n "$login" ]
}

# And again right before the queries, which wait 3 minutes for Application Insights after the metrics.
t_workflow_signs_in_again_right_before_the_queries() {
  local wf="$HERE/../../.github/workflows/load-test.yml" metrics queries login
  metrics=$(grep -n -- '- name: Platform metrics of the window' "$wf" | cut -d: -f1)
  queries=$(grep -n -- '- name: Saved telemetry queries of the window' "$wf" | cut -d: -f1)
  login=$(grep -n 'uses: azure/login@' "$wf" | cut -d: -f1 | awk -v a="$metrics" -v b="$queries" '$1>a && $1<b' | head -n1)
  [ -n "$metrics" ] && [ -n "$queries" ] && [ -n "$login" ]
}

t_unknown_command_is_a_usage_error() { setup; lt nope; run; [ "$(exit_code)" = 2 ]; }

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "load-test: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
