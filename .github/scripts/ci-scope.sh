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
# A merge CI already proved (push to main only, --git): main's ruleset requires a PR to be up to date with main, so a
# squash merge's tree is the PR head's tree, and the PR's own CI run tested exactly that tree. When all of this holds,
# the push needs no job but sql-image (it keeps main's cache entry current, the one every PR reads) and prints
# proven-pr/proven-run for "CI result": the push is one commit on top of BEFORE; exactly one PR, merged into main, was
# merged as this commit; its head is in this repository; the head's tree is this commit's tree; the head contained
# BEFORE (behind_by 0, so the run's merge ref had that same tree); and the newest ci.yml pull_request run on that head
# is completed, successful, this repository's, and its "CI result" job succeeded. Anything else (a direct push, a fork,
# a mismatch, a red, cancelled or unfinished run, any API error, any other event or branch) keeps the normal scope.
# Needs REPO, REF and gh with GH_TOKEN (actions: read, pull-requests: read).
#
# Usage: <changed files, one per line> | ci-scope.sh
#        ci-scope.sh --git    lists the files itself: on a pull request (EVENT=pull_request) the checkout's merge commit
#                             against its first parent (the base), else BEFORE..HEAD (a push: github.event.before);
#                             needs both commits in the clone (fetch-depth: 2; it fetches BEFORE when missing).
# Output: <job>=true|false for each job (stdout and $GITHUB_OUTPUT), a table in $GITHUB_STEP_SUMMARY; proven-pr and
#         proven-run in $GITHUB_OUTPUT (empty unless a PR's run proved the tree; on stdout when it did).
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

# prove_merge: 0 when the PR merged as HEAD proved this tree green (see above), setting proven_pr and proven_run; else 1
# with the reason in proof_why. Every doubt is a 1: the caller then runs the normal scope.
proven_pr=""; proven_run=""; proof_why=""
prove_merge() {
  local sha parent pulls pr head head_tree tree compare runs run id jobs result
  no() { proof_why="$1"; return 1; }
  [ "${EVENT:-}" = push ] && [ "${REF:-}" = refs/heads/main ] || no "not a push to main" || return 1
  [ -n "${REPO:-}" ] || no "no repository named" || return 1
  [[ "${BEFORE:-}" =~ ^[0-9a-f]{40}$ ]] && [[ ! "${BEFORE}" =~ ^0+$ ]] || no "no previous commit for this push" || return 1
  sha="$(git rev-parse -q --verify HEAD 2>/dev/null)" || no "could not read this commit" || return 1
  parent="$(git rev-parse -q --verify 'HEAD^1' 2>/dev/null)" || no "could not read this commit's parent" || return 1
  [ "$parent" = "$BEFORE" ] || no "the push is not one commit on top of the previous main" || return 1
  tree="$(git rev-parse -q --verify 'HEAD^{tree}' 2>/dev/null)" || no "could not read this commit's tree" || return 1

  pulls="$(gh api "repos/$REPO/commits/$sha/pulls" 2>/dev/null)" || no "GitHub did not list the PRs of this commit" || return 1
  pr="$(jq -c --arg sha "$sha" '[.[] | select(.merged_at != null and .base.ref == "main" and .merge_commit_sha == $sha)]
        | if length == 1 then .[0] else empty end' <<<"$pulls" 2>/dev/null)" || no "GitHub's PR list was not readable" || return 1
  [ -n "$pr" ] || no "not exactly one PR was merged into main as this commit (a direct push?)" || return 1
  proven_pr="$(jq -r '.number' <<<"$pr")"
  [ "$(jq -r '.head.repo.full_name // ""' <<<"$pr")" = "$REPO" ] || no "PR #$proven_pr's head is not in $REPO" || return 1
  head="$(jq -r '.head.sha // ""' <<<"$pr")"
  [[ "$head" =~ ^[0-9a-f]{40}$ ]] || no "PR #$proven_pr has no head commit" || return 1

  head_tree="$(gh api "repos/$REPO/git/commits/$head" 2>/dev/null | jq -r '.tree.sha // ""' 2>/dev/null)" || head_tree=""
  [ -n "$head_tree" ] || no "GitHub did not give PR #$proven_pr's head tree" || return 1
  [ "$head_tree" = "$tree" ] || no "this commit's tree is not PR #$proven_pr's head tree" || return 1
  compare="$(gh api "repos/$REPO/compare/$BEFORE...$head" 2>/dev/null | jq -r '.behind_by // ""' 2>/dev/null)" || compare=""
  [ -n "$compare" ] || no "GitHub did not compare PR #$proven_pr's head with the previous main commit" || return 1
  [ "$compare" = 0 ] || no "PR #$proven_pr's head did not contain the previous main commit" || return 1

  runs="$(gh api "repos/$REPO/actions/workflows/ci.yml/runs?head_sha=$head&event=pull_request&per_page=20" 2>/dev/null)" \
    || no "GitHub did not list the CI runs of PR #$proven_pr" || return 1
  run="$(jq -c '[.workflow_runs[]] | max_by(.id) // empty' <<<"$runs" 2>/dev/null)" || run=""
  [ -n "$run" ] || no "no CI run of PR #$proven_pr on its head" || return 1
  id="$(jq -r '.id' <<<"$run")"
  jq -e --arg h "$head" --arg r "$REPO" '.event == "pull_request" and .status == "completed" and .conclusion == "success"
        and .head_sha == $h and .head_repository.full_name == $r' <<<"$run" > /dev/null 2>&1 \
    || no "PR #$proven_pr's newest CI run ($id) did not succeed" || return 1
  jobs="$(gh api "repos/$REPO/actions/runs/$id/jobs?filter=latest&per_page=100" 2>/dev/null)" \
    || no "GitHub did not list the jobs of CI run $id" || return 1
  result="$(jq -r '[.jobs[] | select(.name == "CI result")] | max_by(.id) | if . == null then "" else "\(.status)/\(.conclusion)" end' \
    <<<"$jobs" 2>/dev/null)" || result=""
  [ "$result" = completed/success ] || no "CI run $id's \"CI result\" is not green (${result:-missing})" || return 1
  proven_run="$(jq -r '.html_url // ""' <<<"$run")"
  [ -n "$proven_run" ] || proven_run="https://github.com/$REPO/actions/runs/$id"
  return 0
}

if [ "${1:-}" = --git ]; then files="$(changed_files)"; else files="$(cat)"; fi

declare -A need=()
all() { local job; for job in "${JOBS[@]}"; do need[$job]=1; done; }
why=()
proven=""
if [ "${1:-}" = --git ] && [ "${EVENT:-}" = push ] && [ "${REF:-}" = refs/heads/main ]; then
  if prove_merge; then proven=1
  else proven_pr=""; proven_run=""; why+=("Not proven by a PR's CI run, so the push runs its own scope: $proof_why.")
  fi
fi

if [ -n "$proven" ]; then
  why+=("Proven by PR #$proven_pr run $proven_run: that run passed on this exact tree, so no job reruns (only the SQL Server image, which keeps main's cache entry current).")
  need[sql-image]=1
elif [ -z "$(tr -d '[:space:]' <<<"$files")" ]; then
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
if [ -z "$proven" ]; then
  unset 'need[sql-image]'
  for job in build-test chaos e2e smoke-scripts; do [ -z "${need[$job]:-}" ] || need[sql-image]=1; done
fi

summary_rows=()
for job in "${JOBS[@]}"; do
  value=false; [ -z "${need[$job]:-}" ] || value=true
  echo "$job=$value"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$job=$value" >> "$GITHUB_OUTPUT"; fi
  summary_rows+=("| $job | $([ "$value" = true ] && echo runs || echo 'skipped: not needed') |")
done
if [ -n "$proven" ]; then echo "proven-pr=$proven_pr"; echo "proven-run=$proven_run"; fi
if [ -n "${GITHUB_OUTPUT:-}" ]; then { echo "proven-pr=$proven_pr"; echo "proven-run=$proven_run"; } >> "$GITHUB_OUTPUT"; fi
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  { echo "### What this change runs (docs/ci-scope.md)"; echo
    [ "${#why[@]}" = 0 ] || { printf '%s\n' "${why[@]}"; echo; }
    echo "| Job | |"; echo "|---|---|"; printf '%s\n' "${summary_rows[@]}"
    echo; echo "<details><summary>Changed files</summary>"; echo; echo '```'; printf '%s\n' "$files"; echo '```'; echo "</details>"
  } >> "$GITHUB_STEP_SUMMARY"
fi
