#!/usr/bin/env bash
# Tests for the iOS release scripts (.github/scripts/ios-*.sh, testflight-upload.sh, asc-build-check.sh) against fake
# gh, xcrun and curl written into a temp dir. No Apple account, no GitHub, no macOS needed: runs in CI's Linux job.
# Run: bash tests/scripts/ios-release.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
SCRIPTS="$HERE/../../.github/scripts"
PASS=0; FAILED=0

setup() {
  WORK="$(mktemp -d)"
  FAKES="$WORK/fakes"; mkdir -p "$FAKES" "$WORK/api"
  export FAKE_LOG="$WORK/calls.log" FAKE_API="$WORK/api" GITHUB_OUTPUT="$WORK/github_output" GITHUB_STEP_SUMMARY="$WORK/summary"
  : > "$FAKE_LOG"; : > "$GITHUB_OUTPUT"; : > "$GITHUB_STEP_SUMMARY"
  write_fakes
}

write_fakes() {
  # gh api <path>: prints $FAKE_API/<path with / as _>.json, or fails like a 404 when there is no such file.
  cat > "$FAKES/gh" <<'SH'
#!/usr/bin/env bash
echo "gh $*" >> "$FAKE_LOG"
[ "$1" = api ] || { echo "fake gh: unexpected: $*" >&2; exit 99; }
f="$FAKE_API/$(printf '%s' "$2" | tr '/' '_').json"
[ -f "$f" ] && cat "$f" && exit 0
echo "gh: Not Found (HTTP 404)" >&2; exit 1
SH
  # xcrun altool ...: records its arguments and the key file altool would read; exits $FAKE_ALTOOL_EXIT.
  # xcrun simctl ...: records its arguments and plays a simulator:
  #   list devices available -j   $FAKE_API/simctl-list.json, else one iPhone 17 (UDID-17) on iOS 27.0
  #   bootstatus <udid> -b        waits (up to 20 s) while $FAKE_API/hold-boot exists; fails once if $FAKE_API/fail-boot
  #                               exists (and removes it)
  #   launch ...                  prints the render check's three log lines when $FAKE_API/renders exists
  #   io <udid> screenshot ... f  copies $FAKE_API/screen.bmp to f (when it exists)
  #   anything else               exits 0
  cat > "$FAKES/xcrun" <<'SH'
#!/usr/bin/env bash
echo "xcrun $*" >> "$FAKE_LOG"
if [ "$1" = simctl ]; then
  case "$2" in
    list)
      if [ -f "$FAKE_API/simctl-list.json" ]; then cat "$FAKE_API/simctl-list.json"
      else echo '{"devices":{"com.apple.CoreSimulator.SimRuntime.iOS-27-0":[{"udid":"UDID-17","name":"iPhone 17"}]}}'; fi ;;
    bootstatus)
      for _ in $(seq 200); do [ -f "$FAKE_API/hold-boot" ] || break; sleep 0.1; done
      if [ -f "$FAKE_API/fail-boot" ]; then rm -f "$FAKE_API/fail-boot"; echo "boot failed" >&2; exit 3; fi ;;
    launch)
      [ -f "$FAKE_API/renders" ] && printf '%s\n' "render-probe: landing page rendered" "haptic: turn" "audio session: ambient"
      [ -f "$FAKE_API/renders" ] && [ ! -f "$FAKE_API/motion-prompt" ] && echo "motion: the page reads the tilt (granted)" ;;
    io) [ -f "$FAKE_API/screen.bmp" ] && cp "$FAKE_API/screen.bmp" "${*: -1}" ;;
  esac
  exit 0
fi
key="$(ls "$HOME"/.appstoreconnect/private_keys/AuthKey_*.p8 2>/dev/null | head -1)"
[ -n "$key" ] && { cp "$key" "$FAKE_API/key-seen-by-altool"; stat -c '%a' "$key" 2>/dev/null > "$FAKE_API/key-mode" || stat -f '%Lp' "$key" > "$FAKE_API/key-mode"; }
echo '{"product-errors":[]}'
exit "${FAKE_ALTOOL_EXIT:-0}"
SH
  # curl ... -H @<file> <url>: keeps the Authorization header it was given, answers from $FAKE_API:
  #   apps?...            -> apps.json
  #   builds?...          -> the next file of builds-1.json, builds-2.json, ... (the last one repeats)
  #   .../buildBetaDetail -> beta.json
  cat > "$FAKES/curl" <<'SH'
#!/usr/bin/env bash
url="${*: -1}"; echo "curl $url" >> "$FAKE_LOG"
for a in "$@"; do case "$a" in @*) cp "${a#@}" "$FAKE_API/last-auth" ;; esac; done
case "$url" in
  */apps\?*) cat "$FAKE_API/apps.json" ;;
  */buildBetaDetail) cat "$FAKE_API/beta.json" ;;
  */builds\?*)
    n=$(( $(cat "$FAKE_API/builds-calls" 2>/dev/null || echo 0) + 1 )); echo "$n" > "$FAKE_API/builds-calls"
    f="$FAKE_API/builds-$n.json"; [ -f "$f" ] || f="$(ls "$FAKE_API"/builds-*.json | sort -V | tail -1)"; cat "$f" ;;
  *) echo "fake curl: unexpected $url" >&2; exit 22 ;;
esac
SH
  chmod +x "$FAKES"/*
}

run() { # run <script> [env assignments...]: output in $WORK/out.txt, exit code in $WORK/exit
  local script="$1"; shift
  env PATH="$FAKES:$PATH" HOME="$WORK/home" "$@" bash "$SCRIPTS/$script" > "$WORK/out.txt" 2>&1; echo $? > "$WORK/exit"
}
exit_code() { cat "$WORK/exit"; }
out() { cat "$WORK/out.txt"; }
output() { grep "^$1=" "$GITHUB_OUTPUT" | tail -1 | cut -d= -f2-; }

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$WORK/out.txt"; fi
}

# ── ios-version.sh ───────────────────────────────────────────────────────────────────────────────────────────────────
t_version_build_number_is_the_run_number() {
  setup; run ios-version.sh RUN_NUMBER=42
  [ "$(exit_code)" = 0 ] && [ "$(output build_number)" = 42 ] && [ "$(output display_version)" = 1.0 ]
}
t_version_takes_the_marketing_version() {
  setup; run ios-version.sh RUN_NUMBER=7 MARKETING_VERSION=1.2.3
  [ "$(exit_code)" = 0 ] && [ "$(output display_version)" = 1.2.3 ] && [ "$(output build_number)" = 7 ]
}
t_version_strips_leading_zeros() {
  setup; run ios-version.sh RUN_NUMBER=007
  [ "$(exit_code)" = 0 ] && [ "$(output build_number)" = 7 ]
}
t_version_rejects_a_missing_or_bad_run_number() {
  setup; run ios-version.sh RUN_NUMBER=; local a; a="$(exit_code)"
  run ios-version.sh RUN_NUMBER=12a; local b; b="$(exit_code)"
  run ios-version.sh RUN_NUMBER=0; local c; c="$(exit_code)"
  [ "$a" != 0 ] && [ "$b" != 0 ] && [ "$c" != 0 ]
}
t_version_rejects_a_marketing_version_apple_refuses() {
  # CFBundleShortVersionString: one to three period-separated integers.
  setup; run ios-version.sh RUN_NUMBER=1 MARKETING_VERSION=1.0-beta; local a; a="$(exit_code)"
  run ios-version.sh RUN_NUMBER=1 MARKETING_VERSION=1.2.3.4; local b; b="$(exit_code)"
  [ "$a" != 0 ] && [ "$b" != 0 ]
}

# ── ios-release-plan.sh ──────────────────────────────────────────────────────────────────────────────────────────────
KEY_ID=ABCDE12345
ISSUER=69a6de7e-0000-47e3-e053-5b8c7c11a4d1
BUNDLE=com.davidacm.hoss

gated_environment() { # gated_environment <name> [reviewers]: exists, main only (a custom branch policy), N reviewers
  local name="$1" reviewers="${2:-1}" rules='[]'
  [ "$reviewers" -gt 0 ] && rules='[{"type":"required_reviewers","reviewers":[{"type":"User"}]}]'
  printf '{"name":"%s","protection_rules":%s,"deployment_branch_policy":{"protected_branches":false,"custom_branch_policies":true}}' \
    "$name" "$rules" > "$FAKE_API/repos_david-acm_hoss_environments_$name.json"
  printf '{"total_count":1,"branch_policies":[{"name":"main","type":"branch"}]}' \
    > "$FAKE_API/repos_david-acm_hoss_environments_${name}_deployment-branch-policies.json"
}
# The release job runs in ios-signing (the signing material and the upload key); there is no approval step any more.
ready_repo() { gated_environment ios-signing 0; }
plan() { run ios-release-plan.sh REPO=david-acm/hoss ASC_KEY_ID="$KEY_ID" ASC_ISSUER_ID="$ISSUER" IOS_BUNDLE_ID="$BUNDLE" "$@"; }

t_plan_passes_when_ios_signing_is_set_up() {
  setup; ready_repo; plan
  [ "$(exit_code)" = 0 ] && [ "$(output bundle_id)" = "$BUNDLE" ] && grep -q TestFlight "$GITHUB_STEP_SUMMARY"
}
t_plan_no_longer_reads_the_testflight_environment() {
  # The upload has no approval step: the testflight environment (and its reviewer) is not needed.
  setup; ready_repo; plan
  [ "$(exit_code)" = 0 ] && ! grep -q "environments/testflight" "$FAKE_LOG"
}
t_plan_summary_says_one_macos_job_without_approval() {
  setup; ready_repo; plan
  [ "$(exit_code)" = 0 ] && grep -qi "one macOS job" "$GITHUB_STEP_SUMMARY" && ! grep -qi "approv" "$GITHUB_STEP_SUMMARY"
}
t_plan_warns_when_the_release_environment_still_has_a_reviewer() {
  # Not a failure: the release still works, it only waits for an approval before it gets a runner.
  setup; gated_environment ios-signing 1; plan
  [ "$(exit_code)" = 0 ] && out | grep -q "::warning" && out | grep -q "ios-signing" && out | grep -qi "approval" &&
  grep -qi "reviewer" "$GITHUB_STEP_SUMMARY"
}
t_plan_fails_closed_when_ios_signing_is_missing() {
  setup; plan
  [ "$(exit_code)" != 0 ] && out | grep -q "Environment 'ios-signing' does not exist"
}
t_plan_fails_closed_when_ios_signing_deploys_from_any_branch() {
  setup; ready_repo
  printf '{"name":"ios-signing","protection_rules":[],"deployment_branch_policy":null}' \
    > "$FAKE_API/repos_david-acm_hoss_environments_ios-signing.json"
  plan
  [ "$(exit_code)" != 0 ] && out | grep -q "ios-signing" && out | grep -q "main"
}
t_plan_fails_closed_when_ios_signing_admits_protected_branches() {
  setup; ready_repo
  printf '{"name":"ios-signing","protection_rules":[],"deployment_branch_policy":{"protected_branches":true,"custom_branch_policies":false}}' \
    > "$FAKE_API/repos_david-acm_hoss_environments_ios-signing.json"
  plan
  [ "$(exit_code)" != 0 ]
}
t_plan_fails_closed_when_a_branch_policy_admits_more_than_main() {
  setup; ready_repo
  printf '{"branch_policies":[{"name":"main","type":"branch"},{"name":"claude/*","type":"branch"}]}' \
    > "$FAKE_API/repos_david-acm_hoss_environments_ios-signing_deployment-branch-policies.json"
  plan
  [ "$(exit_code)" != 0 ]
}
t_plan_names_every_missing_variable() {
  setup; ready_repo; run ios-release-plan.sh REPO=david-acm/hoss ASC_KEY_ID= ASC_ISSUER_ID= IOS_BUNDLE_ID=
  [ "$(exit_code)" != 0 ] && out | grep -q ASC_KEY_ID && out | grep -q ASC_ISSUER_ID && out | grep -q IOS_BUNDLE_ID
}
t_plan_rejects_malformed_ids() {
  setup; ready_repo; plan ASC_KEY_ID='abc;rm'; local a; a="$(exit_code)"
  plan ASC_ISSUER_ID='not a uuid'; local b; b="$(exit_code)"
  plan IOS_BUNDLE_ID='com.x/../y'; local c; c="$(exit_code)"
  [ "$a" != 0 ] && [ "$b" != 0 ] && [ "$c" != 0 ]
}

# The TestFlight processing check's gate (testflight-status.yml): only its own environment, no reviewer.
status_gate() { plan ENVIRONMENTS="testflight-status:no"; }
t_plan_status_gate_passes_with_only_its_environment() {
  setup; gated_environment testflight-status 0; status_gate
  [ "$(exit_code)" = 0 ] && ! grep -q "environments/testflight$" "$FAKE_LOG" && ! grep -q "environments/ios-signing" "$FAKE_LOG"
}
t_plan_status_gate_fails_clearly_until_the_environment_exists() {
  setup; status_gate
  [ "$(exit_code)" != 0 ] && out | grep -q "Environment 'testflight-status' does not exist" && grep -q testflight-status "$GITHUB_STEP_SUMMARY"
}
t_plan_status_gate_fails_when_the_environment_deploys_from_any_branch() {
  setup; gated_environment testflight-status 0
  printf '{"name":"testflight-status","protection_rules":[],"deployment_branch_policy":null}' \
    > "$FAKE_API/repos_david-acm_hoss_environments_testflight-status.json"
  status_gate
  [ "$(exit_code)" != 0 ] && out | grep -q "main"
}

# ── testflight-upload.sh ─────────────────────────────────────────────────────────────────────────────────────────────
P8='-----BEGIN PRIVATE KEY-----
not-a-real-key
-----END PRIVATE KEY-----'
upload() { : > "$WORK/Hoss.ipa"; run testflight-upload.sh ASC_KEY_ID="$KEY_ID" ASC_ISSUER_ID="$ISSUER" ASC_API_KEY_P8="$P8" IPA="$WORK/Hoss.ipa" "$@"; }

t_upload_calls_altool_with_the_api_key() {
  setup; upload
  [ "$(exit_code)" = 0 ] &&
  grep -q "xcrun altool --upload-app -f $WORK/Hoss.ipa -t ios --apiKey $KEY_ID --apiIssuer $ISSUER" "$FAKE_LOG"
}
t_upload_gives_altool_the_key_owner_only_and_deletes_it() {
  setup; upload
  [ "$(exit_code)" = 0 ] && [ "$(cat "$FAKE_API/key-seen-by-altool")" = "$P8" ] && [ "$(cat "$FAKE_API/key-mode")" = 600 ] &&
  [ -z "$(ls "$WORK/home/.appstoreconnect/private_keys/" 2>/dev/null)" ]
}
t_upload_deletes_the_key_when_altool_fails() {
  setup; upload FAKE_ALTOOL_EXIT=1
  [ "$(exit_code)" != 0 ] && [ -z "$(ls "$WORK/home/.appstoreconnect/private_keys/" 2>/dev/null)" ]
}
t_upload_never_prints_the_key() {
  setup; upload FAKE_ALTOOL_EXIT=1
  ! out | grep -q "not-a-real-key"
}
t_upload_names_the_environment_that_lacks_the_key() {
  setup; upload ASC_API_KEY_P8=
  [ "$(exit_code)" != 0 ] && out | grep -q "'ios-signing' environment" && ! out | grep -q "'testflight' environment"
}
t_upload_refuses_without_a_key_or_ipa() {
  setup; upload ASC_API_KEY_P8=; local a; a="$(exit_code)"
  run testflight-upload.sh ASC_KEY_ID="$KEY_ID" ASC_ISSUER_ID="$ISSUER" ASC_API_KEY_P8="$P8" IPA="$WORK/missing.ipa"; local b; b="$(exit_code)"
  [ "$a" != 0 ] && [ "$b" != 0 ] && ! grep -q altool "$FAKE_LOG"
}

# ── asc-build-check.sh ───────────────────────────────────────────────────────────────────────────────────────────────
make_key() { # a real, throwaway P-256 key, so the token's signature can be verified
  openssl ecparam -name prime256v1 -genkey -noout 2>/dev/null | openssl pkcs8 -topk8 -nocrypt -out "$WORK/key.p8"
  openssl ec -in "$WORK/key.p8" -pubout -out "$WORK/pub.pem" 2>/dev/null
}
build_state() { # build_state <n> <processingState>
  printf '{"data":[{"id":"BUILD1","attributes":{"version":"42","processingState":"%s"}}]}' "$2" > "$FAKE_API/builds-$1.json"
}
check_build() {
  run asc-build-check.sh ASC_KEY_ID="$KEY_ID" ASC_ISSUER_ID="$ISSUER" ASC_API_KEY_P8="$(cat "$WORK/key.p8")" \
    BUNDLE_ID="$BUNDLE" BUILD_NUMBER=42 POLL_SECONDS=0 "$@"
}
ready_app() {
  make_key
  printf '{"data":[{"id":"APP1"}]}' > "$FAKE_API/apps.json"
  printf '{"data":{"attributes":{"internalBuildState":"%s"}}}' "${1:-READY_FOR_BETA_TESTING}" > "$FAKE_API/beta.json"
}

t_check_waits_for_processing_then_reports_ready() {
  setup; ready_app; build_state 1 PROCESSING; build_state 2 PROCESSING; build_state 3 VALID; check_build
  [ "$(exit_code)" = 0 ] && [ "$(cat "$FAKE_API/builds-calls")" = 3 ] &&
  [ "$(output beta_state)" = READY_FOR_BETA_TESTING ] && grep -q "42" "$GITHUB_STEP_SUMMARY" &&
  grep -q 'filter\[bundleId\]=com.davidacm.hoss' "$FAKE_LOG" && grep -q 'filter\[version\]=42' "$FAKE_LOG"
}
t_check_waits_while_apple_has_not_listed_the_build_yet() {
  setup; ready_app; printf '{"data":[]}' > "$FAKE_API/builds-1.json"; build_state 2 VALID; check_build
  [ "$(exit_code)" = 0 ]
}
t_check_signs_a_valid_es256_token() {
  setup; ready_app; build_state 1 VALID; check_build
  [ "$(exit_code)" = 0 ] || return 1
  local token; token="$(sed -n 's/^Authorization: Bearer //p' "$FAKE_API/last-auth")"
  python3 - "$token" "$WORK" "$KEY_ID" "$ISSUER" <<'PY'
import base64, json, subprocess, sys
token, work, kid, iss = sys.argv[1:]
def unb64(s): return base64.urlsafe_b64decode(s + "=" * (-len(s) % 4))
h, c, s = token.split(".")
header, claims, sig = json.loads(unb64(h)), json.loads(unb64(c)), unb64(s)
assert header == {"alg": "ES256", "kid": kid, "typ": "JWT"}, header
assert claims["iss"] == iss and claims["aud"] == "appstoreconnect-v1", claims
assert 0 < claims["exp"] - claims["iat"] <= 1200, claims
assert len(sig) == 64
def der_int(b):
    b = b.lstrip(b"\0") or b"\0"
    if b[0] & 0x80: b = b"\0" + b
    return b"\x02" + bytes([len(b)]) + b
body = der_int(sig[:32]) + der_int(sig[32:])
open(f"{work}/sig.der", "wb").write(b"\x30" + bytes([len(body)]) + body)
open(f"{work}/signed", "w").write(f"{h}.{c}")
subprocess.run(["openssl", "dgst", "-sha256", "-verify", f"{work}/pub.pem", "-signature", f"{work}/sig.der", f"{work}/signed"],
               check=True, capture_output=True)
PY
}
t_check_fails_when_processing_fails() {
  setup; ready_app; build_state 1 INVALID; check_build
  [ "$(exit_code)" != 0 ] && out | grep -q INVALID
}
t_check_fails_when_the_wait_runs_out() {
  setup; ready_app; build_state 1 PROCESSING; check_build WAIT_SECONDS=0
  [ "$(exit_code)" != 0 ] && out | grep -q PROCESSING
}
t_check_fails_when_held_for_export_compliance() {
  setup; ready_app MISSING_EXPORT_COMPLIANCE; build_state 1 VALID; check_build
  [ "$(exit_code)" != 0 ] && out | grep -q ITSAppUsesNonExemptEncryption
}
t_check_fails_when_the_app_is_unknown() {
  setup; ready_app; printf '{"data":[]}' > "$FAKE_API/apps.json"; build_state 1 VALID; check_build
  [ "$(exit_code)" != 0 ] && out | grep -q "$BUNDLE"
}
t_check_deletes_its_copy_of_the_key() {
  setup; ready_app; build_state 1 VALID; local before; before="$(find "${TMPDIR:-/tmp}" -maxdepth 2 -name key.p8 2>/dev/null | wc -l)"
  check_build
  [ "$(exit_code)" = 0 ] && [ "$(find "${TMPDIR:-/tmp}" -maxdepth 2 -name key.p8 2>/dev/null | wc -l)" = "$before" ]
}

t_check_names_the_environment_that_lacks_the_key() {
  setup; ready_app; build_state 1 VALID; check_build ASC_API_KEY_P8=
  [ "$(exit_code)" != 0 ] && out | grep -q "'testflight-status' environment" && out | grep -q docs/ios-release.md
}
t_check_timeout_says_the_build_is_uploaded_and_still_processing() {
  setup; ready_app; build_state 1 PROCESSING; check_build WAIT_SECONDS=0
  [ "$(exit_code)" != 0 ] && out | grep -q "uploaded" && out | grep -q "still PROCESSING" && out | grep -qi "do not re-run"
}

# What the processing check leaves for the report (testflight-status.yml's `report` job) when it fails.
t_check_reports_a_failed_processing_state() {
  setup; ready_app; build_state 1 INVALID; check_build
  [ "$(exit_code)" != 0 ] && [ "$(output processing_state)" = INVALID ]
}
t_check_reports_the_state_it_timed_out_in() {
  setup; ready_app; build_state 1 PROCESSING; check_build WAIT_SECONDS=0
  [ "$(exit_code)" != 0 ] && [ "$(output processing_state)" = PROCESSING ]
}
t_check_reports_the_beta_state_when_not_ready() {
  setup; ready_app MISSING_EXPORT_COMPLIANCE; build_state 1 VALID; check_build
  [ "$(exit_code)" != 0 ] && [ "$(output processing_state)" = VALID ] && [ "$(output beta_state)" = MISSING_EXPORT_COMPLIANCE ]
}

# ── ios-release-secrets.sh ───────────────────────────────────────────────────────────────────────────────────────
# The release job's first step: every secret it needs is set, before about 40 minutes of macOS go into the builds.
all_secrets() {
  run ios-release-secrets.sh IOS_DIST_CERT_P12_BASE64=Y2VydA== IOS_DIST_CERT_PASSWORD=s3cret-pass \
    IOS_PROVISIONING_PROFILE_BASE64=cHJvZmlsZQ== ASC_API_KEY_P8="$P8" "$@"
}
t_secrets_pass_when_all_four_are_set() { setup; all_secrets; [ "$(exit_code)" = 0 ]; }
t_secrets_name_every_missing_one_and_the_environment() {
  setup; all_secrets IOS_DIST_CERT_PASSWORD= ASC_API_KEY_P8=
  [ "$(exit_code)" != 0 ] && out | grep -q IOS_DIST_CERT_PASSWORD && out | grep -q ASC_API_KEY_P8 &&
  ! out | grep -q IOS_DIST_CERT_P12_BASE64 && out | grep -q "'ios-signing' environment" && out | grep -q docs/ios-release.md
}
t_secrets_each_one_is_required() {
  local name
  for name in IOS_DIST_CERT_P12_BASE64 IOS_DIST_CERT_PASSWORD IOS_PROVISIONING_PROFILE_BASE64 ASC_API_KEY_P8; do
    setup; all_secrets "$name="
    { [ "$(exit_code)" != 0 ] && out | grep -q "$name"; } || return 1
  done
}
t_secrets_never_prints_a_value() {
  setup; all_secrets IOS_DIST_CERT_PASSWORD=; local a; a="$(out)"
  all_secrets; local b; b="$(out)"
  ! grep -q -e "not-a-real-key" -e "Y2VydA==" -e "cHJvZmlsZQ==" -e "s3cret-pass" <<<"$a$b"
}

# ── ios-release.yml: one macOS job, render check → signed build → upload ────────────────────────────────────────────
WORKFLOW="$HERE/../../.github/workflows/ios-release.yml"
# workflow_check <python expression>: true for the release workflow. In scope: `text` (the file), `jobs` (job name ->
# its lines), `mac` (the jobs that run on macOS).
workflow_check() {
  python3 - "$WORKFLOW" "$1" > "$WORK/out.txt" 2>&1 <<'PY'
import re, sys
text = open(sys.argv[1]).read()
jobs, current, inside = {}, None, False
for line in text.split('\n'):
    if re.match(r'^jobs:', line): inside = True; continue
    if inside and re.match(r'^\S', line): inside = False
    if not inside: continue
    m = re.match(r'^  ([A-Za-z0-9_-]+):\s*$', line)
    if m: current = m.group(1); jobs[current] = []; continue
    if current: jobs[current].append(line)
jobs = {k: '\n'.join(v) for k, v in jobs.items()}
mac = [k for k, v in jobs.items() if re.search(r'^    runs-on: (xcode-|macos-)', v, re.M)]
try: ok = bool(eval(sys.argv[2]))
except Exception as e: ok = False; print('error:', e)
if not ok: print('expected:', sys.argv[2]); print('jobs:', list(jobs), 'macOS jobs:', mac)
sys.exit(0 if ok else 1)
PY
}
t_release_has_exactly_one_macos_job_and_calls_no_workflow() {
  setup; workflow_check "len(mac) == 1 and './.github/workflows/' not in text"
}
t_release_has_no_approval_environment() {
  setup; workflow_check "not re.search(r'environment:\s*testflight\b(?!-)', text) and 'testflight-approval' not in text"
}
t_release_job_runs_in_ios_signing_with_a_timeout() {
  setup; workflow_check "re.search(r'^    environment: ios-signing\b', jobs[mac[0]], re.M) and re.search(r'^    timeout-minutes: \d+', jobs[mac[0]], re.M)"
}
t_release_checks_secrets_then_renders_then_builds_then_uploads() {
  setup; workflow_check "(lambda j: 0 <= j.find('ios-release-secrets.sh') < j.find('./.github/actions/ios-render') < j.find('./.github/actions/ios-signed-ipa') < j.find('testflight-upload.sh'))(jobs[mac[0]])"
}
t_release_upload_never_runs_after_a_failed_step() {
  # Steps run in order and stop at the first failure: nothing in the job may opt out of that.
  setup; workflow_check "not re.search(r'always\(\)|failure\(\)|cancelled\(\)|continue-on-error', jobs[mac[0]])"
}
t_release_is_one_at_a_time_and_never_cancelled_once_started() {
  setup; workflow_check "re.search(r'^concurrency:\n  group: ios-release\n  cancel-in-progress: false', text, re.M) and 'cancel-in-progress: true' not in text"
}

# ── ios-simulator.sh: boot in the background during the build, wait before the launch, shut down after ───────────────
SIM_STATE_DIR=""
sim() { # sim <start|ready|stop> [env...]: the state dir is $WORK/sim
  local cmd="$1"; shift; SIM_STATE_DIR="$WORK/sim"
  env PATH="$FAKES:$PATH" HOME="$WORK/home" "$@" bash "$SCRIPTS/ios-simulator.sh" "$cmd" "$SIM_STATE_DIR" > "$WORK/out.txt" 2> "$WORK/err.txt"
  echo $? > "$WORK/exit"
}
wait_for_file() { local _; for _ in $(seq 100); do [ -f "$1" ] && return 0; sleep 0.1; done; return 1; }
calls() { grep '^xcrun simctl' "$FAKE_LOG" | sed 's/^xcrun simctl //'; }

t_sim_start_picks_the_newest_runtimes_first_iphone() {
  setup
  cat > "$FAKE_API/simctl-list.json" <<'JSON'
{"devices":{
  "com.apple.CoreSimulator.SimRuntime.iOS-26-2":[{"udid":"OLD","name":"iPhone 16"}],
  "com.apple.CoreSimulator.SimRuntime.iOS-27-1":[{"udid":"PAD","name":"iPad Pro 13-inch"},{"udid":"NEW","name":"iPhone 17 Pro"}],
  "com.apple.CoreSimulator.SimRuntime.watchOS-12-0":[{"udid":"WATCH","name":"Apple Watch"}]}}
JSON
  sim start; wait_for_file "$WORK/sim/boot.status"
  [ "$(exit_code)" = 0 ] && [ "$(cat "$WORK/sim/device")" = "NEW iPhone_17_Pro iOS-27-1" ]
}
t_sim_start_returns_before_the_boot_finishes() {
  # The boot runs while the build does: start must not wait for it.
  setup; touch "$FAKE_API/hold-boot"; sim start
  local returned_early=false; [ ! -f "$WORK/sim/boot.status" ] && returned_early=true
  rm -f "$FAKE_API/hold-boot"; wait_for_file "$WORK/sim/boot.status"
  [ "$(exit_code)" = 0 ] && [ "$returned_early" = true ] && [ "$(cat "$WORK/sim/boot.status")" = 0 ] &&
    calls | grep -qx 'boot UDID-17' && calls | grep -qx 'bootstatus UDID-17 -b'
}
t_sim_ready_waits_for_the_background_boot_then_prints_the_device() {
  setup; touch "$FAKE_API/hold-boot"; sim start
  ( sleep 0.5; rm -f "$FAKE_API/hold-boot" ) &
  sim ready; wait
  # stdout is the device line only: ios-render-check.sh reads it.
  [ "$(exit_code)" = 0 ] && [ "$(cat "$WORK/out.txt")" = "UDID-17 iPhone_17 iOS-27-0" ] && [ "$(calls | grep -c '^bootstatus UDID-17 -b')" = 2 ]
}
t_sim_ready_boots_again_when_the_background_boot_failed() {
  setup; touch "$FAKE_API/fail-boot"; sim start; wait_for_file "$WORK/sim/boot.status"
  local status; status="$(cat "$WORK/sim/boot.status")"
  : > "$FAKE_LOG"; sim ready
  [ "$status" != 0 ] && [ "$(exit_code)" = 0 ] && [ "$(cat "$WORK/out.txt")" = "UDID-17 iPhone_17 iOS-27-0" ] &&
    grep -q '::warning::The background boot' "$WORK/err.txt" &&
    [ "$(calls | xargs)" = "shutdown UDID-17 boot UDID-17 bootstatus UDID-17 -b" ]
}
t_sim_ready_without_start_picks_and_boots() {
  setup; sim ready
  [ "$(exit_code)" = 0 ] && [ "$(cat "$WORK/out.txt")" = "UDID-17 iPhone_17 iOS-27-0" ] &&
    calls | grep -qx 'boot UDID-17' && calls | grep -qx 'bootstatus UDID-17 -b'
}
t_sim_ready_fails_when_the_simulator_never_boots() {
  setup; touch "$FAKE_API/fail-boot"; sim ready
  [ "$(exit_code)" != 0 ] && [ ! -s "$WORK/out.txt" ]
}
t_sim_start_without_an_iphone_warns_and_passes() {
  setup; echo '{"devices":{"com.apple.CoreSimulator.SimRuntime.iOS-27-0":[{"udid":"PAD","name":"iPad mini"}]}}' > "$FAKE_API/simctl-list.json"
  sim start
  [ "$(exit_code)" = 0 ] && grep -q '::warning::No iPhone simulator' "$WORK/out.txt" && [ ! -f "$WORK/sim/device" ] && ! calls | grep -q '^boot'
}
t_sim_stop_shuts_the_simulator_down() {
  setup; sim start; wait_for_file "$WORK/sim/boot.status"; sim stop
  [ "$(exit_code)" = 0 ] && calls | grep -qx 'shutdown UDID-17'
}
t_sim_stop_with_no_simulator_does_nothing() {
  setup; sim stop
  [ "$(exit_code)" = 0 ] && [ -z "$(calls)" ]
}

# ── ios-render-check.sh: the simulator is shut down when the check ends, pass or fail ────────────────────────────────
render_check() { # render_check [env...]: a fake .app, results in $WORK/render
  mkdir -p "$WORK/Hoss.Shell.app/wwwroot"; : > "$WORK/Hoss.Shell.app/wwwroot/index.html"
  env PATH="$FAKES:$PATH" HOME="$WORK/home" SIM_STATE="$WORK/sim" RENDER_POLL=1 RENDER_SETTLE=0 "$@" \
    bash "$SCRIPTS/ios-render-check.sh" "$WORK/Hoss.Shell.app" com.davidacm.hoss "$WORK/render" > "$WORK/out.txt" 2>&1
  echo $? > "$WORK/exit"
}
page_screenshot() { # a screen of another colour than the ground: rendered for ios-screen-check.py
  python3 -I - "$FAKE_API/screen.bmp" <<'PY'
import struct, sys
w, h = 20, 40
pixels = bytes([0xC0, 0x60, 0x20, 0xFF]) * (w * h)
header = struct.pack("<2sIHHI", b"BM", 54 + len(pixels), 0, 0, 54)
info = struct.pack("<IiiHHIIiiII", 40, w, -h, 1, 32, 0, len(pixels), 2835, 2835, 0, 0)
open(sys.argv[1], "wb").write(header + info + pixels)
PY
}
t_render_check_passes_and_shuts_the_simulator_down() {
  setup; touch "$FAKE_API/renders"; page_screenshot; sim start; wait_for_file "$WORK/sim/boot.status"
  : > "$FAKE_LOG"; render_check RENDER_TIMEOUT=20
  # Shut down last: after the launch, never before it.
  [ "$(exit_code)" = 0 ] && grep -q 'The audio session is ambient' "$WORK/out.txt" &&
    [ "$(calls | tail -1)" = "shutdown UDID-17" ] && calls | grep -q '^launch' &&
    grep -q 'UDID-17' "$WORK/render/device.txt" && [ -f "$WORK/render/simulator-boot.log" ]
}
t_render_check_fails_when_the_app_leaves_the_tilt_question_to_ios() {
  setup; touch "$FAKE_API/renders" "$FAKE_API/motion-prompt"; page_screenshot; render_check RENDER_TIMEOUT=20 MOTION_TIMEOUT=2
  [ "$(exit_code)" = 1 ] && grep -q 'iOS app asks for the tilt' "$WORK/out.txt" && [ "$(calls | tail -1)" = "shutdown UDID-17" ]
}
t_render_check_passes_when_the_app_answers_the_tilt_question() {
  setup; touch "$FAKE_API/renders"; page_screenshot; render_check RENDER_TIMEOUT=20
  [ "$(exit_code)" = 0 ] && grep -q 'The page reads the tilt with no prompt' "$WORK/out.txt"
}
t_render_check_failure_still_shuts_the_simulator_down() {
  setup; sim start; wait_for_file "$WORK/sim/boot.status"
  : > "$FAKE_LOG"; render_check RENDER_TIMEOUT=0
  [ "$(exit_code)" = 1 ] && grep -q 'iOS app did not render' "$WORK/out.txt" && [ "$(calls | tail -1)" = "shutdown UDID-17" ]
}
t_render_check_boots_a_simulator_itself_when_none_was_started() {
  setup; touch "$FAKE_API/renders"; page_screenshot; render_check RENDER_TIMEOUT=20
  [ "$(exit_code)" = 0 ] && calls | grep -qx 'boot UDID-17' && [ "$(calls | tail -1)" = "shutdown UDID-17" ]
}

# ── .github/actions/ios-render: boot before the build, wait after it, shut down always ───────────────────────────────
ACTION="$HERE/../../.github/actions/ios-render/action.yml"
t_render_action_can_boot_before_the_build_and_shuts_down_always() {
  setup
  python3 - "$ACTION" > "$WORK/out.txt" 2>&1 <<'PY'
import re, sys
text = open(sys.argv[1]).read()
steps = re.split(r'\n    - ', text)
def index(pattern):
    hits = [i for i, s in enumerate(steps) if re.search(pattern, s)]
    return hits[0] if hits else -1
start, build = index(r'ios-simulator\.sh start'), index(r'dotnet build src/Hoss\.Shell')
check, stop, upload = index(r'ios-render-check\.sh'), index(r'ios-simulator\.sh stop'), index(r'upload-artifact')
ok = 0 <= start < build < check < stop < upload and re.search(r'if: always\(\)', steps[stop]) and re.search(r'if: always\(\)', steps[upload])
# The background boot is opt-in: beside a booting simulator the Release build took twice as long (PR #179).
ok = ok and re.search(r"if: inputs\.boot-during-build == 'true'", steps[start]) and re.search(r"boot-during-build:\n(?:    .*\n)*?    default: 'false'", text)
if not ok: print('order', start, build, check, stop, upload)
sys.exit(0 if ok else 1)
PY
}

# ── ios-render-needed.sh ─────────────────────────────────────────────────────────────────────────────────────────────
render_needed() { printf '%s\n' "$@" > "$WORK/files"; run ios-render-needed.sh < "$WORK/files"; output render; }
render_needed_from_stdin() { run ios-render-needed.sh < "$WORK/files"; output render; }
t_render_runs_when_the_shell_changes() { setup; [ "$(render_needed src/Hoss.Ui/Pages/Home.razor src/Hoss.Shell/MauiProgram.cs)" = true ]; }
t_render_runs_when_an_ios_workflow_changes() { setup; [ "$(render_needed .github/workflows/ios-build.yml)" = true ]; }
t_render_runs_when_setup_maui_changes() { setup; [ "$(render_needed .github/actions/setup-maui/action.yml)" = true ]; }
t_render_runs_when_an_ios_action_changes() {
  setup; [ "$(render_needed .github/actions/ios-render/action.yml)" = true ] &&
  [ "$(render_needed .github/actions/ios-signed-ipa/action.yml)" = true ]
}
t_render_runs_when_the_render_check_changes() {
  setup; [ "$(render_needed .github/scripts/ios-render-check.sh)" = true ] && [ "$(render_needed .github/scripts/ios-screen-check.py)" = true ] &&
  [ "$(render_needed .github/scripts/select-xcode.sh)" = true ]
}
t_render_skipped_for_ui_shared_and_icon_changes() {
  setup; [ "$(render_needed src/Hoss.Ui/Pages/Game.razor src/Hoss.Shared/Domain/Card.cs src/Hoss.Web/wwwroot/icons/icon.svg)" = false ]
}
t_render_skipped_for_unrelated_scripts() { setup; [ "$(render_needed .github/scripts/deploy-plan.sh)" = false ]; }
t_render_runs_when_the_file_list_is_empty() { setup; : > "$WORK/files"; [ "$(render_needed_from_stdin)" = true ]; }

# compile: ios-shell.yml runs on every PR; only the PRs this says need it spend macOS minutes on the compile: a change
# that can break the iOS build (the shell, project/package/SDK files, NuGet config, the iOS pipeline). Hoss.Ui and
# Hoss.Shared are already compiled for the web; their iOS build is checked on main by the TestFlight release.
compile_needed() { printf '%s\n' "$@" > "$WORK/files"; run ios-render-needed.sh < "$WORK/files"; output compile; }
t_compile_runs_for_shell_changes() { setup; [ "$(compile_needed src/Hoss.Shell/MauiProgram.cs)" = true ]; }
t_compile_runs_for_project_package_and_sdk_files() {
  setup; local f
  for f in src/Hoss.Ui/Hoss.Ui.csproj src/Hoss.Shared/Hoss.Shared.csproj src/Hoss/Hoss.csproj Directory.Packages.props \
      Directory.Build.props Directory.Build.targets global.json nuget.config NuGet.Config; do
    [ "$(compile_needed docs/x.md "$f")" = true ] || { echo "no compile for $f"; return 1; }
  done
}
t_compile_skipped_for_ui_shared_and_icon_changes() {
  setup; [ "$(compile_needed src/Hoss.Ui/Pages/Game.razor src/Hoss.Ui/Components/Hand/Hand.razor.css src/Hoss.Ui/GameSession.cs \
    src/Hoss.Shared/Domain/Card.cs src/Hoss.Web/wwwroot/icons/icon.svg)" = false ]
}
t_compile_runs_whenever_the_render_check_does() {
  setup; [ "$(compile_needed .github/workflows/ios-shell.yml)" = true ] && [ "$(compile_needed .github/actions/ios-render/action.yml)" = true ] &&
  [ "$(compile_needed .github/scripts/ios-simulator.sh)" = true ] && [ "$(compile_needed .github/actions/setup-maui/action.yml)" = true ] &&
  [ "$(compile_needed .github/scripts/select-xcode.sh)" = true ]
}
t_compile_skipped_for_server_docs_and_other_changes() {
  setup; [ "$(compile_needed src/Hoss/Features/PlayCard/PlayCardDecider.cs src/Hoss.Web/Program.cs docs/ios-release.md \
    tests/Hoss.Tests/Domain/TrumpsShould.cs .github/workflows/ci.yml .github/scripts/deploy-plan.sh \
    .github/workflows/mac-runner-retry.yml .github/scripts/mac-runner.sh)" = false ]
}
t_render_stays_off_for_project_files() {
  setup; [ "$(render_needed src/Hoss.Ui/Hoss.Ui.csproj Directory.Packages.props global.json)" = false ]
}
t_compile_runs_when_the_file_list_is_empty() { setup; : > "$WORK/files"; run ios-render-needed.sh < "$WORK/files"; [ "$(output compile)" = true ]; }

# ── ios-render-needed.sh MODE=release: the files since the last release that can break the app's startup ───────────
release_needed() { printf '%s\n' "$@" > "$WORK/files"; run ios-render-needed.sh MODE=release < "$WORK/files"; output render; }
t_release_render_skipped_for_ui_razor_and_cs_changes() {
  setup; [ "$(release_needed src/Hoss.Ui/Pages/Game.razor src/Hoss.Ui/Components/Hand/Hand.razor.css src/Hoss.Ui/GameSession.cs \
    src/Hoss.Shared/Domain/Card.cs src/Hoss/Features/PlayCard/PlayCardDecider.cs release-notes/2026-12-15-x.md)" = false ] &&
    [ "$(output triggers)" = "" ]
}
t_release_render_runs_for_each_startup_path() {
  setup; local f
  for f in src/Hoss.Shell/MauiProgram.cs .github/workflows/ios-build.yml .github/actions/ios-render/action.yml \
      .github/actions/setup-maui/action.yml .github/scripts/ios-simulator.sh .github/scripts/select-xcode.sh \
      .github/scripts/testflight-github.sh src/Hoss.Ui/wwwroot/hoss-feedback.js src/Hoss.Shell/wwwroot/index.html \
      src/Hoss.Web/Components/App.razor src/Hoss.Ui/Routes.razor src/Hoss.Ui/HossUi.cs src/Hoss.Ui/Hoss.Ui.csproj \
      src/Hoss.Shared/Hoss.Shared.csproj Directory.Packages.props Directory.Build.props global.json \
      src/Hoss.Web/wwwroot/icons/icon-ios.svg src/Hoss.Ui/Layout/MainLayout.razor src/Hoss.Ui/Layout/HostHaptics.razor \
      src/Hoss.Ui/Layout/FeatureFlagsKeeper.razor; do
    [ "$(release_needed src/Hoss.Ui/Pages/Game.razor "$f")" = true ] || { echo "not rendered for $f"; return 1; }
    [ "$(output triggers)" = "$f" ] || { echo "triggers for $f: $(output triggers)"; return 1; }
  done
}
t_release_render_runs_when_the_file_list_is_empty() { setup; [ "$(release_needed '')" = true ]; }
t_release_mode_leaves_the_pr_decision_alone() {
  # The PR render check stays as it was: a Ui JS or Layout change gets the compile only there.
  setup; [ "$(render_needed src/Hoss.Ui/wwwroot/hoss-feedback.js src/Hoss.Ui/Layout/MainLayout.razor global.json)" = false ]
}

# ── ios-release-render.sh: the release's decision, from the commits since the previous successful release ──────────
RUNS_FILE='repos_david-acm_hoss_actions_workflows_ios-release.yml_runs?branch=main&per_page=100.json'
release_repo() { # release_repo <file changed after the last release>...: a repository, last release = run 4, this run = 5
  local repo="$WORK/repo" f
  git init -q -b main "$repo"; git -C "$repo" config user.email t@example.com; git -C "$repo" config user.name t
  mkdir -p "$repo/src" && echo a > "$repo/src/a.cs" && git -C "$repo" add -A && git -C "$repo" commit -qm released
  RELEASED="$(git -C "$repo" rev-parse HEAD)"
  for f in "$@"; do mkdir -p "$repo/$(dirname "$f")"; echo "$RANDOM" >> "$repo/$f"; done
  git -C "$repo" add -A && git -C "$repo" commit -qm change
  HEAD_SHA="$(git -C "$repo" rev-parse HEAD)"
  cat > "$FAKE_API/$RUNS_FILE" <<JSON
{"workflow_runs":[
  {"run_number":5,"event":"push","conclusion":null,"head_sha":"$HEAD_SHA"},
  {"run_number":4,"event":"push","conclusion":"success","head_sha":"$RELEASED"},
  {"run_number":3,"event":"push","conclusion":"failure","head_sha":"$RELEASED"}]}
JSON
}
release_render() { # release_render [env...]: runs ios-release-render.sh in the repository as run 5
  ( cd "$WORK/repo" && env PATH="$FAKES:$PATH" REPO=david-acm/hoss BUILD_NUMBER=5 "$@" \
      bash "$SCRIPTS/ios-release-render.sh" > "$WORK/out.txt" 2>&1; echo $? > "$WORK/exit" )
}
t_release_skips_the_render_for_ui_only_commits() {
  setup; release_repo src/Hoss.Ui/Pages/Game.razor src/Hoss.Ui/GameSession.cs; release_render
  [ "$(exit_code)" = 0 ] && [ "$(output render)" = false ] && grep -q 'skipped, straight to the signed build' "$GITHUB_STEP_SUMMARY" &&
    grep -q 'build 4' "$GITHUB_STEP_SUMMARY"
}
t_release_renders_when_a_startup_file_changed_and_lists_it() {
  setup; release_repo src/Hoss.Ui/Pages/Game.razor src/Hoss.Ui/Layout/MainLayout.razor; release_render
  [ "$(exit_code)" = 0 ] && [ "$(output render)" = true ] && grep -q 'runs before the signed build' "$GITHUB_STEP_SUMMARY" &&
    grep -qF -- "- \`src/Hoss.Ui/Layout/MainLayout.razor\`" "$GITHUB_STEP_SUMMARY" && ! grep -q 'Game.razor' "$GITHUB_STEP_SUMMARY"
}
t_release_renders_when_there_is_no_earlier_release() {
  setup; release_repo src/Hoss.Ui/Pages/Game.razor
  sed -i '/"run_number":4/d' "$FAKE_API/$RUNS_FILE"
  release_render
  [ "$(exit_code)" = 0 ] && [ "$(output render)" = true ] && grep -q 'no earlier successful release' "$GITHUB_STEP_SUMMARY"
}
t_release_renders_when_the_api_fails() {
  setup; release_repo src/Hoss.Ui/Pages/Game.razor; rm "$FAKE_API/$RUNS_FILE"; release_render
  [ "$(exit_code)" = 0 ] && [ "$(output render)" = true ] && grep -q 'could not be found' "$GITHUB_STEP_SUMMARY"
}
t_release_dispatch_always_renders_without_reading_the_api() {
  setup; release_repo src/Hoss.Ui/Pages/Game.razor; release_render REQUESTED=always
  [ "$(exit_code)" = 0 ] && [ "$(output render)" = true ] && ! grep -q '^gh ' "$FAKE_LOG"
}
t_release_dispatch_skip_skips_even_a_shell_change() {
  setup; release_repo src/Hoss.Shell/MauiProgram.cs; release_render REQUESTED=skip
  [ "$(exit_code)" = 0 ] && [ "$(output render)" = false ] && grep -q 'skip' "$GITHUB_STEP_SUMMARY"
}
t_release_dispatch_auto_is_the_default() {
  setup; release_repo src/Hoss.Shell/MauiProgram.cs; release_render REQUESTED=auto
  [ "$(exit_code)" = 0 ] && [ "$(output render)" = true ]
}
t_release_rejects_an_unknown_render_input() {
  setup; release_repo src/Hoss.Ui/Pages/Game.razor; release_render REQUESTED=sometimes; [ "$(exit_code)" != 0 ]
}
t_release_job_renders_only_when_plan_says_so() {
  # shellcheck disable=SC2016 # a Python expression, not shell
  setup; workflow_check 're.search(r"- name: 1\. iOS app renders.*\n        if: needs\.plan\.outputs\.render == .true.\n", jobs[mac[0]]) and "ios-release-render.sh" in jobs["plan"] and re.search(r"render: \$\{\{ steps\.render\.outputs\.render \}\}", jobs["plan"]) and "fetch-depth: 0" in jobs["plan"]'
}
t_release_dispatch_offers_auto_always_skip() {
  setup; workflow_check "re.search(r'workflow_dispatch:\n    inputs:\n      render:\n(?:        .*\n)*?        options: \[auto, always, skip\]\n        default: auto', text)"
}

# ── ios-shell.yml: on every PR, one stable check ("iOS shell result"), macOS only when needed ───────────────────────
SHELL_WORKFLOW="$HERE/../../.github/workflows/ios-shell.yml"
shell_check() { WORKFLOW="$SHELL_WORKFLOW" workflow_check "$1"; }
t_shell_runs_on_every_pull_request() {
  setup; shell_check "re.search(r'^on:\n  pull_request:\n    branches: \[main\]\n', text, re.M) and 'paths' not in text.split('jobs:')[0]"
}
t_shell_compile_and_render_run_only_when_needed() {
  # shellcheck disable=SC2016 # a Python expression, not shell
  setup; shell_check 're.search(r"if: \$\{\{ needs\.changes\.outputs\.compile == .true. \}\}", jobs["compile"]) and re.search(r"if: \$\{\{ needs\.changes\.outputs\.render == .true. \}\}", jobs["render"]) and "ios-render-needed.sh" in jobs["changes"] and "runs-on: ubuntu-latest" in jobs["changes"]'
}
t_shell_result_is_the_stable_check() {
  setup; shell_check "(lambda r: 'name: iOS shell result' in r and 'if: always()' in r and re.search(r'needs: \[changes, linux-build, compile\]', r) and 'ci-result.sh' in r and 'runs-on: ubuntu-latest' in r)(jobs['result'])"
}
t_shell_runs_no_macos_job_of_its_own() {
  # Its macOS work is in the called workflows, which run only when needed: no PR pays for macOS by default.
  setup; shell_check "mac == []"
}

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "ios-release: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
