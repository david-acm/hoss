#!/usr/bin/env bash
# Tests for .github/scripts/image-scan-summary.sh (the prod image scan's report, docs/deploy.md#image-scan) on
# hand-written Trivy JSON, and the guard that deploy.yml's `image-scan` job is report only: it runs after the deploy,
# never fails the run and never stops or delays the roll. jq and python3, no Trivy, no Docker, no GitHub.
# Run: bash tests/scripts/image-scan.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SCRIPT="$ROOT/.github/scripts/image-scan-summary.sh"
DEPLOY="$ROOT/.github/workflows/deploy.yml"
PASS=0; FAILED=0
WORK=""

# vuln <severity> <package> <installed> <fixed or ""> <id>: one Trivy vulnerability object.
vuln() {
  jq -nc --arg s "$1" --arg p "$2" --arg i "$3" --arg f "$4" --arg id "$5" \
    '{VulnerabilityID: $id, PkgName: $p, InstalledVersion: $i, Severity: $s, PrimaryURL: ("https://avd.aquasec.com/nvd/" + ($id | ascii_downcase))}
     + (if $f == "" then {Status: "affected"} else {FixedVersion: $f, Status: "fixed"} end)'
}
# report <target>=<vuln json>... : a Trivy JSON report with one result per target.
report() {
  local pair json='{"ArtifactName":"hoss-web:scan","Results":[]}'
  for pair in "$@"; do
    json="$(jq -c --arg t "${pair%%=*}" --argjson v "${pair#*=}" '
      if any(.Results[]; .Target == $t) then (.Results[] | select(.Target == $t) | .Vulnerabilities) += [$v]
      else .Results += [{Target: $t, Vulnerabilities: [$v]}] end' <<< "$json")"
  done
  echo "$json"
}

run() { # run <report json> [env...]: the script on that report; stdout+stderr in $WORK/log, the summary in $WORK/summary.md
  WORK="$(mktemp -d)"; printf '%s' "$1" > "$WORK/trivy.json"
  env "${@:2}" GITHUB_STEP_SUMMARY="$WORK/summary.md" bash "$SCRIPT" "$WORK/trivy.json" > "$WORK/log" 2>&1
  echo $? > "$WORK/exit"
}
exit_is() { [ "$(cat "$WORK/exit")" = "$1" ]; }
summary_has() { grep -qF -- "$1" "$WORK/summary.md"; }
log_has() { grep -qF -- "$1" "$WORK/log"; }

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"
    [ -z "$WORK" ] || { sed 's/^/    | /' "$WORK/log" "$WORK/summary.md" 2>/dev/null; }; fi
  [ -z "$WORK" ] || rm -rf "$WORK"; WORK=""
}

OS='hoss-web:scan (ubuntu 24.04)'

t_no_findings_says_so_and_passes() {
  run '{"ArtifactName":"hoss-web:scan","Results":[{"Target":"app/Hoss.Web.deps.json"}]}'
  exit_is 0 && summary_has 'No HIGH or CRITICAL vulnerabilities' && ! log_has '::warning::'
}
check "no findings: says so, no warning, exit 0" t_no_findings_says_so_and_passes

t_a_finding_is_a_table_row() {
  run "$(report "$OS=$(vuln HIGH libssl3t64 3.0.13-0ubuntu3.5 3.0.13-0ubuntu3.6 CVE-2026-1111)")"
  exit_is 0 &&
    summary_has '| Severity | Package | Installed → fixed | Vulnerability | Where |' &&
    summary_has '| HIGH | libssl3t64 | 3.0.13-0ubuntu3.5 → 3.0.13-0ubuntu3.6 | [CVE-2026-1111](https://avd.aquasec.com/nvd/cve-2026-1111) | hoss-web:scan (ubuntu 24.04) |'
}
check "a finding is a row: severity, package, installed → fixed, CVE link, target" t_a_finding_is_a_table_row

t_findings_warn_but_never_fail() {
  # Report only: an advisory published after the code was written must not turn a deploy red.
  run "$(report "$OS=$(vuln CRITICAL libc6 2.39-0ubuntu8.4 2.39-0ubuntu8.5 CVE-2026-2222)")"
  exit_is 0 && log_has '::warning::'
}
check "findings: a warning annotation, still exit 0" t_findings_warn_but_never_fail

t_counts_by_severity_and_fix() {
  run "$(report "$OS=$(vuln HIGH openssl 3.0.13 3.0.14 CVE-2026-1)" "$OS=$(vuln HIGH dash 0.5.12 '' CVE-2026-2)" \
                "app/Hoss.Web.deps.json=$(vuln CRITICAL System.Text.Json 10.0.1 10.0.2 GHSA-aaaa-bbbb-cccc)")"
  exit_is 0 && summary_has '**3** HIGH/CRITICAL: 1 CRITICAL, 2 HIGH; **2** with a fix available, 1 without one yet.'
}
check "counts by severity, and how many have a fix" t_counts_by_severity_and_fix

t_critical_first_then_package() {
  run "$(report "$OS=$(vuln HIGH zlib1g 1 2 CVE-2026-10)" "$OS=$(vuln HIGH bash 1 2 CVE-2026-11)" \
                "$OS=$(vuln CRITICAL perl-base 1 2 CVE-2026-12)")"
  local rows; rows="$(grep -E '^\| (HIGH|CRITICAL) ' "$WORK/summary.md" | cut -d'|' -f3 | xargs)"
  [ "$rows" = "perl-base bash zlib1g" ] || { echo "row order: $rows" >> "$WORK/log"; return 1; }
}
check "rows: CRITICAL first, then by package" t_critical_first_then_package

t_unfixed_reads_no_fix_yet() {
  run "$(report "$OS=$(vuln HIGH gpgv 2.4.4 '' CVE-2026-3)")"
  summary_has '| HIGH | gpgv | 2.4.4 → no fix yet |'
}
check "a finding without a fix reads 'no fix yet'" t_unfixed_reads_no_fix_yet

t_other_severities_are_left_out() {
  # The scan asks Trivy for HIGH,CRITICAL; a wider SEVERITY (a repo variable) still reports only what was asked.
  run "$(report "$OS=$(vuln MEDIUM libicu74 74.2 '' CVE-2026-4)" "$OS=$(vuln HIGH openssl 3.0.13 3.0.14 CVE-2026-5)")" \
    SEVERITY=HIGH,CRITICAL
  summary_has '| HIGH | openssl |' && ! summary_has 'libicu74'
}
check "severities outside SEVERITY are left out" t_other_severities_are_left_out

t_a_wider_severity_is_reported() {
  run "$(report "$OS=$(vuln MEDIUM libicu74 74.2 '' CVE-2026-4)")" SEVERITY=MEDIUM,HIGH,CRITICAL
  summary_has '| MEDIUM | libicu74 |' && summary_has '**1** MEDIUM/HIGH/CRITICAL'
}
check "SEVERITY=MEDIUM,HIGH,CRITICAL reports MEDIUM too" t_a_wider_severity_is_reported

t_the_same_cve_in_one_package_is_one_row() {
  # Trivy lists a CVE once per binary package; several targets can carry the same package and CVE.
  local v; v="$(vuln HIGH libssl3t64 3.0.13 3.0.14 CVE-2026-6)"
  run "$(report "$OS=$v" "$OS=$v")"
  [ "$(grep -c 'CVE-2026-6' "$WORK/summary.md")" = 1 ]
}
check "a package's CVE listed twice is one row" t_the_same_cve_in_one_package_is_one_row

t_a_missing_report_warns_and_passes() {
  WORK="$(mktemp -d)"
  GITHUB_STEP_SUMMARY="$WORK/summary.md" bash "$SCRIPT" "$WORK/none.json" > "$WORK/log" 2>&1; echo $? > "$WORK/exit"
  exit_is 0 && log_has '::warning::' && summary_has 'no report'
}
check "no Trivy report (the scan failed): a warning, exit 0" t_a_missing_report_warns_and_passes

t_long_lists_are_capped() {
  local args=() i
  for i in $(seq 1 30); do args+=("$OS=$(vuln HIGH "pkg$i" 1 2 "CVE-2026-$i")"); done
  run "$(report "${args[@]}")" MAX_ROWS=25
  [ "$(grep -cE '^\| HIGH ' "$WORK/summary.md")" = 25 ] && summary_has '5 more'
}
check "more rows than MAX_ROWS: capped, the rest counted" t_long_lists_are_capped

# ── deploy.yml's image-scan job: report only ───────────────────────────────────────────────────────────────────────
t_deploy_scan_is_report_only() {
  WORK="$(mktemp -d)"
  python3 - "$DEPLOY" > "$WORK/log" 2>&1 <<'PY'
import re, sys
lines = open(sys.argv[1]).read().split('\n')
jobs, current, in_jobs = {}, None, False
for line in lines:
    if re.match(r'^jobs:', line): in_jobs = True; continue
    if in_jobs and re.match(r'^\S', line): in_jobs = False
    if not in_jobs: continue
    m = re.match(r'^  ([A-Za-z0-9_-]+):\s*$', line)
    if m: current = m.group(1); jobs[current] = []; continue
    if current: jobs[current].append(line)
ok = True
def fail(msg):
    global ok; ok = False; print(msg)
scan = '\n'.join(jobs.get('image-scan', []))
if not scan: fail('deploy.yml has no image-scan job'); sys.exit(1)
if not re.search(r'^    needs: deploy\s*$', scan, re.M): fail('image-scan must need deploy (it scans what was rolled, after the roll)')
if not re.search(r'^    continue-on-error: true\s*$', scan, re.M): fail('image-scan must be continue-on-error: true')
if "needs.deploy.outputs.fqdn != ''" not in scan: fail('image-scan must run only when prod rolled')
if "github.event_name != 'pull_request'" not in scan: fail('image-scan must not run on pull requests')
if not re.search(r"^\s+exit-code: '0'\s*$", scan, re.M): fail("the Trivy step must use exit-code: '0'")
if not re.search(r'uses: aquasecurity/trivy-action@[0-9a-f]{40} # v\d+\.\d+\.\d+\s*$', scan, re.M):
    fail('trivy-action must be pinned to a full commit SHA with its tag in a trailing comment')
if 'category: container-image' not in scan: fail('the SARIF upload must use category container-image')
for job, body in jobs.items():
    b = '\n'.join(body)
    if job != 'image-scan' and re.search(r'needs:.*image-scan', b): fail(f'{job} needs image-scan: the scan must never hold anything up')
sys.exit(0 if ok else 1)
PY
}
check "deploy.yml: image-scan runs after the roll, report only, pinned" t_deploy_scan_is_report_only

echo "image-scan: $PASS passed, $FAILED failed"
[ "$FAILED" -eq 0 ]
