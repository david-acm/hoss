#!/usr/bin/env bash
# The prod image scan's report (deploy.yml's `image-scan` job, docs/deploy.md#image-scan): Trivy's JSON report of the
# image as a markdown table in the job summary, one row per vulnerability (severity, package, installed → fixed
# version, the advisory, where it was found), CRITICAL first. Report only: findings raise a ::warning:: annotation,
# never a failing exit (an advisory published after the code was written must not turn a deploy red), and a missing
# report (the scan itself failed) is a warning too.
#
# Usage: image-scan-summary.sh <trivy.json>
# Env:   SEVERITY  the severities the scan asked for (default HIGH,CRITICAL); others in the report are left out
#        MAX_ROWS  the most rows in the table (default 200; the rest are counted below it)
#        GITHUB_STEP_SUMMARY  where the markdown goes (stdout when unset)
# Tested by tests/scripts/image-scan.test.sh.
set -euo pipefail

report="${1:?usage: image-scan-summary.sh <trivy.json>}"
severity="${SEVERITY:-HIGH,CRITICAL}"
max_rows="${MAX_ROWS:-200}"
out="${GITHUB_STEP_SUMMARY:-/dev/stdout}"
label="${severity//,//}"

{
  echo "## Container image scan (Trivy)"
  echo
} >> "$out"

if [ ! -s "$report" ]; then
  echo "Trivy wrote no report: the scan did not run to the end (see the scan step's log)." >> "$out"
  echo "::warning::Image scan: no report from Trivy; see the scan step's log."
  exit 0
fi

# One object per (package, advisory, installed version), in the severities asked for, CRITICAL first, then package.
rows="$(jq -c --arg sev "$severity" '
  ($sev | split(",")) as $wanted
  | ["CRITICAL", "HIGH", "MEDIUM", "LOW", "UNKNOWN"] as $order
  | [ .Results[]? as $r | $r.Vulnerabilities[]?
      | select(.Severity as $s | $wanted | index($s))
      | { severity: .Severity, package: .PkgName, installed: (.InstalledVersion // ""), fixed: (.FixedVersion // ""),
          id: .VulnerabilityID, url: (.PrimaryURL // ""), target: $r.Target } ]
  | unique_by([.package, .id, .installed])
  | sort_by([(.severity as $s | $order | index($s)), .package, .id])' "$report")"

total="$(jq 'length' <<< "$rows")"
if [ "$total" -eq 0 ]; then
  words="${severity//,/, }"   # HIGH,CRITICAL -> "HIGH or CRITICAL"; MEDIUM,HIGH,CRITICAL -> "MEDIUM, HIGH or CRITICAL"
  case "$words" in *", "*) words="${words%, *} or ${words##*, }" ;; esac
  echo "No $words vulnerabilities in the image." >> "$out"
  exit 0
fi

fixable="$(jq '[.[] | select(.fixed != "")] | length' <<< "$rows")"
by_severity="$(jq -r '[group_by(.severity)[] | {s: .[0].severity, n: length}]
  | sort_by(.s as $s | ["CRITICAL", "HIGH", "MEDIUM", "LOW", "UNKNOWN"] | index($s))
  | map("\(.n) \(.s)") | join(", ")' <<< "$rows")"

{
  echo "**$total** $label: $by_severity; **$fixable** with a fix available, $((total - fixable)) without one yet."
  echo
  echo "| Severity | Package | Installed → fixed | Vulnerability | Where |"
  echo "|---|---|---|---|---|"
  jq -r --argjson max "$max_rows" '.[:$max][]
    | "| \(.severity) | \(.package) | \(.installed) → \(if .fixed == "" then "no fix yet" else .fixed end) | "
      + (if .url == "" then .id else "[\(.id)](\(.url))" end) + " | \(.target) |"' <<< "$rows"
  if [ "$total" -gt "$max_rows" ]; then
    echo
    echo "... and $((total - max_rows)) more (the SARIF in the Security tab, category \`container-image\`, has them all)."
  fi
  echo
  echo "OS packages are fixed by a newer base image (the Dockerfile's \`aspnet\` tag, a Dependabot docker PR);"
  echo ".NET packages by a NuGet bump or pin (Directory.Packages.props)."
} >> "$out"

echo "::warning::Image scan: $total $label vulnerabilities ($fixable with a fix); see the job summary."
