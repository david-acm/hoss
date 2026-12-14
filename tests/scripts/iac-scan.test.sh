#!/usr/bin/env bash
# shellcheck disable=SC2016 # the backticks in single quotes are markdown, not command substitution
# Tests for .github/scripts/iac-scan-summary.sh (the Bicep security scan's job summary and code-scanning upload) on a
# SARIF shaped like PSRule 2.9's: rules from PSRule.Rules.Azure sit in tool.extensions, results point at them by index,
# the resource is the location's logicalLocations[0] (a single logicalLocation is read too).
# Also checks the repo's own ps-rule.yaml and .ps-rule suppressions parse into the summary. No PSRule, no Azure.
# Run: bash tests/scripts/iac-scan.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SCRIPT="$ROOT/.github/scripts/iac-scan-summary.sh"
PASS=0; FAILED=0
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/out" 2>/dev/null; fi
}

cat > "$WORK/scan.sarif" <<'JSON'
{ "version": "2.1.0", "runs": [ {
  "tool": {
    "driver": { "name": "PSRule", "rules": [] },
    "extensions": [ { "name": "PSRule.Rules.Azure", "rules": [
      { "id": "AZR-000183", "name": "Azure.SQL.Auditing", "helpUri": "https://azure.github.io/PSRule.Rules.Azure/en/rules/Azure.SQL.Auditing/",
        "shortDescription": { "text": "Enable auditing for Azure SQL logical server." } },
      { "id": "AZR-000325", "name": "Azure.AppInsights.LocalAuth", "helpUri": "https://example.test/LocalAuth" }
    ] } ] },
  "results": [
    { "rule": { "id": "AZR-000183", "toolComponent": { "index": 0 } }, "kind": "fail", "level": "error",
      "message": { "text": "Consider configuring | auditing\nfor the server." },
      "locations": [ { "physicalLocation": { "artifactLocation": { "uri": "infra/env/prod.bicepparam" }, "region": { "startLine": 1 } },
                       "logicalLocation": { "name": "sql-hoss-prod-abc123", "fullyQualifiedName": "Microsoft.Sql/servers/sql-hoss-prod-abc123" } } ] },
    { "rule": { "id": "AZR-000183", "toolComponent": { "index": 0 } }, "kind": "fail", "level": "error",
      "message": { "text": "Consider configuring auditing for the server." },
      "locations": [ { "physicalLocation": { "artifactLocation": { "uri": "infra/env/dev.bicepparam" }, "region": { "startLine": 1 } },
                       "logicalLocations": [ { "name": "sql-hoss-dev-def456", "fullyQualifiedName": "Microsoft.Sql/servers/sql-hoss-dev-def456" } ] } ] },
    { "rule": { "id": "AZR-000325", "toolComponent": { "index": 0 } }, "kind": "fail", "level": "warning",
      "message": { "text": "Disable local auth." },
      "locations": [ { "logicalLocations": [ { "name": "appi-hoss-prod", "fullyQualifiedName": "Microsoft.Insights/components/appi-hoss-prod" } ] } ] },
    { "rule": { "id": "AZR-000183", "toolComponent": { "index": 0 } }, "kind": "pass", "level": "none",
      "message": { "text": "passed" }, "locations": [ { "logicalLocation": { "name": "passing-thing" } } ] }
  ] } ] }
JSON

cat > "$WORK/groups.yaml" <<'YAML'
# header comment
---
# Synopsis: A public site | on purpose.
apiVersion: github.com/microsoft/PSRule/v1
kind: SuppressionGroup
metadata:
  name: Hoss.Public
spec:
  rule:
    - Azure.ContainerApp.ExternalIngress
    - Azure.ContainerApp.PublicAccess
  if:
    type: '.'
    equals: Microsoft.App/containerApps
YAML

summary() { bash "$SCRIPT" summary "$@" > "$WORK/out" 2>&1; }

t_counts_failed_results_only() { summary "$WORK/scan.sarif" "$WORK/groups.yaml" && grep -q '^\*\*3 findings:\*\* 2 error, 1 warning, 0 other\.' "$WORK/out"; }
check "counts the failed results by level, not the passes" t_counts_failed_results_only

t_one_row_per_resource_with_link_and_escaped_fix() {
  summary "$WORK/scan.sarif" "$WORK/groups.yaml" &&
    grep -qF '| [Azure.SQL.Auditing](https://azure.github.io/PSRule.Rules.Azure/en/rules/Azure.SQL.Auditing/) | `sql-hoss-prod-abc123` | error | Consider configuring \| auditing for the server. |' "$WORK/out" &&
    grep -qF '`sql-hoss-dev-def456`' "$WORK/out" && ! grep -q 'passing-thing' "$WORK/out"
}
check "one row per resource: rule linked to its help, fix on one line with pipes escaped" t_one_row_per_resource_with_link_and_escaped_fix

t_errors_before_warnings() {
  summary "$WORK/scan.sarif" "$WORK/groups.yaml" || return 1
  [ "$(grep -n 'Azure.SQL.Auditing' "$WORK/out" | head -1 | cut -d: -f1)" -lt "$(grep -n 'Azure.AppInsights.LocalAuth' "$WORK/out" | cut -d: -f1)" ]
}
check "errors are listed before warnings" t_errors_before_warnings

t_lists_suppressions_with_reasons() {
  summary "$WORK/scan.sarif" "$WORK/groups.yaml" &&
    grep -qF '| Hoss.Public | `Azure.ContainerApp.ExternalIngress`, `Azure.ContainerApp.PublicAccess` | A public site \| on purpose. |' "$WORK/out"
}
check "lists each suppression group with its rules and reason" t_lists_suppressions_with_reasons

t_missing_report_is_said_not_failed() { summary "$WORK/none.sarif" "$WORK/groups.yaml" && grep -q 'No report was produced' "$WORK/out"; }
check "a missing report is said in the summary and exits 0" t_missing_report_is_said_not_failed

t_no_findings() {
  echo '{"version":"2.1.0","runs":[{"tool":{"driver":{"name":"PSRule","rules":[]}},"results":[]}]}' > "$WORK/empty.sarif"
  summary "$WORK/empty.sarif" "$WORK/groups.yaml" && grep -q '^\*\*No findings\.\*\*' "$WORK/out"
}
check "an empty run says no findings" t_no_findings

t_upload_adds_locations_and_fingerprints() {
  bash "$SCRIPT" upload "$WORK/scan.sarif" "$WORK/up.sarif" > "$WORK/out" 2>&1 || return 1
  jq -e '[.runs[].results[] | .locations[0].physicalLocation.artifactLocation.uri] ==
         ["infra/env/prod.bicepparam","infra/env/dev.bicepparam","infra/modules/workload.bicep","infra/modules/workload.bicep"]' "$WORK/up.sarif" >> "$WORK/out" &&
    jq -e '[.runs[].results[] | .partialFingerprints["hossTarget/v1"]] | unique | length == 4' "$WORK/up.sarif" >> "$WORK/out" &&
    jq -e '.runs[].results[2].locations[0].logicalLocations[0].name == "appi-hoss-prod"' "$WORK/up.sarif" >> "$WORK/out"
}
check "upload: every result has a file location and a per-resource fingerprint" t_upload_adds_locations_and_fingerprints

t_no_unknown_resources() { summary "$WORK/scan.sarif" "$WORK/groups.yaml" && ! grep -qF '| `?` |' "$WORK/out" && grep -qF '`appi-hoss-prod`' "$WORK/out"; }
check "every row names its resource, in either logical-location form" t_no_unknown_resources

t_repo_suppressions_parse() {
  summary "$WORK/empty.sarif" "$ROOT/.ps-rule/Hoss.Rule.yaml" || return 1
  local rows; rows="$(grep -c '^| Hoss\.' "$WORK/out")"
  [ "$rows" = "$(grep -c '^kind: SuppressionGroup' "$ROOT/.ps-rule/Hoss.Rule.yaml")" ] &&
    ! grep -E '^\| Hoss\.[^|]*\|  *\|' "$WORK/out" && ! grep -E '\|  *\|$' "$WORK/out"
}
check "every suppression group in .ps-rule/Hoss.Rule.yaml has rules and a reason in the summary" t_repo_suppressions_parse

t_config_scans_only_the_parameter_files() {
  grep -q "baseline: Azure.Pillar.Security" "$ROOT/.github/workflows/iac-scan.yml" && grep -qF "'!infra/env/*.bicepparam'" "$ROOT/ps-rule.yaml"
}
check "the security baseline (workflow) over the parameter files (ps-rule.yaml)" t_config_scans_only_the_parameter_files

echo "iac-scan.test.sh: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
