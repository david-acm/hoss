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
  cat > "$FAKES/xcrun" <<'SH'
#!/usr/bin/env bash
echo "xcrun $*" >> "$FAKE_LOG"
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
  [ "$(exit_code)" = 0 ] && [ "$(output build_number)" = 42 ] && [ "$(output display_version)" = 1.0.1 ]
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

# ── ios-release.yml: one macOS job, signed build → upload ────────────────────────────────────────────────────────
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
t_release_checks_secrets_then_builds_then_uploads() {
  setup; workflow_check "(lambda j: 0 <= j.find('ios-release-secrets.sh') < j.find('./.github/actions/ios-signed-ipa') < j.find('testflight-upload.sh'))(jobs[mac[0]])"
}
t_release_runs_no_render_check() {
  # The render check was dropped (it cost about 60% of each release and only ever caught compile errors).
  setup; workflow_check "'render' not in text.lower() and 'simulator' not in text"
}
t_release_upload_never_runs_after_a_failed_step() {
  # Steps run in order and stop at the first failure: nothing in the job may opt out of that.
  setup; workflow_check "not re.search(r'always\(\)|failure\(\)|cancelled\(\)|continue-on-error', jobs[mac[0]])"
}
t_release_is_one_at_a_time_and_never_cancelled_once_started() {
  setup; workflow_check "re.search(r'^concurrency:\n  group: ios-release\n  cancel-in-progress: false', text, re.M) and 'cancel-in-progress: true' not in text"
}

# ── ios-compile-needed.sh ────────────────────────────────────────────────────────────────────────────────────────────
# compile: ios-shell.yml runs on every PR; only the PRs this says need it spend macOS minutes on the compile: a change
# that can break the iOS build (the shell, project/package/SDK files, NuGet config, the iOS pipeline). Hoss.Ui and
# Hoss.Shared are already compiled for the web; their iOS build is checked on main by the TestFlight release.
compile_needed() { printf '%s\n' "$@" > "$WORK/files"; run ios-compile-needed.sh < "$WORK/files"; output compile; }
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
t_compile_runs_for_the_ios_pipeline() {
  setup; [ "$(compile_needed .github/workflows/ios-shell.yml)" = true ] && [ "$(compile_needed .github/actions/ios-signed-ipa/action.yml)" = true ] &&
  [ "$(compile_needed .github/scripts/ios-version.sh)" = true ] && [ "$(compile_needed .github/actions/setup-maui/action.yml)" = true ] &&
  [ "$(compile_needed .github/scripts/select-xcode.sh)" = true ]
}
t_compile_skipped_for_server_docs_and_other_changes() {
  setup; [ "$(compile_needed src/Hoss/Features/PlayCard/PlayCardDecider.cs src/Hoss.Web/Program.cs docs/ios-release.md \
    tests/Hoss.Tests/Domain/TrumpsShould.cs .github/workflows/ci.yml .github/scripts/deploy-plan.sh \
    .github/workflows/mac-runner-retry.yml .github/scripts/mac-runner.sh)" = false ]
}
t_compile_runs_when_the_file_list_is_empty() { setup; : > "$WORK/files"; run ios-compile-needed.sh < "$WORK/files"; [ "$(output compile)" = true ]; }
t_compile_says_nothing_about_a_render() { setup; compile_needed src/Hoss.Shell/MauiProgram.cs > /dev/null; ! grep -q render "$GITHUB_OUTPUT"; }

# ── iOS shell's production server address ────────────────────────────────────────────────────────────────────────────
t_shell_uses_the_public_domain_by_default() {
  setup
  grep -Eq '<HossApiAddress Condition="[^"]+">https://playhoss\.app</HossApiAddress>' "$HERE/../../src/Hoss.Shell/Hoss.Shell.csproj" &&
  ! grep -q '<HossApiAddress Condition="[^"]+">https://.*azurecontainerapps\.io' "$HERE/../../src/Hoss.Shell/Hoss.Shell.csproj"
}

# ── ios-shell.yml: on every PR, one stable check ("iOS shell result"), macOS only when needed ───────────────────────
SHELL_WORKFLOW="$HERE/../../.github/workflows/ios-shell.yml"
shell_check() { WORKFLOW="$SHELL_WORKFLOW" workflow_check "$1"; }
t_shell_runs_on_every_pull_request() {
  setup; shell_check "re.search(r'^on:\n  pull_request:\n    branches: \[main\]\n', text, re.M) and 'paths' not in text.split('jobs:')[0]"
}
t_shell_compile_runs_only_when_needed() {
  # shellcheck disable=SC2016 # a Python expression, not shell
  setup; shell_check 're.search(r"if: \$\{\{ needs\.changes\.outputs\.compile == .true. \}\}", jobs["compile"]) and "render" not in jobs and "ios-render" not in text and "ios-compile-needed.sh" in jobs["changes"] and "runs-on: ubuntu-latest" in jobs["changes"]'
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
