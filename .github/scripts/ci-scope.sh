#!/usr/bin/env bash
# ci.yml's `changes` job: which CI jobs does this change need (docs/ci-scope.md)? CI itself always runs, so the
# required "CI result" check always appears; a job this prints `false` for is skipped by its `if:`, and ci-result.sh
# counts that skip as a pass (and a skip of a job printed `true` as a failure).
#
# Each changed file needs some jobs; the change needs the union. When in doubt, a file needs every job:
#   release-notes/** (the player-facing notes, docs/release-notes.md)                 release-notes (their check),
#                                                                                     build-test (Hoss.Ui builds them in:
#                                                                                     the app's What's new)
#   *.md anywhere else, and pictures under docs/ or assets/ (png, jpg, gif, svg, webp) nothing
#   infra/ Bicep, parameters and SQL (.bicep, .bicepparam, .sql)                      nothing (deploy.yml checks them on
#                                                                                     the PR: Bicep build + lint)
#   infra/scripts/**                                                                  build-test (their script tests),
#                                                                                     smoke-scripts
#   Dockerfile, .dockerignore                                                         image
#   docker-compose.yml, any other infra/ file                                         build-test (SqlServerImageShould
#                                                                                     reads every .yml/.json/bare file)
#   contracts/** (the App API compatibility check)                                    build-test
#   store/** (the App Store listing text: store-listing.test.sh)                      build-test
#   tools/Hoss.Load/** (the load runner: in Hoss.sln, its tests in Hoss.Tests)         build-test
#   tests/** (the suites, tests/sql, the shared scripts)                              every job but image
#   everything else: src/**, .github/**, the build-wide files, an unknown path        every job
# coverage runs only when build-test, chaos and e2e all do (it merges their reports, the E2E shards' JS coverage too); sql-image (the cached SQL Server
# image) whenever a job that starts SQL Server does: build-test, chaos, e2e or smoke-scripts. No file list (the diff could not be
# read) needs every job: when unsure, check.
#
# Usage: <changed files, one per line> | ci-scope.sh
#        ci-scope.sh --git    lists the files itself: on a pull request (EVENT=pull_request) the checkout's merge commit
#                             against its first parent (the base), else BEFORE..HEAD (a push: github.event.before);
#                             needs both commits in the clone (fetch-depth: 2; it fetches BEFORE when missing).
# Output: <job>=true|false for each job (stdout and $GITHUB_OUTPUT), a table in $GITHUB_STEP_SUMMARY.
# Tested by tests/scripts/ci-scope.test.sh.
set -euo pipefail

readonly JOBS=(build-test chaos coverage e2e smoke-scripts image sql-image release-notes)

changed_files() {
  local base=""
  if [ "${EVENT:-}" = pull_request ]; then
    base="$(git rev-parse -q --verify 'HEAD^1' 2>/dev/null || true)"
  elif [[ "${BEFORE:-}" =~ ^[0-9a-f]{40}$ ]] && [[ ! "${BEFORE}" =~ ^0+$ ]]; then
    git cat-file -e "${BEFORE}^{commit}" 2>/dev/null || git fetch -q --depth=1 origin "$BEFORE" 2>/dev/null || true
    git cat-file -e "${BEFORE}^{commit}" 2>/dev/null && base="$BEFORE"
  fi
  [ -z "$base" ] || git diff --name-only "$base" HEAD 2>/dev/null || true
}

if [ "${1:-}" = --git ]; then files="$(changed_files)"; else files="$(cat)"; fi

declare -A need=()
all() { local job; for job in "${JOBS[@]}"; do need[$job]=1; done; }
why=()

if [ -z "$(tr -d '[:space:]' <<<"$files")" ]; then
  all; why+=("no list of changed files: every job")
else
  while IFS= read -r f; do
    [ -n "$f" ] || continue
    case "$f" in
      release-notes/*) need[release-notes]=1; need[build-test]=1 ;;
      *.md) ;;
      docs/*.png|docs/*.jpg|docs/*.jpeg|docs/*.gif|docs/*.svg|docs/*.webp) ;;
      assets/*.png|assets/*.jpg|assets/*.jpeg|assets/*.gif|assets/*.svg|assets/*.webp) ;;
      infra/scripts/*) need[build-test]=1; need[smoke-scripts]=1 ;;
      infra/*.bicep|infra/*.bicepparam|infra/*.sql) ;;
      infra/*|docker-compose.yml|contracts/*|store/*|tools/Hoss.Load/*) need[build-test]=1 ;;
      Dockerfile|.dockerignore) need[image]=1 ;;
      tests/*) need[build-test]=1; need[chaos]=1; need[e2e]=1; need[smoke-scripts]=1 ;;
      *) all ;;
    esac
  done <<<"$files"
fi
if [ -n "${need[build-test]:-}" ] && [ -n "${need[chaos]:-}" ] && [ -n "${need[e2e]:-}" ]; then need[coverage]=1; else unset 'need[coverage]'; fi
unset 'need[sql-image]'
for job in build-test chaos e2e smoke-scripts; do [ -z "${need[$job]:-}" ] || need[sql-image]=1; done

summary_rows=()
for job in "${JOBS[@]}"; do
  value=false; [ -z "${need[$job]:-}" ] || value=true
  echo "$job=$value"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$job=$value" >> "$GITHUB_OUTPUT"; fi
  summary_rows+=("| $job | $([ "$value" = true ] && echo runs || echo 'skipped: not needed') |")
done
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  { echo "### What this change runs (docs/ci-scope.md)"; echo
    [ "${#why[@]}" = 0 ] || { printf '%s\n' "${why[@]}"; echo; }
    echo "| Job | |"; echo "|---|---|"; printf '%s\n' "${summary_rows[@]}"
    echo; echo "<details><summary>Changed files</summary>"; echo; echo '```'; printf '%s\n' "$files"; echo '```'; echo "</details>"
  } >> "$GITHUB_STEP_SUMMARY"
fi
