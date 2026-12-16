#!/usr/bin/env bash
# Files what CI finds as GitHub issues (#222), so a flake or a chaos finding is seen across PRs, not only as a warning
# on one of them.
#
#   ci-issues.sh flaky <records dir>   ci.yml's "Flaky test issues" job: the records test-retry.sh left, one per retried
#                                      test (test, step, rerun verdict, first failure message)
#   ci-issues.sh chaos <shards dir>    chaos-nightly.yml's summary job: the seed-<n>.txt outcomes of the seeded run
#
# Each finding has ONE open issue, found by its exact title among the open issues with its label (`flaky`: "Flaky:
# Class.Method"; `chaos`: "Chaos: seed <n> broke an invariant"); a missing one is opened, a missing label created. Every
# occurrence is a comment on it: the run link, the PR or branch, the date and the failure. A flaky test's comment says
# it moves to the nightly run once it needed a retry twice within 7 days (CLAUDE.md, "Flaky tests"; nothing is moved
# automatically). The issues and the job summary link each other.
#
# A GitHub call that is refused (no token, no permission, an outage) is a ::warning::, and the script goes on with the
# next finding: it never fails the job that runs it. Only a wrong invocation exits non-zero (2).
#
# Env: GH_TOKEN (issues: write), REPO (default $GITHUB_REPOSITORY), RUN_URL (default this run), PR_NUMBER (empty off a
# PR), BRANCH, NOW (epoch seconds; tests), GITHUB_STEP_SUMMARY. Tested by tests/scripts/ci-issues.test.sh (fake gh).
set -uo pipefail
shopt -s nullglob globstar

usage() { echo "usage: ci-issues.sh flaky <records dir> | chaos <shards dir>" >&2; exit 2; }
[[ $# -eq 2 ]] || usage
mode=$1 dir=$2
[[ $mode == flaky || $mode == chaos ]] || usage

warn() { echo "::warning title=CI issues::$*"; }

REPO=${REPO:-${GITHUB_REPOSITORY:-}}
RUN_URL=${RUN_URL:-${GITHUB_SERVER_URL:-https://github.com}/$REPO/actions/runs/${GITHUB_RUN_ID:-}}
BRANCH=${BRANCH:-${GITHUB_HEAD_REF:-${GITHUB_REF_NAME:-}}}
PR_NUMBER=${PR_NUMBER:-}
now=${NOW:-$(date -u +%s)}
when=$(date -u -d "@$now" '+%Y-%m-%d %H:%M UTC')
summary=${GITHUB_STEP_SUMMARY:-/dev/null}
if [[ -n $PR_NUMBER ]]; then where="PR #$PR_NUMBER (\`$BRANCH\`)"; else where="\`$BRANCH\`"; fi
FLAKY_MARK='<!-- hoss-flaky-retry -->'
CHAOS_MARK='<!-- hoss-chaos-seed -->'

# The findings, before any GitHub call: nothing found, nothing asked.
findings=()
if [[ $mode == flaky ]]; then
  findings=("$dir"/**/retry-*.txt)
else
  for f in "$dir"/**/seed-*.txt; do head -1 "$f" | grep -q '^FAIL' && findings+=("$f"); done
fi
[[ ${#findings[@]} -eq 0 ]] && exit 0

if [[ -z ${GH_TOKEN:-} || -z $REPO ]]; then
  warn "no GH_TOKEN or repository: ${#findings[@]} finding(s) not filed as issues"
  exit 0
fi

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

# ensure_label <name> <colour> <description>
ensure_label() {
  gh api "repos/$REPO/labels/$1" >/dev/null 2>&1 && return 0
  jq -n --arg n "$1" --arg c "$2" --arg d "$3" '{name: $n, color: $c, description: $d}' > "$work/label.json"
  gh api -X POST "repos/$REPO/labels" --input "$work/label.json" >/dev/null 2>"$work/err" \
    || warn "could not create the label $1: $(cat "$work/err")"
}

# find_issue <label> <title>: the number of the open issue with that label and exact title (empty when none); fails
# when GitHub refuses.
find_issue() {
  local list
  list=$(gh api --paginate "repos/$REPO/issues?labels=$1&state=open&per_page=100" 2>"$work/err") || return 1
  jq -rs --arg t "$2" 'add // [] | map(select(.pull_request == null and .title == $t)) | .[0].number // empty' <<<"$list"
}

# open_issue <label> <title> <body file>: opens it, prints its number.
open_issue() {
  jq -n --arg t "$2" --rawfile b "$3" --arg l "$1" '{title: $t, body: $b, labels: [$l]}' > "$work/issue.json"
  gh api -X POST "repos/$REPO/issues" --input "$work/issue.json" 2>"$work/err" | jq -r '.number // empty'
}

# issue_for <label> <title> <body file>: the open issue's number, opened when there is none; fails with a warning.
issue_for() {
  local n
  if ! n=$(find_issue "$1" "$2"); then warn "could not read the open $1 issues: $(cat "$work/err")"; return 1; fi
  if [[ -z $n ]]; then
    n=$(open_issue "$1" "$2" "$3")
    [[ -n $n ]] || { warn "could not open the issue \"$2\": $(cat "$work/err")"; return 1; }
  fi
  echo "$n"
}

# recent_marks <issue> <mark>: how many of its comments carry the mark and were written in the last 7 days.
recent_marks() {
  local comments
  comments=$(gh api --paginate "repos/$REPO/issues/$1/comments" 2>"$work/err") || { echo 0; return; }
  jq -s --arg m "$2" --argjson since "$((now - 7 * 24 * 3600))" \
    'add // [] | map(select((.body | contains($m)) and ((.created_at | fromdateiso8601) >= $since))) | length' <<<"$comments"
}

# comment_on <issue> <body file>
comment_on() {
  jq -n --rawfile b "$2" '{body: $b}' > "$work/comment.json"
  gh api -X POST "repos/$REPO/issues/$1/comments" --input "$work/comment.json" >/dev/null 2>"$work/err" \
    || { warn "could not comment on #$1: $(cat "$work/err")"; return 1; }
}

# fenced <text file>: the text in a code block (a ``` inside it would end the block early).
fenced() { echo '```text'; sed 's/```/'"'''"'/g' "$1" | head -c 4000; echo; echo '```'; }

link() { echo "${GITHUB_SERVER_URL:-https://github.com}/$REPO/issues/$1"; }

if [[ $mode == flaky ]]; then
  ensure_label flaky d93f0b "A test CI had to retry (test-retry.sh)"
  { echo "### Flaky test issues"; echo; echo "| Test | Issue |"; echo "|---|---|"; } >> "$summary"
  for record in "${findings[@]}"; do
    test=$(sed -n 's/^test: //p' "$record" | head -1)
    step=$(sed -n 's/^step: //p' "$record" | head -1)
    verdict=$(sed -n 's/^rerun: //p' "$record" | head -1)
    sed '1,/^message:$/d' "$record" > "$work/message"
    [[ -s $work/message ]] || echo "(no message in the log)" > "$work/message"
    [[ -n $test ]] || { warn "a record without a test: $record"; continue; }
    short=$(awk -F. '{ print (NF > 1 ? $(NF-1) "." $NF : $0) }' <<<"$test")
    title="Flaky: $short"
    {
      echo "\`$test\` failed in CI and \`tests/scripts/test-retry.sh\` reran it."
      echo
      echo "Each retry is a comment below, with its run and the first failure. The rule (CLAUDE.md, \"Flaky tests\"): a test"
      echo "that needed a retry twice in a week moves to the nightly run (its own \`Category\`, filtered out of the PR jobs),"
      echo "and is fixed at its root cause with a reproduction first before it comes back. Close this issue with that fix."
      echo
      echo "Filed by CI."
    } > "$work/body"
    n=$(issue_for flaky "$title" "$work/body") || continue
    count=$(( $(recent_marks "$n" "$FLAKY_MARK") + 1 ))
    if [[ $verdict == failed ]]; then outcome="the rerun failed too"; else outcome="the rerun passed"; fi
    {
      echo "$FLAKY_MARK"
      echo "Retried in [run]($RUN_URL) (step \`$step\`) on $where, $when: $outcome."
      echo
      echo "First failure:"
      echo
      fenced "$work/message"
      if (( count >= 2 )); then
        echo
        echo "**Retried $count times in the last 7 days.** Per CLAUDE.md (\"Flaky tests\") this test moves to the nightly run:"
        echo "give it its own \`Category\`, filter it out of the PR jobs, and fix it at its root cause with a reproduction first."
      fi
      echo
      echo "Filed by CI."
    } > "$work/comment"
    comment_on "$n" "$work/comment" || continue
    echo "| \`$test\` | $(link "$n") |" >> "$summary"
    echo "::notice title=Flaky test issue::$test: $(link "$n")"
  done
else
  ensure_label chaos 5319e7 "A finding of the seeded chaos run (chaos-nightly.yml)"
  { echo "### Chaos seed issues"; echo; echo "| Seed | Issue |"; echo "|---|---|"; } >> "$summary"
  for file in "${findings[@]}"; do
    seed=$(basename "$file" .txt); seed=${seed#seed-}
    sed -n '2s/^invariant: //p' "$file" > "$work/invariant"
    [[ -s $work/invariant ]] || echo "(no invariant in the outcome file)" > "$work/invariant"
    repro="CHAOS_SEED=$seed dotnet test tests/Hoss.WebTests --filter Category=ChaosExplore"
    title="Chaos: seed $seed broke an invariant"
    {
      echo "Seed $seed of the seeded chaos run (\`Chaos/ExploreShould\`, chaos-nightly.yml) broke an invariant:"
      echo
      fenced "$work/invariant"
      echo
      echo "Repro: \`$repro\`"
      echo
      echo "The seed's failure dump is in its run's \`chaos-shard-*\` artifact. Per CLAUDE.md a finding is promoted into"
      echo "\`Chaos/\` as a deterministic experiment, skipped until fixed. Each run the seed failed in is a comment below."
      echo
      echo "Filed by CI."
    } > "$work/body"
    n=$(issue_for chaos "$title" "$work/body") || continue
    {
      echo "$CHAOS_MARK"
      echo "Failed in [run]($RUN_URL) on $where, $when:"
      echo
      fenced "$work/invariant"
      echo
      echo "Filed by CI."
    } > "$work/comment"
    comment_on "$n" "$work/comment" || continue
    echo "| $seed | $(link "$n") |" >> "$summary"
    echo "::notice title=Chaos seed issue::seed $seed: $(link "$n")"
  done
fi
exit 0
