#!/usr/bin/env bash
# Tests for .github/scripts/sql-image.sh (CI's SQL Server image cache) against a fake docker. The fake's pulls follow
# FAKE_PULLS (';'-separated, one entry per call): ok | fail | hang (sleeps past the attempt's timeout). An image is
# present once a pull succeeded or a load ran (a load resolves the digest reference unless FAKE_LOAD_RESOLVES=0).
# Every call is logged, one per line, to $WORK/docker.log.
# Run: bash tests/scripts/sql-image.test.sh
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
SCRIPT="$ROOT/.github/scripts/sql-image.sh"
REF='registry.example.com/db/server:1-latest@sha256:aaaa'   # not the real image: SqlServerImageShould keeps that in tests/sql/Dockerfile
pass=0
fail=0

FAKE_BIN="$(mktemp -d)"
trap 'rm -rf "$FAKE_BIN"' EXIT
cat > "$FAKE_BIN/docker" <<'FAKE'
#!/usr/bin/env bash
printf '%s\n' "$*" >> "$FAKE_DIR/docker.log"
case "$1 ${2:-}" in
  "pull "*)
    n=$(( $(cat "$FAKE_DIR/pulls" 2>/dev/null || echo 0) + 1 )); echo "$n" > "$FAKE_DIR/pulls"
    IFS=';' read -r -a pulls <<< "${FAKE_PULLS:-ok}"
    case "${pulls[$((n - 1))]:-ok}" in
      ok) touch "$FAKE_DIR/present"; echo "pulled $2" ;;
      fail) echo "Error response from daemon: Get \"https://registry.example.com/v2/\": net/http: TLS handshake timeout" >&2; exit 1 ;;
      hang) sleep 30 ;;
    esac ;;
  "image inspect") [ -f "$FAKE_DIR/present" ] || { echo "Error: No such image: $3" >&2; exit 1; } ;;
  "tag "*) printf '%s\n' "$3" >> "$FAKE_DIR/names" ;;
  "save -o") shift 2; file="$1"; shift; printf '%s\n' "$@" > "$file" ;;
  "load -i")
    [ -f "$3" ] || { echo "open $3: no such file or directory" >&2; exit 1; }
    [ "${FAKE_LOAD_RESOLVES:-1}" = 0 ] || touch "$FAKE_DIR/present"
    echo "Loaded image: $(head -1 "$3")" ;;
  *) echo "fake docker: unexpected call: $*" >&2; exit 2 ;;
esac
FAKE
chmod +x "$FAKE_BIN/docker"

# Each test gets a fresh $WORK (the fake's state, a Dockerfile, the load's state) and the script's env.
setup() {
  WORK="$(mktemp -d)"
  printf '# a comment\nFROM %s\n' "$REF" > "$WORK/Dockerfile"
  export FAKE_DIR="$WORK" PATH="$FAKE_BIN:$PATH" SQL_DOCKERFILE="$WORK/Dockerfile" SQL_IMAGE_STATE="$WORK/state" \
    SQL_PULL_ATTEMPTS=2 SQL_PULL_TIMEOUT=1 SQL_PULL_PAUSE=0 SQL_WAIT_TIMEOUT=20
  unset FAKE_PULLS FAKE_LOAD_RESOLVES
}

# run <args...>: runs the script, output in $WORK/out, exit code in $code.
run() { bash "$SCRIPT" "$@" > "$WORK/out" 2>&1; code=$?; }
says() { grep -qF -- "$1" "$WORK/out"; }
calls() { grep -c -- "^$1" "$WORK/docker.log" 2>/dev/null || true; }

check() {
  local name="$1"
  setup
  if "$name"; then pass=$((pass + 1)); else fail=$((fail + 1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/out" 2>/dev/null; fi
  rm -rf "$WORK"
}

t_ref_is_the_dockerfiles_from_line() {
  run ref
  [ "$code" = 0 ] && [ "$(cat "$WORK/out")" = "$REF" ]
}

t_the_key_names_the_exact_image_so_a_digest_bump_misses() {
  run key; local first; first="$(cat "$WORK/out")"
  sed -i 's/aaaa/bbbb/' "$WORK/Dockerfile"
  run key
  [ "$first" = "sql-server-image-$REF" ] && [ "$(cat "$WORK/out")" = "sql-server-image-${REF/aaaa/bbbb}" ]
}

t_a_pull_that_works_pulls_once() {
  run pull
  [ "$code" = 0 ] && [ "$(calls "pull $REF")" = 1 ]
}

t_a_pull_that_hangs_is_cut_off_and_tried_again() {
  FAKE_PULLS='hang;ok' run pull
  [ "$code" = 0 ] && [ "$(calls pull)" = 2 ] && says 'attempt 1 of 2 timed out after 1 s'
}

t_a_pull_that_never_works_fails_naming_the_registry() {
  FAKE_PULLS='fail;hang' run pull
  [ "$code" = 1 ] && [ "$(calls pull)" = 2 ] \
    && says "::error title=SQL Server image::could not pull $REF from registry.example.com (2 attempts of up to 1 s)" \
    && says 'TLS handshake timeout'
}

t_save_names_the_image_by_its_tag_so_a_load_restores_the_digest() {
  # Saved by its digest alone, the image would load without a name, and the digest reference would not resolve.
  run save "$WORK/cache/image.tar"
  [ "$code" = 0 ] && [ "$(cat "$WORK/cache/image.tar")" = "${REF%@*}" ] \
    && grep -qx "${REF%@*}" "$WORK/names"
}

t_save_tags_an_untagged_reference() {
  printf 'FROM registry.example.com/db/server@sha256:aaaa\n' > "$WORK/Dockerfile"
  run save "$WORK/image.tar"
  [ "$code" = 0 ] && [ "$(cat "$WORK/image.tar")" = 'registry.example.com/db/server:cached' ]
}

t_load_from_the_cache_never_pulls() {
  echo "${REF%@*}" > "$WORK/image.tar"
  run load "$WORK/image.tar"
  [ "$code" = 0 ] && [ "$(calls pull)" = 0 ] && [ "$(calls 'load -i')" = 1 ] && says 'loaded from the cache'
}

t_load_without_a_cached_image_pulls() {
  run load "$WORK/missing.tar"
  [ "$code" = 0 ] && [ "$(calls 'load -i')" = 0 ] && [ "$(calls pull)" = 1 ] && says '::warning title=SQL Server image::'
}

t_load_that_does_not_resolve_the_reference_pulls() {
  # Testcontainers starts the image by this exact reference: an image it can't find there, it would pull itself.
  echo "${REF%@*}" > "$WORK/image.tar"
  FAKE_LOAD_RESOLVES=0 run load "$WORK/image.tar"
  [ "$code" = 0 ] && [ "$(calls pull)" = 1 ] && says "$REF is not there after the load"
}

t_wait_returns_a_background_loads_success() {
  echo "${REF%@*}" > "$WORK/image.tar"
  run start "$WORK/image.tar" && [ "$code" = 0 ] || return 1
  run wait
  [ "$code" = 0 ] && says 'loaded from the cache'
}

t_wait_returns_a_background_loads_failure() {
  export FAKE_PULLS='fail;fail'
  run start "$WORK/missing.tar" && [ "$code" = 0 ] || return 1
  run wait
  [ "$code" = 1 ] && says '::error title=SQL Server image::'
}

t_wait_without_a_load_fails() {
  run wait
  [ "$code" = 1 ] && says 'no image load was started'
}

t_wait_is_bounded() {
  export FAKE_PULLS='hang' SQL_PULL_ATTEMPTS=1 SQL_PULL_TIMEOUT=20
  run start "$WORK/missing.tar" && [ "$code" = 0 ] || return 1
  SQL_WAIT_TIMEOUT=1 run wait
  [ "$code" = 1 ] && says '::error title=SQL Server image::the image load did not finish within 1 s'
}

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t"; done

echo "sql-image.test.sh: $pass passed, $fail failed"
[ "$fail" = 0 ]
