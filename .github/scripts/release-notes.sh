#!/usr/bin/env bash
# What changed between two released commits (docs/release-notes.md), for TestFlight's "What to Test", the GitHub
# pre-release of a TestFlight build and the where-it-shipped links:
#   - the notes: every release-notes/*.md file added between BASE and HEAD_SHA (git diff by path), sorted by id;
#   - the pull requests: each first-parent commit in BASE..HEAD_SHA that names one ("Title (#N)", a squash merge, or
#     "Merge pull request #N from ...") and changed something under PATHS or added a note. A pull request that touched
#     PATHS without adding a note is listed by its title under "Also in this build" (TestFlight only; players never
#     see it: the in-app screen reads the note files).
#
# Inputs (env): BASE, HEAD_SHA (commits; BASE must be an ancestor), OUT (output folder), PATHS (newline-separated git
#   pathspecs; empty: every path), NOTES_DIR (default release-notes), MAX_CHARS (default 4000: App Store Connect's limit),
#   SINCE (optional, e.g. "build 41", for the text).
# Outputs: $OUT/whats-new.txt (plain text, at most MAX_CHARS characters), $OUT/notes.md (markdown for a GitHub
#   release), $OUT/prs ("<number><TAB><title>" per line, in merge order); prs (space-separated), notes (how many) and
#   whats_new_b64 on stdout and in $GITHUB_OUTPUT. No network: run from a checkout with full history.
# Tested by tests/scripts/release-notes.test.sh.
set -euo pipefail
export LC_ALL=C.UTF-8

die() { echo "::error title=Release notes::$*" >&2; exit 1; }
emit() {
  echo "$1=$2"
  if [ -n "${GITHUB_OUTPUT:-}" ]; then echo "$1=$2" >> "$GITHUB_OUTPUT"; fi
}

BASE="${BASE:-}"
HEAD_SHA="${HEAD_SHA:-HEAD}"
OUT="${OUT:?OUT is required}"
PATHS="${PATHS:-}"
NOTES_DIR="${NOTES_DIR:-release-notes}"
MAX_CHARS="${MAX_CHARS:-4000}"
SINCE="${SINCE:-}"

# shellcheck source=.github/scripts/release-notes-check.sh
source "$(dirname "${BASH_SOURCE[0]}")/release-notes-check.sh"

git cat-file -e "${HEAD_SHA}^{commit}" 2>/dev/null || die "HEAD_SHA '$HEAD_SHA' is not a commit in this checkout"
git cat-file -e "${BASE}^{commit}" 2>/dev/null || die "BASE '$BASE' is not a commit in this checkout (fetch-depth: 0?)"
git merge-base --is-ancestor "$BASE" "$HEAD_SHA" || die "BASE ${BASE:0:7} is not an ancestor of ${HEAD_SHA:0:7}"
mkdir -p "$OUT"
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT

pathspecs=()
while IFS= read -r p; do [ -z "$p" ] || pathspecs+=("$p"); done <<<"$PATHS"

# The notes added in the range, read as they are at HEAD_SHA.
mapfile -t note_files < <(git diff --no-renames --name-only --diff-filter=A "$BASE" "$HEAD_SHA" -- "$NOTES_DIR/*.md" | sort)
players=(); testers=()
for path in "${note_files[@]}"; do
  [ -n "$path" ] || continue
  f="$work/$(basename "$path")"; git show "$HEAD_SHA:$path" > "$f"
  if [ "$(note_field "$f" audience)" = testers ]; then testers+=("$f"); else players+=("$f"); fi
done

# The pull requests, in merge order.
: > "$OUT/prs"; fallback=()
while IFS= read -r sha; do
  [ -n "$sha" ] || continue
  subject="$(git log -1 --format=%s "$sha")"
  if [[ "$subject" =~ ^(.*)\ \(#([0-9]+)\)$ ]]; then n="${BASH_REMATCH[2]}"; title="${BASH_REMATCH[1]}"
  elif [[ "$subject" =~ ^Merge\ pull\ request\ #([0-9]+)\  ]]; then n="${BASH_REMATCH[1]}"
    title="$(git log -1 --format=%b "$sha" | sed -n '/./{p;q}')"; title="${title:-$subject}"
  else continue; fi
  parent="$(git rev-parse -q --verify "$sha^1" 2>/dev/null)" || continue
  added_note="$(git diff --no-renames --name-only --diff-filter=A "$parent" "$sha" -- "$NOTES_DIR/*.md")"
  in_paths=true
  if [ "${#pathspecs[@]}" -gt 0 ] && git diff --quiet "$parent" "$sha" -- "${pathspecs[@]}"; then in_paths=false; fi
  [ -n "$added_note" ] || [ "$in_paths" = true ] || continue
  printf '%s\t%s\n' "$n" "$title" >> "$OUT/prs"
  [ -n "$added_note" ] || fallback+=("$title (#$n)")
done < <(git rev-list --first-parent --reverse "$BASE..$HEAD_SHA")

# flag_words <file>: " (HardBot flag on)" for a note behind a flag (testers can switch flags; players see it only then).
flag_words() { local g; g="$(note_field "$1" flag)"; [ -z "$g" ] || printf ' (%s flag on)' "$g"; }

# whats-new.txt: plain text, as TestFlight shows it.
indent() { sed 's/^/  /'; }
{
  if [ "${#players[@]}" -gt 0 ]; then
    echo "WHAT'S NEW"
    for f in "${players[@]}"; do
      echo "• $(note_field "$f" title)"; note_body "$f" | indent
      t="$(note_field "$f" testers)"; [ -z "$t" ] || echo "  To test$(flag_words "$f"): $t"
    done
  fi
  if [ "${#testers[@]}" -gt 0 ]; then
    [ "${#players[@]}" = 0 ] || echo
    echo "FOR TESTERS"
    for f in "${testers[@]}"; do
      echo "• $(note_field "$f" title)"; note_body "$f" | indent
      t="$(note_field "$f" testers)"; [ -z "$t" ] || echo "  To test$(flag_words "$f"): $t"
    done
  fi
  if [ "${#fallback[@]}" -gt 0 ]; then
    [ $(( ${#players[@]} + ${#testers[@]} )) = 0 ] || echo
    echo "ALSO IN THIS BUILD"
    printf '• %s\n' "${fallback[@]}"
  fi
  if [ $(( ${#players[@]} + ${#testers[@]} + ${#fallback[@]} )) = 0 ]; then
    echo "No changes for players${SINCE:+ since $SINCE}: this build has the same game as the last one."
  fi
} > "$work/whats-new.txt"
python3 - "$work/whats-new.txt" "$OUT/whats-new.txt" "$MAX_CHARS" <<'PY'
import sys
text = open(sys.argv[1], encoding="utf-8").read().rstrip("\n")
limit = int(sys.argv[3])
more = "\n…and more: the full list is in this build's GitHub release."
if len(text) > limit:
    cut = text[: limit - len(more)]
    text = cut[: cut.rfind("\n")] if "\n" in cut else cut
    text += more
open(sys.argv[2], "w", encoding="utf-8").write(text + "\n")
PY

# notes.md: the same content as markdown, then every pull request.
note_md() { # note_md <file>
  local t; t="$(note_field "$1" testers)"
  printf -- '- **%s** — %s' "$(note_field "$1" title)" "$(note_body "$1" | tr '\n' ' ' | sed 's/ $//')"
  [ -z "$t" ] || printf '<br>*To test%s:* %s' "$(flag_words "$1")" "$t"
  echo
}
{
  if [ "${#players[@]}" -gt 0 ]; then echo "### What's new"; for f in "${players[@]}"; do note_md "$f"; done; echo; fi
  if [ "${#testers[@]}" -gt 0 ]; then echo "### For testers"; for f in "${testers[@]}"; do note_md "$f"; done; echo; fi
  if [ "${#fallback[@]}" -gt 0 ]; then echo "### Also in this build"; printf -- '- %s\n' "${fallback[@]}"; echo; fi
  if [ -s "$OUT/prs" ]; then
    echo "### Pull requests"; while IFS=$'\t' read -r n title; do echo "- #$n $title"; done < "$OUT/prs"
  else
    echo "No pull requests${SINCE:+ since $SINCE}."
  fi
} > "$OUT/notes.md"

emit prs "$(cut -f1 "$OUT/prs" | xargs)"
emit notes "${#note_files[@]}"
emit whats_new_b64 "$(base64 -w0 < "$OUT/whats-new.txt")"
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  { echo "### Release notes${SINCE:+ since $SINCE} (\`${BASE:0:7}..${HEAD_SHA:0:7}\`)"; echo; cat "$OUT/notes.md"; } >> "$GITHUB_STEP_SUMMARY"
fi
