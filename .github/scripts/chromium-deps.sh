#!/usr/bin/env bash
# Chromium's OS packages for the E2E shards (ci.yml) and the live browser smoke (deploy-azure.yml), through
# .github/actions/chromium. Playwright's own `install-deps chromium` (the package list always matches the Playwright
# version), bounded and retried, from a cache of the .debs apt downloaded last time.
#
# Why: the step usually takes 16 s (p90 36 s, slowest healthy 71 s over 228 runs), but 10 of 228 took 4.4-13 min,
# all of it apt downloading ~36 MB from the Azure Ubuntu mirror at ~115 kB/s (docs/ci-timeouts.md).
#
# Usage: chromium-deps.sh <playwright.ps1> [deb dir]
#   - writes an apt drop-in: Acquire::Retries 3, a 30 s stall timeout (default 120 s), keep downloaded packages;
#   - copies the cached .debs of <deb dir> into apt's archives, so apt downloads only what changed since;
#   - runs install-deps up to CHROMIUM_DEPS_ATTEMPTS (3) times, each under `timeout` CHROMIUM_DEPS_TIMEOUT s (150),
#     as root (so the time box stops apt itself), finishing an interrupted dpkg before the next attempt; a retry resumes
#     apt's partial downloads. A retry is a ::warning::; no success after the last attempt is a ::error:: and exit 1;
#   - on success copies apt's archives into <deb dir> (the action caches it).
# SUDO (sudo), APT_ARCHIVES (/var/cache/apt/archives), APT_CONF_D (/etc/apt/apt.conf.d) and CHROMIUM_DEPS_PAUSE (5 s
# between attempts) are for the tests: tests/scripts/chromium-deps.test.sh (fake pwsh and dpkg).
set -uo pipefail

if [[ $# -lt 1 ]]; then
  echo "usage: chromium-deps.sh <playwright.ps1> [deb dir]" >&2
  exit 2
fi
ps1=$1
debs=${2:-}
attempts=${CHROMIUM_DEPS_ATTEMPTS:-3}
limit=${CHROMIUM_DEPS_TIMEOUT:-150}
pause=${CHROMIUM_DEPS_PAUSE:-5}
archives=${APT_ARCHIVES:-/var/cache/apt/archives}
conf_d=${APT_CONF_D:-/etc/apt/apt.conf.d}
as_root=()
[[ -n ${SUDO-sudo} ]] && as_root=("${SUDO-sudo}")

"${as_root[@]}" tee "$conf_d/99hoss-chromium-deps" > /dev/null <<'APT'
Acquire::Retries "3";
Acquire::http::Timeout "30";
Acquire::https::Timeout "30";
APT::Keep-Downloaded-Packages "true";
APT

if [[ -n $debs ]] && compgen -G "$debs/*.deb" > /dev/null; then
  "${as_root[@]}" cp "$debs"/*.deb "$archives/"
  echo "chromium-deps: $(compgen -G "$debs/*.deb" | wc -l) cached package(s) seeded into $archives"
fi

for ((attempt = 1; attempt <= attempts; attempt++)); do
  start=$SECONDS
  echo "chromium-deps: install-deps chromium (attempt $attempt of $attempts, up to $limit s)"
  "${as_root[@]}" timeout -k 15 "$limit" pwsh "$ps1" install-deps chromium
  code=$?
  if [[ $code -eq 0 ]]; then
    echo "chromium-deps: installed in $((SECONDS - start)) s"
    if [[ -n $debs ]]; then
      mkdir -p "$debs"
      if compgen -G "$archives/*.deb" > /dev/null; then cp "$archives"/*.deb "$debs/"; fi
    fi
    exit 0
  fi
  [[ $attempt -lt $attempts ]] || break
  if [[ $code -eq 124 || $code -eq 137 ]]; then
    echo "::warning title=Chromium OS dependencies::attempt $attempt of $attempts stopped after $limit s (a slow apt mirror?); retrying"
  else
    echo "::warning title=Chromium OS dependencies::attempt $attempt of $attempts failed (exit $code); retrying"
  fi
  "${as_root[@]}" dpkg --configure -a || true
  sleep "$pause"
done

echo "::error title=Chromium OS dependencies::not installed after $attempts attempts of up to $limit s each (apt: see the log above)"
exit 1
