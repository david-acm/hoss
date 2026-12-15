#!/usr/bin/env bash
# iOS release, plan job (Linux): does this TestFlight release run the slow "iOS app renders" check (about 19 minutes of
# the macOS job)? Only when the commits it ships can break the app's startup: the files changed since the previous
# SUCCESSFUL release run (release-base.sh) go through `MODE=release ios-render-needed.sh`, which holds the paths.
# Fails safe: no earlier successful release (release-base.sh's fallback), an API error or a range git cannot diff
# all mean render. The nightly run (ios-render.yml) and the PR runs are not affected.
#
#   REQUESTED  the workflow_dispatch input: auto (default; also on push), always, skip
#
# Inputs (env): REQUESTED, REPO, BUILD_NUMBER (this run's number), WORKFLOW (default ios-release.yml); gh authenticated
#   (actions: read). Run from a checkout with full history.
# Outputs: render=true|false and reason (stdout and $GITHUB_OUTPUT); the decision and the files that triggered it in
#   $GITHUB_STEP_SUMMARY. Tested by tests/scripts/ios-release.test.sh (fake gh, throwaway repository).
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"

emit() {
  echo "$1=$2"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$1=$2" >> "$GITHUB_OUTPUT"; fi
}

REQUESTED="${REQUESTED:-auto}"
render=true reason="" triggers="" range=""
case "$REQUESTED" in
  always) reason="forced by the run's render input (always)" ;;
  skip) render=false reason="skipped by the run's render input (skip)" ;;
  auto)
    base_out="$(mktemp)"; trap 'rm -f "$base_out"' EXIT
    if ! GITHUB_OUTPUT="$base_out" MODE=testflight bash "$HERE/release-base.sh" >&2; then
      reason="the previous successful release could not be found (see the log): checking to be safe"
    else
      base="$(grep '^base=' "$base_out" | tail -1 | cut -d= -f2-)"
      head="$(grep '^head=' "$base_out" | tail -1 | cut -d= -f2-)"
      base_from="$(grep '^base_from=' "$base_out" | tail -1 | cut -d= -f2-)"
      range="${base:0:7}..${head:0:7} ($base_from)"
      if [[ "$base_from" == fallback* ]]; then
        reason="no earlier successful release to compare with: checking to be safe"
      elif ! files="$(git diff --name-only --no-renames "$base" "$head")"; then
        reason="could not list the files changed since $base_from: checking to be safe"
      else
        decision="$(MODE=release GITHUB_OUTPUT="" bash "$HERE/ios-render-needed.sh" <<<"$files")"
        triggers="$(grep '^triggers=' <<<"$decision" | cut -d= -f2-)"
        if grep -qx 'render=true' <<<"$decision"; then
          reason="the commits since $base_from change what the app starts with"
        else
          render=false reason="nothing since $base_from can break the app's startup"
        fi
      fi
    fi
    ;;
  *) echo "::error title=iOS release::render must be auto, always or skip, got '$REQUESTED'" >&2; exit 1 ;;
esac

emit render "$render"
emit reason "$reason"
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  {
    if [ "$render" = true ]; then echo "### iOS app renders: runs before the signed build"
    else echo "### iOS app renders: skipped, straight to the signed build"; fi
    echo
    echo "$reason (render: \`$REQUESTED\`)."
    [ -z "$range" ] || { echo; echo "Range: $range"; }
    if [ -n "$triggers" ]; then
      echo; echo "Files that can break startup:"
      # shellcheck disable=SC2016 # Markdown backticks, not a command
      tr ',' '\n' <<<"$triggers" | while read -r f; do printf -- '- `%s`\n' "$f"; done
    fi
  } >> "$GITHUB_STEP_SUMMARY"
fi
