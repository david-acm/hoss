#!/usr/bin/env bash
# Tests for the release notes (docs/release-notes.md): the note check (.github/scripts/release-notes-check.sh, CI's
# "Release notes" job), the collector that turns the notes and pull requests between two commits into TestFlight's
# "What to Test" and a GitHub release body (release-notes.sh), and the search for the previous released commit
# (release-base.sh, fake gh). Throwaway git repositories; no GitHub, no .NET.
# Run: bash tests/scripts/release-notes.test.sh
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
SCRIPTS="$ROOT/.github/scripts"
PASS=0; FAILED=0
WORK=""

setup() {
  WORK="$(mktemp -d)"; mkdir -p "$WORK/fakes" "$WORK/api" "$WORK/out"
  export FAKE_LOG="$WORK/calls.log" FAKE_API="$WORK/api" GITHUB_OUTPUT="$WORK/github_output" GITHUB_STEP_SUMMARY="$WORK/summary"
  : > "$FAKE_LOG"; : > "$GITHUB_OUTPUT"; : > "$GITHUB_STEP_SUMMARY"; : > "$WORK/log"
  # gh api <path>: prints $FAKE_API/<path with / ? & = as _>.json, or fails like a 404 when there is no such file.
  cat > "$WORK/fakes/gh" <<'SH'
#!/usr/bin/env bash
echo "gh $*" >> "$FAKE_LOG"
[ "$1" = api ] || { echo "fake gh: unexpected: $*" >&2; exit 99; }
path=""; for a in "${@:2}"; do case "$a" in -*) ;; *) path="$a" ;; esac; done
f="$FAKE_API/$(printf '%s' "$path" | tr '/?&=' '____').json"
[ -f "$f" ] && cat "$f" && exit 0
echo "gh: Not Found (HTTP 404)" >&2; exit 1
SH
  chmod +x "$WORK/fakes/gh"
}

check() {
  local name="$1"; shift
  if "$@"; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; [ -z "$WORK" ] || sed 's/^/    | /' "$WORK/log" 2>/dev/null; fi
  cd "$ROOT" || exit 1
  [ -z "$WORK" ] || rm -rf "$WORK"; WORK=""
}
output() { grep "^$1=" "$GITHUB_OUTPUT" | tail -1 | cut -d= -f2-; }
says() { grep -q -- "$1" "$WORK/log"; }

# note <path> <id> <title> <audience> [testers] [body]: writes a note file.
note() {
  local path="$1" id="$2" title="$3" audience="$4" testers="${5:-}" body="${6:-One plain sentence for players.}"
  mkdir -p "$(dirname "$path")"
  { echo "---"; echo "id: $id"; echo "title: $title"; echo "audience: $audience"
    [ -z "$testers" ] || echo "testers: $testers"
    echo "---"; echo "$body"; } > "$path"
}

# ── release-notes-check.sh ──────────────────────────────────────────────────────────────────────────────────────────
notes_check() { (cd "$WORK" && bash "$SCRIPTS/release-notes-check.sh" "$@") > "$WORK/log" 2>&1; echo $? > "$WORK/exit"; }
exit_is() { [ "$(cat "$WORK/exit")" = "$1" ]; }

t_check_passes_a_good_player_note() {
  setup; note "$WORK/release-notes/2026-12-14-swap-asks-trump.md" 2026-12-14-swap-asks-trump "Swapping asks for trump" players
  notes_check release-notes; exit_is 0 && says "1 note"
}
t_check_passes_a_tester_note_with_how_to_test() {
  setup; note "$WORK/release-notes/2026-12-14-a.md" 2026-12-14-a "Faster deals" testers "Deal three hands in a row."
  notes_check release-notes; exit_is 0
}
t_check_passes_quoted_values() {
  setup; mkdir -p "$WORK/release-notes"
  printf -- '---\nid: "2026-12-14-q"\ntitle: '\''Bids: louder'\''\naudience: players\n---\nA sentence.\n' > "$WORK/release-notes/2026-12-14-q.md"
  notes_check release-notes; exit_is 0
}
t_check_passes_when_there_are_no_notes() { setup; notes_check release-notes; exit_is 0; }
t_check_fails_when_the_id_is_not_the_file_name() {
  setup; note "$WORK/release-notes/2026-12-14-a.md" 2026-12-14-b "Title" players
  notes_check release-notes; exit_is 1 && says "::error file=release-notes/2026-12-14-a.md" && says "id"
}
t_check_fails_a_badly_named_file() {
  setup; note "$WORK/release-notes/swap.md" swap "Title" players; note "$WORK/release-notes/2026-13-40-x.md" 2026-13-40-x "Title" players
  note "$WORK/release-notes/2026-12-14-Big_Name.md" 2026-12-14-Big_Name "Title" players
  notes_check release-notes; exit_is 1 && says "swap.md" && says "2026-13-40-x.md" && says "2026-12-14-Big_Name.md"
}
t_check_fails_an_unknown_audience() {
  setup; note "$WORK/release-notes/2026-12-14-a.md" 2026-12-14-a "Title" everyone
  notes_check release-notes; exit_is 1 && says "audience"
}
t_check_fails_a_missing_title() {
  setup; mkdir -p "$WORK/release-notes"
  printf -- '---\nid: 2026-12-14-a\naudience: players\n---\nBody.\n' > "$WORK/release-notes/2026-12-14-a.md"
  notes_check release-notes; exit_is 1 && says "title"
}
t_check_fails_an_unknown_key() {
  setup; note "$WORK/release-notes/2026-12-14-a.md" 2026-12-14-a "Title" players
  sed -i 's/^audience: players$/audience: players\npr: 153/' "$WORK/release-notes/2026-12-14-a.md"
  notes_check release-notes; exit_is 1 && says "pr"
}
t_check_fails_a_duplicate_key() {
  setup; note "$WORK/release-notes/2026-12-14-a.md" 2026-12-14-a "Title" players
  sed -i 's/^audience: players$/audience: players\ntitle: Again/' "$WORK/release-notes/2026-12-14-a.md"
  notes_check release-notes; exit_is 1 && says "twice"
}
t_check_fails_without_front_matter() {
  setup; mkdir -p "$WORK/release-notes"; echo "Just text." > "$WORK/release-notes/2026-12-14-a.md"
  notes_check release-notes; exit_is 1 && says "front matter"
}
t_check_fails_unclosed_front_matter() {
  setup; mkdir -p "$WORK/release-notes"; printf -- '---\nid: 2026-12-14-a\ntitle: T\naudience: players\nBody.\n' > "$WORK/release-notes/2026-12-14-a.md"
  notes_check release-notes; exit_is 1 && says "front matter"
}
t_check_fails_an_empty_body() {
  setup; mkdir -p "$WORK/release-notes"; printf -- '---\nid: 2026-12-14-a\ntitle: T\naudience: players\n---\n\n' > "$WORK/release-notes/2026-12-14-a.md"
  notes_check release-notes; exit_is 1 && says "body"
}
t_check_fails_pr_numbers_in_player_text() {
  setup; note "$WORK/release-notes/2026-12-14-a.md" 2026-12-14-a "Title (#153)" players
  note "$WORK/release-notes/2026-12-14-b.md" 2026-12-14-b "Title" players "" "Fixed in #154."
  notes_check release-notes; exit_is 1 && says "2026-12-14-a.md" && says "2026-12-14-b.md"
}
t_check_fails_a_long_title() {
  setup; note "$WORK/release-notes/2026-12-14-a.md" 2026-12-14-a "$(printf 'x%.0s' {1..61})" players
  notes_check release-notes; exit_is 1 && says "title"
}
t_check_fails_a_player_title_that_wraps_the_landing_card() {
  # The newest players' note is the What's new card's headline: a second line pushes the landing page down.
  setup; note "$WORK/release-notes/2026-12-26-a.md" 2026-12-26-a "$(printf 'x%.0s' {1..41})" players
  notes_check release-notes; exit_is 1 && says "title is 41 characters: keep it to 40"
}
t_check_passes_a_player_title_of_40() {
  setup; note "$WORK/release-notes/2026-12-26-a.md" 2026-12-26-a "$(printf 'x%.0s' {1..40})" players
  notes_check release-notes; exit_is 0
}
t_check_passes_a_longer_title_off_the_card() {
  # A testers' note is never on the card, and the players' notes from before the limit are no longer the newest.
  setup; note "$WORK/release-notes/2026-12-26-a.md" 2026-12-26-a "$(printf 'x%.0s' {1..60})" testers
  note "$WORK/release-notes/2026-12-16-b.md" 2026-12-16-b "$(printf 'x%.0s' {1..53})" players
  notes_check release-notes; exit_is 0
}
t_check_fails_a_comment_in_front_matter() {
  setup; note "$WORK/release-notes/2026-12-14-a.md" "2026-12-14-a      # = file name" "Title" players
  notes_check release-notes; exit_is 1 && says "comment"
}
t_check_fails_windows_line_endings() {
  setup; note "$WORK/release-notes/2026-12-14-a.md" 2026-12-14-a "Title" players; sed -i 's/$/\r/' "$WORK/release-notes/2026-12-14-a.md"
  notes_check release-notes; exit_is 1 && says "CRLF"
}
t_check_fails_a_file_that_is_not_a_note() {
  setup; note "$WORK/release-notes/2026-12-14-a.md" 2026-12-14-a "Title" players; echo x > "$WORK/release-notes/notes.txt"
  mkdir -p "$WORK/release-notes/sub"
  notes_check release-notes; exit_is 1 && says "notes.txt" && says "sub"
}
t_check_names_every_bad_file_and_counts_them() {
  setup; note "$WORK/release-notes/2026-12-14-a.md" 2026-12-14-a "Title" everyone; note "$WORK/release-notes/2026-12-14-b.md" 2026-12-14-x "Title" players
  note "$WORK/release-notes/2026-12-14-c.md" 2026-12-14-c "Title" players
  notes_check release-notes; exit_is 1 && says "2026-12-14-a.md" && says "2026-12-14-b.md" && ! says "file=release-notes/2026-12-14-c.md" && says "2 of 3"
}
# flag_note <path> <flag>: adds "flag: <flag>" after the audience line.
flag_note() { sed -i "s/^audience: \(.*\)$/audience: \1\nflag: $2/" "$1"; }
t_check_passes_a_flag_that_hoss_has() {
  setup; note "$WORK/release-notes/2026-12-15-hard-bots.md" 2026-12-15-hard-bots "Hard bots" players
  flag_note "$WORK/release-notes/2026-12-15-hard-bots.md" HardBot
  notes_check release-notes; exit_is 0
}
t_check_fails_a_flag_that_hoss_does_not_have() {
  setup; note "$WORK/release-notes/2026-12-15-a.md" 2026-12-15-a "Title" players; flag_note "$WORK/release-notes/2026-12-15-a.md" HardBots
  notes_check release-notes; exit_is 1 && says "flag 'HardBots'" && says "HossFeatures"
}
t_check_fails_a_flag_that_is_not_a_flag_name() {
  # Route is a constant in HossFeatures.cs but no flag.
  setup; note "$WORK/release-notes/2026-12-15-a.md" 2026-12-15-a "Title" players; flag_note "$WORK/release-notes/2026-12-15-a.md" Route
  notes_check release-notes; exit_is 1 && says "flag 'Route'"
}
t_check_fails_an_empty_flag() {
  setup; note "$WORK/release-notes/2026-12-15-a.md" 2026-12-15-a "Title" players; sed -i 's/^audience: players$/audience: players\nflag: ""/' "$WORK/release-notes/2026-12-15-a.md"
  notes_check release-notes; exit_is 1 && says "flag"
}
t_the_repository_notes_pass() {
  # Every note in this repository, as CI's "Release notes" job checks them.
  WORK="$(mktemp -d)"; (cd "$ROOT" && bash "$SCRIPTS/release-notes-check.sh") > "$WORK/log" 2>&1
}
t_the_repository_has_seed_notes() { [ "$(find "$ROOT/release-notes" -name "2026-12-14-*.md" | wc -l)" -ge 2 ]; }

# ── release-notes.sh: notes and pull requests between two commits ──────────────────────────────────────────────────
repo() {
  setup; git init -q -b main "$WORK/repo"; cd "$WORK/repo" || return 1
  git config user.email t@example.com; git config user.name t
  mkdir -p src/Hoss.Ui docs && echo a > src/Hoss.Ui/a.razor && echo a > docs/a.md && git add -A && git commit -qm "Start"
}
# merge_pr <number> <title> <file>...: one squash-merged pull request touching those files ("Title (#N)").
merge_pr() {
  local n="$1" title="$2"; shift 2
  local f; for f in "$@"; do mkdir -p "$(dirname "$f")"; [ -f "$f" ] && [[ "$f" == release-notes/* ]] || echo "$RANDOM" >> "$f"; done
  git add -A; git commit -qm "$title (#$n)"
}
APP_PATHS=$'src/Hoss.Ui\nsrc/Hoss.Shell\nsrc/Hoss.Shared'
collect() { # collect <base> [env...]
  local base="$1"; shift
  env BASE="$base" HEAD_SHA="$(git rev-parse HEAD)" OUT="$WORK/out" REPO=david-acm/hoss PATHS="$APP_PATHS" "$@" \
    bash "$SCRIPTS/release-notes.sh" > "$WORK/log" 2>&1; echo $? > "$WORK/exit"
}
whats_new() { cat "$WORK/out/whats-new.txt"; }

t_collect_takes_the_notes_added_since_base() {
  repo || return 1; local base; base="$(git rev-parse HEAD)"
  note release-notes/2026-12-14-swap.md 2026-12-14-swap "Swapping asks for trump" players "" "Your ask starts on trump."
  merge_pr 153 "Hoss swap: ask for the best trump" src/Hoss.Ui/swap.razor release-notes/2026-12-14-swap.md
  collect "$base"
  exit_is 0 && whats_new | grep -q "Swapping asks for trump" && whats_new | grep -q "Your ask starts on trump." &&
    ! whats_new | grep -q "Hoss swap: ask for the best trump"
}
t_collect_skips_notes_released_before_base() {
  repo || return 1
  note release-notes/2026-12-13-old.md 2026-12-13-old "Old news" players; merge_pr 140 "Old" src/Hoss.Ui/o.razor release-notes/2026-12-13-old.md
  local base; base="$(git rev-parse HEAD)"
  note release-notes/2026-12-14-new.md 2026-12-14-new "New news" players; merge_pr 141 "New" src/Hoss.Ui/n.razor release-notes/2026-12-14-new.md
  collect "$base"
  exit_is 0 && whats_new | grep -q "New news" && ! whats_new | grep -q "Old news"
}
t_collect_falls_back_to_the_pr_title_for_an_app_change_without_a_note() {
  repo || return 1; local base; base="$(git rev-parse HEAD)"
  merge_pr 152 "Brass on the filled buttons" src/Hoss.Ui/b.razor.css
  collect "$base"
  exit_is 0 && whats_new | grep -q "Brass on the filled buttons (#152)" && [ "$(output prs)" = 152 ]
}
t_collect_leaves_out_prs_outside_the_paths() {
  # A CI-only or docs-only pull request is not in the app: no line, no link.
  repo || return 1; local base; base="$(git rev-parse HEAD)"
  merge_pr 144 "CI runs only what it needs" .github/workflows/ci.yml; merge_pr 145 "Docs" docs/b.md
  merge_pr 152 "Brass" src/Hoss.Ui/b.razor.css
  collect "$base"
  exit_is 0 && ! whats_new | grep -q "CI runs only" && ! whats_new | grep -q "Docs" && [ "$(output prs)" = 152 ]
}
t_collect_links_a_pr_that_adds_a_note_outside_the_paths() {
  repo || return 1; local base; base="$(git rev-parse HEAD)"
  note release-notes/2026-12-14-bots.md 2026-12-14-bots "Smarter bots" players; merge_pr 150 "Bots" src/Hoss/Bot.cs release-notes/2026-12-14-bots.md
  collect "$base"
  exit_is 0 && [ "$(output prs)" = 150 ] && whats_new | grep -q "Smarter bots"
}
t_collect_every_path_when_no_paths_are_given() {
  repo || return 1; local base; base="$(git rev-parse HEAD)"
  merge_pr 144 "CI change" .github/workflows/ci.yml
  collect "$base" PATHS=
  exit_is 0 && [ "$(output prs)" = 144 ]
}
t_collect_keeps_the_merge_order_of_prs() {
  repo || return 1; local base; base="$(git rev-parse HEAD)"
  merge_pr 149 "Celebrations" src/Hoss.Ui/c.razor; merge_pr 152 "Brass" src/Hoss.Ui/b.razor; merge_pr 154 "Motion" src/Hoss.Ui/m.razor
  collect "$base"
  exit_is 0 && [ "$(output prs)" = "149 152 154" ] && grep -q '^149	Celebrations$' "$WORK/out/prs"
}
t_collect_reads_merge_commits_too() {
  repo || return 1; local base; base="$(git rev-parse HEAD)"
  git checkout -q -b feature; echo x > src/Hoss.Ui/f.razor; git add -A; git commit -qm "Work"; git checkout -q main
  git merge -q --no-ff feature -m "Merge pull request #160 from someone/feature"
  collect "$base"
  exit_is 0 && [ "$(output prs)" = 160 ]
}
t_collect_puts_tester_notes_in_their_own_section() {
  repo || return 1; local base; base="$(git rev-parse HEAD)"
  note release-notes/2026-12-14-p.md 2026-12-14-p "Player thing" players "Play a Hoss hand."
  note release-notes/2026-12-14-t.md 2026-12-14-t "Tester thing" testers
  merge_pr 153 "Both" src/Hoss.Ui/x.razor release-notes/2026-12-14-p.md release-notes/2026-12-14-t.md
  collect "$base"
  exit_is 0 && python3 - "$WORK/out/whats-new.txt" <<'PY'
import sys
t = open(sys.argv[1]).read()
assert t.index("WHAT'S NEW") < t.index("Player thing") < t.index("FOR TESTERS") < t.index("Tester thing"), t
assert "To test: Play a Hoss hand." in t, t
PY
}
t_collect_names_the_flag_on_a_flagged_notes_test_line() {
  # Testers can switch flags, so a flagged note stays in What to Test, with its flag named.
  repo || return 1; local base; base="$(git rev-parse HEAD)"
  note release-notes/2026-12-15-hard.md 2026-12-15-hard "Hard bots" players "Pick HARD."; flag_note release-notes/2026-12-15-hard.md HardBot
  merge_pr 180 "Hard bots" src/Hoss.Ui/h.razor release-notes/2026-12-15-hard.md
  collect "$base"
  exit_is 0 && whats_new | grep -q "Hard bots" && whats_new | grep -q "To test (HardBot flag on): Pick HARD." &&
    grep -q 'HardBot flag on' "$WORK/out/notes.md"
}
t_collect_writes_a_markdown_body_with_the_pr_list() {
  repo || return 1; local base; base="$(git rev-parse HEAD)"
  note release-notes/2026-12-14-swap.md 2026-12-14-swap "Swapping asks for trump" players
  merge_pr 153 "Hoss swap" src/Hoss.Ui/s.razor release-notes/2026-12-14-swap.md; merge_pr 152 "Brass" src/Hoss.Ui/b.razor
  collect "$base"
  exit_is 0 && grep -q '\*\*Swapping asks for trump\*\*' "$WORK/out/notes.md" && grep -q '^- #153 Hoss swap$' "$WORK/out/notes.md" &&
    grep -q '^- #152 Brass$' "$WORK/out/notes.md"
}
t_collect_says_so_when_nothing_changed() {
  repo || return 1; local base; base="$(git rev-parse HEAD)"; merge_pr 144 "CI" .github/x.yml
  collect "$base"
  exit_is 0 && whats_new | grep -qi "no changes" && [ -z "$(output prs)" ]
}
t_collect_caps_whats_new_at_4000_characters() {
  repo || return 1; local base; base="$(git rev-parse HEAD)"; local i
  for i in $(seq 100 160); do merge_pr "$i" "A rather long pull request title that says a great deal about change number $i" "src/Hoss.Ui/f$i.razor"; done
  collect "$base"
  exit_is 0 && [ "$(python3 -c 'import sys; print(len(open(sys.argv[1], encoding="utf-8").read()))' "$WORK/out/whats-new.txt")" -le 4000 ] &&
    whats_new | grep -qi "github release"
}
t_collect_emits_whats_new_as_base64() {
  repo || return 1; local base; base="$(git rev-parse HEAD)"; merge_pr 152 "Brass ♠" src/Hoss.Ui/b.razor
  collect "$base"
  exit_is 0 && [ "$(output whats_new_b64 | base64 -d)" = "$(whats_new)" ]
}
t_collect_refuses_a_base_that_is_not_an_ancestor() {
  repo || return 1; git checkout -q -b other; merge_pr 1 "Elsewhere" src/Hoss.Ui/e.razor; local other; other="$(git rev-parse HEAD)"
  git checkout -q main; merge_pr 2 "Here" src/Hoss.Ui/h.razor
  collect "$other"
  exit_is 1 && says "ancestor"
}

# ── release-base.sh: the previous released commit ──────────────────────────────────────────────────────────────────
# runs_json <workflow-file-key> <json>: the fake runs list for a workflow.
runs() { printf '%s' "$2" > "$FAKE_API/repos_david-acm_hoss_actions_workflows_$1_runs_branch_main_per_page_100.json"; }
run_obj() { printf '{"id":%s,"run_number":%s,"head_sha":"%s","event":"%s","status":"completed","conclusion":"%s","html_url":"https://github.com/r/%s"}' "$@" "$1"; }
base_of() { env PATH="$WORK/fakes:$PATH" REPO=david-acm/hoss "$@" bash "$SCRIPTS/release-base.sh" > "$WORK/log" 2>&1; echo $? > "$WORK/exit"; }
three_commits() { repo || return 1; merge_pr 1 "One" src/Hoss.Ui/1; C1="$(git rev-parse HEAD)"; merge_pr 2 "Two" src/Hoss.Ui/2; C2="$(git rev-parse HEAD)"
  merge_pr 3 "Three" src/Hoss.Ui/3; C3="$(git rev-parse HEAD)"; }

t_base_testflight_is_the_previous_successful_upload() {
  three_commits || return 1
  runs ios-release.yml "{\"workflow_runs\":[$(run_obj 903 43 "$C3" push success),$(run_obj 902 42 "$C2" push failure),$(run_obj 901 41 "$C1" workflow_dispatch success)]}"
  base_of MODE=testflight BUILD_NUMBER=43
  exit_is 0 && [ "$(output head)" = "$C3" ] && [ "$(output base)" = "$C1" ] && [ "$(output previous_build)" = 41 ] && says "build 41"
}
t_base_testflight_head_comes_from_the_build_number() {
  three_commits || return 1
  runs ios-release.yml "{\"workflow_runs\":[$(run_obj 903 43 "$C3" push success),$(run_obj 902 42 "$C2" push success),$(run_obj 901 41 "$C1" push success)]}"
  base_of MODE=testflight BUILD_NUMBER=42
  exit_is 0 && [ "$(output head)" = "$C2" ] && [ "$(output base)" = "$C1" ]
}
t_base_testflight_ignores_pull_request_runs() {
  three_commits || return 1
  runs ios-release.yml "{\"workflow_runs\":[$(run_obj 903 43 "$C3" push success),$(run_obj 902 42 "$C2" pull_request success),$(run_obj 901 41 "$C1" push success)]}"
  base_of MODE=testflight BUILD_NUMBER=43
  exit_is 0 && [ "$(output base)" = "$C1" ]
}
t_base_falls_back_to_recent_commits_without_an_earlier_release() {
  three_commits || return 1
  runs ios-release.yml "{\"workflow_runs\":[$(run_obj 903 43 "$C3" push success)]}"
  base_of MODE=testflight BUILD_NUMBER=43 FALLBACK_COMMITS=2
  exit_is 0 && [ "$(output base)" = "$C1" ] && says "fallback"
}
t_base_falls_back_when_the_previous_commit_is_not_an_ancestor() {
  three_commits || return 1
  git checkout -q -b gone "$C1"; merge_pr 9 "Gone" src/Hoss.Ui/g; local gone; gone="$(git rev-parse HEAD)"; git checkout -q main
  runs ios-release.yml "{\"workflow_runs\":[$(run_obj 903 43 "$C3" push success),$(run_obj 901 41 "$gone" push success)]}"
  base_of MODE=testflight BUILD_NUMBER=43 FALLBACK_COMMITS=1
  exit_is 0 && [ "$(output base)" = "$C2" ] && says "not an ancestor"
}
t_base_testflight_fails_without_its_build() {
  three_commits || return 1
  runs ios-release.yml "{\"workflow_runs\":[$(run_obj 901 41 "$C1" push success)]}"
  base_of MODE=testflight BUILD_NUMBER=43
  exit_is 1 && says "43"
}
jobs_of() { printf '{"jobs":[{"name":"%s","conclusion":"%s"}]}' "$2" "$3" > "$FAKE_API/repos_david-acm_hoss_actions_runs_$1_jobs_per_page_100.json"; }
t_base_prod_is_the_previous_run_that_rolled_prod() {
  three_commits || return 1
  runs deploy.yml "{\"workflow_runs\":[$(run_obj 503 13 "$C3" push success),$(run_obj 502 12 "$C2" push success),$(run_obj 501 11 "$C1" push success)]}"
  jobs_of 502 "Production / Wait for CI" success   # superseded: CI waited, prod never rolled
  jobs_of 501 "Production / Deploy to Azure (prod)" success
  base_of MODE=prod HEAD_SHA="$C3" RUN_ID=503
  exit_is 0 && [ "$(output head)" = "$C3" ] && [ "$(output base)" = "$C1" ]
}
t_base_prod_skips_a_failed_roll() {
  three_commits || return 1
  runs deploy.yml "{\"workflow_runs\":[$(run_obj 503 13 "$C3" push success),$(run_obj 502 12 "$C2" push failure),$(run_obj 501 11 "$C1" push success)]}"
  jobs_of 502 "Production / Deploy to Azure (prod)" failure; jobs_of 501 "Production / Deploy to Azure (prod)" success
  base_of MODE=prod HEAD_SHA="$C3" RUN_ID=503
  exit_is 0 && [ "$(output base)" = "$C1" ]
}
t_base_rejects_an_unknown_mode() { setup; base_of MODE=staging; exit_is 1; }

for t in $(declare -F | awk '{print $3}' | grep '^t_'); do check "$t" "$t"; done
echo "release-notes.test.sh: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
