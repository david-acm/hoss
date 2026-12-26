#!/usr/bin/env bash
# CI's "Release notes" job: every file under release-notes/ is a note the in-app "What's new" screen and the TestFlight
# notes can read (docs/release-notes.md). A note is release-notes/<YYYY-MM-DD>-<slug>.md:
#
#   ---
#   id: 2026-12-14-swap-asks-trump     the file name without .md
#   title: Swapping asks for trump     player language, at most 40 characters (testers' notes: 60)
#   audience: players                  players | testers (testers: only in the TestFlight notes)
#   testers: Start a Hoss hand...      optional: how to test it, for TestFlight only
#   flag: HardBot                      optional: the HossFeatures flag the feature is behind; the app shows the note to
#                                      players only while it is on (TestFlight keeps it, naming the flag)
#   ---
#   One or two plain sentences for players (at most 400 characters).
#
# Values may be quoted ("..." or '...'); no comments, no other keys, no key twice, LF line endings. No PR or issue
# numbers (#123) in the title, the text or the testers line: players never see them.
#
# A players' title is the landing page's What's new headline while its note is the newest: a second line there pushes the
# page down, and the name field under an iPhone's keyboard. Notes dated before PLAYER_TITLE_SINCE keep their titles.
#
# Usage: release-notes-check.sh [dir]   (default release-notes; a missing folder has no notes, which passes)
#        source it for note_field <file> <key> and note_body <file> (release-notes.sh does).
# Output: one ::error file=...:: line per problem; exit 1 when any note is wrong. Tested by tests/scripts/release-notes.test.sh.
set -euo pipefail

readonly NOTE_KEYS="id title audience testers flag"
# The flags a note may name: HossFeatures' nameof constants (not Route). HOSS_FEATURES overrides the file.
HOSS_FEATURES="${HOSS_FEATURES:-$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)/src/Hoss.Shared/Features/GetFeatures/HossFeatures.cs}"
hoss_flags() { sed -nE 's/^[[:space:]]*public const string ([A-Za-z0-9_]+) = nameof\(\1\);.*/\1/p' "$HOSS_FEATURES" 2>/dev/null; }
readonly TITLE_MAX=60 PLAYER_TITLE_MAX=40 PLAYER_TITLE_SINCE=2026-12-24 TEXT_MAX=400

# note_front <file>: the front-matter lines (between the first two --- lines), or exit 1 when there is none.
note_front() { awk 'NR == 1 { if ($0 != "---") exit 1; next } $0 == "---" { done = 1; exit } { print } END { if (!done) exit 1 }' "$1"; }
# note_field <file> <key>: the value, quotes taken off; empty when absent.
note_field() {
  note_front "$1" | awk -v k="$2" 'index($0, k ": ") == 1 { v = substr($0, length(k) + 3)
      if (v ~ /^".*"$/ || v ~ /^'\''.*'\''$/) v = substr(v, 2, length(v) - 2); print v; exit }'
}
# note_body <file>: the text after the front matter, blank lines at either end dropped.
note_body() {
  awk 'NR == 1 { next } !done && $0 == "---" { done = 1; next } done { print }' "$1" | sed -e '/./,$!d' | sed -e ':a' -e '/^\n*$/{$d;N;ba' -e '}'
}

check_note() { # check_note <path>: prints one problem per line
  local f="$1" name id value key keys=() front body title_max=$TITLE_MAX
  name="$(basename "$f" .md)"
  if [[ ! "$name" =~ ^([0-9]{4}-[0-9]{2}-[0-9]{2})-[a-z0-9]+(-[a-z0-9]+)*$ ]] || \
     [ "$(date -u -d "${BASH_REMATCH[1]:-x}" +%F 2>/dev/null)" != "${BASH_REMATCH[1]:-}" ]; then
    echo "the file name must be <YYYY-MM-DD>-<slug>.md: a real date, then lower-case words joined by '-'"
  fi
  if grep -q $'\r' "$f"; then echo "CRLF line endings: save it with LF"; return; fi
  if ! front="$(note_front "$f")"; then echo "no front matter: the file must start with a --- line and close it with another"; return; fi
  while IFS= read -r line; do
    [ -n "$line" ] || continue
    if [[ ! "$line" =~ ^([a-z]+):\ (.*)$ ]]; then echo "front matter line is not 'key: value': $line"; continue; fi
    key="${BASH_REMATCH[1]}"; value="${BASH_REMATCH[2]}"
    [[ " $NOTE_KEYS " == *" $key "* ]] || echo "unknown key '$key' (allowed: $NOTE_KEYS)"
    [[ " ${keys[*]:-} " != *" $key "* ]] || echo "key '$key' appears twice"
    keys+=("$key")
    if [[ ! "$value" =~ ^\".*\"$ && ! "$value" =~ ^\'.*\'$ && "$value" =~ [[:space:]]# ]]; then
      echo "no comments in the front matter ('$key' has one): quote the value if it holds a '#'"
    fi
  done <<<"$front"
  for key in id title audience; do [ -n "$(note_field "$f" "$key")" ] || echo "missing '$key'"; done
  id="$(note_field "$f" id)"
  [ -z "$id" ] || [ "$id" = "$name" ] || echo "id '$id' must be the file name without .md ('$name')"
  value="$(note_field "$f" audience)"
  [ -z "$value" ] || [[ "$value" =~ ^(players|testers)$ ]] || echo "audience must be players or testers, not '$value'"
  if [[ " ${keys[*]:-} " == *" flag "* ]]; then
    value="$(note_field "$f" flag)"
    if [ -z "$value" ] || ! hoss_flags | grep -qxF -- "$value"; then
      echo "flag '$value' is not a flag in HossFeatures ($(hoss_flags | xargs | sed 's/ /, /g'))"
    fi
  fi
  value="$(note_field "$f" title)"
  if [ "$(note_field "$f" audience)" = players ] && [[ ! "$name" < "$PLAYER_TITLE_SINCE" ]]; then title_max=$PLAYER_TITLE_MAX; fi
  [ "${#value}" -le "$title_max" ] || echo "title is ${#value} characters: keep it to $title_max"
  body="$(note_body "$f")"
  [ -n "$(tr -d '[:space:]' <<<"$body")" ] || echo "empty body: write one or two plain sentences for players under the front matter"
  [ "${#body}" -le "$TEXT_MAX" ] || echo "the body is ${#body} characters: keep it to $TEXT_MAX (one or two sentences)"
  value="$(note_field "$f" testers)"
  [ "${#value}" -le "$TEXT_MAX" ] || echo "testers is ${#value} characters: keep it to $TEXT_MAX"
  if grep -qE '#[0-9]+' <<<"$(note_field "$f" title)"$'\n'"$body"$'\n'"$value"; then
    echo "no PR or issue numbers (#123): players never see them, and the PR list is in the GitHub release"
  fi
}

main() {
  local dir="${1:-release-notes}" f problems bad=0 total=0
  export LC_ALL=C.UTF-8
  [ -d "$dir" ] || { echo "release-notes: no $dir folder, no notes to check"; return 0; }
  while IFS= read -r f; do
    [ -n "$f" ] || continue
    if [ -d "$f" ]; then echo "::error file=$f::a folder in $dir: notes are files directly in $dir"; bad=$((bad+1)); total=$((total+1)); continue; fi
    total=$((total+1))
    if [[ "$f" != *.md ]]; then echo "::error file=$f::not a note: every file in $dir is <YYYY-MM-DD>-<slug>.md (docs/release-notes.md)"; bad=$((bad+1)); continue; fi
    problems="$(check_note "$f")"
    if [ -n "$problems" ]; then
      bad=$((bad+1))
      while IFS= read -r p; do echo "::error file=$f::$p"; done <<<"$problems"
    fi
  done < <(find "$dir" -mindepth 1 -maxdepth 1 | sort)
  if [ "$bad" -gt 0 ]; then
    echo "release-notes: $bad of $total notes need fixing (docs/release-notes.md)" >&2
    return 1
  fi
  echo "release-notes: $total note$([ "$total" = 1 ] || echo s) OK"
}

if [ "${BASH_SOURCE[0]}" = "$0" ]; then main "$@"; fi
