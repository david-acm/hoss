#!/usr/bin/env bash
# Tests for where a change shipped (docs/release-notes.md): the one upserted comment and the label on each pull request
# and the issues it closes (.github/scripts/release-links.sh), the GitHub pre-release per TestFlight build and its state
# (testflight-github.sh), TestFlight's "What to Test" and beta app description through the App Store Connect API
# (asc-test-info.sh), and the wiring of testflight-status.yml, deploy.yml and ci.yml. Fake gh and curl (python3) keep
# their state in a temp dir; no GitHub, no Apple account.
# Run: bash tests/scripts/release-links.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SCRIPTS="$ROOT/.github/scripts"
WORKFLOWS="$ROOT/.github/workflows"
PASS=0; FAILED=0
WORK=""

setup() {
  WORK="$(mktemp -d)"; mkdir -p "$WORK/fakes" "$WORK/gh" "$WORK/asc"
  export FAKE_LOG="$WORK/calls.log" FAKE_GH="$WORK/gh" FAKE_ASC="$WORK/asc" GITHUB_OUTPUT="$WORK/github_output" \
    GITHUB_STEP_SUMMARY="$WORK/summary" FAKE_GH_FAIL="" FAKE_CURL_FAIL=""
  : > "$FAKE_LOG"; : > "$GITHUB_OUTPUT"; : > "$GITHUB_STEP_SUMMARY"; : > "$WORK/out.txt"
  # gh api [-X METHOD] <path> [--input file] [--paginate] [-f/-F k=v]: issues' comments and labels, repo labels,
  # releases, and graphql's closingIssuesReferences, all in JSON files under $FAKE_GH. FAKE_GH_FAIL (a regex on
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
method, path, body, fields = "GET", None, None, {}
i = 1
while i < len(args):
    a = args[i]
    if a in ("-X", "--method"): method = args[i + 1]; i += 2
    elif a == "--input": body = json.load(open(args[i + 1])); i += 2
    elif a in ("-f", "-F", "--raw-field", "--field"): k, v = args[i + 1].split("=", 1); fields[k] = v; i += 2
    elif a.startswith("-"): i += 1
    else: path = a; i += 1
if path == "graphql" and method == "GET": method = "POST"
with open(os.environ["FAKE_LOG"], "a") as log:
    log.write(f"{method} {path}" + (f" {json.dumps(body)}" if body is not None else "") + (f" {json.dumps(fields)}" if fields and path != "graphql" else "") + "\n")
fail = os.environ.get("FAKE_GH_FAIL", "")
if fail and re.search(fail, f"{method} {path}"):
    print("gh: Server Error (HTTP 500)", file=sys.stderr); sys.exit(1)
def out(v): print(json.dumps(v)); sys.exit(0)
def notfound(): print("gh: Not Found (HTTP 404)", file=sys.stderr); sys.exit(1)
if path == "graphql":
    n = int(fields.get("number", "0"))
    closes = load("closes", {}).get(str(n))
    if closes is None and str(n) in load("not_prs", {}): print("gh: Could not resolve to a PullRequest", file=sys.stderr); sys.exit(1)
    out({"data": {"repository": {"pullRequest": {"closingIssuesReferences": {"nodes": [{"number": c} for c in (closes or [])]}}}}})
m = re.match(r"repos/[^/]+/[^/]+/(.*)$", path); rest = m.group(1)
comments, labels = load("comments", {}), load("labels", {})
if (m := re.match(r"issues/(\d+)/comments$", rest)):
    n = m.group(1)
    if method == "GET": out(comments.get(n, []))
    nid = 1000 + sum(len(v) for v in comments.values())
    c = {"id": nid, "body": body["body"], "user": {"login": "github-actions[bot]", "type": "Bot"}}
    comments.setdefault(n, []).append(c); save("comments", comments); out(c)
if (m := re.match(r"issues/comments/(\d+)$", rest)) and method == "PATCH":
    for v in comments.values():
        for c in v:
            if c["id"] == int(m.group(1)): c["body"] = body["body"]; save("comments", comments); out(c)
    notfound()
if (m := re.match(r"issues/(\d+)/labels$", rest)):
    n = m.group(1)
    if method == "GET": out([{"name": x} for x in labels.get(n, [])])
    labels.setdefault(n, []); labels[n] += [x for x in body["labels"] if x not in labels[n]]; save("labels", labels)
    out([{"name": x} for x in labels[n]])
if (m := re.match(r"labels/(.+)$", rest)) and method == "GET":
    name = urllib.parse.unquote(m.group(1))
    if name in load("repo_labels", []): out({"name": name})
    notfound()
if rest == "labels" and method == "POST":
    rl = load("repo_labels", []); rl.append(body["name"]); save("repo_labels", rl); out(body)
releases = load("releases", [])
if (m := re.match(r"releases/tags/(.+)$", rest)):
    for r in releases:
        if r["tag_name"] == m.group(1): out(r)
    notfound()
if rest == "releases" and method == "POST":
    r = dict(body); r["id"] = 7000 + len(releases); r["html_url"] = f"https://github.com/r/releases/tag/{body['tag_name']}"
    releases.append(r); save("releases", releases); out(r)
if (m := re.match(r"releases/(\d+)$", rest)) and method == "PATCH":
    for r in releases:
        if r["id"] == int(m.group(1)): r.update(body); save("releases", releases); out(r)
    notfound()
print(f"fake gh: unexpected {method} {path}", file=sys.stderr); sys.exit(99)
PY
  # curl [-X METHOD] -H @<auth file> [--data @file] <url>: App Store Connect. State in $FAKE_ASC: apps.json,
  # app_locs.json (betaAppLocalizations), builds.json (a list of answers, one per call; the last repeats),
  # build_locs.json (betaBuildLocalizations). FAKE_CURL_FAIL (a regex on "METHOD path") answers an error.
  cat > "$WORK/fakes/curl" <<'PY'
#!/usr/bin/env python3
import json, os, re, shutil, sys
d = os.environ["FAKE_ASC"]
def load(n, default):
    p = os.path.join(d, n + ".json")
    return json.load(open(p)) if os.path.exists(p) else default
def save(n, v): json.dump(v, open(os.path.join(d, n + ".json"), "w"))
args = sys.argv[1:]; method, body, url = "GET", None, args[-1]
i = 0
while i < len(args) - 1:
    a = args[i]
    if a == "-X": method = args[i + 1]; i += 2
    elif a in ("--data", "--data-binary", "-d"): body = json.load(open(args[i + 1][1:])); method = "POST" if method == "GET" else method; i += 2
    elif a == "-H":
        if args[i + 1].startswith("@"): shutil.copy(args[i + 1][1:], os.path.join(d, "last-auth"))
        i += 2
    else: i += 1
path = re.sub(r"^https://api\.appstoreconnect\.apple\.com/v1/", "", url)
with open(os.environ["FAKE_LOG"], "a") as log: log.write(f"curl {method} {path}" + (f" {json.dumps(body)}" if body else "") + "\n")
fail = os.environ.get("FAKE_CURL_FAIL", "")
if fail and re.search(fail, f"{method} {path}"):
    print(json.dumps({"errors": [{"status": "403", "detail": "The API key in use does not allow this request"}]})); sys.exit(22)
def out(v): print(json.dumps(v)); sys.exit(0)
if path.startswith("apps?"): out(load("apps", {"data": []}))
if re.match(r"apps/[^/]+/betaAppLocalizations", path) and method == "GET": out({"data": load("app_locs", [])})
if path == "betaAppLocalizations" and method == "POST":
    locs = load("app_locs", []); new = {"id": "APPLOC-NEW", "attributes": body["data"]["attributes"]}; locs.append(new); save("app_locs", locs); out({"data": new})
if (m := re.match(r"betaAppLocalizations/(.+)$", path)) and method == "PATCH":
    locs = load("app_locs", [])
    for l in locs:
        if l["id"] == m.group(1): l["attributes"].update(body["data"]["attributes"]); save("app_locs", locs); out({"data": l})
if path.startswith("builds?"):
    answers = load("builds", [{"data": []}]); n = load("builds_calls", 0); save("builds_calls", n + 1)
    out(answers[min(n, len(answers) - 1)])
if re.match(r"builds/[^/]+/betaBuildLocalizations", path) and method == "GET": out({"data": load("build_locs", [])})
if path == "betaBuildLocalizations" and method == "POST":
    locs = load("build_locs", []); new = {"id": "BLOC-NEW", "attributes": body["data"]["attributes"]}; locs.append(new); save("build_locs", locs); out({"data": new})
if (m := re.match(r"betaBuildLocalizations/(.+)$", path)) and method == "PATCH":
    locs = load("build_locs", [])
    for l in locs:
        if l["id"] == m.group(1): l["attributes"].update(body["data"]["attributes"]); save("build_locs", locs); out({"data": l})
print(f"fake curl: unexpected {method} {path}", file=sys.stderr); sys.exit(22)
PY
  chmod +x "$WORK/fakes/gh" "$WORK/fakes/curl"
}

run() { # run <script> [args...] -- [env...]: output in $WORK/out.txt, exit code in $WORK/exit
  local script="$1"; shift; local args=()
  while [ $# -gt 0 ] && [ "$1" != -- ]; do args+=("$1"); shift; done; [ $# -gt 0 ] && shift
  env PATH="$WORK/fakes:$PATH" HOME="$WORK/home" "$@" bash "$SCRIPTS/$script" "${args[@]}" > "$WORK/out.txt" 2>&1; echo $? > "$WORK/exit"
}
exit_code() { cat "$WORK/exit"; }
out() { cat "$WORK/out.txt"; }
output() { grep "^$1=" "$GITHUB_OUTPUT" | tail -1 | cut -d= -f2-; }
comment_of() { jq -r --arg n "$1" '.[$n] // [] | map(select(.body | contains("<!-- hoss-release-status -->"))) | .[0].body // empty' "$FAKE_GH/comments.json" 2>/dev/null; }
comments_count() { jq -r --arg n "$1" '.[$n] // [] | length' "$FAKE_GH/comments.json" 2>/dev/null || echo 0; }
labels_of() { jq -r --arg n "$1" '.[$n] // [] | join(" ")' "$FAKE_GH/labels.json" 2>/dev/null; }

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; [ -z "$WORK" ] || { sed 's/^/    | /' "$WORK/out.txt"; sed 's/^/    log| /' "$FAKE_LOG"; }; fi
  [ -z "$WORK" ] || rm -rf "$WORK"; WORK=""
}

# ── release-links.sh ────────────────────────────────────────────────────────────────────────────────────────────────
links() { run release-links.sh -- REPO=david-acm/hoss "$@"; }
# shellcheck disable=SC2016 # backticks are markdown
prod_line='deployed by [CD - Deploy run 88](https://github.com/r/runs/1) · 2026-12-14 15:02 UTC · `abc1234`'
tf_line='[1.0 (build 42)](https://github.com/r/releases/tag/testflight-build-42) · uploaded, Apple is processing it'

t_links_posts_one_comment_with_the_channel_line() {
  setup; links CHANNEL=prod PRS="153" LINE="$prod_line"
  [ "$(exit_code)" = 0 ] && [ "$(comments_count 153)" = 1 ] && comment_of 153 | grep -qF "**Production:** $prod_line" &&
    comment_of 153 | grep -qF '<!-- release:prod -->'
}
t_links_adds_the_channel_label_and_creates_it_once() {
  setup; links CHANNEL=testflight PRS="152 153" LINE="$tf_line"
  [ "$(exit_code)" = 0 ] && [ "$(labels_of 152)" = released:testflight ] && [ "$(labels_of 153)" = released:testflight ] &&
    [ "$(grep -c '^POST repos/david-acm/hoss/labels ' "$FAKE_LOG")" = 1 ]
}
t_links_edits_the_same_comment_in_place() {
  setup; links CHANNEL=testflight PRS="153" LINE="$tf_line"
  links CHANNEL=testflight PRS="153" LINE="${tf_line/uploaded, Apple is processing it/ready for testers}"
  [ "$(exit_code)" = 0 ] && [ "$(comments_count 153)" = 1 ] && comment_of 153 | grep -q "ready for testers" &&
    ! comment_of 153 | grep -q "processing it" && grep -q '^PATCH repos/david-acm/hoss/issues/comments/' "$FAKE_LOG"
}
t_links_keeps_the_other_channels_line() {
  setup; links CHANNEL=testflight PRS="153" LINE="$tf_line"; links CHANNEL=prod PRS="153" LINE="$prod_line"
  [ "$(exit_code)" = 0 ] && [ "$(comments_count 153)" = 1 ] && python3 - "$(comment_of 153)" <<'PY'
import sys
b = sys.argv[1]
assert b.count("**Production:**") == 1 and b.count("**TestFlight:**") == 1, b
assert b.index("**Production:**") < b.index("**TestFlight:**"), b   # production first, whatever came first
PY
}
t_links_ignores_a_comment_a_person_wrote_with_the_marker() {
  setup
  printf '{"153":[{"id":5,"body":"quoting <!-- hoss-release-status -->","user":{"login":"someone","type":"User"}}]}' > "$FAKE_GH/comments.json"
  links CHANNEL=prod PRS="153" LINE="$prod_line"
  [ "$(exit_code)" = 0 ] && [ "$(comments_count 153)" = 2 ] && [ "$(jq -r '."153"[0].body' "$FAKE_GH/comments.json")" = "quoting <!-- hoss-release-status -->" ]
}
t_links_reaches_the_issues_a_pr_closes() {
  setup; printf '{"153":[150,151]}' > "$FAKE_GH/closes.json"
  links CHANNEL=testflight PRS="153" LINE="$tf_line"
  [ "$(exit_code)" = 0 ] && comment_of 150 | grep -qF "$tf_line" && comment_of 150 | grep -q "(via #153)" &&
    comment_of 151 | grep -q "(via #153)" && [ "$(labels_of 150)" = released:testflight ] && ! comment_of 153 | grep -q "via #"
}
t_links_skips_prs_already_labelled_when_asked() {
  setup; printf '{"152":["released:prod"]}' > "$FAKE_GH/labels.json"
  links CHANNEL=prod PRS="152 153" LINE="$prod_line" SKIP_LABELLED=true
  [ "$(exit_code)" = 0 ] && [ "$(comments_count 152)" = 0 ] && [ "$(comments_count 153)" = 1 ]
}
t_links_warns_and_goes_on_when_github_refuses() {
  # A link that cannot be written never fails the release it describes.
  setup; FAKE_GH_FAIL='issues/152/' links CHANNEL=prod PRS="152 153" LINE="$prod_line"
  [ "$(exit_code)" = 0 ] && out | grep -q '::warning' && out | grep -q 152 && [ "$(comments_count 153)" = 1 ]
}
t_links_does_nothing_without_prs() {
  setup; links CHANNEL=prod PRS="" LINE="$prod_line"
  [ "$(exit_code)" = 0 ] && ! grep -q 'POST\|PATCH' "$FAKE_LOG"
}
t_links_rejects_an_unknown_channel_or_bad_pr() {
  setup; links CHANNEL=staging PRS="1" LINE=x; local a; a="$(exit_code)"
  links CHANNEL=prod PRS="1;rm" LINE=x; local b; b="$(exit_code)"
  [ "$a" != 0 ] && [ "$b" != 0 ]
}
t_links_lists_what_it_updated_in_the_summary() {
  setup; printf '{"153":[150]}' > "$FAKE_GH/closes.json"; links CHANNEL=prod PRS="153" LINE="$prod_line"
  grep -q '#153' "$GITHUB_STEP_SUMMARY" && grep -q '#150' "$GITHUB_STEP_SUMMARY"
}

# ── testflight-github.sh ────────────────────────────────────────────────────────────────────────────────────────────
SHA=0123456789abcdef0123456789abcdef01234567
tf() { # tf <mode> [env...]
  local mode="$1"; shift
  printf '### What'\''s new\n- **Swapping asks for trump.** Your ask starts on trump.\n\n### Pull requests\n- #153 Hoss swap\n' > "$WORK/notes.md"
  run testflight-github.sh "$mode" -- REPO=david-acm/hoss BUILD_NUMBER=42 DISPLAY_VERSION=1.0 HEAD_SHA="$SHA" NOTES_FILE="$WORK/notes.md" \
    PRS="153" PREVIOUS_BUILD=41 RUN_URL=https://github.com/r/runs/9 "$@"
}
release_body() { jq -r '.[0].body' "$FAKE_GH/releases.json"; }

t_tf_announce_creates_a_prerelease_on_the_built_commit() {
  setup; tf announce
  [ "$(exit_code)" = 0 ] && jq -e --arg sha "$SHA" '.[0] | .tag_name == "testflight-build-42" and .target_commitish == $sha
      and .prerelease == true and .name == "TestFlight 1.0 (build 42)" and .make_latest == "false"' "$FAKE_GH/releases.json" >/dev/null &&
    release_body | grep -q "Swapping asks for trump" && release_body | grep -qi "processing" && release_body | grep -q "build 41" &&
    [ "$(output release_url)" = "https://github.com/r/releases/tag/testflight-build-42" ]
}
t_tf_announce_links_the_prs_with_the_build_and_its_state() {
  setup; tf announce
  [ "$(exit_code)" = 0 ] && comment_of 153 | grep -qF "**TestFlight:** [1.0 (build 42)](https://github.com/r/releases/tag/testflight-build-42)" &&
    comment_of 153 | grep -qi "uploaded" && [ "$(labels_of 153)" = released:testflight ]
}
t_tf_announce_again_updates_the_same_release() {
  setup; tf announce; tf announce
  [ "$(exit_code)" = 0 ] && [ "$(jq length "$FAKE_GH/releases.json")" = 1 ] && grep -q '^PATCH repos/david-acm/hoss/releases/7000' "$FAKE_LOG"
}
state() { tf state "$@"; }
t_tf_state_ready() {
  setup; tf announce; state CHECK_RESULT=success PROCESSING_STATE=VALID BETA_STATE=READY_FOR_BETA_TESTING
  [ "$(exit_code)" = 0 ] && release_body | grep -qi "ready for testers" && ! release_body | grep -qi "processing it" &&
    release_body | grep -q "Swapping asks for trump" && comment_of 153 | grep -qi "ready for testers" && [ "$(comments_count 153)" = 1 ]
}
t_tf_state_failed_processing() {
  setup; tf announce; state CHECK_RESULT=failure PROCESSING_STATE=INVALID
  [ "$(exit_code)" = 0 ] && release_body | grep -qi "failed" && comment_of 153 | grep -q "INVALID"
}
t_tf_state_still_processing() {
  setup; tf announce; state CHECK_RESULT=failure PROCESSING_STATE=PROCESSING
  [ "$(exit_code)" = 0 ] && release_body | grep -qi "still processing"
}
t_tf_state_export_compliance() {
  setup; tf announce; state CHECK_RESULT=failure PROCESSING_STATE=VALID BETA_STATE=MISSING_EXPORT_COMPLIANCE
  [ "$(exit_code)" = 0 ] && release_body | grep -qi "export compliance"
}
t_tf_state_unknown_when_the_check_never_reported() {
  setup; tf announce; state CHECK_RESULT=skipped
  [ "$(exit_code)" = 0 ] && release_body | grep -qi "unknown" && release_body | grep -qF "https://github.com/r/runs/9"
}
t_tf_never_fails_when_github_refuses() {
  setup; FAKE_GH_FAIL='releases' tf announce
  [ "$(exit_code)" = 0 ] && out | grep -q '::warning' && comment_of 153 | grep -q "build 42"
}
t_tf_rejects_a_bad_build_number() { setup; tf announce BUILD_NUMBER=x; [ "$(exit_code)" != 0 ]; }

# ── asc-test-info.sh ────────────────────────────────────────────────────────────────────────────────────────────────
KEY_ID=ABCDE12345
ISSUER=69a6de7e-0000-47e3-e053-5b8c7c11a4d1
make_key() { openssl ecparam -name prime256v1 -genkey -noout 2>/dev/null | openssl pkcs8 -topk8 -nocrypt -out "$WORK/key.p8"; }
ready_asc() {
  make_key
  printf '{"data":[{"id":"APP1"}]}' > "$FAKE_ASC/apps.json"
  printf '[{"data":[{"id":"BUILD1","attributes":{"version":"42","processingState":"PROCESSING"}}]}]' > "$FAKE_ASC/builds.json"
  printf 'Play a few hands with bots.\n' > "$WORK/description.txt"
}
info() {
  run asc-test-info.sh -- ASC_KEY_ID="$KEY_ID" ASC_ISSUER_ID="$ISSUER" ASC_API_KEY_P8="$(cat "$WORK/key.p8")" BUNDLE_ID=com.davidacm.hoss \
    BUILD_NUMBER=42 WHATS_NEW_B64="$(printf 'WHAT'\''S NEW\n• Swapping asks for trump' | base64 -w0)" DESCRIPTION_FILE="$WORK/description.txt" \
    POLL_SECONDS=0 "$@"
}
build_whats_new() { jq -r '.[0].attributes.whatsNew' "$FAKE_ASC/build_locs.json"; }

t_info_creates_whats_new_for_the_build() {
  setup; ready_asc; info
  [ "$(exit_code)" = 0 ] && build_whats_new | grep -q "Swapping asks for trump" && [ "$(jq -r '.[0].attributes.locale' "$FAKE_ASC/build_locs.json")" = en-US ] &&
    grep -q 'curl POST betaBuildLocalizations .*"builds".*"BUILD1"' "$FAKE_LOG" && [ "$(output whats_new_set)" = true ]
}
t_info_patches_an_existing_whats_new() {
  setup; ready_asc; printf '[{"id":"BLOC1","attributes":{"locale":"en-US","whatsNew":"old"}}]' > "$FAKE_ASC/build_locs.json"; info
  [ "$(exit_code)" = 0 ] && grep -q 'curl PATCH betaBuildLocalizations/BLOC1' "$FAKE_LOG" && build_whats_new | grep -q "Swapping" &&
    ! grep -q 'curl POST betaBuildLocalizations' "$FAKE_LOG"
}
t_info_waits_until_apple_lists_the_build() {
  setup; ready_asc
  printf '[{"data":[]},{"data":[]},{"data":[{"id":"BUILD1","attributes":{"version":"42","processingState":"PROCESSING"}}]}]' > "$FAKE_ASC/builds.json"
  info
  [ "$(exit_code)" = 0 ] && [ "$(cat "$FAKE_ASC/builds_calls.json")" = 3 ] && build_whats_new | grep -q "Swapping"
}
t_info_warns_when_the_build_never_shows() {
  setup; ready_asc; printf '[{"data":[]}]' > "$FAKE_ASC/builds.json"; info WAIT_SECONDS=0
  [ "$(exit_code)" = 0 ] && out | grep -q '::warning' && [ "$(output whats_new_set)" = false ]
}
t_info_sets_the_beta_app_description_and_feedback_email() {
  setup; ready_asc; printf '[{"id":"ALOC1","attributes":{"locale":"en-US","description":"old","feedbackEmail":null}}]' > "$FAKE_ASC/app_locs.json"
  info FEEDBACK_EMAIL=tester@example.com
  [ "$(exit_code)" = 0 ] && grep -q 'curl PATCH betaAppLocalizations/ALOC1' "$FAKE_LOG" &&
    [ "$(jq -r '.[0].attributes.description' "$FAKE_ASC/app_locs.json")" = "Play a few hands with bots." ] &&
    [ "$(jq -r '.[0].attributes.feedbackEmail' "$FAKE_ASC/app_locs.json")" = tester@example.com ]
}
t_info_leaves_an_unchanged_description_alone() {
  setup; ready_asc; printf '[{"id":"ALOC1","attributes":{"locale":"en-US","description":"Play a few hands with bots.","feedbackEmail":null}}]' > "$FAKE_ASC/app_locs.json"
  info
  [ "$(exit_code)" = 0 ] && ! grep -q 'betaAppLocalizations/ALOC1' "$FAKE_LOG"
}
t_info_creates_the_app_localization_when_missing() {
  setup; ready_asc; info
  [ "$(exit_code)" = 0 ] && grep -q 'curl POST betaAppLocalizations .*"apps".*"APP1"' "$FAKE_LOG"
}
t_info_warns_and_succeeds_when_apple_refuses() {
  # An upload that worked is never failed by its notes: a refused write (a key role too low) is a warning.
  setup; ready_asc; FAKE_CURL_FAIL='betaBuildLocalizations|betaAppLocalizations' info
  [ "$(exit_code)" = 0 ] && out | grep -q '::warning' && out | grep -qi 'App Manager' && [ "$(output whats_new_set)" = false ]
}
t_info_warns_without_a_key() {
  setup; ready_asc; info ASC_API_KEY_P8=
  [ "$(exit_code)" = 0 ] && out | grep -q '::warning' && ! grep -q curl "$FAKE_LOG"
}
t_info_skips_whats_new_without_notes() {
  setup; ready_asc; info WHATS_NEW_B64=
  [ "$(exit_code)" = 0 ] && ! grep -q 'betaBuildLocalizations' "$FAKE_LOG" && grep -q 'betaAppLocalizations' "$FAKE_LOG"
}
t_info_never_prints_the_key_or_token() {
  setup; ready_asc; FAKE_CURL_FAIL='.' info
  local token; token="$(sed -n 's/^Authorization: Bearer //p' "$FAKE_ASC/last-auth" 2>/dev/null)"
  ! out | grep -q "PRIVATE KEY" && { [ -z "$token" ] || ! out | grep -qF "$token"; }
}
t_info_caps_whats_new_at_4000_characters() {
  setup; ready_asc; info WHATS_NEW_B64="$(python3 -c 'print("x" * 5000)' | base64 -w0)"
  [ "$(exit_code)" = 0 ] && [ "$(build_whats_new | tr -d '\n' | wc -c)" -le 4000 ]
}

# ── The workflows ───────────────────────────────────────────────────────────────────────────────────────────────────
# job_check <workflow> <python expression>: `text` (the file) and `jobs` (job id -> its lines) are in scope.
job_check() {
  python3 - "$WORKFLOWS/$1" "$2" > "$WORK/out.txt" 2>&1 <<'PY'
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
def perms(job):
    m = re.search(r'^    permissions:\n((?:      .*\n?)+)', jobs[job], re.M)
    return dict(re.findall(r'^      ([a-z-]+): (\w+)', m.group(1), re.M)) if m else None
try: ok = bool(eval("(" + sys.argv[2] + ")"))
except Exception as e: ok = False; print('error:', repr(e))
if not ok: print('expected:', sys.argv[2]); print('jobs:', list(jobs))
sys.exit(0 if ok else 1)
PY
}
t_status_announces_with_only_github_write_permissions() {
  setup; job_check testflight-status.yml "perms('announce') == {'contents': 'write', 'issues': 'write', 'pull-requests': 'write', 'actions': 'read'}
    and 'environment:' not in jobs['announce'] and 'release-notes.sh' in jobs['announce'] and 'testflight-github.sh announce' in jobs['announce']
    and 'fetch-depth: 0' in jobs['announce']"
}
t_status_sets_test_info_in_the_key_environment() {
  setup; job_check testflight-status.yml "'environment: testflight-status' in jobs['check'] and jobs['check'].count('asc-test-info.sh') == 2
    and jobs['check'].find('asc-test-info.sh') < jobs['check'].find('asc-build-check.sh') < jobs['check'].rfind('asc-test-info.sh')
    and perms('check') in (None, {'contents': 'read'})"
}
t_status_reports_the_final_state_whatever_the_check_did() {
  setup; job_check testflight-status.yml "'testflight-github.sh state' in jobs['report'] and '!cancelled()' in jobs['report']
    and 'needs.check.result' in jobs['report'] and 'environment:' not in jobs['report']
    and perms('report') == {'contents': 'write', 'issues': 'write', 'pull-requests': 'write'}"
}
t_status_default_permissions_stay_read_only() {
  setup; job_check testflight-status.yml "re.search(r'^permissions:\n  contents: read\n', text, re.M)"
}
t_deploy_links_prs_after_prod_rolled() {
  setup; job_check deploy.yml "'release-links.sh' in jobs['released'] and 'needs: deploy' in jobs['released']
    and \"needs.deploy.outputs.fqdn != ''\" in jobs['released'] and \"inputs.image_tag == ''\" in jobs['released']
    and perms('released') == {'contents': 'read', 'actions': 'read', 'issues': 'write', 'pull-requests': 'write'}
    and 'id-token' not in str(perms('released'))"
}
t_ci_checks_the_notes_in_its_own_job() {
  setup; job_check ci.yml "'release-notes-check.sh' in jobs['release-notes'] and 'release-notes.test.sh' in jobs['build-test']
    and 'release-links.test.sh' in jobs['build-test']"
}

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "release-links.test.sh: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
