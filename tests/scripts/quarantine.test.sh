#!/usr/bin/env bash
# Tests for .github/scripts/quarantine.sh: the flaky tests CI has quarantined (open issues labelled `flaky` and
# `quarantined`, set by ci-issues.sh on a test's second retry within 7 days) are left out of every CI test step
# (test-retry.sh reads them from the `changes` job) and run in quarantine-nightly.yml instead, until the issue's fix PR
# (the PR whose body closes the issue runs the test again) closes it. A fake gh (python3) serves the issues; no GitHub.
# Run: bash tests/scripts/quarantine.test.sh
# shellcheck disable=SC2016  # the expected texts hold literal backticks and ${{ }}
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SCRIPT="$ROOT/.github/scripts/quarantine.sh"
WORKFLOWS="$ROOT/.github/workflows"
PASS=0; FAILED=0
WORK=""

setup() {
  WORK="$(mktemp -d)"; mkdir -p "$WORK/fakes"
  export FAKE_LOG="$WORK/calls.log" FAKE_ISSUES="$WORK/issues.json" FAKE_GH_FAIL=""
  : > "$FAKE_LOG"; echo '[]' > "$FAKE_ISSUES"
  # gh api [--paginate] repos/<o>/<r>/issues?labels=a,b&state=open: the open issues carrying every label asked for.
  cat > "$WORK/fakes/gh" <<'PY'
#!/usr/bin/env python3
import json, os, re, sys, urllib.parse
path = next(a for a in sys.argv[2:] if not a.startswith("-"))
open(os.environ["FAKE_LOG"], "a").write(f"GET {path}\n")
if os.environ.get("FAKE_GH_FAIL"):
    print("gh: Server Error (HTTP 500)", file=sys.stderr); sys.exit(1)
url = urllib.parse.urlparse(re.sub(r"^repos/[^/]+/[^/]+/", "", path))
assert url.path == "issues", path
q = urllib.parse.parse_qs(url.query)
wanted = [l for l in q.get("labels", [""])[0].split(",") if l]
issues = json.load(open(os.environ["FAKE_ISSUES"]))
print(json.dumps([i for i in issues if i["state"] == q.get("state", ["open"])[0] and all(l in i["labels"] for l in wanted)]))
PY
  chmod +x "$WORK/fakes/gh"
}

# issue <number> <title> <body> [labels] [state]
issue() {
  python3 - "$FAKE_ISSUES" "$@" <<'PY'
import json, sys
p, n, title, body = sys.argv[1], int(sys.argv[2]), sys.argv[3], sys.argv[4]
labels = (sys.argv[5] if len(sys.argv) > 5 else "flaky,quarantined").split(",")
state = sys.argv[6] if len(sys.argv) > 6 else "open"
xs = json.load(open(p)); xs.append({"number": n, "title": title, "body": body, "labels": labels, "state": state})
json.dump(xs, open(p, "w"))
PY
}
music() { issue 239 "Flaky: MusicShould.WaitForTheFirstTapBeforeFetchingOrPlaying" '`Hoss.E2eTests.MusicShould.WaitForTheFirstTapBeforeFetchingOrPlaying` failed in CI and `tests/scripts/test-retry.sh` reran it.'; }
stall() { issue 243 "Flaky: DatabaseFaultsShould.Stall_once" '`Hoss.WebTests.Chaos.DatabaseFaultsShould.Stall_once` failed in CI and `tests/scripts/test-retry.sh` reran it.'; }

# list [env...]: quarantine.sh list on a PR (o/r) into $WORK/list.
list() {
  env PATH="$WORK/fakes:$PATH" GH_TOKEN=x REPO=o/r "$@" bash "$SCRIPT" list "$WORK/list" > "$WORK/out" 2>&1
  echo $? > "$WORK/exit"
}
exit_is() { [ "$(cat "$WORK/exit")" = "$1" ]; }
says() { grep -qF -- "$1" "$WORK/out"; }
listed() { [ "$(cat "$WORK/list")" = "$(printf '%b' "$1")" ]; }
has() { grep -qF -- "$1" <<<"$2"; }
q() { bash "$SCRIPT" "$@" 2>&1; }

check() {
  local name="$1"; shift
  setup
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"
    sed 's/^/    | /' "$WORK/out" "$FAKE_LOG" "$WORK/list" 2>/dev/null; fi
  rm -rf "$WORK"
}

# ── list ────────────────────────────────────────────────────────────────────────────────────────────────────────────
t_list_names_each_quarantined_test_with_its_issue() {
  music; stall
  list
  exit_is 0 && listed '239\tHoss.E2eTests.MusicShould.WaitForTheFirstTapBeforeFetchingOrPlaying\n243\tHoss.WebTests.Chaos.DatabaseFaultsShould.Stall_once' \
    && grep -qF 'issues?labels=flaky,quarantined&state=open' "$FAKE_LOG"
}

t_list_names_a_quarantined_test_of_the_server_project() {
  # The server's own project is Hoss.Tests: nothing between "Hoss." and "Tests" (issue 462 was never left out).
  issue 462 "Flaky: SummaryReadinessShould.Wake" '`Hoss.Tests.Features.Bots.SummaryReadinessShould.Wake` failed in CI and `tests/scripts/test-retry.sh` reran it.'
  list
  exit_is 0 && listed '462\tHoss.Tests.Features.Bots.SummaryReadinessShould.Wake' && ! says '::warning'
}

t_list_skips_flaky_issues_not_quarantined_and_closed_ones() {
  music; issue 241 "Flaky: ChristmasShould.Walk" '`Hoss.E2eTests.ChristmasShould.Walk` failed' flaky
  issue 250 "Flaky: A.B" '`Hoss.Tests.A.B` failed' flaky,quarantined closed
  list
  exit_is 0 && listed '239\tHoss.E2eTests.MusicShould.WaitForTheFirstTapBeforeFetchingOrPlaying'
}

t_list_brings_back_the_tests_the_pr_closes() {
  # The fix PR runs its test again: that is how a quarantined test comes back.
  music; stall
  list PR_BODY=$'Fixes the race.\n\nCloses #239'
  exit_is 0 && listed '243\tHoss.WebTests.Chaos.DatabaseFaultsShould.Stall_once' && says 'runs again in this PR'
}

t_list_reads_every_closing_keyword_but_not_a_mention() {
  music; stall
  list PR_BODY=$'fixes: #243\nSee #239 for the other one.'
  listed '239\tHoss.E2eTests.MusicShould.WaitForTheFirstTapBeforeFetchingOrPlaying' \
    && { : > "$WORK/list"; list PR_BODY='Resolved #2390'; listed '239\tHoss.E2eTests.MusicShould.WaitForTheFirstTapBeforeFetchingOrPlaying\n243\tHoss.WebTests.Chaos.DatabaseFaultsShould.Stall_once'; }
}

t_list_warns_about_an_issue_without_the_full_name() {
  # ci-issues.sh opens every flaky issue with the test's full name; without it the project to run it in is unknown.
  issue 260 "Flaky: OrderingShould.Push_in_order" "(body edited by hand)"
  list
  exit_is 0 && [ ! -s "$WORK/list" ] && says '::warning title=Quarantine::#260'
}

t_list_ignores_a_name_that_is_not_a_test_name() {
  # The names go into a dotnet test --filter: anything but letters, digits, _ and . is refused, with a warning.
  issue 261 'Flaky: A.B|FullyQualifiedName~X' 'no name' ; issue 262 'Flaky: C.D' '`Hoss.Tests.C.D)&(x` failed'
  list
  exit_is 0 && [ ! -s "$WORK/list" ] && says '::warning' && says '#261' && says '#262'
}

t_github_refusing_warns_and_quarantines_nothing() {
  music
  list FAKE_GH_FAIL=1
  exit_is 0 && [ -f "$WORK/list" ] && [ ! -s "$WORK/list" ] && says '::warning title=Quarantine::'
}

t_no_token_warns_and_quarantines_nothing() {
  music
  env PATH="$WORK/fakes:$PATH" GH_TOKEN= REPO=o/r bash "$SCRIPT" list "$WORK/list" > "$WORK/out" 2>&1; echo $? > "$WORK/exit"
  exit_is 0 && [ ! -s "$WORK/list" ] && says '::warning' && [ ! -s "$FAKE_LOG" ]
}

# ── exclude / include / projects / summary ──────────────────────────────────────────────────────────────────────────
quarantined() { printf '239\tHoss.E2eTests.MusicShould.Wait\n243\tHoss.WebTests.Chaos.DatabaseFaultsShould.Stall\n244\tHoss.E2eTests.ChristmasShould.Walk\n' > "$WORK/list"; }

t_exclude_leaves_out_every_test_of_the_project() {
  quarantined
  [ "$(q exclude "$WORK/list" Hoss.E2eTests)" = 'FullyQualifiedName!~Hoss.E2eTests.MusicShould.Wait&FullyQualifiedName!~Hoss.E2eTests.ChristmasShould.Walk' ] \
    && [ "$(q exclude "$WORK/list" Hoss.Tests)" = '' ] \
    && [ "$(q exclude "$WORK/list")" = 'FullyQualifiedName!~Hoss.E2eTests.MusicShould.Wait&FullyQualifiedName!~Hoss.WebTests.Chaos.DatabaseFaultsShould.Stall&FullyQualifiedName!~Hoss.E2eTests.ChristmasShould.Walk' ]
}

t_an_empty_list_excludes_nothing() {
  : > "$WORK/list"
  [ "$(q exclude "$WORK/list" Hoss.Tests)" = '' ]
}

t_projects_is_the_nightly_matrix() {
  quarantined
  local m; m="$(q projects "$WORK/list")"
  [ "$(jq -c . <<<"$m")" = '[{"project":"Hoss.E2eTests","filter":"FullyQualifiedName~Hoss.E2eTests.MusicShould.Wait|FullyQualifiedName~Hoss.E2eTests.ChristmasShould.Walk","issues":"#239 #244"},{"project":"Hoss.WebTests","filter":"FullyQualifiedName~Hoss.WebTests.Chaos.DatabaseFaultsShould.Stall","issues":"#243"}]' ]
}

t_projects_of_an_empty_list_is_an_empty_matrix() {
  : > "$WORK/list"
  [ "$(q projects "$WORK/list")" = '[]' ]
}

t_summary_lists_each_test_and_its_issue() {
  quarantined
  local s; s="$(REPO=o/r q summary "$WORK/list" Hoss.E2eTests)"
  has '### Quarantined tests' "$s" && has '| `Hoss.E2eTests.MusicShould.Wait` | [#239](https://github.com/o/r/issues/239) |' "$s" \
    && ! has 'DatabaseFaultsShould' "$s" && has 'quarantine-nightly.yml' "$s"
}

t_an_unknown_command_is_a_usage_error() {
  bash "$SCRIPT" nope > "$WORK/out" 2>&1; [ $? = 2 ]
}

# ── Wiring ──────────────────────────────────────────────────────────────────────────────────────────────────────────
job() { awk -v j="  $2:" '$0 == j {f=1; next} f && /^  [A-Za-z0-9_-]+:[[:space:]]*$/ {exit} f' "$WORKFLOWS/$1"; }

t_the_changes_job_reads_the_quarantine_once() {
  local j; j="$(job ci.yml changes)"
  has 'issues: read' "$j" && has 'bash .github/scripts/quarantine.sh list' "$j" && has 'PR_BODY: ${{ github.event.pull_request.body }}' "$j" \
    && has "quarantine: \${{ steps.quarantine.outputs.tests }}" "$j" && has 'continue-on-error: true' "$j"
}

t_every_retrying_test_job_leaves_the_quarantined_tests_out() {
  local name
  for name in build-test chaos e2e; do
    has 'QUARANTINE: ${{ needs.changes.outputs.quarantine }}' "$(job ci.yml "$name")" || { echo "$name: no QUARANTINE"; return 1; }
  done
}

t_the_nightly_runs_the_quarantined_tests() {
  local f="$WORKFLOWS/quarantine-nightly.yml"
  [ -f "$f" ] && grep -qF 'schedule:' "$f" && grep -qF 'bash .github/scripts/quarantine.sh list' "$f" \
    && grep -qF 'bash .github/scripts/quarantine.sh projects' "$f" && grep -qF 'fromJSON(needs.plan.outputs.matrix)' "$f" \
    && grep -qF -- '--filter "$FILTER"' "$f" && grep -qF -- '--blame-hang-timeout 5m' "$f" && ! grep -qF 'test-retry.sh' "$f"
}

check "list names each quarantined test with its issue" t_list_names_each_quarantined_test_with_its_issue
check "list skips flaky issues not quarantined, and closed ones" t_list_skips_flaky_issues_not_quarantined_and_closed_ones
check "list brings back the tests the PR closes" t_list_brings_back_the_tests_the_pr_closes
check "list reads every closing keyword, not a mention or another number" t_list_reads_every_closing_keyword_but_not_a_mention
check "list warns about an issue without the test's full name" t_list_warns_about_an_issue_without_the_full_name
check "list names a quarantined test of the server project" t_list_names_a_quarantined_test_of_the_server_project
check "list refuses a name that is not a test name" t_list_ignores_a_name_that_is_not_a_test_name
check "GitHub refusing warns and quarantines nothing" t_github_refusing_warns_and_quarantines_nothing
check "no token warns and quarantines nothing" t_no_token_warns_and_quarantines_nothing
check "exclude leaves out every quarantined test of the project" t_exclude_leaves_out_every_test_of_the_project
check "an empty list excludes nothing" t_an_empty_list_excludes_nothing
check "projects is the nightly matrix" t_projects_is_the_nightly_matrix
check "projects of an empty list is an empty matrix" t_projects_of_an_empty_list_is_an_empty_matrix
check "summary lists each test and its issue" t_summary_lists_each_test_and_its_issue
check "an unknown command is a usage error" t_an_unknown_command_is_a_usage_error
check "ci.yml's changes job reads the quarantine once" t_the_changes_job_reads_the_quarantine_once
check "every retrying test job leaves the quarantined tests out" t_every_retrying_test_job_leaves_the_quarantined_tests_out
check "quarantine-nightly.yml runs the quarantined tests" t_the_nightly_runs_the_quarantined_tests

echo "quarantine.test.sh: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
