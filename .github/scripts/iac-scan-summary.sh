#!/usr/bin/env bash
# The Bicep security scan's job summary (.github/workflows/iac-scan.yml, docs/deploy.md#bicep-security-scan).
#
#   iac-scan-summary.sh summary <sarif> <suppressions.yaml>   markdown on stdout: counts, one row per finding
#                                                             (rule, resource, level, fix), then the repo's suppressions
#   iac-scan-summary.sh upload  <sarif> <out.sarif>           the SARIF for code scanning: every result gets a location
#                                                             (PSRule may leave it out) and a fingerprint per resource, so
#                                                             two resources failing one rule stay two alerts
#
# Report only: never exits non-zero for findings. A missing report is said in the summary, not failed on.
# Needs jq and awk. Tested by tests/scripts/iac-scan.test.sh.
set -euo pipefail

FALLBACK_URI="infra/modules/workload.bicep"

# One TSV row per failed result: level, rule name, help URI, resource, fix. The resource is the location's logical
# location: `logicalLocations[0]` as PSRule 2.9 writes it (SARIF 2.1), or a single `logicalLocation`. Rule metadata sits in the driver
# (PSRule's own rules) or in the extension the result's toolComponent points at (PSRule.Rules.Azure).
rows() {
  jq -r '
    .runs[] as $run
    | ($run.tool.extensions // []) as $ext
    | ($run.results // [])[]
    | select((.kind // "fail") != "pass")
    | (.rule.id // .ruleId) as $id
    | (.rule.toolComponent.index // -1) as $i
    | ((if $i >= 0 then $ext[$i].rules else $run.tool.driver.rules end) // [] | map(select(.id == $id)) | first) as $r
    | [ (if (.level // "warning") == "none" then "rule error" else (.level // "warning") end),
        ($r.name // $id // "?"),
        ($r.helpUri // ""),
        ((.locations[0].logicalLocations[0] // .locations[0].logicalLocation).name // "?"),
        ((.message.text // $r.shortDescription.text // "") | gsub("[\r\n\t]+"; " ")) ]
    | @tsv' "$1"
}

md() { sed -e 's/|/\\|/g'; }

summary() {
  local sarif="$1" groups="$2"
  echo "## Bicep security scan (PSRule for Azure, report only)"
  echo
  echo "Commit \`${GITHUB_SHA:-local}\`; \`ps-rule.yaml\` (baseline \`Azure.Pillar.Security\`) over \`infra/env/*.bicepparam\`."
  echo "Findings never fail this job or a deploy: weigh them, then fix the Bicep or suppress the rule with its reason in \`.ps-rule/Hoss.Rule.yaml\`."
  echo
  if [ ! -s "$sarif" ]; then
    echo "**No report was produced:** see the PSRule step's log (module install or Bicep expansion failed)."
  else
    local tsv; tsv="$(rows "$sarif" | sort -t$'\t' -k1,1 -k2,2 -k4,4)"
    if [ -z "$tsv" ]; then
      echo "**No findings.**"
    else
      local total errors warnings others
      total="$(grep -c '' <<<"$tsv")"
      errors="$(awk -F'\t' '$1 == "error"' <<<"$tsv" | grep -c '' || true)"
      warnings="$(awk -F'\t' '$1 == "warning"' <<<"$tsv" | grep -c '' || true)"
      others=$((total - errors - warnings))
      echo "**$total findings:** $errors error, $warnings warning, $others other."
      echo
      echo "| Rule | Resource | Level | Fix |"
      echo "|---|---|---|---|"
      while IFS=$'\t' read -r level rule uri resource fix; do
        local name; name="$(md <<<"$rule")"
        [ -z "$uri" ] || name="[$name]($uri)"
        # shellcheck disable=SC2016 # markdown backticks
        printf '| %s | `%s` | %s | %s |\n' "$name" "$(md <<<"$resource")" "$level" "$(md <<<"$fix")"
      done <<<"$tsv"
    fi
  fi
  echo
  echo "### Suppressed in the repo"
  echo
  if [ ! -s "$groups" ]; then echo "None."; return; fi
  echo "| Suppression | Rules | Reason |"
  echo "|---|---|---|"
  awk '
    function flush() { if (name != "") printf "| %s | %s | %s |\n", name, rules, reason; name = ""; rules = ""; reason = "" }
    /^---/                 { flush(); inrule = 0; next }
    /^# Synopsis:/         { sub(/^# Synopsis:[ ]*/, ""); gsub(/\|/, "\\|"); reason = $0; next }
    /^  name:/             { sub(/^  name:[ ]*/, ""); name = $0; next }
    /^  rule:/             { inrule = 1; next }
    inrule && /^    - /    { sub(/^    - [ ]*/, ""); rules = rules (rules == "" ? "" : ", ") "`" $0 "`"; next }
    /^  [a-z]/             { inrule = 0 }
    END                    { flush() }
  ' "$groups"
}

upload() {
  jq --arg uri "$FALLBACK_URI" '
    .runs[] |= (
      .results = [ (.results // [])[]
        | (.rule.id // .ruleId) as $id
        | (.locations[0].logicalLocations[0] // .locations[0].logicalLocation // {}) as $logical
        | ($logical.fullyQualifiedName // $logical.name // "") as $target
        | if ((.locations // []) | map(select(.physicalLocation.artifactLocation.uri != null)) | length) == 0
          then .locations = [ { physicalLocation: { artifactLocation: { uri: $uri },
                                                    region: { startLine: 1 } },
                                logicalLocations: [ $logical ] } ]
          else . end
        | .partialFingerprints = ((.partialFingerprints // {}) + { "hossTarget/v1": ($id + "|" + $target) }) ]
    )' "$1" > "$2"
}

case "${1:-}" in
  summary) summary "$2" "$3" ;;
  upload)  upload "$2" "$3" ;;
  *) echo "usage: $0 summary <sarif> <suppressions.yaml> | upload <sarif> <out.sarif>" >&2; exit 2 ;;
esac
