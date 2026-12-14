#!/usr/bin/env bash
# Tests for infra/scripts/smoke-api.sh (the deploy job's API smoke test) and infra/scripts/wait-ready.sh (the
# readiness gate before it) against a real Hoss host.
# By default it starts SQL Server 2025 in Docker and the already-built host (dotnet run --no-build) on a
# free port, and stops both at the end; HOSS_SMOKE_BASE_URL points it at a host you started yourself.
# Run: dotnet build src/Hoss.Web -c Release && bash tests/scripts/smoke-api.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SCRIPT="$ROOT/infra/scripts/smoke-api.sh"
WAIT_READY="$ROOT/infra/scripts/wait-ready.sh"
CONFIGURATION="${HOSS_SMOKE_CONFIGURATION:-Release}"
SQL_IMAGE="$(sed -n 's/^FROM //p' "$ROOT/tests/sql/Dockerfile")"   # the tests' one pinned SQL Server image
PASS=0; FAILED=0
WORK="$(mktemp -d)"
SQL_CONTAINER=""; HOST_PID=""

cleanup() {
  [ -n "$HOST_PID" ] && kill "$HOST_PID" 2>/dev/null && wait "$HOST_PID" 2>/dev/null
  [ -n "$SQL_CONTAINER" ] && docker rm -f "$SQL_CONTAINER" > /dev/null 2>&1
  rm -rf "$WORK"
}
trap cleanup EXIT

free_port() { python3 -c 'import socket; s=socket.socket(); s.bind(("127.0.0.1",0)); print(s.getsockname()[1])'; }

start_host() {
  local sql_port app_port password='Hoss_Smoke_Passw0rd!'
  sql_port="$(free_port)"
  SQL_CONTAINER="hoss-smoke-sql-$$"
  docker run -d --name "$SQL_CONTAINER" -e ACCEPT_EULA=Y -e MSSQL_SA_PASSWORD="$password" \
    -p "127.0.0.1:${sql_port}:1433" "$SQL_IMAGE" > /dev/null || return 1
  for _ in $(seq 1 90); do
    docker logs "$SQL_CONTAINER" 2>&1 | grep -q 'SQL Server is now ready for client connections' && break
    sleep 2
  done

  app_port="$(free_port)"
  BASE_URL="http://127.0.0.1:${app_port}"
  ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS="$BASE_URL" \
    ConnectionStrings__Hoss="Server=127.0.0.1,${sql_port};Database=master;User Id=sa;Password=${password};TrustServerCertificate=true" \
    dotnet run --project "$ROOT/src/Hoss.Web" --no-build -c "$CONFIGURATION" --no-launch-profile > "$WORK/host.log" 2>&1 &
  HOST_PID=$!
  for _ in $(seq 1 90); do
    [ "$(curl -s -o /dev/null -w '%{http_code}' "$BASE_URL/health/live")" = 200 ] && return 0
    kill -0 "$HOST_PID" 2>/dev/null || break
    sleep 2
  done
  echo "The host did not start:"; sed 's/^/    | /' "$WORK/host.log"
  return 1
}

run() {
  : > "$WORK/summary.md"
  GITHUB_STEP_SUMMARY="$WORK/summary.md" GITHUB_RUN_ID=test SMOKE_RETRIES="${SMOKE_RETRIES:-2}" SMOKE_RETRY_SECONDS=1 \
    bash "$SCRIPT" "$@" > "$WORK/out.txt" 2>&1
  echo $? > "$WORK/exit"
}

wait_ready() {
  READY_ATTEMPTS="${READY_ATTEMPTS:-2}" READY_INTERVAL_SECONDS=1 bash "$WAIT_READY" "$@" > "$WORK/out.txt" 2>&1
  echo $? > "$WORK/exit"
}

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); echo "ok: $name"; else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/out.txt"; fi
}

t_passes_against_the_real_host() {
  run "$BASE_URL"
  [ "$(cat "$WORK/exit")" = 0 ] &&
  grep -qE 'Smoke game [0-9]{6}' "$WORK/summary.md" &&
  grep -q 'Bidding' "$WORK/out.txt" &&
  ! grep -q '::error::' "$WORK/out.txt"
}

t_a_trailing_slash_is_fine() {
  run "$BASE_URL/"
  [ "$(cat "$WORK/exit")" = 0 ]
}

t_fails_on_a_wrong_game_route_naming_the_step_and_status() {
  run "$BASE_URL/not-the-api"
  [ "$(cat "$WORK/exit")" != 0 ] &&
  grep -qE '::error::Create game: .*HTTP 4[0-9][0-9]' "$WORK/out.txt"
}

t_fails_when_nothing_answers() {
  SMOKE_RETRIES=1 run "http://127.0.0.1:$(free_port)"
  [ "$(cat "$WORK/exit")" != 0 ] &&
  grep -qE '::error::Create game: .*HTTP 000' "$WORK/out.txt"
}

t_needs_a_base_url() {
  run
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q '::error::' "$WORK/out.txt"
}

t_wait_ready_passes_once_the_host_is_ready() {
  wait_ready "$BASE_URL/"
  [ "$(cat "$WORK/exit")" = 0 ] && grep -q 'ready' "$WORK/out.txt" && ! grep -q '::error::' "$WORK/out.txt"
}

t_wait_ready_times_out_with_a_clear_message_when_nothing_answers() {
  READY_ATTEMPTS=2 wait_ready "http://127.0.0.1:$(free_port)"
  [ "$(cat "$WORK/exit")" != 0 ] &&
  grep -qE '::error::.*/health/ready did not answer 200 after 2 attempts' "$WORK/out.txt"
}

t_wait_ready_needs_a_base_url() {
  wait_ready
  [ "$(cat "$WORK/exit")" != 0 ] && grep -q '::error::' "$WORK/out.txt"
}

if [ -n "${HOSS_SMOKE_BASE_URL:-}" ]; then
  BASE_URL="${HOSS_SMOKE_BASE_URL%/}"
else
  start_host || exit 1
fi

check "passes against the real host" t_passes_against_the_real_host
check "a trailing slash on the base URL is fine" t_a_trailing_slash_is_fine
check "fails on a wrong game route, naming the step and the status" t_fails_on_a_wrong_game_route_naming_the_step_and_status
check "fails when nothing answers" t_fails_when_nothing_answers
check "needs a base URL" t_needs_a_base_url
check "wait-ready passes once the host is ready" t_wait_ready_passes_once_the_host_is_ready
check "wait-ready times out with a clear message when nothing answers" t_wait_ready_times_out_with_a_clear_message_when_nothing_answers
check "wait-ready needs a base URL" t_wait_ready_needs_a_base_url

echo "smoke-api.sh + wait-ready.sh: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
