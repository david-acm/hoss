#!/usr/bin/env bash
# What runs for which change (docs/ci-scope.md): .github/scripts/ci-scope.sh (ci.yml's `changes` job) on a fixture file
# list per kind of change, its --git mode in a throwaway repository, ci.yml's wiring, and the path filters of the
# workflows that start on their own (deploy.yml, ios-release.yml, ios-shell.yml, security.yml, iac-scan.yml) on the same fixtures.
# No GitHub, no .NET: git, bash and python3.
# Run: bash tests/scripts/ci-scope.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SCRIPT="$ROOT/.github/scripts/ci-scope.sh"
WORKFLOWS="$ROOT/.github/workflows"
PASS=0; FAILED=0
WORK=""

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; [ -z "$WORK" ] || sed 's/^/    | /' "$WORK/log" 2>/dev/null; fi
  [ -z "$WORK" ] || rm -rf "$WORK"; WORK=""
}

# ── The table: kind of change -> files ──────────────────────────────────────────────────────────────────────────────
declare -A FILES=(
  [docs]="docs/deploy.md docs/decisions/0009-app-api-compatibility.md docs/screenshots/01-landing.png"
  [claude-md]="CLAUDE.md"
  [assets-readme]="assets/logo/README.md"
  [server]="src/Hoss/Features/PlayCard/PlayCardDecider.cs src/Hoss.Web/Program.cs"
  [shared]="src/Hoss.Shared/Domain/Card.cs"
  [ui]="src/Hoss.Ui/Pages/Game.razor"
  [shell]="src/Hoss.Shell/MauiProgram.cs"
  [icons]="src/Hoss.Web/wwwroot/icons/icon-ios.svg"
  [infra-bicep]="infra/main.bicep infra/env/prod.bicepparam infra/sql/grant-app-identity.sql"
  [infra-scripts]="infra/scripts/smoke-api.sh"
  [ci-workflow]=".github/workflows/ci.yml"
  [deploy-script]=".github/scripts/deploy-plan.sh"
  [ios-pipeline]=".github/workflows/ios-build.yml .github/scripts/ios-version.sh"
  [compile-needed-script]=".github/scripts/ios-compile-needed.sh"
  [ios-actions]=".github/actions/ios-signed-ipa/action.yml"
  [tests]="tests/Hoss.Tests/Domain/TrumpsShould.cs tests/Hoss.WebTests/Slices/PlayCardShould.cs"
  [nuget-bump]="Directory.Packages.props"
  [actions-bump]=".github/workflows/ci.yml .github/workflows/ios-build.yml .github/workflows/deploy-azure.yml"
  [dockerfile]="Dockerfile"
  [contracts]="contracts/app-live"
  [store-listing]="store/en-US/description.txt"
  [load-runner]="tools/Hoss.Load/LoadRun.cs tools/Hoss.Load/Hoss.Load.csproj"
  [release-note]="release-notes/2026-12-14-swap-asks-trump.md"
  [release-script]=".github/scripts/release-links.sh"
  [mac-runner-retry]=".github/workflows/mac-runner-retry.yml .github/scripts/mac-runner.sh"
)

# ci.yml's jobs each kind needs (the rest are skipped as not needed).
declare -A CI=(
  [docs]="" [claude-md]="" [assets-readme]="" [infra-bicep]=""
  [server]=all [shared]=all [ui]=all [shell]=all [icons]=all
  [ci-workflow]=all [deploy-script]=all [ios-pipeline]=all [compile-needed-script]=all
  [ios-actions]=all
  [nuget-bump]=all [actions-bump]=all
  [infra-scripts]="build-test smoke-scripts sql-image"
  [tests]="build-test chaos coverage e2e smoke-scripts sql-image"
  [dockerfile]="image"
  [contracts]="build-test sql-image"
  [store-listing]="build-test sql-image"
  [load-runner]="build-test sql-image"
  [release-note]="release-notes build-test sql-image"
  [release-script]=all
  [mac-runner-retry]=all
)
ALL_JOBS="build-test chaos coverage e2e smoke-scripts image sql-image release-notes"
# The jobs that start SQL Server: each needs `sql-image` (the cached image), which runs whenever one of them does.
SQL_JOBS="build-test chaos e2e smoke-scripts"

# The kinds that start each workflow (on the event named), every other kind must not.
declare -A STARTS=(
  [deploy.yml:push]="server shared ui icons infra-bicep infra-scripts deploy-script nuget-bump actions-bump dockerfile"
  [ios-release.yml:push]="shared ui shell icons ios-pipeline ios-actions actions-bump"
  # Every PR: its "iOS shell result" check must always appear (main's ruleset can require it); the first job decides
  # what spends macOS minutes (ios-compile-needed.sh, tested in ios-release.test.sh).
  [ios-shell.yml:pull_request]="${!FILES[*]}"
  [security.yml:pull_request]="server shared ui shell icons infra-bicep infra-scripts ci-workflow deploy-script ios-pipeline
                               ios-actions compile-needed-script tests nuget-bump actions-bump dockerfile contracts store-listing
                               release-script mac-runner-retry load-runner"
  # The Bicep security scan starts on a PR only when the scan's own files change (none of these kinds); per release it is
  # called by deploy.yml.
  [iac-scan.yml:pull_request]=""
  [ci.yml:pull_request]="${!FILES[*]}"
  [ci.yml:push]="${!FILES[*]}"
)

scope_of() { # scope_of <kind>: the jobs ci-scope.sh says are needed, sorted, one line
  tr ' ' '\n' <<<"${FILES[$1]}" | GITHUB_OUTPUT="" GITHUB_STEP_SUMMARY="" bash "$SCRIPT" | awk -F= '$2 == "true" { print $1 }' | sort | xargs
}
expected_jobs() { local want="${CI[$1]}"; [ "$want" = all ] && want="$ALL_JOBS"; tr ' ' '\n' <<<"$want" | sed '/^$/d' | sort | xargs; }

for kind in $(printf '%s\n' "${!FILES[@]}" | sort); do
  t() { local got want; got="$(scope_of "$1")"; want="$(expected_jobs "$1")"
        [ "$got" = "$want" ] || { echo "ci.yml jobs for $1: got [$got], want [$want]"; return 1; }; }
  check "ci-scope: $kind runs [$(expected_jobs "$kind")]" t "$kind"
done

t_every_kind_is_in_the_table() { local kind; for kind in "${!FILES[@]}"; do [ -n "${CI[$kind]+x}" ] || { echo "no CI row: $kind"; return 1; }; done; }
check "every kind of change has a CI row" t_every_kind_is_in_the_table

t_unknown_path_runs_everything() { [ "$(printf 'something/new.txt\n' | bash "$SCRIPT" | grep -c '=true')" = 8 ]; }
check "an unknown path runs every job" t_unknown_path_runs_everything

t_no_list_runs_everything() { [ "$(printf '\n' | bash "$SCRIPT" | grep -c '=true')" = 8 ]; }
check "no file list runs every job" t_no_list_runs_everything

t_docs_plus_code_runs_everything() { [ "$(printf 'docs/deploy.md\nsrc/Hoss/CritterStack.cs\n' | bash "$SCRIPT" | grep -c '=true')" = 8 ]; }
check "docs plus code runs every job" t_docs_plus_code_runs_everything

t_coverage_needs_both_reports() {
  # coverage merges Build & test's, the chaos shards' and the E2E shards' (JS) reports: never on without all three.
  [ "$(printf 'contracts/app-live\n' | bash "$SCRIPT" | grep '^coverage=')" = coverage=false ]
}
check "coverage runs only with build-test, chaos and e2e" t_coverage_needs_both_reports

t_sql_image_runs_with_any_sql_job() {
  # The cached SQL Server image: on whenever a job that starts SQL Server is, off when none is (a Dockerfile change
  # runs only Container image, which builds its own image).
  [ "$(printf 'Dockerfile\n' | bash "$SCRIPT" | grep '^sql-image=')" = sql-image=false ] &&
    [ "$(printf 'docs/a.md\n' | bash "$SCRIPT" | grep '^sql-image=')" = sql-image=false ] &&
    [ "$(printf 'contracts/app-live\n' | bash "$SCRIPT" | grep '^sql-image=')" = sql-image=true ] &&
    [ "$(printf 'infra/scripts/smoke-api.sh\n' | bash "$SCRIPT" | grep '^sql-image=')" = sql-image=true ]
}
check "sql-image runs exactly when a SQL Server job does" t_sql_image_runs_with_any_sql_job

t_writes_outputs_and_summary() {
  WORK="$(mktemp -d)"
  printf 'docs/deploy.md\n' | GITHUB_OUTPUT="$WORK/out" GITHUB_STEP_SUMMARY="$WORK/sum" bash "$SCRIPT" > "$WORK/log" 2>&1
  grep -qx 'build-test=false' "$WORK/out" && grep -qx 'image=false' "$WORK/out" && grep -q '| e2e | skipped: not needed |' "$WORK/sum"
}
check "writes \$GITHUB_OUTPUT and a summary table" t_writes_outputs_and_summary

# ── --git: the file list from the checkout ──────────────────────────────────────────────────────────────────────────
repo() {
  WORK="$(mktemp -d)"; : > "$WORK/log"; git init -q -b main "$WORK/repo"; cd "$WORK/repo" || return 1
  git config user.email t@example.com; git config user.name t
  mkdir -p docs src && echo a > docs/a.md && echo a > src/a.cs && git add -A && git commit -qm base
}
commit() { mkdir -p "$(dirname "$1")"; echo "$RANDOM" >> "$1"; git add -A; git commit -qm "$1"; }
scope_git() { "$@" bash "$SCRIPT" --git 2>>"$WORK/err" | tee -a "$WORK/out" | awk -F= '$2 == "true" { print $1 }' | xargs; }

t_git_pull_request_diffs_the_merge_commit_with_its_base() {
  repo || return 1
  git checkout -q -b pr; commit docs/b.md; git checkout -q main; commit src/main-moved.cs
  git merge -q --no-ff --no-edit pr   # the checkout of a pull_request event: the merge commit, base first
  local got; got="$(scope_git env EVENT=pull_request)"; cd "$ROOT" || return 1
  [ -z "$got" ]   # only the PR's docs: main's own src change since the branch point is not the PR's
}
check "--git on a PR diffs the merge commit with its base" t_git_pull_request_diffs_the_merge_commit_with_its_base

t_git_push_diffs_before_and_head() {
  repo || return 1; local before; before="$(git rev-parse HEAD)"; commit infra/scripts/owner-setup.sh
  local got; got="$(scope_git env EVENT=push BEFORE="$before")"; cd "$ROOT" || return 1
  [ "$got" = "build-test smoke-scripts sql-image" ]
}
check "--git on a push diffs BEFORE..HEAD" t_git_push_diffs_before_and_head

t_git_push_without_before_runs_everything() {
  repo || return 1; commit docs/c.md
  local got; got="$(scope_git env EVENT=push BEFORE=0000000000000000000000000000000000000000)"; cd "$ROOT" || return 1
  [ "$got" = "$ALL_JOBS" ]
}
check "--git on a new branch (BEFORE all zeros) runs every job" t_git_push_without_before_runs_everything

t_git_push_with_unknown_before_runs_everything() {
  repo || return 1; commit docs/c.md
  local got; got="$(scope_git env EVENT=push BEFORE=1111111111111111111111111111111111111111)"; cd "$ROOT" || return 1
  [ "$got" = "$ALL_JOBS" ]
}
check "--git with a BEFORE it cannot fetch runs every job" t_git_push_with_unknown_before_runs_everything

# ── ci.yml's wiring ─────────────────────────────────────────────────────────────────────────────────────────────────
# Every job but `changes`, "CI result" and "Flaky test issues" needs `changes` and runs only when its own output says so; the outputs are
# exactly ci-scope.sh's jobs. The jobs that start SQL Server also need `sql-image`.
t_ci_jobs_are_gated_by_changes() {
  WORK="$(mktemp -d)"
  python3 - "$WORKFLOWS/ci.yml" "$ALL_JOBS" "$SQL_JOBS" > "$WORK/log" 2>&1 <<'PY'
import re, sys
text = open(sys.argv[1]).read().split('\n')
want = sorted(sys.argv[2].split())
sql_jobs = sys.argv[3].split()
jobs, current = {}, None
in_jobs = False
for line in text:
    if re.match(r'^jobs:', line): in_jobs = True; continue
    if in_jobs and re.match(r'^\S', line): in_jobs = False
    if not in_jobs: continue
    m = re.match(r'^  ([A-Za-z0-9_-]+):\s*$', line)
    if m: current = m.group(1); jobs[current] = []; continue
    if current: jobs[current].append(line)
ok = True
def fail(msg):
    global ok; ok = False; print(msg)
if 'changes' not in jobs: fail('ci.yml has no `changes` job'); sys.exit(1)
body = '\n'.join(jobs['changes'])
outputs = sorted(re.findall(r'^      ([A-Za-z0-9_-]+): \$\{\{ steps\.scope\.outputs\[\'([A-Za-z0-9_-]+)\'\] \}\}', body, re.M))
names = sorted(o for o, src in outputs if o == src)
if names != want: fail(f'changes outputs {names}, want {want}')
if 'ci-scope.sh --git' not in body: fail('changes does not run ci-scope.sh --git')
for job, lines in jobs.items():
    b = '\n'.join(lines)
    # The flaky-test issues job files what the test jobs left (#222): it runs after them, whenever one of them ran.
    if job == 'changes' or 'name: CI result' in b or 'name: Flaky test issues' in b: continue
    needs = re.search(r'^    needs: \[([^\]]*)\]', b, re.M)
    needed = [n.strip() for n in needs.group(1).split(',')] if needs else []
    if 'changes' not in needed: fail(f'{job} does not need changes')
    if job in sql_jobs and 'sql-image' not in needed: fail(f'{job} starts SQL Server but does not need sql-image')
    cond = f"if: ${{{{ needs.changes.outputs['{job}'] == 'true' }}}}"
    if cond not in b: fail(f'{job} lacks `{cond}`')
    if job not in want: fail(f'{job} is not a job ci-scope.sh decides')
sys.exit(0 if ok else 1)
PY
}
check "ci.yml: every job needs \`changes\` and runs on its output" t_ci_jobs_are_gated_by_changes

# ── The workflows' own path filters ─────────────────────────────────────────────────────────────────────────────────
# starts <workflow> <event> <files...>: exit 0 when GitHub would start the workflow for that event and those files.
# GitHub's rules: no `on.<event>` never starts; no filter always does; `paths` starts when some file's last matching
# pattern is not a `!` one; `paths-ignore` starts unless every file's last matching pattern ignores it.
starts() {
  python3 - "$WORKFLOWS/$1" "$2" "${@:3}" <<'PY'
import re, sys
path, event, files = sys.argv[1], sys.argv[2], sys.argv[3:]
lines = open(path).read().split('\n')
def block(lines, indent, key):
    out, inside = [], False
    for line in lines:
        if re.match(rf'^{" " * indent}{re.escape(key)}:', line): inside = True; continue
        if inside and line.strip() and not line.startswith(' ' * (indent + 1)) and not line.lstrip().startswith('#'): break
        if inside: out.append(line)
    return out, inside
on, found = block(lines, 0, 'on')
if not found: sys.exit(2)
ev, found = block(on, 2, event)
if not found: sys.exit(1)
def patterns(key):
    items, f = block(ev, 4, key)
    return [re.sub(r'\s+#.*$', '', l.strip()[2:]).strip().strip('\'"') for l in items if l.strip().startswith('- ')] if f else None
def rx(glob):
    out, i = '', 0
    while i < len(glob):
        if glob.startswith('**/', i): out += '(?:.*/)?'; i += 3
        elif glob.startswith('**', i): out += '.*'; i += 2
        elif glob[i] == '*': out += '[^/]*'; i += 1
        elif glob[i] == '?': out += '[^/]'; i += 1
        else: out += re.escape(glob[i]); i += 1
    return re.compile(out + r'\Z')
def last_match(pats, f):
    hit = None
    for p in pats:
        neg = p.startswith('!')
        if rx(p[1:] if neg else p).match(f): hit = not neg
    return hit
paths, ignore = patterns('paths'), patterns('paths-ignore')
if paths is not None: sys.exit(0 if any(last_match(paths, f) for f in files) else 1)
if ignore is not None: sys.exit(0 if any(not last_match(ignore, f) for f in files) else 1)
sys.exit(0)
PY
}

for key in $(printf '%s\n' "${!STARTS[@]}" | sort); do
  wf="${key%%:*}"; ev="${key#*:}"
  for kind in $(printf '%s\n' "${!FILES[@]}" | sort); do
    # shellcheck disable=SC2086 # the kinds and files are words
    if grep -qx -- "$kind" <<<"$(tr -s ' \n' '\n' <<<"${STARTS[$key]}")"; then
      t() { starts "$1" "$2" ${FILES[$3]}; }
      check "$wf on $ev starts for $kind" t "$wf" "$ev" "$kind"
    else
      t() { ! starts "$1" "$2" ${FILES[$3]}; }
      check "$wf on $ev does not start for $kind" t "$wf" "$ev" "$kind"
    fi
  done
done

echo "ci-scope.test.sh: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
