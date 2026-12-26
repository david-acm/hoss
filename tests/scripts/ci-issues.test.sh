#!/usr/bin/env bash
# Tests for .github/scripts/ci-issues.sh (#222): CI files what it finds as GitHub issues. `flaky` turns the records
# test-retry.sh leaves for each retried test into ONE open issue per test (label `flaky`) with a comment per retry, and
# a line, and the label `quarantined`, once it needed a retry twice in 7 days (CLAUDE.md, flaky tests; quarantine.sh).
# Only a retry that passed, in a job where no other retry failed, is a flake: the rest are named in the summary, not filed.
# `chaos` does the same for every failing seed of the Chaos nightly (label `chaos`). A refused GitHub call is a warning:
# the script never fails the job. Also the wiring in ci.yml and chaos-nightly.yml. A fake gh (python3) keeps issues,
# comments and labels in a temp dir; no GitHub.
# Run: bash tests/scripts/ci-issues.test.sh
# shellcheck disable=SC2016  # the expected texts hold literal backticks and ${{ }}
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SCRIPT="$ROOT/.github/scripts/ci-issues.sh"
WORKFLOWS="$ROOT/.github/workflows"
PASS=0; FAILED=0
WORK=""
NOW_ISO="2026-12-16T12:00:00Z"
NOW_EPOCH=$(date -u -d "$NOW_ISO" +%s)

setup() {
  WORK="$(mktemp -d)"; mkdir -p "$WORK/fakes" "$WORK/gh" "$WORK/records" "$WORK/shards"
  export FAKE_LOG="$WORK/calls.log" FAKE_GH="$WORK/gh" FAKE_GH_FAIL="" FAKE_NOW="$NOW_ISO" \
    GITHUB_STEP_SUMMARY="$WORK/summary"
  : > "$FAKE_LOG"; : > "$GITHUB_STEP_SUMMARY"
  # gh api [-X METHOD] <path> [--input file] [--paginate]: issues (with their labels and state), their comments
  # (created_at = FAKE_NOW) and the repo's labels, in JSON files under $FAKE_GH. FAKE_GH_FAIL (a regex on
  # "METHOD path") makes a call fail like an HTTP 500.
  cat > "$WORK/fakes/gh" <<'PY'
#!/usr/bin/env python3
import json, os, re, sys, urllib.parse
d = os.environ["FAKE_GH"]
def load(n, default):
    p = os.path.join(d, n + ".json")
    return json.load(open(p)) if os.path.exists(p) else default
def save(n, v): json.dump(v, open(os.path.join(d, n + ".json"), "w"))
args = sys.argv[1:]
assert args[0] == "api", args
method, path, body = "GET", None, None
i = 1
while i < len(args):
    a = args[i]
    if a in ("-X", "--method"): method = args[i + 1]; i += 2
    elif a == "--input": body = json.load(open(args[i + 1])); i += 2
    elif a.startswith("-"): i += 1
    else: path = a; i += 1
with open(os.environ["FAKE_LOG"], "a") as log:
    log.write(f"{method} {path}" + (f" {json.dumps(body)}" if body is not None else "") + "\n")
fail = os.environ.get("FAKE_GH_FAIL", "")
if fail and re.search(fail, f"{method} {path}"):
    print("gh: Server Error (HTTP 500)", file=sys.stderr); sys.exit(1)
def out(v): print(json.dumps(v)); sys.exit(0)
def notfound(): print("gh: Not Found (HTTP 404)", file=sys.stderr); sys.exit(1)
m = re.match(r"repos/([^/]+/[^/]+)/(.*)$", path); repo, rest = m.group(1), m.group(2)
issues, comments = load("issues", []), load("comments", {})
url = urllib.parse.urlparse(rest)
if url.path == "issues" and method == "GET":
    q = urllib.parse.parse_qs(url.query)
    label, state = q.get("labels", [""])[0], q.get("state", ["open"])[0]
    out([x for x in issues if (not label or label in x["labels"]) and x["state"] == state])
if rest == "issues" and method == "POST":
    n = 200 + len(issues)
    x = {"number": n, "title": body["title"], "body": body["body"], "labels": body.get("labels", []), "state": "open",
         "html_url": f"https://github.com/{repo}/issues/{n}"}
    issues.append(x); save("issues", issues); out(x)
if (m := re.match(r"issues/(\d+)/comments$", rest)):
    n = m.group(1)
    if method == "GET": out(comments.get(n, []))
    c = {"id": 1000 + sum(len(v) for v in comments.values()), "body": body["body"], "created_at": os.environ["FAKE_NOW"]}
    comments.setdefault(n, []).append(c); save("comments", comments); out(c)
if (m := re.match(r"issues/(\d+)/labels$", rest)) and method == "POST":
    x = next(i for i in issues if i["number"] == int(m.group(1)))
    x["labels"] += [l for l in body["labels"] if l not in x["labels"]]; save("issues", issues); out(x["labels"])
if (m := re.match(r"issues/(\d+)$", rest)) and method == "GET":
    x = next((i for i in issues if i["number"] == int(m.group(1))), None)
    if x is None: notfound()
    out({**x, "labels": [{"name": l} for l in x["labels"]]})
if (m := re.match(r"labels/(.+)$", rest)) and method == "GET":
    name = urllib.parse.unquote(m.group(1))
    if name in load("repo_labels", []): out({"name": name})
    notfound()
if rest == "labels" and method == "POST":
    rl = load("repo_labels", []); rl.append(body["name"]); save("repo_labels", rl); out(body)
print(f"fake gh: unexpected {method} {path}", file=sys.stderr); sys.exit(99)
PY
  chmod +x "$WORK/fakes/gh"
}

# record <test> <step> passed|failed [message]: one record, as test-retry.sh writes it, in the folder of the job JOB
# names (each job's artifact downloads into its own; none: the only job's, which downloads straight into records/).
record() {
  local f; mkdir -p "$WORK/records/${JOB:-}"; f=$(mktemp "$WORK/records/${JOB:-}/retry-XXXXXX.txt")
  printf 'test: %s\nstep: %s\nrerun: %s\nmessage:\n%s\n' "$1" "$2" "$3" "${4:-Expected true, but found false.}" > "$f"
}
# issue <number> <title> <label> [state]: an issue already on GitHub.
issue() {
  python3 - "$WORK/gh/issues.json" "$@" <<'PY'
import json, os, sys
p, n, title, label = sys.argv[1], int(sys.argv[2]), sys.argv[3], sys.argv[4]
state = sys.argv[5] if len(sys.argv) > 5 else "open"
xs = json.load(open(p)) if os.path.exists(p) else []
xs.append({"number": n, "title": title, "body": "", "labels": [label], "state": state, "html_url": f"https://github.com/o/r/issues/{n}"})
json.dump(xs, open(p, "w"))
PY
}
# retried_before <issue> <created_at> [text]: a retry comment already on that issue.
retried_before() {
  python3 - "$WORK/gh/comments.json" "$1" "$2" "${3:-Retried in an earlier run.}" <<'PY'
import json, os, sys
p, n, at, text = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4]
cs = json.load(open(p)) if os.path.exists(p) else {}
cs.setdefault(n, []).append({"id": 1, "body": "<!-- hoss-flaky-retry -->\n" + text, "created_at": at})
json.dump(cs, open(p, "w"))
PY
}
# seed <n> PASS|FAIL [invariant]: one chaos seed's outcome, as ExploreShould writes it.
seed() {
  mkdir -p "$WORK/shards/chaos-shard-1-7"
  if [ "$2" = PASS ]; then printf 'PASS 0123 v120\nschedule: seed %s\n' "$1"
  else printf 'FAIL seed %s after 15.0s, 0 checks\ninvariant: %s\nschedule: seed %s\n' "$1" "${3:-XunitException: boom}" "$1"
  fi > "$WORK/shards/chaos-shard-1-7/seed-$1.txt"
}

# run <mode> <dir> [env...]: the script on a pull request (#12, branch feat/x) unless env says otherwise.
run() {
  local mode="$1" dir="$2"; shift 2
  env PATH="$WORK/fakes:$PATH" GH_TOKEN=x REPO=o/r RUN_URL=https://github.com/o/r/actions/runs/77 PR_NUMBER=12 \
    BRANCH=feat/x NOW="$NOW_EPOCH" "$@" bash "$SCRIPT" "$mode" "$dir" > "$WORK/out" 2>&1
  echo $? > "$WORK/exit"
}
exit_is() { [ "$(cat "$WORK/exit")" = "$1" ]; }
says() { grep -qF -- "$1" "$WORK/out"; }
issues_json() { cat "$WORK/gh/issues.json" 2>/dev/null || echo '[]'; }
comments_json() { cat "$WORK/gh/comments.json" 2>/dev/null || echo '{}'; }
issue_count() { issues_json | jq 'length'; }
comment_count() { comments_json | jq --arg n "$1" '.[$n] // [] | length'; }
last_comment() { comments_json | jq -r --arg n "$1" '.[$n][-1].body'; }
issue_body() { issues_json | jq -r --arg n "$1" '.[] | select(.number == ($n | tonumber)) | .body'; }
has() { grep -qF -- "$1" <<<"$2"; }

check() {
  local name="$1"; shift
  setup
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"
    sed 's/^/    | /' "$WORK/out" "$FAKE_LOG" 2>/dev/null; fi
  rm -rf "$WORK"
}

# ── Flaky tests ─────────────────────────────────────────────────────────────────────────────────────────────────────
t_a_new_flaky_test_opens_one_issue() {
  record Hoss.E2eTests.IdleReminderShould.RemindAtFifteenThirtyAndSixtySecondsThenStop e2e passed 'Timeout 5000ms exceeded.'
  run flaky "$WORK/records"
  exit_is 0 && [ "$(issue_count)" = 1 ] \
    && [ "$(issues_json | jq -r '.[0].title')" = "Flaky: IdleReminderShould.RemindAtFifteenThirtyAndSixtySecondsThenStop" ] \
    && [ "$(issues_json | jq -r '.[0].labels | join(",")')" = flaky ] \
    && has 'Hoss.E2eTests.IdleReminderShould.RemindAtFifteenThirtyAndSixtySecondsThenStop' "$(issue_body 200)" \
    && has 'Filed by CI' "$(issue_body 200)"
}

t_the_retry_is_a_comment_with_run_pr_date_and_message() {
  record Ns.A.First e2e passed 'Timeout 5000ms exceeded.'
  run flaky "$WORK/records"
  local c; c="$(last_comment 200)"
  [ "$(comment_count 200)" = 1 ] && has 'https://github.com/o/r/actions/runs/77' "$c" && has 'PR #12' "$c" \
    && has 'feat/x' "$c" && has '2026-12-16' "$c" && has 'Timeout 5000ms exceeded.' "$c" && has 'step `e2e`' "$c" \
    && has 'the rerun passed' "$c" && has 'Filed by CI' "$c" && ! has 'Quarantined' "$c"
}

t_the_flaky_label_is_created_when_missing() {
  record Ns.A.First e2e passed
  run flaky "$WORK/records"
  grep -q '^POST repos/o/r/labels .*"name": "flaky"' "$FAKE_LOG"
}

t_an_existing_label_is_not_created_again() {
  echo '["flaky"]' > "$WORK/gh/repo_labels.json"
  record Ns.A.First e2e passed
  run flaky "$WORK/records"
  ! grep -q '^POST repos/o/r/labels' "$FAKE_LOG"
}

t_an_open_issue_is_reused() {
  issue 31 "Flaky: A.First" flaky
  record Ns.A.First e2e passed
  run flaky "$WORK/records"
  exit_is 0 && [ "$(issue_count)" = 1 ] && [ "$(comment_count 31)" = 1 ] && ! grep -q '^POST repos/o/r/issues ' "$FAKE_LOG"
}

t_a_closed_issue_is_not_reused() {
  # A closed issue was fixed: a new flake of the same test is a new finding.
  issue 31 "Flaky: A.First" flaky closed
  record Ns.A.First e2e passed
  run flaky "$WORK/records"
  [ "$(issue_count)" = 2 ] && [ "$(comment_count 31)" = 0 ]
}

labels_of() { issues_json | jq -r --arg n "$1" '.[] | select(.number == ($n | tonumber)) | .labels | join(",")'; }

t_two_retries_in_one_run_share_one_issue_and_quarantine_it() {
  record Ns.A.First e2e passed; record Ns.A.First chaos passed
  run flaky "$WORK/records"
  [ "$(issue_count)" = 1 ] && [ "$(comment_count 200)" = 2 ] && has 'Quarantined' "$(last_comment 200)" \
    && [ "$(labels_of 200)" = "flaky,quarantined" ]
}

t_a_second_retry_within_7_days_quarantines_the_test() {
  issue 31 "Flaky: A.First" flaky; retried_before 31 "2026-12-13T08:00:00Z"
  record Ns.A.First unit passed
  run flaky "$WORK/records"
  local c; c="$(last_comment 31)"
  has 'Retried 2 times in the last 7 days' "$c" && has '**Quarantined.**' "$c" && has 'quarantine-nightly.yml' "$c" \
    && has 'Closes #31' "$c" && [ "$(labels_of 31)" = "flaky,quarantined" ] \
    && grep -qF 'POST repos/o/r/issues/31/labels {"labels": ["quarantined"]}' "$FAKE_LOG"
}

t_the_quarantine_is_never_silent() {
  issue 31 "Flaky: A.First" flaky; retried_before 31 "2026-12-13T08:00:00Z"
  record Ns.A.First unit passed
  run flaky "$WORK/records"
  says '::warning title=Test quarantined::Ns.A.First' && grep -qF '| `Ns.A.First` | https://github.com/o/r/issues/31 (quarantined) |' "$GITHUB_STEP_SUMMARY"
}

t_the_quarantined_label_is_created_when_missing() {
  issue 31 "Flaky: A.First" flaky; retried_before 31 "2026-12-13T08:00:00Z"
  record Ns.A.First unit passed
  run flaky "$WORK/records"
  grep -qF 'POST repos/o/r/labels {"name": "quarantined"' "$FAKE_LOG"
}

t_a_quarantined_test_is_not_labelled_again() {
  issue 31 "Flaky: A.First" flaky; retried_before 31 "2026-12-13T08:00:00Z"
  python3 - "$WORK/gh/issues.json" <<'PY'
import json, sys
xs = json.load(open(sys.argv[1])); xs[0]["labels"].append("quarantined"); json.dump(xs, open(sys.argv[1], "w"))
PY
  record Ns.A.First e2e passed
  run flaky "$WORK/records"
  ! grep -qF 'issues/31/labels' "$FAKE_LOG" && has 'already quarantined' "$(last_comment 31)"
}

t_a_refused_label_warns_and_still_comments() {
  issue 31 "Flaky: A.First" flaky; retried_before 31 "2026-12-13T08:00:00Z"
  record Ns.A.First unit passed
  run flaky "$WORK/records" FAKE_GH_FAIL='POST .*/issues/31/labels'
  exit_is 0 && says 'could not quarantine' && has 'could not be labelled' "$(last_comment 31)"
}

t_a_retry_older_than_7_days_does_not_count() {
  issue 31 "Flaky: A.First" flaky; retried_before 31 "2026-12-08T08:00:00Z"
  record Ns.A.First unit passed
  run flaky "$WORK/records"
  ! has 'Quarantined' "$(last_comment 31)" && [ "$(labels_of 31)" = flaky ]
}

t_a_test_that_failed_its_rerun_is_not_filed() {
  # It fails every time: the change under test broke it, and its job is red already.
  record Ns.A.First web failed
  run flaky "$WORK/records"
  exit_is 0 && [ ! -s "$FAKE_LOG" ] && [ "$(issue_count)" = 0 ]
}

t_a_failed_rerun_does_not_reach_an_open_issue() {
  issue 31 "Flaky: A.First" flaky; retried_before 31 "2026-12-13T08:00:00Z"
  record Ns.A.First web failed
  run flaky "$WORK/records"
  exit_is 0 && [ "$(comment_count 31)" = 1 ] && [ "$(labels_of 31)" = flaky ]
}

t_a_pass_beside_a_failed_rerun_in_its_job_is_not_filed() {
  # One cause broke both (a rate limit the whole job ran into): the one that passed alone is no flake.
  JOB=flaky-records-e2e-3-77 record Ns.A.First e2e passed; JOB=flaky-records-e2e-3-77 record Ns.B.Second e2e failed
  run flaky "$WORK/records"
  exit_is 0 && [ ! -s "$FAKE_LOG" ] && [ "$(issue_count)" = 0 ]
}

t_a_failed_rerun_in_another_job_leaves_a_flake_filed() {
  JOB=flaky-records-e2e-3-77 record Ns.A.First e2e passed; JOB=flaky-records-build-test-77 record Ns.B.Second ui failed
  run flaky "$WORK/records"
  exit_is 0 && [ "$(issue_count)" = 1 ] && [ "$(issues_json | jq -r '.[0].title')" = "Flaky: A.First" ]
}

t_the_summary_names_what_was_not_filed() {
  record Ns.A.First e2e passed; record Ns.B.Second e2e failed
  run flaky "$WORK/records"
  grep -qF '| `Ns.A.First` | not filed: another retry in its job failed |' "$GITHUB_STEP_SUMMARY" \
    && grep -qF '| `Ns.B.Second` | not filed: the rerun failed too |' "$GITHUB_STEP_SUMMARY"
}

t_an_earlier_failed_rerun_does_not_count_towards_the_quarantine() {
  # Comments from before this rule stay on open issues.
  issue 31 "Flaky: A.First" flaky
  retried_before 31 "2026-12-13T08:00:00Z" 'Retried in [run](u) (step `web`) on PR #9 (`feat/y`), 2026-12-13 08:00 UTC: the rerun failed too.'
  record Ns.A.First web passed
  run flaky "$WORK/records"
  [ "$(comment_count 31)" = 2 ] && [ "$(labels_of 31)" = flaky ] && ! has 'Quarantined' "$(last_comment 31)"
}

t_a_push_to_main_names_the_branch() {
  record Ns.A.First unit passed
  run flaky "$WORK/records" PR_NUMBER= BRANCH=main
  local c; c="$(last_comment 200)"
  has '`main`' "$c" && ! has 'PR #' "$c"
}

t_a_fence_in_the_message_does_not_break_the_comment() {
  record Ns.A.First unit passed $'look:\n```\ncode\n```'
  run flaky "$WORK/records"
  [ "$(grep -c '^```' <<<"$(last_comment 200)")" = 2 ]
}

t_the_summary_links_the_issue() {
  record Ns.A.First unit passed
  run flaky "$WORK/records"
  grep -qF '| `Ns.A.First` | https://github.com/o/r/issues/200 |' "$GITHUB_STEP_SUMMARY"
}

t_github_refusing_warns_and_never_fails() {
  record Ns.A.First unit passed
  run flaky "$WORK/records" FAKE_GH_FAIL='.'
  exit_is 0 && says '::warning title=CI issues::' && [ "$(issue_count)" = 0 ]
}

t_a_refused_comment_warns_and_goes_on() {
  record Ns.A.First unit passed; record Ns.B.Second unit passed
  run flaky "$WORK/records" FAKE_GH_FAIL='POST repos/o/r/issues/200/comments'
  exit_is 0 && says '::warning title=CI issues::' && [ "$(comment_count 201)" = 1 ]
}

t_no_records_calls_nothing() {
  run flaky "$WORK/records"
  exit_is 0 && [ ! -s "$FAKE_LOG" ]
}

t_a_missing_records_dir_calls_nothing() {
  run flaky "$WORK/nothing-here"
  exit_is 0 && [ ! -s "$FAKE_LOG" ]
}

t_no_token_warns_and_files_nothing() {
  record Ns.A.First unit passed
  run flaky "$WORK/records" GH_TOKEN=
  exit_is 0 && says '::warning title=CI issues::' && [ ! -s "$FAKE_LOG" ]
}

t_an_unknown_mode_is_a_usage_error() {
  run bogus "$WORK/records"
  exit_is 2
}

# ── Chaos nightly seeds ─────────────────────────────────────────────────────────────────────────────────────────────
t_a_failing_seed_opens_an_issue_with_its_invariant_and_repro() {
  seed 10001 PASS; seed 10002 FAIL 'InvalidOperationException: No stuck table'
  run chaos "$WORK/shards" PR_NUMBER= BRANCH=main
  local b; b="$(issue_body 200)"
  exit_is 0 && [ "$(issue_count)" = 1 ] && [ "$(issues_json | jq -r '.[0].title')" = "Chaos: seed 10002 broke an invariant" ] \
    && [ "$(issues_json | jq -r '.[0].labels | join(",")')" = chaos ] \
    && has 'InvalidOperationException: No stuck table' "$b" \
    && has 'CHAOS_SEED=10002 dotnet test tests/Hoss.WebTests --filter Category=ChaosExplore' "$b" && has 'Filed by CI' "$b" \
    && has 'https://github.com/o/r/actions/runs/77' "$(last_comment 200)"
}

t_a_seed_failing_again_comments_on_its_issue() {
  issue 40 "Chaos: seed 10002 broke an invariant" chaos
  seed 10002 FAIL
  run chaos "$WORK/shards" PR_NUMBER= BRANCH=main
  [ "$(issue_count)" = 1 ] && [ "$(comment_count 40)" = 1 ] && has 'XunitException: boom' "$(last_comment 40)"
}

t_every_failing_seed_gets_its_own_issue() {
  seed 10001 FAIL; seed 10002 FAIL; seed 10003 PASS
  run chaos "$WORK/shards" PR_NUMBER= BRANCH=main
  [ "$(issue_count)" = 2 ] && grep -qF '| 10001 | https://github.com/o/r/issues/' "$GITHUB_STEP_SUMMARY"
}

t_passing_seeds_file_nothing() {
  seed 10001 PASS
  run chaos "$WORK/shards" PR_NUMBER= BRANCH=main
  exit_is 0 && [ ! -s "$FAKE_LOG" ]
}

# ── Wiring ──────────────────────────────────────────────────────────────────────────────────────────────────────────
# job <workflow> <job>: that job's lines.
job() { awk -v j="  $2:" '$0 == j {f=1; next} f && /^  [A-Za-z0-9_-]+:[[:space:]]*$/ {exit} f' "$WORKFLOWS/$1"; }

t_ci_files_flaky_issues_from_a_job_of_its_own() {
  local j; j="$(job ci.yml flaky-issues)"
  has 'needs: [changes, build-test, chaos, e2e]' "$j" && has 'issues: write' "$j" \
    && has "github.event.pull_request.head.repo.full_name == github.repository" "$j" && has "github.event_name == 'push'" "$j" \
    && has 'always()' "$j" && has 'bash .github/scripts/ci-issues.sh flaky' "$j" && has 'GH_TOKEN: ${{ github.token }}' "$j"
}

t_only_the_filing_job_may_write_issues() {
  # The workflow's default stays read-only; the test jobs run the PR's code and get no issues: write.
  [ "$(grep -cE '^[[:space:]]+issues: write' "$WORKFLOWS/ci.yml")" = 1 ] \
    && ! awk '/^jobs:/{exit} {print}' "$WORKFLOWS/ci.yml" | grep -q 'issues:'
}

t_every_retrying_test_job_uploads_its_records() {
  local name j
  for name in build-test chaos e2e; do
    j="$(job ci.yml "$name")"
    has 'FLAKY_RECORDS: ${{ github.workspace }}/flaky-records' "$j" || { echo "$name: no FLAKY_RECORDS"; return 1; }
    has 'name: flaky-records-' "$j" || { echo "$name: does not upload its records"; return 1; }
  done
}

t_each_jobs_records_stay_in_their_own_folder() {
  # ci-issues.sh tells the jobs apart by folder: merging the artifacts would make one job's break hide another's flake.
  local j; j="$(job ci.yml flaky-issues)"
  has 'pattern: flaky-records-*' "$j" && ! has 'merge-multiple: true' "$j"
}

t_ci_result_waits_for_the_filing_job() {
  has 'flaky-issues' "$(job ci.yml result)"
}

t_the_chaos_nightly_files_its_failing_seeds() {
  local j; j="$(job chaos-nightly.yml summary)"
  has 'issues: write' "$j" && has 'bash .github/scripts/ci-issues.sh chaos shards' "$j" \
    && has "github.event_name == 'schedule' || github.ref == 'refs/heads/main'" "$j" && has 'continue-on-error: true' "$j" \
    && [ "$(grep -cE '^[[:space:]]+issues: write' "$WORKFLOWS/chaos-nightly.yml")" = 1 ]
}

check "a new flaky test opens one issue labelled flaky" t_a_new_flaky_test_opens_one_issue
check "each retry is a comment: run, PR, branch, date, step, verdict, message" t_the_retry_is_a_comment_with_run_pr_date_and_message
check "the flaky label is created when missing" t_the_flaky_label_is_created_when_missing
check "an existing label is not created again" t_an_existing_label_is_not_created_again
check "an open issue for the test is reused, never a duplicate" t_an_open_issue_is_reused
check "a closed issue is not reused" t_a_closed_issue_is_not_reused
check "two retries in one run share one issue, and the second quarantines it" t_two_retries_in_one_run_share_one_issue_and_quarantine_it
check "a second retry within 7 days quarantines the test (label, comment)" t_a_second_retry_within_7_days_quarantines_the_test
check "a quarantine is a warning and a summary row, never silent" t_the_quarantine_is_never_silent
check "the quarantined label is created when missing" t_the_quarantined_label_is_created_when_missing
check "a test already quarantined is not labelled again" t_a_quarantined_test_is_not_labelled_again
check "a refused label warns, and the comment says so" t_a_refused_label_warns_and_still_comments
check "a retry older than 7 days does not count" t_a_retry_older_than_7_days_does_not_count
check "a test that failed its rerun too is not filed" t_a_test_that_failed_its_rerun_is_not_filed
check "a failed rerun adds nothing to the test's open issue" t_a_failed_rerun_does_not_reach_an_open_issue
check "a pass beside a failed rerun in its job is not filed" t_a_pass_beside_a_failed_rerun_in_its_job_is_not_filed
check "a failed rerun in another job leaves a flake filed" t_a_failed_rerun_in_another_job_leaves_a_flake_filed
check "the job summary names what was not filed, and why" t_the_summary_names_what_was_not_filed
check "an earlier failed rerun does not count towards the quarantine" t_an_earlier_failed_rerun_does_not_count_towards_the_quarantine
check "a push to main names the branch, no PR" t_a_push_to_main_names_the_branch
check "a code fence in the message does not break the comment" t_a_fence_in_the_message_does_not_break_the_comment
check "the job summary links the issue" t_the_summary_links_the_issue
check "GitHub refusing warns and never fails" t_github_refusing_warns_and_never_fails
check "a refused comment warns and the next record is still filed" t_a_refused_comment_warns_and_goes_on
check "no records: no GitHub call" t_no_records_calls_nothing
check "a missing records folder: no GitHub call" t_a_missing_records_dir_calls_nothing
check "no token: a warning, nothing filed" t_no_token_warns_and_files_nothing
check "an unknown mode is a usage error" t_an_unknown_mode_is_a_usage_error
check "a failing chaos seed opens an issue with its invariant and repro" t_a_failing_seed_opens_an_issue_with_its_invariant_and_repro
check "a seed failing again comments on its issue" t_a_seed_failing_again_comments_on_its_issue
check "every failing seed gets its own issue, linked in the summary" t_every_failing_seed_gets_its_own_issue
check "passing seeds file nothing" t_passing_seeds_file_nothing
check "ci.yml files flaky issues from a job of its own, never for a fork" t_ci_files_flaky_issues_from_a_job_of_its_own
check "only the filing job may write issues" t_only_the_filing_job_may_write_issues
check "every retrying test job uploads its records" t_every_retrying_test_job_uploads_its_records
check "each job's records stay in their own folder" t_each_jobs_records_stay_in_their_own_folder
check "CI result waits for the filing job" t_ci_result_waits_for_the_filing_job
check "the chaos nightly files its failing seeds, from main only" t_the_chaos_nightly_files_its_failing_seeds

echo "ci-issues.test.sh: $PASS passed, $FAILED failed"
[ "$FAILED" -eq 0 ]
