#!/usr/bin/env bash
# The flaky-test quarantine (CLAUDE.md, "Flaky tests"). A test that needed a retry twice within 7 days is quarantined by
# CI itself: ci-issues.sh labels its `flaky` issue `quarantined` (with a comment and a job-summary line). From then on
# every CI test step leaves it out (ci.yml's `changes` job lists them once; test-retry.sh applies the list to each step,
# per project) and quarantine-nightly.yml runs it every night instead. It comes back with its fix: the PR whose body
# closes the issue ("Closes #N") runs the test again in its own CI, and once that PR merges the issue is closed and the
# test is no longer listed. No code edit moves a test in or out; the open issue is the record.
#
#   quarantine.sh list <out>                  the quarantined tests, one "<issue>\t<test>" line each, into <out>: open
#                                             issues labelled flaky AND quarantined; the test is the full name the issue
#                                             body opens with (`Hoss.<Project>.Class.Method`, as ci-issues.sh writes
#                                             it). Skips the issues PR_BODY closes. Never fails: GitHub refusing is a ::warning::
#                                             and an empty list (the tests then run as usual).
#   quarantine.sh exclude <list> [project]    the --filter clause leaving them out: "FullyQualifiedName!~T&..." (empty
#                                             for none). With a project (Hoss.E2eTests), only its tests.
#   quarantine.sh projects <list>             the nightly matrix: [{project, filter: "FullyQualifiedName~T|...", issues}]
#   quarantine.sh summary <list> [project]    a markdown section naming each test and its issue (empty for none)
#
# Env: GH_TOKEN, REPO (default $GITHUB_REPOSITORY), PR_BODY (the pull request's body; empty off a PR).
# Tested by tests/scripts/quarantine.test.sh (fake gh).
set -uo pipefail

usage() { echo "usage: quarantine.sh list <out> | exclude <list> [project] | projects <list> | summary <list> [project]" >&2; exit 2; }
[[ $# -ge 2 ]] || usage
cmd=$1 file=$2 project=${3:-}
REPO=${REPO:-${GITHUB_REPOSITORY:-}}
warn() { echo "::warning title=Quarantine::$*"; }

# A full test name, safe in a dotnet test --filter: Hoss.Tests or Hoss.<Project>Tests, then at least Class.Method; letters,
# digits, _.
NAME='^Hoss\.[A-Za-z0-9]*Tests(\.[A-Za-z_][A-Za-z0-9_]*){2,}$'

# The tests of <list> that belong to <project> (all with no project).
of_project() {
  awk -F'\t' -v p="$1" '$2 != "" && (p == "" || index($2, p ".") == 1)' "$file"
}

case $cmd in
  list)
    : > "$file" || exit 2
    if [[ -z ${GH_TOKEN:-} || -z $REPO ]]; then warn "no GH_TOKEN or repository: no test is quarantined in this run"; exit 0; fi
    if ! issues=$(gh api --paginate "repos/$REPO/issues?labels=flaky,quarantined&state=open&per_page=100" 2>&1); then
      warn "could not read the quarantined tests, so none is left out of this run: $issues"
      exit 0
    fi
    jq -rs 'add // [] | map(select(.pull_request == null))[] |
      [.number, (.title | sub("^Flaky: "; "")), ((.body // "") | capture("^`(?<n>[^`]+)`").n // "")] | @tsv' <<<"$issues" |
    while IFS=$'\t' read -r number short full; do
      test=$full
      if ! [[ $test =~ $NAME ]]; then
        warn "#$number ($short): its body does not open with the test's full name, so it is not quarantined"
        continue
      fi
      if grep -qiE "\\b(close[sd]?|fix(e[sd])?|resolve[sd]?):?[[:space:]]+#$number\\b" <<<"${PR_BODY:-}"; then
        echo "::notice title=Quarantine::$test (#$number) runs again in this PR, which closes its issue"
        continue
      fi
      printf '%s\t%s\n' "$number" "$test" >> "$file"
    done
    ;;
  exclude)
    of_project "$project" | awk -F'\t' '{ printf "%sFullyQualifiedName!~%s", (n++ ? "&" : ""), $2 }'
    ;;
  projects)
    awk -F'\t' '$2 != "" { split($2, a, "."); print a[1] "." a[2] "\t" $2 "\t#" $1 }' "$file" |
      jq -Rsc 'split("\n") | map(select(length > 0) | split("\t")) | group_by(.[0]) |
        map({project: .[0][0], filter: (map("FullyQualifiedName~" + .[1]) | join("|")), issues: (map(.[2]) | join(" "))})'
    ;;
  summary)
    rows=$(of_project "$project" | awk -F'\t' -v r="${GITHUB_SERVER_URL:-https://github.com}/$REPO/issues/" \
      '{ printf "| `%s` | [#%s](%s%s) |\n", $2, $1, r, $1 }')
    [[ -z $rows ]] && exit 0
    echo "### Quarantined tests${project:+: $project}"
    echo
    echo "Left out of CI's test steps after two retries within 7 days; they run every night in quarantine-nightly.yml and"
    echo "come back with the PR that closes their issue (CLAUDE.md, \"Flaky tests\")."
    echo
    echo "| Test | Issue |"
    echo "|---|---|"
    echo "$rows"
    echo
    ;;
  *) usage ;;
esac
exit 0
