#!/usr/bin/env bash
# Tests for .github/scripts/chromium-deps.sh (Chromium's OS packages for the E2E shards and the live smoke, bounded and
# retried, from a .deb cache) against a fake pwsh and dpkg. The fake pwsh's runs follow FAKE_RUNS (';'-separated, one
# entry per call): ok | ok+deb (apt downloaded a package: one .deb appears in the archives) | fail | hang (sleeps past
# the attempt's timeout). Every call is logged, one per line, to $CASE/calls.
# Run: bash tests/scripts/chromium-deps.test.sh
set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
SCRIPT="$ROOT/.github/scripts/chromium-deps.sh"
pass=0
fail=0

WORK="$(mktemp -d)"
trap 'rm -rf "$WORK"' EXIT
mkdir -p "$WORK/bin"
cat > "$WORK/bin/pwsh" <<'FAKE'
#!/usr/bin/env bash
printf 'pwsh %s\n' "$*" >> "$FAKE_DIR/calls"
n=$(( $(cat "$FAKE_DIR/count" 2>/dev/null || echo 0) + 1 )); echo "$n" > "$FAKE_DIR/count"
IFS=';' read -r -a runs <<< "${FAKE_RUNS:-ok}"
case "${runs[$((n - 1))]:-ok}" in
  ok) echo "Installing dependencies..." ;;
  ok+deb) touch "$APT_ARCHIVES/libfake_1.0_amd64.deb"; echo "Fetched 36.3 MB in 2s" ;;
  fail) echo "E: Failed to fetch http://azure.archive.ubuntu.com/ubuntu/pool/x.deb  Connection timed out" >&2; exit 100 ;;
  hang) sleep 30 ;;
esac
FAKE
cat > "$WORK/bin/dpkg" <<'FAKE'
#!/usr/bin/env bash
printf 'dpkg %s\n' "$*" >> "$FAKE_DIR/calls"
FAKE
chmod +x "$WORK/bin/pwsh" "$WORK/bin/dpkg"

# run <name> <FAKE_RUNS> [extra env...]: runs the script with an empty archive, apt.conf.d and .deb cache of its own.
run() {
  local name=$1 runs=$2
  shift 2
  CASE="$WORK/$name"
  mkdir -p "$CASE/archives" "$CASE/conf" "$CASE/debs"
  [[ -n ${SEED:-} ]] && touch "$CASE/debs/$SEED"
  OUT=$(env PATH="$WORK/bin:$PATH" FAKE_DIR="$CASE" FAKE_RUNS="$runs" SUDO="" APT_ARCHIVES="$CASE/archives" \
    APT_CONF_D="$CASE/conf" CHROMIUM_DEPS_TIMEOUT=1 CHROMIUM_DEPS_PAUSE=0 "$@" \
    bash "$SCRIPT" tests/Hoss.E2eTests/bin/Release/net10.0/playwright.ps1 "$CASE/debs" 2>&1)
  CODE=$?
  CALLS=$(grep -c '^pwsh' "$CASE/calls" 2>/dev/null)
}

check() {   # check <description> <condition...>
  local what=$1
  shift
  if "$@"; then pass=$((pass + 1)); else fail=$((fail + 1)); echo "FAIL: $what"; echo "  exit $CODE, pwsh calls $CALLS"; echo "  | ${OUT//$'\n'/$'\n'  | }"; fi
}
says() { grep -qF -- "$1" <<< "$OUT"; }

run green "ok"
check "a quick install runs once and exits 0" test "$CODE" -eq 0 -a "$CALLS" -eq 1
check "it runs Playwright's own install-deps for Chromium" \
  grep -qF 'pwsh tests/Hoss.E2eTests/bin/Release/net10.0/playwright.ps1 install-deps chromium' "$CASE/calls"
check "it sets apt's retries and its stall timeout" \
  bash -c "grep -qF 'Acquire::Retries \"3\";' '$CASE/conf/99hoss-chromium-deps' && grep -qF 'Acquire::http::Timeout \"30\";' '$CASE/conf/99hoss-chromium-deps'"
check "it keeps apt's downloads, so they can be cached" grep -qF 'APT::Keep-Downloaded-Packages "true";' "$CASE/conf/99hoss-chromium-deps"
check "no retry, no warning" bash -c "! grep -qF '::warning' <<< '$OUT'"

SEED=libcached_2.0_amd64.deb run seeded "ok"
check "cached .debs are put where apt looks before it downloads" test -f "$CASE/archives/libcached_2.0_amd64.deb"
check "it says how many it seeded" says 'chromium-deps: 1 cached package(s) seeded'

run fills "ok+deb"
check "what apt downloaded is copied to the .deb cache for the next run" test -f "$CASE/debs/libfake_1.0_amd64.deb"

run slow "hang;ok"
check "an attempt over its time box is stopped and retried" test "$CODE" -eq 0 -a "$CALLS" -eq 2
check "the stopped attempt is a warning naming the time box" \
  says '::warning title=Chromium OS dependencies::attempt 1 of 3 stopped after 1 s (a slow apt mirror?); retrying'
check "an interrupted dpkg is finished before the retry" grep -qF 'dpkg --configure -a' "$CASE/calls"

run flaky "fail;ok"
check "a failed attempt is retried" test "$CODE" -eq 0 -a "$CALLS" -eq 2
check "the failure is a warning with its exit code" \
  says '::warning title=Chromium OS dependencies::attempt 1 of 3 failed (exit 100); retrying'

run broken "hang;fail;hang"
check "three failed attempts fail the step" test "$CODE" -ne 0 -a "$CALLS" -eq 3
check "with an error saying so" says '::error title=Chromium OS dependencies::not installed after 3 attempts of up to 1 s each'

run fewer "fail;fail;ok" CHROMIUM_DEPS_ATTEMPTS=2
check "CHROMIUM_DEPS_ATTEMPTS bounds the attempts" test "$CODE" -ne 0 -a "$CALLS" -eq 2

OUT=$(bash "$SCRIPT" 2>&1); CODE=$?; CALLS=0
check "no playwright.ps1 is a usage error" test "$CODE" -eq 2

echo "chromium-deps.test.sh: $pass passed, $fail failed"
[[ $fail -eq 0 ]]
