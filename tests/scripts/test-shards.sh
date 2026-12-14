#!/usr/bin/env bash
# CI's test shards (.github/workflows/ci.yml): the E2E and Chaos test classes each parallel job runs. A shard is one
# matrix entry with a `<key>: ClassA ClassB ...` line (e2e_classes, chaos_classes), balanced by measured class time.
# The lists are written by hand; `check` keeps them honest against the test sources, so a new, renamed or moved class
# can never fall out of every shard (or run twice).
#
# Usage:
#   test-shards.sh check <workflow> <key> <test-dir> <category>
#       Fails unless every class under <test-dir> tagged [Trait("Category", "<category>")] is in exactly one `<key>:`
#       list of <workflow>, and every listed class is such a class. bin/ and obj/ are not sources.
#   test-shards.sh filter <class>...
#       The dotnet test --filter selecting those classes, e.g. (FullyQualifiedName~.AShould.|FullyQualifiedName~.BShould.)
#       The dots match the whole class name: FeedbackShould never selects FeedbackInboxShould.
set -euo pipefail

usage() { echo "usage: test-shards.sh check <workflow> <key> <test-dir> <category> | filter <class>..." >&2; exit 2; }

# The classes tagged with the category: a [Trait("Category", "<category>")] line, then (past other attributes,
# blank lines and comments) the class declaration. A method-level trait is followed by a method, so it never counts.
tagged_classes() {
  local dir="$1" category="$2"
  # shellcheck disable=SC2016 # the awk program is single-quoted on purpose
  find "$dir" -name '*.cs' -not -path '*/bin/*' -not -path '*/obj/*' -print0 | sort -z |
    xargs -0 -r awk -v trait="[Trait(\"Category\", \"$category\")]" '
      FNR == 1 { want = 0 }
      index($0, trait) { want = 1; next }
      want && match($0, /class [A-Za-z_][A-Za-z0-9_]*/) { print substr($0, RSTART + 6, RLENGTH - 6); want = 0; next }
      want && $0 !~ /^[[:space:]]*(\[|\/\/|$)/ { want = 0 }
    ' | sort
}

check() {
  local workflow="$1" key="$2" dir="$3" category="$4" lists listed sources failed=0 class count
  lists="$(sed -n "s/^[[:space:]]*-\{0,1\}[[:space:]]*$key:[[:space:]]*//p" "$workflow" | tr -d "\"'")"
  if [ -z "$lists" ]; then echo "test-shards: no $key lists in $workflow" >&2; exit 1; fi
  listed="$(tr -s ' \t' '\n' <<< "$lists" | sed '/^$/d' | sort)"
  sources="$(tagged_classes "$dir" "$category")"
  if [ -z "$sources" ]; then echo "test-shards: no class tagged Category=$category under $dir" >&2; exit 1; fi

  while IFS= read -r class; do
    count="$(grep -cx -- "$class" <<< "$listed" || true)"
    if [ "$count" = 0 ]; then
      echo "test-shards: $class is in no shard: add it to one $key list in $workflow" >&2; failed=1
    elif [ "$count" -gt 1 ]; then
      echo "test-shards: $class is in $count shards of $key in $workflow: keep it in one" >&2; failed=1
    fi
  done <<< "$sources"
  while IFS= read -r class; do
    grep -qx -- "$class" <<< "$sources" ||
      { echo "test-shards: $class is in a shard but no class tagged Category=$category under $dir has that name" >&2; failed=1; }
  done < <(uniq <<< "$listed")

  [ "$failed" = 0 ] || exit 1
  echo "test-shards: Category=$category: $(wc -l <<< "$sources" | tr -d ' ') class(es) in $(wc -l <<< "$lists" | tr -d ' ') shard(s), each once"
}

filter() {
  [ "$#" -gt 0 ] || { echo "test-shards: filter needs at least one class" >&2; exit 1; }
  local parts=() class
  for class in "$@"; do parts+=("FullyQualifiedName~.$class."); done
  local IFS='|'
  echo "(${parts[*]})"
}

case "${1:-}" in
  check) [ "$#" = 5 ] || usage; check "$2" "$3" "$4" "$5" ;;
  filter) shift; filter "$@" ;;
  *) usage ;;
esac
