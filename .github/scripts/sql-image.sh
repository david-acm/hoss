#!/usr/bin/env bash
# CI's SQL Server image cache (ci.yml): the pinned image of tests/sql/Dockerfile comes from actions/cache, so most runs
# never reach mcr.microsoft.com. ci.yml's `sql-image` job fills the cache once per image (pull + save, only on a miss);
# every job that starts SQL Server restores the tarball and loads it in the background (start), then waits for it
# before its tests (wait). Testcontainers and smoke-api.test.sh then find the image under the same reference and never
# pull it.
#
# Usage: sql-image.sh ref           the image (the FROM of tests/sql/Dockerfile; SQL_DOCKERFILE overrides the file)
#        sql-image.sh key           the cache key: the exact reference, so a digest bump misses once and refills
#        sql-image.sh pull          a bounded pull: SQL_PULL_ATTEMPTS (2) tries of SQL_PULL_TIMEOUT s (720) each,
#                                   SQL_PULL_PAUSE s (15) apart; a failure is a ::error:: naming the registry
#        sql-image.sh save <tar>    the pulled image into <tar>, named by its tag (an image saved by digest alone
#                                   loads without a name, and the digest reference would not resolve)
#        sql-image.sh load <tar>    docker load <tar>; pulls (bounded) when there is no tar or the reference does
#                                   not resolve after the load
#        sql-image.sh start <tar>   load in the background (log and status under SQL_IMAGE_STATE)
#        sql-image.sh wait          waits up to SQL_WAIT_TIMEOUT s (1500) for start's load, prints its log, exits
#                                   with its status
# Tested by tests/scripts/sql-image.test.sh (fake docker).
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
DOCKERFILE="${SQL_DOCKERFILE:-$ROOT/tests/sql/Dockerfile}"
STATE="${SQL_IMAGE_STATE:-${RUNNER_TEMP:-/tmp}/sql-image-load}"
ATTEMPTS="${SQL_PULL_ATTEMPTS:-2}"
TIMEOUT="${SQL_PULL_TIMEOUT:-720}"
PAUSE="${SQL_PULL_PAUSE:-15}"
WAIT_TIMEOUT="${SQL_WAIT_TIMEOUT:-1500}"

ref() {
  local from
  from="$(sed -n 's/^FROM[[:space:]]\{1,\}//p' "$DOCKERFILE" | head -1)"
  [ -n "$from" ] || { echo "sql-image: $DOCKERFILE has no FROM line" >&2; exit 1; }
  echo "$from"
}

# The registry a reference pulls from: its first part when that names a host, else Docker Hub.
registry() {
  local first="${1%%/*}"
  case "$first" in
    *.*|*:*|localhost) [ "$first" != "$1" ] && { echo "$first"; return; } ;;
  esac
  echo docker.io
}

# The reference without its digest, with a tag (":cached" when it has none).
named() {
  local base="${1%@*}"
  case "${base##*/}" in *:*) echo "$base" ;; *) echo "$base:cached" ;; esac
}

pull() {
  local image attempt start status last
  image="$(ref)"
  for attempt in $(seq 1 "$ATTEMPTS"); do
    start=$SECONDS
    echo "sql-image: pulling $image (attempt $attempt of $ATTEMPTS, up to $TIMEOUT s)"
    status=0
    last="$(timeout "$TIMEOUT" docker pull "$image" 2>&1)" || status=$?
    [ -z "$last" ] || echo "$last"
    if [ "$status" = 0 ]; then echo "sql-image: pulled in $((SECONDS - start)) s"; return 0; fi
    if [ "$status" = 124 ]; then echo "sql-image: attempt $attempt of $ATTEMPTS timed out after $TIMEOUT s"
    else echo "sql-image: attempt $attempt of $ATTEMPTS failed (exit $status)"; fi
    [ "$attempt" = "$ATTEMPTS" ] || sleep "$PAUSE"
  done
  echo "::error title=SQL Server image::could not pull $image from $(registry "$image") ($ATTEMPTS attempts of up to $TIMEOUT s): the registry is slow or down; re-run the job later"
  return 1
}

save() {
  local tar="${1:?usage: sql-image.sh save <tar>}" image name start=$SECONDS
  image="$(ref)"; name="$(named "$image")"
  mkdir -p "$(dirname "$tar")"
  docker tag "$image" "$name"
  docker save -o "$tar" "$name"
  echo "sql-image: saved $name to $tar ($(du -h "$tar" | cut -f1)) in $((SECONDS - start)) s"
}

load() {
  local tar="${1:?usage: sql-image.sh load <tar>}" image start=$SECONDS
  image="$(ref)"
  if [ ! -f "$tar" ]; then
    echo "::warning title=SQL Server image::no cached image at $tar; pulling $image instead"
    pull; return
  fi
  docker load -i "$tar"
  if docker image inspect "$image" > /dev/null 2>&1; then
    echo "sql-image: $image loaded from the cache in $((SECONDS - start)) s"
  else
    echo "::warning title=SQL Server image::$image is not there after the load; pulling it instead"
    pull
  fi
}

start() {
  local tar="${1:?usage: sql-image.sh start <tar>}"
  rm -rf "$STATE"; mkdir -p "$STATE"
  # shellcheck disable=SC2016 # expanded by the inner shell
  nohup bash -c 'bash "$0" load "$1" > "$2/log" 2>&1; echo $? > "$2/status"' "${BASH_SOURCE[0]}" "$tar" "$STATE" \
    > /dev/null 2>&1 &
  echo "sql-image: loading $tar in the background (pid $!)"
}

wait_for_load() {
  [ -d "$STATE" ] || { echo "::error title=SQL Server image::no image load was started (run sql-image.sh start first)"; exit 1; }
  local waited=0
  until [ -f "$STATE/status" ]; do
    if [ "$waited" -ge "$WAIT_TIMEOUT" ]; then
      cat "$STATE/log" 2>/dev/null || true
      echo "::error title=SQL Server image::the image load did not finish within $WAIT_TIMEOUT s"
      exit 1
    fi
    sleep 1; waited=$((waited + 1))
  done
  cat "$STATE/log"
  echo "sql-image: waited $waited s for the image"
  exit "$(cat "$STATE/status")"
}

case "${1:-}" in
  ref) ref ;;
  key) echo "sql-server-image-$(ref)" ;;
  pull) pull ;;
  save) save "${2:-}" ;;
  load) load "${2:-}" ;;
  start) start "${2:-}" ;;
  wait) wait_for_load ;;
  *) echo "usage: sql-image.sh ref | key | pull | save <tar> | load <tar> | start <tar> | wait" >&2; exit 2 ;;
esac
