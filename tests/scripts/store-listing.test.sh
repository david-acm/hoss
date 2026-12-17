#!/usr/bin/env bash
# The App Store listing text (store/, store/README.md): every locale has every field, and every field keeps to App
# Store Connect's limits, counted in characters as Apple counts them (not bytes: Spanish has accents). A field is the
# file's text without its final newline. The checker is check_store; the self-tests below feed it broken copies, so a
# checker that stopped catching a limit fails here too. Run in CI's Build & test; no .NET, no network.
# Run: bash tests/scripts/store-listing.test.sh            (STORE_DIR=<dir> checks another folder)
set -uo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(cd "$HERE/../.." && pwd)"
export LC_ALL=C.UTF-8
PASS=0; FAILED=0

# The fields of each locale folder and their limits (App Store Connect, 2026).
FIELDS=(name:30 subtitle:30 promotional-text:170 description:4000 keywords:100 support-url:255 privacy-url:255 marketing-url:255)
# The text App Review reads (one, in English) and its limit.
REVIEW_NOTES=review-notes.txt:4000

chars() { local text; text="$(cat "$1")"; printf '%s' "$text" | wc -m | tr -d ' '; }

# check_store <dir>: prints one line per problem; fails if there is any.
check_store() {
  local dir="$1" problems=0 locale field file limit count text
  local locales=()
  for locale in "$dir"/*/; do [ -d "$locale" ] && locales+=("$(basename "$locale")"); done
  [ "${#locales[@]}" -gt 0 ] || { echo "no locale folders in $dir"; return 1; }
  for want in en-US es-MX; do
    [ -d "$dir/$want" ] || { echo "missing locale $want"; problems=1; }
  done
  for locale in "${locales[@]}"; do
    for entry in "${FIELDS[@]}"; do
      field="${entry%%:*}"; limit="${entry##*:}"; file="$dir/$locale/$field.txt"
      [ -f "$file" ] || { echo "$locale: missing $field.txt"; problems=1; continue; }
      count="$(chars "$file")"; text="$(cat "$file")"
      [ "$count" -gt 0 ] || { echo "$locale/$field.txt is empty"; problems=1; continue; }
      [ "$count" -le "$limit" ] || { echo "$locale/$field.txt: $count characters, the limit is $limit"; problems=1; }
      if [[ "$field" != description && "$field" != promotional-text ]] && [ "$(printf '%s' "$text" | wc -l)" -gt 0 ]; then
        echo "$locale/$field.txt: one line only"; problems=1
      fi
      if grep -qE '[[:space:]]$' "$file"; then echo "$locale/$field.txt: trailing whitespace"; problems=1; fi
      if grep -qE '[$€£]|USD|\bprice|\bprecio' "$file"; then echo "$locale/$field.txt: no prices in the listing"; problems=1; fi
      case "$field" in
        keywords)
          if [[ "$text" == *", "* || "$text" == *" ,"* ]]; then echo "$locale/keywords.txt: no spaces around commas"; problems=1; fi
          if [[ "$text" == *",,"* || "$text" == ,* || "$text" == *, ]]; then echo "$locale/keywords.txt: an empty keyword"; problems=1; fi
          if [ "$(tr ',' '\n' <<<"$text" | tr '[:upper:]' '[:lower:]' | sort | uniq -d | wc -l)" -gt 0 ]; then
            echo "$locale/keywords.txt: a keyword twice"; problems=1
          fi
          ;;
        *-url)
          [[ "$text" =~ ^https://[^[:space:]]+$ ]] || { echo "$locale/$field.txt: not one https:// URL"; problems=1; } ;;
      esac
    done
  done
  field="${REVIEW_NOTES%%:*}"; limit="${REVIEW_NOTES##*:}"
  if [ -f "$dir/$field" ]; then
    count="$(chars "$dir/$field")"
    [ "$count" -le "$limit" ] || { echo "$field: $count characters, the limit is $limit"; problems=1; }
  else
    echo "missing $field"; problems=1
  fi
  return "$problems"
}

check() {
  local name="$1"; shift
  if "$@" > "$LOG" 2>&1; then PASS=$((PASS+1)); else FAILED=$((FAILED+1)); echo "FAIL: $name"; sed 's/^/    | /' "$LOG"; fi
}

WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
LOG="$WORK/log"
STORE="${STORE_DIR:-$ROOT/store}"

t_the_listing_keeps_every_limit() { check_store "$STORE"; }
check "store/: every field of every locale keeps App Store Connect's limits" t_the_listing_keeps_every_limit

# A good copy to break, one way per self-test.
copy() { rm -rf "$WORK/s"; mkdir -p "$WORK/s"; cp -R "$STORE"/. "$WORK/s"/; }
rejects() { ! check_store "$WORK/s" > "$WORK/out" 2>&1 && grep -q -- "$1" "$WORK/out"; }

t_long_subtitle() { copy && printf '%s\n' "A subtitle that is far too long to fit" > "$WORK/s/en-US/subtitle.txt" && rejects "subtitle.txt: 38 characters"; }
check "a 38-character subtitle is refused" t_long_subtitle

t_accents_count_once() { copy && printf '%s\n' "ÁÉÍÓÚáéíóúñÑ¿¡ÁÉÍÓÚáéíóúñÑ¿¡ÁÉ" > "$WORK/s/es-MX/subtitle.txt" && check_store "$WORK/s"; }
check "an accented letter counts as one character (30 of them fit a subtitle)" t_accents_count_once

t_long_promo() { copy && head -c 171 /dev/zero | tr '\0' 'a' > "$WORK/s/es-MX/promotional-text.txt" && rejects "promotional-text.txt: 171 characters"; }
check "171 characters of promotional text are refused" t_long_promo

t_long_description() { copy && head -c 4001 /dev/zero | tr '\0' 'a' > "$WORK/s/en-US/description.txt" && rejects "description.txt: 4001 characters"; }
check "a 4001-character description is refused" t_long_description

t_long_keywords() { copy && head -c 101 /dev/zero | tr '\0' 'k' > "$WORK/s/en-US/keywords.txt" && rejects "keywords.txt: 101 characters"; }
check "101 characters of keywords are refused" t_long_keywords

t_spaced_keywords() { copy && printf '%s\n' "cards, trump" > "$WORK/s/en-US/keywords.txt" && rejects "no spaces around commas"; }
check "a space after a comma in the keywords is refused" t_spaced_keywords

t_repeated_keyword() { copy && printf '%s\n' "trump,bots,Trump" > "$WORK/s/en-US/keywords.txt" && rejects "a keyword twice"; }
check "a keyword given twice is refused" t_repeated_keyword

t_missing_field() { copy && rm "$WORK/s/es-MX/keywords.txt" && rejects "es-MX: missing keywords.txt"; }
check "a locale without a field is refused" t_missing_field

t_missing_locale() { copy && rm -r "$WORK/s/es-MX" && rejects "missing locale es-MX"; }
check "a listing without Spanish is refused" t_missing_locale

t_plain_url() { copy && printf '%s\n' "http://example.com/support" > "$WORK/s/en-US/support-url.txt" && rejects "not one https:// URL"; }
check "a support URL that is not https is refused" t_plain_url

t_price() { copy && printf '%s\n' "Only \$1.99 today" > "$WORK/s/en-US/promotional-text.txt" && rejects "no prices"; }
check "a price in the listing is refused" t_price

t_two_line_name() { copy && printf 'Hoss\nCard Game\n' > "$WORK/s/en-US/name.txt" && rejects "name.txt: one line only"; }
check "a name on two lines is refused" t_two_line_name

t_long_review_notes() { copy && head -c 4001 /dev/zero | tr '\0' 'a' > "$WORK/s/review-notes.txt" && rejects "review-notes.txt: 4001 characters"; }
check "4001 characters of review notes are refused" t_long_review_notes

echo "store-listing: $PASS passed, $FAILED failed"
[ "$FAILED" = 0 ]
