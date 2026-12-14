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
ready_repo() { gated_environment testflight-approval 1; gated_environment testflight 0; gated_environment ios-signing 0; }
plan() { run ios-release-plan.sh REPO=david-acm/hoss ASC_KEY_ID="$KEY_ID" ASC_ISSUER_ID="$ISSUER" IOS_BUNDLE_ID="$BUNDLE" "$@"; }
open_environment() { # open_environment <name>: exists, deploys from any branch
  printf '{"name":"%s","protection_rules":[{"type":"required_reviewers"}],"deployment_branch_policy":null}' "$1" \
    > "$FAKE_API/repos_david-acm_hoss_environments_$1.json"
}

t_plan_passes_when_the_three_environments_are_set_up() {
  setup; ready_repo; plan
  [ "$(exit_code)" = 0 ] && [ "$(output bundle_id)" = "$BUNDLE" ] && grep -q TestFlight "$GITHUB_STEP_SUMMARY" &&
  grep -q "testflight-approval" "$GITHUB_STEP_SUMMARY"
}
t_plan_passes_while_testflight_still_has_its_old_reviewer() {
  # The changeover: testflight-approval is set up first, testflight's reviewer is removed afterwards.
  setup; ready_repo; gated_environment testflight 1; plan
  [ "$(exit_code)" = 0 ]
}
t_plan_fails_closed_when_the_approval_environment_is_missing() {
  setup; gated_environment testflight 0; gated_environment ios-signing 0; plan
  [ "$(exit_code)" != 0 ] && out | grep -q "Environment 'testflight-approval' does not exist" &&
  out | grep -q "required reviewer" && grep -q "testflight-approval" "$GITHUB_STEP_SUMMARY"
}
t_plan_fails_closed_when_the_approval_environment_has_no_reviewer() {
  setup; ready_repo; gated_environment testflight-approval 0; plan
  [ "$(exit_code)" != 0 ] && out | grep -q "Environment 'testflight-approval' has no required reviewer"
}
t_plan_fails_closed_when_the_approval_environment_deploys_from_any_branch() {
  setup; ready_repo; open_environment testflight-approval; plan
  [ "$(exit_code)" != 0 ] && out | grep -q "Environment 'testflight-approval' must allow deployments from the branch main only"
}
t_plan_fails_closed_when_the_approval_branch_policy_admits_more_than_main() {
  setup; ready_repo
  printf '{"branch_policies":[{"name":"main","type":"branch"},{"name":"claude/*","type":"branch"}]}' \
    > "$FAKE_API/repos_david-acm_hoss_environments_testflight-approval_deployment-branch-policies.json"
  plan
  [ "$(exit_code)" != 0 ] && out | grep -q "testflight-approval"
}
t_plan_fails_closed_when_testflight_is_missing() {
  setup; gated_environment testflight-approval 1; gated_environment ios-signing 0; plan
  [ "$(exit_code)" != 0 ] && out | grep -q "Environment 'testflight' does not exist"
}
t_plan_fails_closed_when_testflight_deploys_from_any_branch() {
  # No reviewer any more, but the upload key still goes to main only.
  setup; ready_repo; open_environment testflight; plan
  [ "$(exit_code)" != 0 ] && out | grep -q "Environment 'testflight' must allow deployments from the branch main only"
}
t_plan_fails_closed_when_a_branch_policy_admits_more_than_main() {
  setup; ready_repo
  printf '{"branch_policies":[{"name":"main","type":"branch"},{"name":"claude/*","type":"branch"}]}' \
    > "$FAKE_API/repos_david-acm_hoss_environments_testflight_deployment-branch-policies.json"
  plan
  [ "$(exit_code)" != 0 ]
}
t_plan_fails_closed_when_ios_signing_is_missing_or_open() {
  setup; gated_environment testflight-approval 1; gated_environment testflight 0; plan; local a; a="$(exit_code)"
  ready_repo; open_environment ios-signing
  plan; local b; b="$(exit_code)"
  [ "$a" != 0 ] && [ "$b" != 0 ] && out | grep -q "ios-signing"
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

# ── ios-release.yml: who cancels what ────────────────────────────────────────────────────────────────────────────────
# A newer release run cancels an older one's plan, build, render check and approval wait; an approved upload is never
# cancelled and two never run at once (docs/ios-release.md#concurrency). GitHub cancels by concurrency group, so these
# pin the groups. wf <python expression>: evaluated with w = the parsed workflow, jobs = its jobs; prints the result.
WORKFLOW="$HERE/../../.github/workflows/ios-release.yml"
wf() {
  python3 - "$WORKFLOW" "$1" > "$WORK/out.txt" 2>&1 <<'PY'
import sys, yaml
w = yaml.safe_load(open(sys.argv[1])); jobs = w["jobs"]
def group(j): return (jobs[j].get("concurrency") or {}).get("group")
def cancels(j): return (jobs[j].get("concurrency") or {}).get("cancel-in-progress")
def needs(j): n = jobs[j].get("needs", []); return [n] if isinstance(n, str) else n
def env(j): e = jobs[j].get("environment"); return e.get("name") if isinstance(e, dict) else e
print(eval(sys.argv[2]))
PY
  cat "$WORK/out.txt"
}

t_workflow_has_no_workflow_level_concurrency() {
  # A workflow-level group would hold every newer run behind one waiting for approval.
  setup; [ "$(wf '"concurrency" in w')" = False ]
}
t_workflow_prepare_jobs_are_cancelled_by_a_newer_run() {
  setup
  for j in plan build render approve; do
    [ "$(wf "cancels('$j')")" = True ] || return 1
    [[ "$(wf "group('$j')")" == ios-release-prepare* ]] || return 1
  done
}
t_workflow_a_new_run_starting_cancels_an_older_approval_wait() {
  # plan and approve share a group: the newer run's plan cancels the older run's wait for the reviewer.
  setup; [ "$(wf "group('plan') == group('approve')")" = True ]
}
t_workflow_build_and_render_never_cancel_each_other() {
  # They run side by side in one run (and after plan): a shared group would cancel one with the other.
  setup; [ "$(wf "len({group('plan'), group('build'), group('render')}) == 3")" = True ]
}
t_workflow_approve_waits_for_a_green_build_and_render_in_its_own_environment() {
  setup
  [ "$(wf "sorted(needs('approve'))")" = "['build', 'plan', 'render']" ] && [ "$(wf "env('approve')")" = testflight-approval ] &&
  [ "$(wf "jobs['approve']['runs-on']")" = ubuntu-latest ] && [ "$(wf "'secrets.' in str(jobs['approve'])")" = False ]
}
t_workflow_upload_is_never_cancelled_and_runs_one_at_a_time() {
  setup
  [ "$(wf "group('testflight')")" = ios-release-upload ] && [ "$(wf "cancels('testflight')")" = False ] &&
  [ "$(wf "sum(1 for j in jobs if group(j) == 'ios-release-upload')")" = 1 ]
}
t_workflow_upload_needs_the_approval_and_holds_the_key() {
  setup; [ "$(wf "'approve' in needs('testflight')")" = True ] && [ "$(wf "env('testflight')")" = testflight ]
}
t_workflow_only_approve_and_upload_name_the_testflight_environments() {
  setup; [ "$(wf "sorted(j for j in jobs if str(env(j)).startswith('testflight'))")" = "['approve', 'testflight']" ]
}

# ── ios-render-needed.sh ─────────────────────────────────────────────────────────────────────────────────────────────
render_needed() { printf '%s\n' "$@" > "$WORK/files"; run ios-render-needed.sh < "$WORK/files"; output render; }
render_needed_from_stdin() { run ios-render-needed.sh < "$WORK/files"; output render; }
t_render_runs_when_the_shell_changes() { setup; [ "$(render_needed src/Hoss.Ui/Pages/Home.razor src/Hoss.Shell/MauiProgram.cs)" = true ]; }
t_render_runs_when_an_ios_workflow_changes() { setup; [ "$(render_needed .github/workflows/ios-build.yml)" = true ]; }
t_render_runs_when_setup_maui_changes() { setup; [ "$(render_needed .github/actions/setup-maui/action.yml)" = true ]; }
t_render_runs_when_the_render_check_changes() {
  setup; [ "$(render_needed .github/scripts/ios-render-check.sh)" = true ] && [ "$(render_needed .github/scripts/ios-screen-check.py)" = true ] &&
  [ "$(render_needed .github/scripts/select-xcode.sh)" = true ]
}
t_render_skipped_for_ui_shared_and_icon_changes() {
  setup; [ "$(render_needed src/Hoss.Ui/Pages/Game.razor src/Hoss.Shared/Domain/Card.cs src/Hoss.Web/wwwroot/icons/icon.svg)" = false ]
}
t_render_skipped_for_unrelated_scripts() { setup; [ "$(render_needed .github/scripts/deploy-plan.sh)" = false ]; }
t_render_runs_when_the_file_list_is_empty() { setup; : > "$WORK/files"; [ "$(render_needed_from_stdin)" = true ]; }

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "ios-release: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
