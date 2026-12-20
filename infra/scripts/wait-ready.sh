#!/usr/bin/env bash
# The deploy's readiness gate: polls <base url>/health/ready until it answers 200 (the app is up and can
# reach the event store) or gives up with a GitHub ::error::. Runs before the API smoke test, so the smoke
# test starts against an app that has finished starting and a database that has resumed.
#
# Usage: infra/scripts/wait-ready.sh https://<fqdn>
# Env:   READY_ATTEMPTS / READY_INTERVAL_SECONDS (default 20 x 15 s, plus up to 30 s per answer: a scale
#        from zero plus a serverless database resume), GITHUB_STEP_SUMMARY (the result is written there).
set -uo pipefail

BASE_URL="${1:-}"
if [ -z "$BASE_URL" ]; then
  echo "::error::wait-ready.sh: usage: wait-ready.sh <base url>, e.g. https://app.example.com"
  exit 2
fi
URL="${BASE_URL%/}/health/ready"
ATTEMPTS="${READY_ATTEMPTS:-20}"
INTERVAL="${READY_INTERVAL_SECONDS:-15}"

for attempt in $(seq 1 "$ATTEMPTS"); do
  code=$(curl -s -o /dev/null -w '%{http_code}' --max-time 30 "$URL")
  code="${code:-000}"
  echo "attempt $attempt/$ATTEMPTS: $URL answered HTTP $code"
  if [ "$code" = 200 ]; then
    echo "ready: $URL"
    [ -n "${GITHUB_STEP_SUMMARY:-}" ] && echo "Ready: \`$URL\` answered 200 on attempt $attempt" >> "$GITHUB_STEP_SUMMARY"
    exit 0
  fi
  [ "$attempt" -lt "$ATTEMPTS" ] && sleep "$INTERVAL"
done

echo "::error::$URL did not answer 200 after $ATTEMPTS attempts (last: HTTP $code). 000 = no answer (the app did not start or is not reachable); 503 = the app runs but cannot reach SQL (paused for the month, firewall, the identity's database user). Logs: az containerapp logs show -g <resource group> -n <app> --type console"
exit 1
